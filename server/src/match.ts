// Authoritative 1v1 duel match handler (guide §3-§6). The C# port in
// client/Assets/_Project/Scripts/Core/Rules/DuelAuthority.cs must keep the same semantics.

const MATCH_MODULE = 'sniper_duel';

interface PlayerRt extends PlayerStateMsg {
    weaponLevel: number;
    presence: nkruntime.Presence | null;
    disconnectedAt: number; // clock seconds, -1 when connected
}

interface DuelState {
    phase: string;
    round: number;
    shooterId: string | null;
    defenderId: string | null;
    shotsLeft: number;
    stateTimer: number;
    aimTimeRemaining: number;
    resolveElapsed: number;
    clock: number;
    arenaId: string;
    players: { [userId: string]: PlayerRt };
    order: string[];                       // userIds by side
    expectedUsers: string[];               // from the matchmaker; empty = open
    walls: WallSpec[];
    barrels: BarrelState[];
    impactHistory: WallImpactMsg[];
    settledChunks: { [chunkId: string]: ChunkTransformMsg };
    lastChunk: { [chunkId: string]: ChunkTransformMsg };
    pendingChunks: { [chunkId: string]: boolean };
    pendingExplosions: { at: number, barrelId: string }[];
    isBotMatch: boolean;
    botId: string | null;
    bot: BotBrain | null;
    winnerId: string | null;
    ended: boolean;
    endedAt: number;
}

// ------------------------------------------------------------------------- lifecycle

function matchInit(_ctx: nkruntime.Context, logger: nkruntime.Logger, _nk: nkruntime.Nakama, params: { [key: string]: any }): { state: DuelState, tickRate: number, label: string } {
    const isBot = params['bot'] === true || params['bot'] === 'true';
    const expected = params['expected'] ? String(params['expected']).split(',') : [];
    const state: DuelState = {
        phase: Phase.WAITING_FOR_PLAYERS,
        round: 0,
        shooterId: null,
        defenderId: null,
        shotsLeft: 0,
        stateTimer: 0,
        aimTimeRemaining: 0,
        resolveElapsed: 0,
        clock: 0,
        arenaId: DEFAULT_ARENA_ID,
        players: {},
        order: [],
        expectedUsers: expected,
        walls: arenaWalls(DEFAULT_ARENA_ID),
        barrels: arenaBarrels(DEFAULT_ARENA_ID),
        impactHistory: [],
        settledChunks: {},
        lastChunk: {},
        pendingChunks: {},
        pendingExplosions: [],
        isBotMatch: isBot,
        botId: null,
        bot: null,
        winnerId: null,
        ended: false,
        endedAt: 0,
    };
    if (isBot) {
        const trophies = Number(params['trophies'] || 0);
        state.botId = 'bot_' + Math.floor(Math.random() * 1e9).toString(36);
        state.bot = createBotBrain(trophies);
        if (params['humanId']) state.expectedUsers = [String(params['humanId'])];
        addPlayer(state, {
            userId: state.botId, displayName: botName(), side: 0, hp: 0, maxHp: 0, x: 0, stance: Stance.STAND,
            weaponId: DEFAULT_WEAPON_ID, characterId: CHARACTERS[1] || CHARACTERS[0], skinId: 'default', isBot: true,
            connected: true, trophies: trophies, weaponLevel: Math.min(MAX_UPGRADE_LEVEL, Math.floor(trophies / 400)),
            presence: null, disconnectedAt: -1,
        });
    }
    logger.info('Duel match created (bot=%s, expected=%s)', String(isBot), expected.join(','));
    return { state: state, tickRate: DUEL_CONFIG.tickRate, label: JSON.stringify({ mode: 'duel', bot: isBot, open: !isBot && expected.length === 0 }) };
}

