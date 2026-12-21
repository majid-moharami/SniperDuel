// Meta-game: profile storage, wallet, loadout/upgrade RPCs, leaderboards and match rewards (guide §8).
// Every currency change happens here on the server; clients only ever call RPCs.

const STORAGE_COLLECTION = 'player';
const KEY_LOADOUT = 'player_loadout';
const KEY_INVENTORY = 'player_inventory';
const KEY_STATS = 'player_stats';
const LEADERBOARD_TROPHIES = 'trophies';
const LEADERBOARD_WEEKLY_WINS = 'weekly_wins';

interface Loadout {
    weaponId: string;
    characterId: string;
    skinId: string;
}

interface Inventory {
    unlockedWeapons: string[];
    weaponLevels: { [weaponId: string]: number };
    unlockedSkins: string[];
}

interface Stats {
    trophies: number;
    wins: number;
    matches: number;
}

interface ProfileDto {
    displayName: string;
    coins: number;
    gems: number;
    trophies: number;
    wins: number;
    matches: number;
    weaponId: string;
    characterId: string;
    skinId: string;
    unlockedWeapons: string[];
    weaponLevels: { [weaponId: string]: number };
}

function defaultLoadout(): Loadout {
    return { weaponId: DEFAULT_WEAPON_ID, characterId: CHARACTERS[0], skinId: 'default' };
}

function defaultInventory(): Inventory {
    const levels: { [id: string]: number } = {};
    levels[DEFAULT_WEAPON_ID] = 0;
    return { unlockedWeapons: [DEFAULT_WEAPON_ID], weaponLevels: levels, unlockedSkins: ['default'] };
}

function defaultStats(): Stats {
    return { trophies: 0, wins: 0, matches: 0 };
}

function readPlayer(nk: nkruntime.Nakama, userId: string): { loadout: Loadout, inventory: Inventory, stats: Stats, versions: { [key: string]: string } } {
    const objects = nk.storageRead([
        { collection: STORAGE_COLLECTION, key: KEY_LOADOUT, userId: userId },
        { collection: STORAGE_COLLECTION, key: KEY_INVENTORY, userId: userId },
        { collection: STORAGE_COLLECTION, key: KEY_STATS, userId: userId },
    ]);
    let loadout = defaultLoadout();
    let inventory = defaultInventory();
    let stats = defaultStats();
    const versions: { [key: string]: string } = {};
    for (let i = 0; i < objects.length; i++) {
        const o = objects[i];
        versions[o.key] = o.version;
        if (o.key === KEY_LOADOUT) loadout = o.value as Loadout;
        else if (o.key === KEY_INVENTORY) inventory = o.value as Inventory;
        else if (o.key === KEY_STATS) stats = o.value as Stats;
    }
    if (!inventory.weaponLevels) inventory.weaponLevels = {};
    if (!inventory.unlockedWeapons || inventory.unlockedWeapons.length === 0) inventory.unlockedWeapons = [DEFAULT_WEAPON_ID];
    return { loadout: loadout, inventory: inventory, stats: stats, versions: versions };
}

/** Clients may read their own objects; only the server writes (permissionWrite 0). */
function writePlayer(nk: nkruntime.Nakama, userId: string, values: { loadout?: Loadout, inventory?: Inventory, stats?: Stats }) {
    const writes: nkruntime.StorageWriteRequest[] = [];
    if (values.loadout) writes.push({ collection: STORAGE_COLLECTION, key: KEY_LOADOUT, userId: userId, value: values.loadout, permissionRead: 1, permissionWrite: 0 });
    if (values.inventory) writes.push({ collection: STORAGE_COLLECTION, key: KEY_INVENTORY, userId: userId, value: values.inventory, permissionRead: 1, permissionWrite: 0 });
    if (values.stats) writes.push({ collection: STORAGE_COLLECTION, key: KEY_STATS, userId: userId, value: values.stats, permissionRead: 1, permissionWrite: 0 });
    if (writes.length > 0) nk.storageWrite(writes);
}

