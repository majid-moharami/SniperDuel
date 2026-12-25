// Server-side bot for bot-fallback matches (guide §7). A lightweight state machine run from matchLoop.
// Nakama has no physics, so the bot picks cover from the arena layout and, when shooting, sends its ray to
// the human client (BOT_SHOT) which traces it against real colliders and reports back (BOT_SHOT_REPORT).

interface BotBrain {
    targetX: number;
    targetZ: number;
    crouch: boolean;
    moveAccumulator: number;
    peekAt: number;          // clock time to stand up briefly, -1 = never this turn
    peekUntil: number;
    relocateAt: number;
    thinkUntil: number;      // shooter: earliest time to fire
    aimDir: number[];        // current (smoothed) aim direction
    aimTarget: number[] | null;
    awaitingReportSince: number; // -1 when no shot is in flight
    spreadDeg: number;
    headshotBias: number;
    medkitAt: number;        // defender: earliest time to heal this turn
    wantsSmoke: boolean;     // defender: pop smoke when aiming starts
    wantsFrag: boolean;      // shooter: throw a frag this turn
    fragAt: number;          // when to throw it, -1 = not decided yet
}

/** How much wider the bot's shots spread while it aims through smoke. */
const BOT_SMOKE_SPREAD = 3;

function createBotBrain(trophies: number): BotBrain {
    // Slightly sharper bots for higher trophy tiers.
    const skill = Math.min(1, Math.max(0, trophies / 2000));
    return {
        targetX: 0,
        targetZ: 0,
        crouch: false,
        moveAccumulator: 0,
        peekAt: -1,
        peekUntil: -1,
        relocateAt: 0,
        thinkUntil: 0,
        aimDir: [0, 0, 1],
        aimTarget: null,
        awaitingReportSince: -1,
        spreadDeg: 1.8 - 1.0 * skill,
        headshotBias: 0.2 + 0.3 * skill,
        medkitAt: 0,
        wantsSmoke: false,
        wantsFrag: false,
        fragAt: -1,
    };
}

interface BotSpot { x: number; z: number; crouch: boolean; }

/** Cover candidates behind the bot's own walls and unbroken props (x and whether to crouch), from the arena layout. */
function botCoverSpots(state: DuelState, side: number): BotSpot[] {
    const spots: BotSpot[] = [];
    for (let i = 0; i < state.walls.length; i++) {
        const w = state.walls[i];
        if (w.side !== side || w.hp <= 0) continue;
        addCoverSpots(spots, side, w.x, w.z, w.width, w.height, w.thickness);
    }
    for (let i = 0; i < state.props.length; i++) {
        const p = state.props[i];
        if (p.side !== side || p.broken) continue;
        addCoverSpots(spots, side, p.x, p.z, PROP_KINDS[p.kind].width, PROP_KINDS[p.kind].height, PROP_KINDS[p.kind].depth);
    }
    return spots;
}

function addCoverSpots(spots: BotSpot[], side: number, x: number, z: number, width: number, height: number, depth: number) {
    if (height < 1) return;   // too low even when crouching
    const half = width * 0.5 - 0.35;
    for (let k = -1; k <= 1; k++) spots.push({ x: clamp(x + k * half * 0.6, -DUEL_CONFIG.laneHalfWidth, DUEL_CONFIG.laneHalfWidth), z: z + (side === 0 ? -1 : 1) * (depth * 0.5 + 0.7), crouch: height < 1.9 });
}

function botChooseCover(state: DuelState, bot: PlayerRt) {
    const brain = state.bot!;
    const spots = botCoverSpots(state, bot.side);
    if (spots.length === 0) { brain.targetX = bot.x; brain.targetZ = bot.z; return; }
    let best = spots[0], bestScore = -1e9;
    for (let i = 0; i < spots.length; i++) {
        const s = spots[i];
        let score = Math.random() * 1.5 - Math.abs(s.x - bot.x) * 0.1;
        for (let b = 0; b < state.barrels.length; b++) {
            const br = state.barrels[b];
            if (br.exploded) continue;
            const dz = br.z - s.z, dx = br.x - s.x;
            if (dx * dx + dz * dz < br.blastRadius * br.blastRadius) score -= 1.5;
        }
        if (!s.crouch) score += 0.4;
        if (score > bestScore) { bestScore = score; best = s; }
    }
    brain.targetX = best.x;
    brain.targetZ = best.z;
    brain.crouch = best.crouch;
}