function matchJoinAttempt(_ctx: nkruntime.Context, _logger: nkruntime.Logger, _nk: nkruntime.Nakama, _dispatcher: nkruntime.MatchDispatcher, _tick: number, state: DuelState, presence: nkruntime.Presence, _metadata: { [key: string]: any }): { state: DuelState, accept: boolean, rejectMessage?: string } | null {
    if (state.ended) return { state: state, accept: false, rejectMessage: 'match ended' };
    if (state.players[presence.userId]) return { state: state, accept: true };   // reconnect
    if (state.order.length >= 2) return { state: state, accept: false, rejectMessage: 'match full' };
    if (state.expectedUsers.length > 0 && state.expectedUsers.indexOf(presence.userId) < 0)
        return { state: state, accept: false, rejectMessage: 'not invited' };
    return { state: state, accept: true };
}

function matchJoin(_ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, dispatcher: nkruntime.MatchDispatcher, _tick: number, state: DuelState, presences: nkruntime.Presence[]): { state: DuelState } | null {
    for (let i = 0; i < presences.length; i++) {
        const presence = presences[i];
        const existing = state.players[presence.userId];
        if (existing) {
            existing.presence = presence;
            existing.connected = true;
            existing.disconnectedAt = -1;
            logger.info('Player %s rejoined', presence.userId);
            if (state.phase !== Phase.WAITING_FOR_PLAYERS) {
                sendTo(dispatcher, OpCode.STATE_SYNC, buildSync(state, true), existing);
                broadcastSync(state, dispatcher);
            }
            continue;
        }
        const meta = loadLoadoutForMatch(nk, presence.userId);
        addPlayer(state, {
            userId: presence.userId, displayName: presence.username, side: 0, hp: 0, maxHp: 0, x: 0, stance: Stance.STAND,
            weaponId: meta.loadout.weaponId, characterId: meta.loadout.characterId, skinId: meta.loadout.skinId, isBot: false,
            connected: true, trophies: meta.trophies, weaponLevel: meta.weaponLevel, presence: presence, disconnectedAt: -1,
        });
    }
    if (state.order.length === 2 && state.phase === Phase.WAITING_FOR_PLAYERS) {
        for (let i = 0; i < state.order.length; i++) {
            const p = state.players[state.order[i]];
            if (p.presence) sendTo(dispatcher, OpCode.STATE_SYNC, buildSync(state, true), p);
        }
        enter(state, dispatcher, Phase.ROUND_PREP, DUEL_CONFIG.roundPrepSeconds);
        dispatcher.matchLabelUpdate(JSON.stringify({ mode: 'duel', bot: state.isBotMatch, open: false }));
    }
    return { state: state };
}

function matchLeave(_ctx: nkruntime.Context, logger: nkruntime.Logger, _nk: nkruntime.Nakama, dispatcher: nkruntime.MatchDispatcher, _tick: number, state: DuelState, presences: nkruntime.Presence[]): { state: DuelState } | null {
    for (let i = 0; i < presences.length; i++) {
        const p = state.players[presences[i].userId];
        if (!p) continue;
        p.presence = null;
        p.connected = false;
        p.disconnectedAt = state.clock;
        logger.info('Player %s disconnected; grace %ds', p.userId, DUEL_CONFIG.disconnectGraceSeconds);
    }
    if (!state.ended && state.phase !== Phase.WAITING_FOR_PLAYERS) broadcastSync(state, dispatcher);
    return { state: state };
}