function buildProfile(nk: nkruntime.Nakama, userId: string): ProfileDto {
    const p = readPlayer(nk, userId);
    const account = nk.accountGetId(userId);
    const wallet = (account.wallet || {}) as { [k: string]: number };
    return {
        displayName: account.user.displayName || account.user.username || 'Sniper',
        coins: wallet['coins'] || 0,
        gems: wallet['gems'] || 0,
        trophies: p.stats.trophies,
        wins: p.stats.wins,
        matches: p.stats.matches,
        weaponId: p.loadout.weaponId,
        characterId: p.loadout.characterId,
        skinId: p.loadout.skinId,
        unlockedWeapons: p.inventory.unlockedWeapons,
        weaponLevels: p.inventory.weaponLevels,
    };
}

// ------------------------------------------------------------------------- hooks & RPCs

function afterAuthenticateDevice(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, data: nkruntime.Session, _req: nkruntime.AuthenticateDeviceRequest) {
    if (!data.created) return;
    try {
        nk.walletUpdate(ctx.userId!, { coins: REWARDS.starterCoins, gems: REWARDS.starterGems }, { reason: 'starter_grant' }, true);
        writePlayer(nk, ctx.userId!, { loadout: defaultLoadout(), inventory: defaultInventory(), stats: defaultStats() });
        logger.info('Initialised new player %s', ctx.userId);
    } catch (e) {
        logger.error('Failed to initialise new player %s: %s', ctx.userId, String(e));
    }
}

function rpcGetProfile(ctx: nkruntime.Context, _logger: nkruntime.Logger, nk: nkruntime.Nakama, _payload: string): string {
    requireUser(ctx);
    return JSON.stringify(buildProfile(nk, ctx.userId!));
}

function rpcEquipLoadout(ctx: nkruntime.Context, _logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    requireUser(ctx);
    const req = parsePayload(payload) as Partial<Loadout>;
    const p = readPlayer(nk, ctx.userId!);
    if (req.weaponId) {
        if (p.inventory.unlockedWeapons.indexOf(req.weaponId) < 0) throw error('weapon not unlocked', 9);
        p.loadout.weaponId = req.weaponId;
    }
    if (req.characterId) {
        if (CHARACTERS.indexOf(req.characterId) < 0) throw error('unknown character', 3);
        p.loadout.characterId = req.characterId;
    }
    if (req.skinId) {
        if (p.inventory.unlockedSkins.indexOf(req.skinId) < 0) throw error('skin not unlocked', 9);
        p.loadout.skinId = req.skinId;
    }
    writePlayer(nk, ctx.userId!, { loadout: p.loadout });
    return JSON.stringify(buildProfile(nk, ctx.userId!));
}

function rpcBuyWeapon(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    requireUser(ctx);
    const req = parsePayload(payload) as { weaponId?: string };
    const weapon = req.weaponId ? WEAPONS[req.weaponId] : undefined;
    if (!weapon) throw error('unknown weapon', 3);
    const p = readPlayer(nk, ctx.userId!);
    if (p.inventory.unlockedWeapons.indexOf(weapon.id) >= 0) throw error('already owned', 6);
    try {
        nk.walletUpdate(ctx.userId!, { coins: -weapon.price }, { reason: 'buy_weapon', weaponId: weapon.id }, true);
    } catch (e) {
        throw error('not enough coins', 9);
    }
    p.inventory.unlockedWeapons.push(weapon.id);
    p.inventory.weaponLevels[weapon.id] = 0;
    writePlayer(nk, ctx.userId!, { inventory: p.inventory });
    logger.info('%s bought %s', ctx.userId, weapon.id);
    return JSON.stringify(buildProfile(nk, ctx.userId!));
}

