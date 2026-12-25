// Nakama runtime entry point. Build with `npm run build`; Nakama loads build/index.js.

function InitModule(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, initializer: nkruntime.Initializer) {
    initializer.registerMatch<DuelState>(MATCH_MODULE, {
        matchInit: matchInit,
        matchJoinAttempt: matchJoinAttempt,
        matchJoin: matchJoin,
        matchLeave: matchLeave,
        matchLoop: matchLoop,
        matchTerminate: matchTerminate,
        matchSignal: matchSignal,
    });
    initializer.registerMatchmakerMatched(onMatchmakerMatched);
    initializer.registerRpc('create_bot_match', rpcCreateBotMatch);
    initializer.registerRpc('get_profile', rpcGetProfile);
    initializer.registerRpc('equip_loadout', rpcEquipLoadout);
    initializer.registerRpc('buy_weapon', rpcBuyWeapon);
    initializer.registerRpc('upgrade_weapon', rpcUpgradeWeapon);
    initializer.registerRpc('buy_hero', rpcBuyHero);
    initializer.registerRpc('buy_skin', rpcBuySkin);
    initializer.registerRpc('buy_outfit', rpcBuyOutfit);
    initializer.registerRpc('wear_outfit', rpcWearOutfit);
    initializer.registerRpc('buy_gear', rpcBuyGear);
    initializer.registerRpc('wear_gear', rpcWearGear);
    initializer.registerRpc('set_profile', rpcSetProfile);
    initializer.registerRpc('claim_daily', rpcClaimDaily);
    initializer.registerRpc('claim_mission', rpcClaimMission);
    initializer.registerRpc('open_crate', rpcOpenCrate);
    initializer.registerRpc('set_name', rpcSetName);
    initializer.registerRpc('get_leaderboard', rpcGetLeaderboard);
    initializer.registerAfterAuthenticateDevice(afterAuthenticateDevice);
    createLeaderboards(nk, logger);
    logger.info('Sniper Duel module loaded (node %s)', ctx.node || '?');
}

/** Two players matched: create an authoritative match reserved for exactly them. */
function onMatchmakerMatched(_ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, matches: nkruntime.MatchmakerResult[]): string | void {
    const ids: string[] = [];
    for (let i = 0; i < matches.length; i++) ids.push(matches[i].presence.userId);
    const matchId = nk.matchCreate(MATCH_MODULE, { expected: ids.join(','), trophies: lowestBest(nk, ids) });
    logger.info('Matchmaker paired %s -> %s', ids.join(','), matchId);
    return matchId;
}

/** Both players must have opened the arena they are sent to. */
function lowestBest(nk: nkruntime.Nakama, ids: string[]): number {
    let best = -1;
    for (let i = 0; i < ids.length; i++) {
        const b = readPlayer(nk, ids[i]).stats.bestTrophies;
        if (best < 0 || b < best) best = b;
    }
    return Math.max(0, best);
}

/** Bot fallback after the matchmaking timeout (guide §7). */
function rpcCreateBotMatch(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    requireUser(ctx);
    const req = parsePayload(payload) as { trophies?: number };
    let trophies = Number(req.trophies || 0);
    try { trophies = readPlayer(nk, ctx.userId!).stats.trophies; } catch (e) { /* fall back to the client hint */ }
    const matchId = nk.matchCreate(MATCH_MODULE, { bot: true, humanId: ctx.userId, trophies: trophies });
    logger.info('Bot match %s for %s (trophies %d)', matchId, ctx.userId, trophies);
    return JSON.stringify({ matchId: matchId });
}

// Reference InitModule so it is never dropped; Nakama looks it up by name in the global scope.
!InitModule && InitModule.bind(null);