function matchLoop(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, dispatcher: nkruntime.MatchDispatcher, _tick: number, state: DuelState, messages: nkruntime.MatchMessage[]): { state: DuelState } | null {
    const dt = 1 / DUEL_CONFIG.tickRate;
    state.clock += dt;

    if (state.ended) {
        // Keep the match alive briefly so MATCH_OVER is delivered, then terminate.
        return state.clock - state.endedAt > 5 || connectedHumans(state) === 0 ? null : { state: state };
    }

    for (let i = 0; i < messages.length; i++) handleMessage(ctx, logger, nk, dispatcher, state, messages[i]);
    if (state.ended) return { state: state };

    if (state.phase === Phase.WAITING_FOR_PLAYERS) {
        if (state.clock > DUEL_CONFIG.waitForOpponentSeconds) { logger.info('No opponent joined; closing match'); return null; }
        return { state: state };
    }

    // Disconnect grace period (guide §9): forfeit after 15 s without a rejoin.
    for (let i = 0; i < state.order.length; i++) {
        const p = state.players[state.order[i]];
        if (!p.isBot && !p.connected && p.disconnectedAt >= 0 && state.clock - p.disconnectedAt > DUEL_CONFIG.disconnectGraceSeconds) {
            const other = otherPlayer(state, p.userId);
            endMatch(state, dispatcher, nk, logger, ctx.matchId, other ? other.userId : null, 'FORFEIT');
            return { state: state };
        }
    }

    // Chain reactions.
    for (let i = 0; i < state.pendingExplosions.length; i++) {
        const pe = state.pendingExplosions[i];
        if (pe.at > state.clock) continue;
        state.pendingExplosions.splice(i--, 1);
        const barrel = findBarrel(state, pe.barrelId);
        if (barrel && !barrel.exploded) explode(state, dispatcher, barrel);
        if (checkKnockout(state, dispatcher, nk, logger, ctx.matchId)) return { state: state };
    }

    switch (state.phase) {
        case Phase.ROUND_PREP:
            state.stateTimer -= dt;
            if (state.stateTimer <= 0) {
                const first = Math.random() < 0.5 ? 0 : 1;
                state.shooterId = state.order[first];
                state.defenderId = state.order[1 - first];
                state.round = 1;
                startTurn(state, dispatcher);
            }
            break;
        case Phase.HIDING_PHASE:
            state.stateTimer -= dt;
            if (state.stateTimer <= 0) {
                state.aimTimeRemaining = DUEL_CONFIG.aimingSeconds;
                enter(state, dispatcher, Phase.AIMING_SHOOTING_PHASE, DUEL_CONFIG.aimingSeconds);
                if (DUEL_CONFIG.blindHiding) sendDefenderPosition(state, dispatcher, state.shooterId);
            }
            break;
        case Phase.AIMING_SHOOTING_PHASE:
            state.aimTimeRemaining -= dt;
            state.stateTimer = state.aimTimeRemaining;
            if (state.aimTimeRemaining <= 0) {
                broadcast(state, dispatcher, OpCode.TURN_TIMEOUT, { nextShooterId: state.defenderId, nextState: Phase.HIDING_PHASE });
                swapRoles(state, dispatcher, nk, logger, ctx.matchId);
            }
            break;
        case Phase.RESOLVE_SHOT:
            state.resolveElapsed += dt;
            if (state.pendingExplosions.length > 0) break;
            if (state.resolveElapsed < DUEL_CONFIG.resolveMinSeconds) break;
            if (hasPending(state) && state.resolveElapsed < DUEL_CONFIG.chunkSettleMaxSeconds) break;
            forceSettlePendingChunks(state, dispatcher);
            if (state.shotsLeft > 0 && state.aimTimeRemaining > 0) enter(state, dispatcher, Phase.AIMING_SHOOTING_PHASE, state.aimTimeRemaining);
            else swapRoles(state, dispatcher, nk, logger, ctx.matchId);
            break;
    }

    if (!state.ended) {
        botTick(state, dispatcher, dt);
        checkKnockout(state, dispatcher, nk, logger, ctx.matchId);
    }
    return { state: state };
}

function matchTerminate(_ctx: nkruntime.Context, _logger: nkruntime.Logger, _nk: nkruntime.Nakama, _dispatcher: nkruntime.MatchDispatcher, _tick: number, state: DuelState, _graceSeconds: number): { state: DuelState } | null {
    return { state: state };
}

function matchSignal(_ctx: nkruntime.Context, _logger: nkruntime.Logger, _nk: nkruntime.Nakama, _dispatcher: nkruntime.MatchDispatcher, _tick: number, state: DuelState, data: string): { state: DuelState, data?: string } | null {
    return { state: state, data: data };
}

// ------------------------------------------------------------------------- messages

