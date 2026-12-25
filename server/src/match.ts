// Authoritative 1v1 duel match handler (guide §3-§6). The C# port in
// client/Assets/_Project/Scripts/Core/Rules/DuelAuthority.cs must keep the same semantics.

const MATCH_MODULE = 'sniper_duel';

interface PlayerRt extends PlayerStateMsg {
    weaponLevel: number;
    presence: nkruntime.Presence | null;
    disconnectedAt: number; // clock seconds, -1 when connected
    stats: MatchStats;
}

/** What a joining player brings along; everything else starts from the match rules (see addPlayer). */
interface PlayerSeed {
    userId: string;
    displayName: string;
    weaponId: string;
    weaponLevel: number;
    characterId: string;
    skinId: string;
    outfitId: string;
    gear: string;
    frameId: string;
    trophies: number;
    isBot: boolean;
    presence: nkruntime.Presence | null;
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
    resolveNeeded: number;
    turnHit: boolean;                      // the turn's one hit has landed
    clock: number;
    arenaId: string;
    players: { [userId: string]: PlayerRt };
    order: string[];                       // userIds by side
    expectedUsers: string[];               // from the matchmaker; empty = open
    walls: WallSpec[];
    barrels: BarrelState[];
    props: PropState[];
    smokeLeft: number;
    frag: { x: number, z: number, at: number } | null;  // the shooter's grenade while it is in the air
    shownX: number;                          // defender pose the shooter last learned about
    shownZ: number;
    shownStance: string;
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
    const arenaId = ARENAS[params['arenaId']] ? String(params['arenaId']) : randomArenaId(Number(params['trophies'] || 0));
    const state: DuelState = {
        phase: Phase.WAITING_FOR_PLAYERS,
        round: 0,
        shooterId: null,
        defenderId: null,
        shotsLeft: 0,
        stateTimer: 0,
        aimTimeRemaining: 0,
        resolveElapsed: 0,
        resolveNeeded: 0,
        turnHit: false,
        clock: 0,
        arenaId: arenaId,
        players: {},
        order: [],
        expectedUsers: expected,
        walls: arenaWalls(arenaId),
        barrels: arenaBarrels(arenaId),
        props: arenaProps(arenaId),
        smokeLeft: 0,
        frag: null,
        shownX: 0,
        shownZ: 0,
        shownStance: Stance.STAND,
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
            userId: state.botId, displayName: botName(), weaponId: DEFAULT_WEAPON_ID,
            weaponLevel: Math.min(MAX_UPGRADE_LEVEL, Math.floor(trophies / 400)),
            characterId: randomHeroId(), skinId: DEFAULT_SKIN_ID, outfitId: DEFAULT_OUTFIT_ID, gear: '', frameId: DEFAULT_FRAME_ID, trophies: trophies, isBot: true, presence: null,
        });
    }
    logger.info('Duel match created (bot=%s, arena=%s, expected=%s)', String(isBot), arenaId, expected.join(','));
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
                sendTo(dispatcher, OpCode.STATE_SYNC, buildSync(state, true, existing.userId), existing);
                broadcastSync(state, dispatcher);
            }
            continue;
        }
        const meta = loadLoadoutForMatch(nk, presence.userId);
        addPlayer(state, {
            userId: presence.userId, displayName: meta.displayName || presence.username, weaponId: meta.loadout.weaponId,
            weaponLevel: meta.weaponLevel, characterId: meta.loadout.characterId, skinId: meta.loadout.skinId,
            outfitId: meta.loadout.outfitId, gear: meta.loadout.gear[meta.loadout.characterId] || '', frameId: meta.loadout.frameId,
            trophies: meta.trophies, isBot: false, presence: presence,
        });
    }
    if (state.order.length === 2 && state.phase === Phase.WAITING_FOR_PLAYERS) {
        for (let i = 0; i < state.order.length; i++) {
            const p = state.players[state.order[i]];
            if (p.presence) sendTo(dispatcher, OpCode.STATE_SYNC, buildSync(state, true, p.userId), p);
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

    if (state.frag && state.frag.at <= state.clock + 1e-6) {
        detonateFrag(state, dispatcher);
        if (checkKnockout(state, dispatcher, nk, logger, ctx.matchId)) return { state: state };
    }

    // Smoke only burns while the shooter can see the lane.
    if (state.smokeLeft > 0 && (state.phase === Phase.AIMING_SHOOTING_PHASE || state.phase === Phase.RESOLVE_SHOT)) {
        state.smokeLeft = state.smokeLeft - dt < 1e-6 ? 0 : state.smokeLeft - dt;
        if (state.smokeLeft === 0) revealDefender(state, dispatcher);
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
                const shooter = state.players[state.shooterId!];
                shooter.z = shooter.side === 0 ? -DUEL_CONFIG.firingZ : DUEL_CONFIG.firingZ;
                shooter.stance = Stance.STAND;
                enter(state, dispatcher, Phase.AIMING_SHOOTING_PHASE, DUEL_CONFIG.aimingSeconds);
                if (DUEL_CONFIG.blindHiding && !defenderHidden(state)) revealDefender(state, dispatcher);
            }
            break;
        case Phase.AIMING_SHOOTING_PHASE:
            state.aimTimeRemaining = Math.max(0, state.aimTimeRemaining - dt);
            state.stateTimer = state.aimTimeRemaining;
            if (state.aimTimeRemaining <= 0 && !state.frag) {
                broadcast(state, dispatcher, OpCode.TURN_TIMEOUT, { nextShooterId: state.defenderId, nextState: Phase.HIDING_PHASE });
                swapRoles(state, dispatcher, nk, logger, ctx.matchId);
            }
            break;
        case Phase.RESOLVE_SHOT:
            state.resolveElapsed += dt;
            if (state.pendingExplosions.length > 0 || state.frag) break;
            if (state.resolveElapsed < state.resolveNeeded) break;
            if (hasPending(state) && state.resolveElapsed < DUEL_CONFIG.chunkSettleMaxSeconds) break;
            forceSettlePendingChunks(state, dispatcher);
            if (!state.turnHit && state.shotsLeft > 0 && state.aimTimeRemaining > 0) enter(state, dispatcher, Phase.AIMING_SHOOTING_PHASE, state.aimTimeRemaining);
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
            const at = resolveMove(sender.side, Number(payload.x) || 0, Number(payload.z) || 0, state.walls, state.props, state.barrels);
            sender.x = at.x;
            sender.z = at.z;
            sender.stance = payload.stance === Stance.CROUCH || payload.stance === Stance.PRONE ? payload.stance : Stance.STAND;
            if (!defenderHidden(state)) revealDefender(state, dispatcher);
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
            if (!checkKnockout(state, dispatcher, nk, logger, ctx.matchId)) broadcastSync(state, dispatcher);
            return;
        case OpCode.USE_GADGET:
            useGadget(state, dispatcher, sender, String(payload.gadget), Number(payload.x), Number(payload.z));
            return;
        case OpCode.BOT_SHOT_REPORT: {
            // Only the bot's human target may report, and only while a bot shot is in flight.
            if (!state.botId || !state.bot || state.bot.awaitingReportSince < 0 || sender.userId !== state.defenderId) return;
            state.bot.awaitingReportSince = -1;
            handleShot(state, dispatcher, state.players[state.botId], payload as ShotFiredMsg);
            if (!checkKnockout(state, dispatcher, nk, logger, ctx.matchId)) broadcastSync(state, dispatcher);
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
    sender.stats.shots++;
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

    state.resolveNeeded = Math.max(DUEL_CONFIG.resolveMinSeconds, weapon.cycleSeconds);
    const pierced: PierceMsg[] = [];
    const hitProps: PropState[] = [];
    const claimed = msg.pierced && typeof msg.pierced.length === 'number' ? msg.pierced : [];
    for (let i = 0; i < claimed.length && pierced.length < DUEL_CONFIG.maxPierced; i++) {
        const c = claimed[i];
        if (!c) break;
        if (c.kind === HitType.WALL) {
            // Never trust the client's hole size: radius comes from the shooter's weapon + upgrade level.
            const wall = findWall(state, c.id), lh = c.localHit;
            if (!wall || wall.hp <= 0 || !lh || !isVec(lh, 2) || lh[0] < -0.2 || lh[0] > wall.width + 0.2 || lh[1] < -0.2 || lh[1] > wall.height + 0.2) continue;
            broadcast(state, dispatcher, OpCode.WALL_IMPACT, addWallImpact(state, wall, lh[0], lh[1], weaponHoleRadius(weapon, sender.weaponLevel), weapon.breach));
        } else if (c.kind === HitType.PROP) {
            const prop = findProp(state, c.id);
            if (!prop || prop.broken || hitProps.indexOf(prop) >= 0) continue;
            hitProps.push(prop);
        } else if (c.kind !== HitType.COVER) continue;
        pierced.push({ kind: c.kind, id: c.id, localHit: c.localHit, worldHit: isVec(c.worldHit, 3) ? c.worldHit : undefined });
    }
    result.pierced = pierced;
    let barrel: BarrelState | null = null;

    switch (result.hitType) {
        case HitType.BODY:
        case HitType.HEAD: {
            const head = result.hitType === HitType.HEAD;
            const dmg = suddenDeathScaled(state, weaponHitDamage(weapon, sender.weaponLevel, head, pierced.length));
            if (msg.targetId !== defender.userId || !hitIsPlausible(defender, msg.worldHit) || !hurt(state, dispatcher, defender, dmg)) { result.hitType = HitType.MISS; break; }
            sender.stats.hits++;
            if (head) sender.stats.headshots++;
            result.targetId = defender.userId;
            result.damageDealt = dmg;
            result.isHeadshot = head;
            result.turnOver = true;
            break;
        }
        case HitType.BARREL: {
            const b = findBarrel(state, msg.barrelId);
            if (!b || b.exploded) { result.hitType = HitType.MISS; break; }
            barrel = b;
            sender.stats.coverBroken++;   // only barrels hit directly count, not the ones they chain into
            break;
        }
        default:
            result.hitType = HitType.MISS;
    }
    result.shotsLeft = state.shotsLeft;
    result.remainingHp = defender.hp;
    broadcast(state, dispatcher, OpCode.SHOT_RESULT, result);
    for (let i = 0; i < hitProps.length; i++) damageProp(state, dispatcher, hitProps[i], weapon.breach);
    if (barrel) explode(state, dispatcher, barrel);
}

/**
 * Every way a player can lose health. A player is hit at most once in a turn, and that hit ends the turn: later
 * bullets, chained barrels or a grenade already in the air do nothing. Returns false when nothing happened.
 */
function hurt(state: DuelState, dispatcher: nkruntime.MatchDispatcher, target: PlayerRt, damage: number): boolean {
    if (state.turnHit || target.userId !== state.defenderId) return false;
    state.players[state.shooterId!].stats.damage += Math.min(damage, target.hp);
    target.hp = Math.max(0, target.hp - damage);
    state.turnHit = true;
    state.shotsLeft = 0;
    state.resolveElapsed = 0;
    state.resolveNeeded = DUEL_CONFIG.hitPauseSeconds;
    if (state.phase === Phase.AIMING_SHOOTING_PHASE && target.hp > 0) enter(state, dispatcher, Phase.RESOLVE_SHOT, 0);
    return true;
}

function hitIsPlausible(target: PlayerRt, worldHit: number[] | undefined): boolean {
    if (!worldHit || !isVec(worldHit, 3)) return false;
    const dx = worldHit[0] - target.x;
    const dz = worldHit[2] - target.z;
    const r = DUEL_CONFIG.hitValidationRadius;
    return dx * dx + dz * dz <= r * r && worldHit[1] > -0.5 && worldHit[1] < 2.6;
}

function isSuddenDeath(state: DuelState): boolean {
    return state.round >= DUEL_CONFIG.suddenDeathRound;
}

/** Shot and grenade damage only; barrels are never scaled. */
function suddenDeathScaled(state: DuelState, damage: number): number {
    return isSuddenDeath(state) ? Math.round(damage * DUEL_CONFIG.suddenDeathMultiplier) : damage;
}

// ------------------------------------------------------------------------- gadgets

/** The single entry point for gadget use, for humans and the bot. A denied use costs nothing. */
function useGadget(state: DuelState, dispatcher: nkruntime.MatchDispatcher, user: PlayerRt, gadget: string, x: number, z: number): boolean {
    const reason = gadgetDenyReason(state, user, gadget);
    const defenderZ = state.defenderId ? sideZ(state.players[state.defenderId].side) : 0;
    // x stays 0 for smoke and medkit: the defender's real position must not leak to the shooter.
    const event: GadgetEventMsg = { userId: user.userId, gadget: gadget, stage: GadgetStage.USED, x: 0, z: defenderZ, seconds: 0, playerDamages: [], hp: user.hp };
    if (reason) {
        event.stage = GadgetStage.DENIED;
        event.reason = reason;
        sendTo(dispatcher, OpCode.GADGET_EVENT, event, user);
        return false;
    }
    switch (gadget) {
        case Gadget.FRAG:
            user.frags--;
            event.x = round2(clamp(x || 0, -DUEL_CONFIG.laneHalfWidth, DUEL_CONFIG.laneHalfWidth));
            const s = defenderZ < 0 ? -1 : 1;
            event.z = z ? s * round2(clamp(z * s, DUEL_CONFIG.moveNearZ, DUEL_CONFIG.moveFarZ)) : state.shownZ;
            event.seconds = DUEL_CONFIG.fragFuseSeconds;
            state.frag = { x: event.x, z: event.z, at: state.clock + DUEL_CONFIG.fragFuseSeconds };
            break;
        case Gadget.SMOKE:
            user.smokes--;
            event.seconds = DUEL_CONFIG.smokeSeconds;
            state.smokeLeft = DUEL_CONFIG.smokeSeconds;
            break;
        case Gadget.MEDKIT:
            user.medkits--;
            user.hp = Math.min(user.maxHp, user.hp + DUEL_CONFIG.medkitHeal);
            event.hp = user.hp;
            break;
    }
    broadcast(state, dispatcher, OpCode.GADGET_EVENT, event);
    broadcastSync(state, dispatcher);
    return true;
}

function gadgetDenyReason(state: DuelState, user: PlayerRt, gadget: string): string | null {
    const aiming = state.phase === Phase.AIMING_SHOOTING_PHASE;
    if (gadget === Gadget.FRAG) {
        if (user.userId !== state.shooterId) return 'wrong_role';
        if (!aiming) return 'wrong_phase';
        return user.frags > 0 ? null : 'no_charge';
    }
    if (gadget !== Gadget.SMOKE && gadget !== Gadget.MEDKIT) return 'unknown_gadget';
    if (user.userId !== state.defenderId) return 'wrong_role';
    if (!aiming && state.phase !== Phase.HIDING_PHASE && state.phase !== Phase.RESOLVE_SHOT) return 'wrong_phase';
    if ((gadget === Gadget.SMOKE ? user.smokes : user.medkits) <= 0) return 'no_charge';
    return gadget === Gadget.MEDKIT && user.hp >= user.maxHp ? 'full_health' : null;
}

function detonateFrag(state: DuelState, dispatcher: nkruntime.MatchDispatcher) {
    // Roles cannot swap while the frag is in the air, so the thrower is still the shooter.
    const shooter = state.players[state.shooterId!];
    const defender = state.players[state.defenderId!];
    const x = state.frag!.x, z = state.frag!.z;
    state.frag = null;
    const event: GadgetEventMsg = {
        userId: shooter.userId, gadget: Gadget.FRAG, stage: GadgetStage.DETONATED, x: x, z: z, seconds: 0, playerDamages: [], hp: shooter.hp,
    };
    const d = Math.sqrt((defender.x - x) * (defender.x - x) + (defender.z - z) * (defender.z - z));
    if (d <= DUEL_CONFIG.fragRadius) {
        const dmg = suddenDeathScaled(state, Math.max(5, Math.round(DUEL_CONFIG.fragDamage * (1 - d / DUEL_CONFIG.fragRadius))));
        if (hurt(state, dispatcher, defender, dmg)) event.playerDamages.push({ userId: defender.userId, damage: dmg, remainingHp: defender.hp });
    }
    broadcast(state, dispatcher, OpCode.GADGET_EVENT, event);
    broadcastSync(state, dispatcher);
}

// ------------------------------------------------------------------------- destruction

/** Only the shooter's shots (and the barrels they set off) damage props, so a break is always credited to the shooter. */
function damageProp(state: DuelState, dispatcher: nkruntime.MatchDispatcher, prop: PropState, damage: number) {
    prop.hp = Math.max(0, prop.hp - damage);
    if (prop.hp === 0) {
        prop.broken = true;
        state.players[state.shooterId!].stats.coverBroken++;
        if (state.bot && state.defenderId === state.botId) state.bot.relocateAt = state.clock;
    }
    const msg: PropStateMsg = { propId: prop.propId, hp: prop.hp, broken: prop.broken };
    broadcast(state, dispatcher, OpCode.PROP_STATE, msg);
}

/** Every hit tears a bigger hole than the one before, and the last one brings the whole wall down. */
function addWallImpact(state: DuelState, wall: WallSpec, localX: number, localY: number, radius: number, hits: number): WallImpactMsg {
    radius *= 1 + DUEL_CONFIG.holeGrowth * (wall.maxHp - wall.hp);
    wall.hp = Math.max(0, wall.hp - hits);
    if (wall.hp === 0) {
        state.players[state.shooterId!].stats.coverBroken++;
        if (state.bot && state.defenderId === state.botId) state.bot.relocateAt = state.clock;
    }
    const impact: WallImpactMsg = {
        wallId: wall.wallId,
        localX: round2(clamp(localX, 0, wall.width)),
        localY: round2(clamp(localY, 0, wall.height)),
        radius: round2(radius),
        seed: 1 + Math.floor(Math.random() * 2147483646),
        impactIndex: state.impactHistory.length,
        shatter: wall.hp === 0,
    };
    state.impactHistory.push(impact);
    return impact;
}

/** Hits a barrel deals to cover: all of them up close, one at the edge of the blast. */
function blastHits(falloff: number): number {
    return Math.max(1, Math.round(DUEL_CONFIG.barrelCoverHits * falloff));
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
        if (wall.hp <= 0) continue;
        const c = closestPointOnWall(wall, barrel.x, barrel.y, barrel.z);
        if (c.distance > barrel.blastRadius) continue;
        const falloff = 1 - c.distance / barrel.blastRadius;
        msg.affectedWalls.push(addWallImpact(state, wall, c.localX, c.localY, 0.5 + 0.45 * falloff, blastHits(falloff)));
    }
    for (let i = 0; i < state.order.length; i++) {
        const p = state.players[state.order[i]];
        const dx = p.x - barrel.x, dz = p.z - barrel.z;
        const d = Math.sqrt(dx * dx + dz * dz);
        if (d > DUEL_CONFIG.barrelHurtRadius) continue;
        const dmg = Math.max(5, Math.round(DUEL_CONFIG.barrelDamage * (1 - d / DUEL_CONFIG.barrelHurtRadius)));
        if (hurt(state, dispatcher, p, dmg)) msg.playerDamages.push({ userId: p.userId, damage: dmg, remainingHp: p.hp });
    }
    for (let i = 0; i < state.barrels.length; i++) {
        const other = state.barrels[i];
        if (other.exploded || other === barrel || isScheduled(state, other.barrelId)) continue;
        const dx = other.x - barrel.x, dy = other.y - barrel.y, dz = other.z - barrel.z;
        if (dx * dx + dy * dy + dz * dz <= barrel.blastRadius * barrel.blastRadius)
            state.pendingExplosions.push({ at: state.clock + DUEL_CONFIG.chainExplosionDelay, barrelId: other.barrelId });
    }
    broadcast(state, dispatcher, OpCode.BARREL_EXPLODE, msg);
    for (let i = 0; i < state.props.length; i++) {
        const prop = state.props[i];
        if (prop.broken) continue;
        const dx = prop.x - barrel.x, dz = prop.z - barrel.z;
        const d = Math.sqrt(dx * dx + dz * dz);
        if (d > barrel.blastRadius) continue;
        damageProp(state, dispatcher, prop, blastHits(1 - d / barrel.blastRadius));
    }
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

function addPlayer(state: DuelState, seed: PlayerSeed) {
    const side = state.order.length;
    const at = resolveMove(side, side === 0 ? 0.5 : -0.5, sideZ(side), state.walls, state.props, state.barrels);
    state.players[seed.userId] = {
        userId: seed.userId, displayName: seed.displayName, side: side, hp: DUEL_CONFIG.maxHp, maxHp: DUEL_CONFIG.maxHp,
        x: at.x, z: at.z, stance: Stance.STAND, weaponId: seed.weaponId, weaponLevel: seed.weaponLevel,
        characterId: seed.characterId, skinId: seed.skinId, outfitId: seed.outfitId, gear: seed.gear, frameId: seed.frameId, isBot: seed.isBot, connected: true, trophies: seed.trophies,
        frags: DUEL_CONFIG.fragsPerMatch, smokes: DUEL_CONFIG.smokesPerMatch, medkits: DUEL_CONFIG.medkitsPerMatch,
        presence: seed.presence, disconnectedAt: -1,
        stats: { shots: 0, hits: 0, headshots: 0, damage: 0, coverBroken: 0 },
    };
    state.order.push(seed.userId);
}

function chunkAuthorityId(state: DuelState): string | null {
    const shooter = state.shooterId ? state.players[state.shooterId] : null;
    if (shooter && !shooter.isBot) return shooter.userId;
    const defender = state.defenderId ? state.players[state.defenderId] : null;
    return defender && !defender.isBot ? defender.userId : (shooter ? shooter.userId : null);
}

function startTurn(state: DuelState, dispatcher: nkruntime.MatchDispatcher) {
    state.turnHit = false;
    state.shotsLeft = weaponOf(state.players[state.shooterId!].weaponId).shots;
    state.aimTimeRemaining = DUEL_CONFIG.aimingSeconds;
    // The new defender just stood at the firing line in plain sight, so this pose is no secret.
    const defender = state.players[state.defenderId!];
    const at = resolveMove(defender.side, defender.x, sideZ(defender.side), state.walls, state.props, state.barrels);
    defender.x = state.shownX = at.x;
    defender.z = state.shownZ = at.z;
    defender.stance = state.shownStance = Stance.STAND;
    enter(state, dispatcher, Phase.HIDING_PHASE, DUEL_CONFIG.hidingSeconds);
    if (state.bot) botOnTurnStart(state);
}

function swapRoles(state: DuelState, dispatcher: nkruntime.MatchDispatcher, nk: nkruntime.Nakama, logger: nkruntime.Logger, matchId: string | undefined) {
    forceSettlePendingChunks(state, dispatcher);
    state.smokeLeft = 0;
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
    state.frag = null;
    state.smokeLeft = 0;
    const rewards: { [userId: string]: Reward } = {};
    for (let i = 0; i < state.order.length; i++) {
        const p = state.players[state.order[i]];
        rewards[p.userId] = p.isBot
            ? { coins: 0, gems: 0, trophies: 0, streak: 0, stats: p.stats }
            : grantMatchRewards(nk, logger, p.userId, p.displayName, p.userId === winnerId, state.isBotMatch, p.stats, matchId);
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

/** `viewerId` is who receives it: while the defender is hidden, the shooter only gets the pose they last saw. */
function buildSync(state: DuelState, full: boolean, viewerId: string): { [key: string]: any } {
    const players: PlayerStateMsg[] = [];
    for (let i = 0; i < state.order.length; i++) {
        const p = state.players[state.order[i]];
        const masked = p.userId === state.defenderId && viewerId === state.shooterId && defenderHidden(state);
        players.push({
            userId: p.userId, displayName: p.displayName, side: p.side, hp: p.hp, maxHp: p.maxHp,
            x: masked ? state.shownX : p.x, z: masked ? state.shownZ : p.z, stance: masked ? state.shownStance : p.stance,
            weaponId: p.weaponId, characterId: p.characterId, skinId: p.skinId, outfitId: p.outfitId, gear: p.gear, frameId: p.frameId, isBot: p.isBot, connected: p.connected, trophies: p.trophies,
            frags: p.frags, smokes: p.smokes, medkits: p.medkits,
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
        suddenDeath: isSuddenDeath(state),
        smokeLeft: state.smokeLeft,
        arenaId: state.arenaId,
        players: players,
        barrels: state.barrels,
    };
    if (full) {
        msg['walls'] = state.walls;
        msg['props'] = state.props;
        msg['impactHistory'] = state.impactHistory;
        const settled: ChunkTransformMsg[] = [];
        const ids = Object.keys(state.settledChunks);
        for (let i = 0; i < ids.length; i++) settled.push(state.settledChunks[ids[i]]);
        msg['settledChunks'] = settled;
    }
    return msg;
}

function broadcastSync(state: DuelState, dispatcher: nkruntime.MatchDispatcher) {
    for (let i = 0; i < state.order.length; i++) {
        const p = state.players[state.order[i]];
        if (p.presence) sendTo(dispatcher, OpCode.STATE_SYNC, buildSync(state, false, p.userId), p);
    }
}

/** True while the shooter must not learn the defender's position: blind hiding, or an active smoke screen. */
function defenderHidden(state: DuelState): boolean {
    if (state.phase === Phase.HIDING_PHASE) return DUEL_CONFIG.blindHiding;
    return state.smokeLeft > 0 && (state.phase === Phase.AIMING_SHOOTING_PHASE || state.phase === Phase.RESOLVE_SHOT);
}

/** Tell the shooter where the defender is. Callers check defenderHidden first. */
function revealDefender(state: DuelState, dispatcher: nkruntime.MatchDispatcher) {
    if (!state.shooterId || !state.defenderId) return;
    const d = state.players[state.defenderId];
    state.shownX = d.x;
    state.shownZ = d.z;
    state.shownStance = d.stance;
    sendTo(dispatcher, OpCode.PLAYER_MOVE, { userId: d.userId, x: d.x, y: 0, z: d.z, stance: d.stance }, state.players[state.shooterId]);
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

function findProp(state: DuelState, id: string | undefined): PropState | null {
    if (!id) return null;
    for (let i = 0; i < state.props.length; i++) if (state.props[i].propId === id) return state.props[i];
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