function botOnTurnStart(state: DuelState) {
    const bot = state.players[state.botId!];
    const brain = state.bot!;
    if (state.defenderId === bot.userId) {
        botChooseCover(state, bot);
        brain.peekAt = Math.random() < 0.35 ? state.clock + DUEL_CONFIG.hidingSeconds + 2 + Math.random() * 5 : -1;
        brain.peekUntil = -1;
        brain.relocateAt = state.clock + DUEL_CONFIG.hidingSeconds + 4 + Math.random() * 5;
        brain.medkitAt = state.clock + 0.5 + Math.random() * 2;
        brain.wantsSmoke = bot.smokes > 0 && bot.hp < bot.maxHp && Math.random() < 0.5;
    } else {
        brain.thinkUntil = -1;
        brain.aimTarget = null;
        brain.awaitingReportSince = -1;
        brain.aimDir = [0, 0, bot.side === 0 ? 1 : -1];
        brain.wantsFrag = bot.frags > 0 && Math.random() < 0.35;
        brain.fragAt = -1;
    }
}

function botTick(state: DuelState, dispatcher: nkruntime.MatchDispatcher, dt: number) {
    if (!state.botId || !state.bot) return;
    const bot = state.players[state.botId];
    const brain = state.bot;
    const phase = state.phase;

    // ---------------------------------------------------------------- defender
    if (state.defenderId === bot.userId && (phase === Phase.HIDING_PHASE || phase === Phase.AIMING_SHOOTING_PHASE || phase === Phase.RESOLVE_SHOT)) {
        if (phase !== Phase.HIDING_PHASE) {
            if (brain.peekAt > 0 && state.clock >= brain.peekAt) { brain.peekUntil = state.clock + 0.8 + Math.random() * 0.8; brain.peekAt = -1; }
            if (state.clock >= brain.relocateAt) { brain.relocateAt = state.clock + 5 + Math.random() * 5; botChooseCover(state, bot); }
        }
        if (bot.medkits > 0 && bot.hp <= 60 && state.clock >= brain.medkitAt) useGadget(state, dispatcher, bot, Gadget.MEDKIT, 0, 0);
        if (brain.wantsSmoke && phase === Phase.AIMING_SHOOTING_PHASE) {
            brain.wantsSmoke = false;
            useGadget(state, dispatcher, bot, Gadget.SMOKE, 0, 0);
        }
        const step = 3.6 * dt;
        const dx = brain.targetX - bot.x, dz = brain.targetZ - bot.z;
        const share = Math.min(1, step / (Math.sqrt(dx * dx + dz * dz) || 1));
        const next = resolveMove(bot.side, bot.x + dx * share, bot.z + dz * share, state.walls, state.props, state.barrels);
        const stance = brain.crouch && state.clock >= brain.peekUntil ? Stance.CROUCH : Stance.STAND;
        if (next.x !== bot.x || next.z !== bot.z || stance !== bot.stance) {
            bot.x = next.x;
            bot.z = next.z;
            bot.stance = stance;
            if (!defenderHidden(state)) revealDefender(state, dispatcher);
        }
        return;
    }

    // ---------------------------------------------------------------- shooter
    if (state.shooterId !== bot.userId || phase !== Phase.AIMING_SHOOTING_PHASE) return;
    const human = state.players[state.defenderId!];
    const eye = [bot.x, 1.6, bot.side === 0 ? -DUEL_CONFIG.firingZ : DUEL_CONFIG.firingZ];

    if (brain.wantsFrag) {
        if (brain.fragAt < 0) brain.fragAt = state.clock + 0.5 + Math.random() * 2;
        else if (state.clock >= brain.fragAt) {
            brain.wantsFrag = false;
            useGadget(state, dispatcher, bot, Gadget.FRAG, state.shownX + (Math.random() * 2 - 1) * 0.8, state.shownZ);
        }
    }

    if (brain.awaitingReportSince >= 0) {
        // The human client never answered (lag or tampering): count it as a miss.
        if (state.clock - brain.awaitingReportSince > DUEL_CONFIG.botReportTimeoutSeconds) {
            brain.awaitingReportSince = -1;
            handleShot(state, dispatcher, bot, { hitType: HitType.MISS, origin: eye, dir: brain.aimDir });
        }
        return;
    }
    if (state.shotsLeft <= 0) return;
    if (brain.thinkUntil < 0) brain.thinkUntil = state.clock + 1.2 + Math.random() * 2;

    if (!brain.aimTarget) {
        brain.aimTarget = botPickTarget(state, human);
        const spread = brain.spreadDeg * (state.smokeLeft > 0 ? BOT_SMOKE_SPREAD : 1) * Math.PI / 180 * Math.abs(brain.aimTarget[2] - eye[2]);
        brain.aimTarget[0] += (Math.random() * 2 - 1) * spread;
        brain.aimTarget[1] += (Math.random() * 2 - 1) * spread * 0.6;
    }
    // The aim error is part of the target, so the laser everyone sees is exactly where the bullet will go.
    const wanted = normalize([brain.aimTarget[0] - eye[0], brain.aimTarget[1] - eye[1], brain.aimTarget[2] - eye[2]]);
    brain.aimDir = rotateTowards(brain.aimDir, wanted, 0.9 * dt);
    dispatcher.broadcastMessage(OpCode.AIM_UPDATE, JSON.stringify({ userId: bot.userId, origin: eye, dir: brain.aimDir }), presencesOf(state, null, bot.userId), null, false);

    if (state.clock < brain.thinkUntil || angleBetween(brain.aimDir, wanted) > 0.05) return;
    const dir = brain.aimDir;
    brain.awaitingReportSince = state.clock;
    const humanPresence = human.presence ? [human.presence] : null;
    if (!humanPresence) {
        // Nobody can trace it right now: resolve as a miss straight away.
        brain.awaitingReportSince = -1;
        handleShot(state, dispatcher, bot, { hitType: HitType.MISS, origin: eye, dir: dir });
        return;
    }
    dispatcher.broadcastMessage(OpCode.BOT_SHOT, JSON.stringify({ shooterId: bot.userId, origin: eye, dir: dir }), humanPresence, null, true);
}