function handleMessage(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, dispatcher: nkruntime.MatchDispatcher, state: DuelState, m: nkruntime.MatchMessage) {
    const sender = state.players[m.sender.userId];
    if (!sender) return;
    let payload: any;
    try { payload = JSON.parse(nk.binaryToString(m.data)); } catch (e) { return; }
    if (!payload || typeof payload !== 'object') return;

    switch (m.opCode) {
        case OpCode.PLAYER_MOVE: {
            if (sender.userId !== state.defenderId) return;
            if (state.phase !== Phase.HIDING_PHASE && state.phase !== Phase.AIMING_SHOOTING_PHASE && state.phase !== Phase.RESOLVE_SHOT) return;
            sender.x = clamp(Number(payload.x) || 0, -DUEL_CONFIG.laneHalfWidth, DUEL_CONFIG.laneHalfWidth);
            sender.stance = payload.stance === Stance.CROUCH ? Stance.CROUCH : Stance.STAND;
            if (state.phase === Phase.HIDING_PHASE && DUEL_CONFIG.blindHiding) return;
            sendDefenderPosition(state, dispatcher, state.shooterId);
            return;
        }
        case OpCode.AIM_UPDATE: {
            if (sender.userId !== state.shooterId || state.phase !== Phase.AIMING_SHOOTING_PHASE) return;
            if (!isVec(payload.origin, 3) || !isVec(payload.dir, 3)) return;
            const targets = presencesOf(state, null, sender.userId);
            if (targets.length > 0) dispatcher.broadcastMessage(OpCode.AIM_UPDATE, JSON.stringify({ userId: sender.userId, origin: payload.origin, dir: payload.dir }), targets, null, false);
            return;
        }
        case OpCode.SHOT_FIRED:
            handleShot(state, dispatcher, sender, payload as ShotFiredMsg);
            checkKnockout(state, dispatcher, nk, logger, ctx.matchId);
            return;
        case OpCode.BOT_SHOT_REPORT: {
            // Only the bot's human target may report, and only while a bot shot is in flight.
            if (!state.botId || !state.bot || state.bot.awaitingReportSince < 0 || sender.userId !== state.defenderId) return;
            state.bot.awaitingReportSince = -1;
            handleShot(state, dispatcher, state.players[state.botId], payload as ShotFiredMsg);
            checkKnockout(state, dispatcher, nk, logger, ctx.matchId);
            return;
        }
        case OpCode.CHUNK_TRANSFORM: {
            const c = payload as ChunkTransformMsg;
            if (!c.chunkId || sender.userId !== chunkAuthorityId(state) || state.settledChunks[c.chunkId]) return;
            if (!isVec(c.pos, 3) || !isVec(c.rot, 4)) return;
            state.pendingChunks[c.chunkId] = true;
            state.lastChunk[c.chunkId] = c;
            const targets = presencesOf(state, null, sender.userId);
            if (targets.length > 0) dispatcher.broadcastMessage(OpCode.CHUNK_TRANSFORM, JSON.stringify(c), targets, null, false);
            return;
        }
        case OpCode.CHUNK_SETTLED: {
            const c = payload as ChunkTransformMsg;
            if (!c.chunkId || sender.userId !== chunkAuthorityId(state) || state.settledChunks[c.chunkId]) return;
            lockChunk(state, dispatcher, sanitizeChunk(state, c));
            return;
        }
    }
}