function rpcUpgradeWeapon(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    requireUser(ctx);
    const req = parsePayload(payload) as { weaponId?: string };
    const weapon = req.weaponId ? WEAPONS[req.weaponId] : undefined;
    if (!weapon) throw error('unknown weapon', 3);
    const p = readPlayer(nk, ctx.userId!);
    if (p.inventory.unlockedWeapons.indexOf(weapon.id) < 0) throw error('weapon not unlocked', 9);
    const level = p.inventory.weaponLevels[weapon.id] || 0;
    if (level >= MAX_UPGRADE_LEVEL) throw error('max level', 9);
    const cost = weapon.upgradeBaseCost * (level + 1);
    try {
        nk.walletUpdate(ctx.userId!, { coins: -cost }, { reason: 'upgrade_weapon', weaponId: weapon.id, level: level + 1 }, true);
    } catch (e) {
        throw error('not enough coins', 9);
    }
    p.inventory.weaponLevels[weapon.id] = level + 1;
    writePlayer(nk, ctx.userId!, { inventory: p.inventory });
    logger.info('%s upgraded %s to %d', ctx.userId, weapon.id, level + 1);
    return JSON.stringify(buildProfile(nk, ctx.userId!));
}

/** Grants rewards once per match, server-side only. Returns what was granted for the MATCH_OVER message. */
function grantMatchRewards(nk: nkruntime.Nakama, logger: nkruntime.Logger, userId: string, username: string, won: boolean, vsBot: boolean, matchId: string | undefined): Reward {
    const r = vsBot ? (won ? REWARDS.botWin : REWARDS.botLoss) : (won ? REWARDS.pvpWin : REWARDS.pvpLoss);
    try {
        const p = readPlayer(nk, userId);
        const trophyDelta = Math.max(-p.stats.trophies, r.trophies);
        p.stats.trophies += trophyDelta;
        p.stats.matches += 1;
        if (won) p.stats.wins += 1;
        writePlayer(nk, userId, { stats: p.stats });
        if (r.coins > 0) nk.walletUpdate(userId, { coins: r.coins }, { reason: 'match_reward', matchId: matchId, won: won }, true);
        nk.leaderboardRecordWrite(LEADERBOARD_TROPHIES, userId, username, p.stats.trophies, 0, undefined, nkruntime.OverrideOperator.SET);
        if (won) nk.leaderboardRecordWrite(LEADERBOARD_WEEKLY_WINS, userId, username, 1, 0, undefined, nkruntime.OverrideOperator.INCREMENTAL);
        return { coins: r.coins, trophies: trophyDelta };
    } catch (e) {
        logger.error('Reward grant failed for %s: %s', userId, String(e));
        return { coins: 0, trophies: 0 };
    }
}

function loadLoadoutForMatch(nk: nkruntime.Nakama, userId: string): { loadout: Loadout, weaponLevel: number, trophies: number } {
    const p = readPlayer(nk, userId);
    const weaponId = WEAPONS[p.loadout.weaponId] ? p.loadout.weaponId : DEFAULT_WEAPON_ID;
    return { loadout: p.loadout, weaponLevel: p.inventory.weaponLevels[weaponId] || 0, trophies: p.stats.trophies };
}

function createLeaderboards(nk: nkruntime.Nakama, logger: nkruntime.Logger) {
    try {
        nk.leaderboardCreate(LEADERBOARD_TROPHIES, true, nkruntime.SortOrder.DESCENDING, nkruntime.Operator.SET, null, null, true);
        nk.leaderboardCreate(LEADERBOARD_WEEKLY_WINS, true, nkruntime.SortOrder.DESCENDING, nkruntime.Operator.INCREMENTAL, '0 0 * * 1', null, true);
    } catch (e) {
        logger.warn('Leaderboard create: %s', String(e));
    }
}

// ------------------------------------------------------------------------- helpers

function requireUser(ctx: nkruntime.Context) {
    if (!ctx.userId) throw error('authentication required', 16);
}

function parsePayload(payload: string): { [key: string]: any } {
    if (!payload) return {};
    try { return JSON.parse(payload); } catch (e) { throw error('invalid JSON payload', 3); }
}

/** Nakama maps {message, code} to a gRPC status (3 invalid arg, 6 exists, 9 failed precondition, 16 unauthenticated). */
function error(message: string, code: number): nkruntime.Error {
    return { message: message, code: code } as nkruntime.Error;
}