function botOnShotResolved(state: DuelState) {
    if (!state.bot) return;
    state.bot.thinkUntil = state.clock + 0.8 + Math.random() * 1.5;
    state.bot.aimTarget = null;
}

function botPickTarget(state: DuelState, human: PlayerRt): number[] {
    // Aim at what the bot was shown, not at the real position, so smoke blinds it like a human.
    const hx = state.shownX, hz = state.shownZ;
    const crouched = state.shownStance === Stance.CROUCH, prone = state.shownStance === Stance.PRONE;
    // Barrel near the target? Use it sometimes.
    for (let i = 0; i < state.barrels.length; i++) {
        const b = state.barrels[i];
        if (b.exploded) continue;
        const dx = b.x - hx, dz = b.z - hz;
        if (dx * dx + dz * dz < b.blastRadius * b.blastRadius * 0.8 && Math.random() < 0.4) return [b.x, b.y, b.z];
    }
    const head = Math.random() < state.bot!.headshotBias;
    if (prone) return [hx, head ? 0.42 : 0.22, hz];
    return [hx, crouched ? (head ? 1.17 : 0.7) : (head ? 1.65 : 1.15), hz];
}

// ------------------------------------------------------------------------- vector helpers

function normalize(v: number[]): number[] {
    const m = Math.sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]) || 1;
    return [v[0] / m, v[1] / m, v[2] / m];
}

function angleBetween(a: number[], b: number[]): number {
    const d = clamp(a[0] * b[0] + a[1] * b[1] + a[2] * b[2], -1, 1);
    return Math.acos(d) * 180 / Math.PI;
}

function rotateTowards(from: number[], to: number[], maxRadians: number): number[] {
    const angle = angleBetween(from, to) * Math.PI / 180;
    if (angle <= maxRadians || angle < 1e-5) return to.slice();
    const t = maxRadians / angle;
    return normalize([from[0] + (to[0] - from[0]) * t, from[1] + (to[1] - from[1]) * t, from[2] + (to[2] - from[2]) * t]);
}

function sideZ(side: number): number {
    return side === 0 ? -DUEL_CONFIG.sideZ : DUEL_CONFIG.sideZ;
}