function handleShot(state: DuelState, dispatcher: nkruntime.MatchDispatcher, sender: PlayerRt, msg: ShotFiredMsg) {
    let reason: string | null = null;
    if (state.phase !== Phase.AIMING_SHOOTING_PHASE) reason = 'wrong_phase';
    else if (sender.userId !== state.shooterId) reason = 'not_shooter';
    else if (state.shotsLeft <= 0) reason = 'no_ammo';
    if (reason) {
        sendTo(dispatcher, OpCode.SHOT_RESULT, { shooterId: sender.userId, valid: false, reason: reason, shotsLeft: state.shotsLeft }, sender);
        return;
    }

    state.shotsLeft--;
    state.resolveElapsed = 0;
    state.phase = Phase.RESOLVE_SHOT;
    if (state.bot && sender.userId === state.botId) botOnShotResolved(state);

    const weapon = weaponOf(sender.weaponId);
    const defender = state.players[state.defenderId!];
    const result: ShotResultMsg = {
        shooterId: sender.userId,
        valid: true,
        hitType: msg.hitType || HitType.MISS,
        origin: isVec(msg.origin, 3) ? msg.origin : undefined,
        worldHit: isVec(msg.worldHit, 3) ? msg.worldHit : undefined,
        shotsLeft: state.shotsLeft,
    };

    switch (result.hitType) {
        case HitType.BODY:
        case HitType.HEAD: {
            if (msg.targetId !== defender.userId || !hitIsPlausible(defender, msg.worldHit)) { result.hitType = HitType.MISS; break; }
            const head = result.hitType === HitType.HEAD;
            let dmg = weaponDamage(weapon, sender.weaponLevel);
            if (head) dmg = Math.round(dmg * weapon.headshotMultiplier);
            defender.hp = Math.max(0, defender.hp - dmg);
            result.targetId = defender.userId;
            result.damageDealt = dmg;
            result.isHeadshot = head;
            break;
        }
        case HitType.WALL: {
            // Never trust the client's hole size: radius comes from the shooter's weapon + upgrade level.
            const wall = findWall(state, msg.wallId);
            const lh = msg.localHit;
            if (!wall || !lh || !isVec(lh, 2) || lh[0] < -0.2 || lh[0] > wall.width + 0.2 || lh[1] < -0.2 || lh[1] > wall.height + 0.2) { result.hitType = HitType.MISS; break; }
            const impact = addWallImpact(state, wall, lh[0], lh[1], weaponHoleRadius(weapon, sender.weaponLevel));
            broadcast(state, dispatcher, OpCode.WALL_IMPACT, impact);
            break;
        }
        case HitType.BARREL: {
            const barrel = findBarrel(state, msg.barrelId);
            if (!barrel || barrel.exploded) { result.hitType = HitType.MISS; break; }
            result.remainingHp = defender.hp;
            broadcast(state, dispatcher, OpCode.SHOT_RESULT, result);
            explode(state, dispatcher, barrel);
            return;
        }
        default:
            result.hitType = result.hitType === HitType.COVER ? HitType.COVER : HitType.MISS;
    }
    result.remainingHp = defender.hp;
    broadcast(state, dispatcher, OpCode.SHOT_RESULT, result);
}

function hitIsPlausible(target: PlayerRt, worldHit: number[] | undefined): boolean {
    if (!worldHit || !isVec(worldHit, 3)) return false;
    const dx = worldHit[0] - target.x;
    const dz = worldHit[2] - sideZ(target.side);
    const r = DUEL_CONFIG.hitValidationRadius;
    return dx * dx + dz * dz <= r * r && worldHit[1] > -0.5 && worldHit[1] < 2.6;
}

// ------------------------------------------------------------------------- destruction

function addWallImpact(state: DuelState, wall: WallSpec, localX: number, localY: number, radius: number): WallImpactMsg {
    const impact: WallImpactMsg = {
        wallId: wall.wallId,
        localX: round2(clamp(localX, 0, wall.width)),
        localY: round2(clamp(localY, 0, wall.height)),
        radius: round2(radius),
        seed: 1 + Math.floor(Math.random() * 2147483646),
        impactIndex: state.impactHistory.length,
    };
    state.impactHistory.push(impact);
    return impact;
}

function explode(state: DuelState, dispatcher: nkruntime.MatchDispatcher, barrel: BarrelState) {
    barrel.exploded = true;
    const msg: BarrelExplodeMsg = {
        barrelId: barrel.barrelId,
        blastRadius: barrel.blastRadius,
        seed: 1 + Math.floor(Math.random() * 2147483646),
        pos: [barrel.x, barrel.y, barrel.z],
        affectedWalls: [],
        playerDamages: [],
    };
    for (let i = 0; i < state.walls.length; i++) {
        const wall = state.walls[i];
        const c = closestPointOnWall(wall, barrel.x, barrel.y, barrel.z);
        if (c.distance > barrel.blastRadius) continue;
        const falloff = 1 - c.distance / barrel.blastRadius;
        msg.affectedWalls.push(addWallImpact(state, wall, c.localX, c.localY, 0.5 + 0.45 * falloff));
    }
    for (let i = 0; i < state.order.length; i++) {
        const p = state.players[state.order[i]];
        const atStep = p.userId === state.shooterId && state.phase !== Phase.HIDING_PHASE;
        const pz = atStep ? (p.side === 0 ? -DUEL_CONFIG.firingZ : DUEL_CONFIG.firingZ) : sideZ(p.side);
        const py = p.stance === Stance.CROUCH ? 0.6 : 1.0;
        const dx = p.x - barrel.x, dy = py - barrel.y, dz = pz - barrel.z;
        const d = Math.sqrt(dx * dx + dy * dy + dz * dz);
        if (d > barrel.blastRadius) continue;
        const dmg = Math.max(5, Math.round(45 * (1 - d / barrel.blastRadius)));
        p.hp = Math.max(0, p.hp - dmg);
        msg.playerDamages.push({ userId: p.userId, damage: dmg, remainingHp: p.hp });
    }
    for (let i = 0; i < state.barrels.length; i++) {
        const other = state.barrels[i];
        if (other.exploded || other === barrel || isScheduled(state, other.barrelId)) continue;
        const dx = other.x - barrel.x, dy = other.y - barrel.y, dz = other.z - barrel.z;
        if (dx * dx + dy * dy + dz * dz <= barrel.blastRadius * barrel.blastRadius)
            state.pendingExplosions.push({ at: state.clock + DUEL_CONFIG.chainExplosionDelay, barrelId: other.barrelId });
    }
    broadcast(state, dispatcher, OpCode.BARREL_EXPLODE, msg);
}

function lockChunk(state: DuelState, dispatcher: nkruntime.MatchDispatcher, c: ChunkTransformMsg) {
    state.settledChunks[c.chunkId] = c;
    delete state.pendingChunks[c.chunkId];
    delete state.lastChunk[c.chunkId];
    broadcast(state, dispatcher, OpCode.CHUNK_SETTLED, c);
}

function forceSettlePendingChunks(state: DuelState, dispatcher: nkruntime.MatchDispatcher) {
    const ids = Object.keys(state.pendingChunks).sort();
    for (let i = 0; i < ids.length; i++) {
        const last = state.lastChunk[ids[i]];
        if (last) lockChunk(state, dispatcher, sanitizeChunk(state, last));
        else delete state.pendingChunks[ids[i]];
    }
}

/** Chunk sanity (guide §6): stay inside the arena and never above the wall's original top. */
function sanitizeChunk(state: DuelState, c: ChunkTransformMsg): ChunkTransformMsg {
    const wall = findWall(state, c.wallId);
    const maxY = wall ? wall.height + 0.5 : 4;
    const pos = isVec(c.pos, 3) ? c.pos.slice(0, 3) : [wall ? wall.x : 0, 0, wall ? wall.z : 0];
    const rot = isVec(c.rot, 4) ? c.rot.slice(0, 4) : [0, 0, 0, 1];
    pos[0] = clamp(pos[0], -12, 12);
    pos[1] = clamp(pos[1], -1, maxY);
    pos[2] = clamp(pos[2], -20, 20);
    return { chunkId: c.chunkId, wallId: c.wallId, pos: pos, rot: rot };
}

function hasPending(state: DuelState): boolean {
    return Object.keys(state.pendingChunks).length > 0;
}

// ------------------------------------------------------------------------- flow

function addPlayer(state: DuelState, p: PlayerRt) {
    p.side = state.order.length;
    p.maxHp = DUEL_CONFIG.maxHp;
    p.hp = DUEL_CONFIG.maxHp;
    p.x = p.side === 0 ? 0.5 : -0.5;
    p.stance = Stance.STAND;
    state.players[p.userId] = p;
    state.order.push(p.userId);
}

function chunkAuthorityId(state: DuelState): string | null {
    const shooter = state.shooterId ? state.players[state.shooterId] : null;
    if (shooter && !shooter.isBot) return shooter.userId;
    const defender = state.defenderId ? state.players[state.defenderId] : null;
    return defender && !defender.isBot ? defender.userId : (shooter ? shooter.userId : null);
}

function startTurn(state: DuelState, dispatcher: nkruntime.MatchDispatcher) {
    state.shotsLeft = DUEL_CONFIG.shotsPerTurn;
    state.aimTimeRemaining = DUEL_CONFIG.aimingSeconds;
    enter(state, dispatcher, Phase.HIDING_PHASE, DUEL_CONFIG.hidingSeconds);
    if (state.bot) botOnTurnStart(state);
}

function swapRoles(state: DuelState, dispatcher: nkruntime.MatchDispatcher, nk: nkruntime.Nakama, logger: nkruntime.Logger, matchId: string | undefined) {
    forceSettlePendingChunks(state, dispatcher);
    if (state.round >= DUEL_CONFIG.maxRounds) {
        const a = state.players[state.order[0]], b = state.players[state.order[1]];
        endMatch(state, dispatcher, nk, logger, matchId, a.hp === b.hp ? null : (a.hp > b.hp ? a.userId : b.userId), 'ROUND_LIMIT');
        return;
    }
    const s = state.shooterId;
    state.shooterId = state.defenderId;
    state.defenderId = s;
    state.round++;
    startTurn(state, dispatcher);
}

function checkKnockout(state: DuelState, dispatcher: nkruntime.MatchDispatcher, nk: nkruntime.Nakama, logger: nkruntime.Logger, matchId: string | undefined): boolean {
    if (state.ended) return true;
    let dead = 0;
    let alive: PlayerRt | null = null;
    for (let i = 0; i < state.order.length; i++) {
        const p = state.players[state.order[i]];
        if (p.hp <= 0) dead++; else alive = p;
    }
    if (dead === 0) return false;
    // Both down from a blast the shooter triggered: the defender wins.
    const winner = dead === 2 ? state.defenderId : (alive ? alive.userId : null);
    endMatch(state, dispatcher, nk, logger, matchId, winner, 'KO');
    return true;
}

function endMatch(state: DuelState, dispatcher: nkruntime.MatchDispatcher, nk: nkruntime.Nakama, logger: nkruntime.Logger, matchId: string | undefined, winnerId: string | null, reason: string) {
    if (state.ended) return;
    state.ended = true;
    state.endedAt = state.clock;
    state.winnerId = winnerId;
    state.pendingExplosions = [];
    const rewards: { [userId: string]: Reward } = {};
    for (let i = 0; i < state.order.length; i++) {
        const p = state.players[state.order[i]];
        rewards[p.userId] = p.isBot ? { coins: 0, trophies: 0 } : grantMatchRewards(nk, logger, p.userId, p.displayName, p.userId === winnerId, state.isBotMatch, matchId);
    }
    state.phase = Phase.MATCH_END;
    state.stateTimer = 0;
    broadcastSync(state, dispatcher);
    broadcast(state, dispatcher, OpCode.MATCH_OVER, { winnerId: winnerId, reason: reason, rewards: rewards });
    logger.info('Match %s over: winner=%s reason=%s', matchId, String(winnerId), reason);
}

function enter(state: DuelState, dispatcher: nkruntime.MatchDispatcher, phase: string, timer: number) {
    state.phase = phase;
    state.stateTimer = timer;
    broadcastSync(state, dispatcher);
}

// ------------------------------------------------------------------------- sync & send

function buildSync(state: DuelState, full: boolean): { [key: string]: any } {
    const players: PlayerStateMsg[] = [];
    for (let i = 0; i < state.order.length; i++) {
        const p = state.players[state.order[i]];
        players.push({
            userId: p.userId, displayName: p.displayName, side: p.side, hp: p.hp, maxHp: p.maxHp, x: p.x, stance: p.stance,
            weaponId: p.weaponId, characterId: p.characterId, skinId: p.skinId, isBot: p.isBot, connected: p.connected, trophies: p.trophies,
        });
    }
    const timer = state.phase === Phase.AIMING_SHOOTING_PHASE || state.phase === Phase.RESOLVE_SHOT ? state.aimTimeRemaining : Math.max(0, state.stateTimer);
    const msg: { [key: string]: any } = {
        full: full,
        state: state.phase,
        round: state.round,
        activeShooterId: state.shooterId,
        defenderId: state.defenderId,
        chunkAuthorityId: state.shooterId ? chunkAuthorityId(state) : null,
        timer: timer,
        shotsLeft: state.shotsLeft,
        arenaId: state.arenaId,
        players: players,
        barrels: state.barrels,
    };
    if (full) {
        msg['walls'] = state.walls;
        msg['impactHistory'] = state.impactHistory;
        const settled: ChunkTransformMsg[] = [];
        const ids = Object.keys(state.settledChunks);
        for (let i = 0; i < ids.length; i++) settled.push(state.settledChunks[ids[i]]);
        msg['settledChunks'] = settled;
    }
    return msg;
}

function broadcastSync(state: DuelState, dispatcher: nkruntime.MatchDispatcher) {
    broadcast(state, dispatcher, OpCode.STATE_SYNC, buildSync(state, false));
}

/** Tell the shooter where the defender is (blind hiding is enforced at the call sites). */
function sendDefenderPosition(state: DuelState, dispatcher: nkruntime.MatchDispatcher, toUserId: string | null) {
    if (!toUserId || !state.defenderId) return;
    const to = state.players[toUserId];
    const d = state.players[state.defenderId];
    if (!to || !to.presence || !d) return;
    sendTo(dispatcher, OpCode.PLAYER_MOVE, { userId: d.userId, x: d.x, y: 0, z: sideZ(d.side), stance: d.stance }, to);
}

function broadcast(state: DuelState, dispatcher: nkruntime.MatchDispatcher, op: number, payload: any) {
    const targets = presencesOf(state, null, null);
    if (targets.length > 0) dispatcher.broadcastMessage(op, JSON.stringify(payload), targets, null, true);
}

function sendTo(dispatcher: nkruntime.MatchDispatcher, op: number, payload: any, player: PlayerRt) {
    if (player.presence) dispatcher.broadcastMessage(op, JSON.stringify(payload), [player.presence], null, true);
}

function presencesOf(state: DuelState, onlyUserId: string | null, exceptUserId: string | null): nkruntime.Presence[] {
    const list: nkruntime.Presence[] = [];
    for (let i = 0; i < state.order.length; i++) {
        const p = state.players[state.order[i]];
        if (!p.presence) continue;
        if (onlyUserId && p.userId !== onlyUserId) continue;
        if (exceptUserId && p.userId === exceptUserId) continue;
        list.push(p.presence);
    }
    return list;
}

// ------------------------------------------------------------------------- small helpers

function otherPlayer(state: DuelState, userId: string): PlayerRt | null {
    for (let i = 0; i < state.order.length; i++) if (state.order[i] !== userId) return state.players[state.order[i]];
    return null;
}

function findWall(state: DuelState, id: string | undefined): WallSpec | null {
    if (!id) return null;
    for (let i = 0; i < state.walls.length; i++) if (state.walls[i].wallId === id) return state.walls[i];
    return null;
}

function findBarrel(state: DuelState, id: string | undefined): BarrelState | null {
    if (!id) return null;
    for (let i = 0; i < state.barrels.length; i++) if (state.barrels[i].barrelId === id) return state.barrels[i];
    return null;
}

function isScheduled(state: DuelState, barrelId: string): boolean {
    for (let i = 0; i < state.pendingExplosions.length; i++) if (state.pendingExplosions[i].barrelId === barrelId) return true;
    return false;
}

function connectedHumans(state: DuelState): number {
    let n = 0;
    for (let i = 0; i < state.order.length; i++) {
        const p = state.players[state.order[i]];
        if (!p.isBot && p.connected) n++;
    }
    return n;
}

function isVec(v: any, n: number): boolean {
    if (!v || typeof v.length !== 'number' || v.length < n) return false;
    for (let i = 0; i < n; i++) if (typeof v[i] !== 'number' || !isFinite(v[i])) return false;
    return true;
}

function botName(): string {
    const names = ['Viper', 'Ghost', 'Falcon', 'Nomad', 'Raven', 'Specter', 'Hunter', 'Shade'];
    return names[Math.floor(Math.random() * names.length)] + Math.floor(10 + Math.random() * 89);
}
