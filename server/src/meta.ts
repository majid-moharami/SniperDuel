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
    outfits: { [heroId: string]: string };            // what each hero wears; missing = original
    outfitId: string;                                 // of the equipped hero, derived
    gear: { [heroId: string]: string };               // 'head,vest,pack,boots' over it; missing = as the outfit comes
    frameId: string;
    titleId: string;
    bannerId: string;
    avatarId: string;                                 // 'hero:<id>', or 'photo' for a picture kept on the player's device
}

interface Inventory {
    unlockedWeapons: string[];
    weaponLevels: { [weaponId: string]: number };
    unlockedHeroes: string[];
    unlockedOutfits: string[];                        // 'hero:style'
    unlockedGear: string[];
    unlockedSkins: string[];                          // 'default', the skins of owned heroes, and skins bought alone
}

interface Stats {
    trophies: number;
    bestTrophies: number;
    wins: number;
    matches: number;
    winStreak: number;
    bestStreak: number;
    shots: number;                                    // lifetime totals for the profile page
    hits: number;
    headshots: number;
    damage: number;
    coverBroken: number;
    xp: number;
    firstWinDay: number;                              // UTC day of the last first-win bonus
    crateStars: number;
    crateMisses: number;                              // crates opened since the last one with gear
    dailyDay: number;                                 // UTC day of the last daily claim, 0 = never
    dailyStreak: number;                              // position of that claim in the cycle, 1..7
    missionDay: number;                               // UTC day the two maps below belong to
    missionProgress: { [missionId: string]: number };
    missionClaimed: { [missionId: string]: boolean };
}

interface PlayerData {
    loadout: Loadout;
    inventory: Inventory;
    stats: Stats;
    versions: { [key: string]: string };
}

interface MissionDto {
    id: string;
    metric: string;
    target: number;
    progress: number;
    claimed: boolean;
    coins: number;
    gems: number;
}

interface ProfileDto {
    displayName: string;
    coins: number;
    gems: number;
    trophies: number;
    bestTrophies: number;
    wins: number;
    matches: number;
    winStreak: number;
    bestStreak: number;
    shots: number;
    hits: number;
    headshots: number;
    damage: number;
    coverBroken: number;
    weaponId: string;
    characterId: string;
    skinId: string;
    outfits: { [heroId: string]: string };
    unlockedOutfits: string[];
    gear: { [heroId: string]: string };
    unlockedGear: string[];
    frameId: string;
    titleId: string;
    bannerId: string;
    avatarId: string;
    unlockedWeapons: string[];
    weaponLevels: { [weaponId: string]: number };
    unlockedHeroes: string[];
    unlockedSkins: string[];
    xp: number;
    firstWinDay: number;
    crateStars: number;
    crateMisses: number;
    dailyDay: number;
    dailyStreak: number;
    day: number;
    missions: MissionDto[];
}

interface LeaderboardEntry {
    rank: number;
    userId: string;
    displayName: string;
    score: number;
}

function readPlayer(nk: nkruntime.Nakama, userId: string): PlayerData {
    const objects = nk.storageRead([
        { collection: STORAGE_COLLECTION, key: KEY_LOADOUT, userId: userId },
        { collection: STORAGE_COLLECTION, key: KEY_INVENTORY, userId: userId },
        { collection: STORAGE_COLLECTION, key: KEY_STATS, userId: userId },
    ]);
    const stored: { [key: string]: any } = {};
    const versions: { [key: string]: string } = {};
    for (let i = 0; i < objects.length; i++) {
        stored[objects[i].key] = objects[i].value;
        versions[objects[i].key] = objects[i].version;
    }
    const inventory = readInventory(stored[KEY_INVENTORY] || {}), stats = readStats(stored[KEY_STATS] || {});
    addFreeWeapons(inventory, levelOf(stats.xp));
    return { loadout: readLoadout(stored[KEY_LOADOUT] || {}, inventory), inventory: inventory, stats: stats, versions: versions };
}

// The read* functions fill in whatever an older (or missing) stored object lacks, so they also define the defaults.

function readInventory(s: Partial<Inventory>): Inventory {
    const weapons = s.unlockedWeapons && s.unlockedWeapons.length > 0 ? s.unlockedWeapons.slice() : [DEFAULT_WEAPON_ID];
    const levels: { [id: string]: number } = {};
    for (let i = 0; i < weapons.length; i++) levels[weapons[i]] = (s.weaponLevels && s.weaponLevels[weapons[i]]) || 0;

    const heroes = HERO_TIERS['starter'].heroes.slice();
    const storedHeroes = s.unlockedHeroes || [];
    for (let i = 0; i < storedHeroes.length; i++) if (heroTierOf(storedHeroes[i])) addUnique(heroes, storedHeroes[i]);

    const skins = [DEFAULT_SKIN_ID].concat(heroes);   // owning a hero includes its skin
    const storedSkins = s.unlockedSkins || [];
    for (let i = 0; i < storedSkins.length; i++) if (heroTierOf(storedSkins[i])) addUnique(skins, storedSkins[i]);
    const outfits: string[] = [];
    const storedOutfits = s.unlockedOutfits || [];
    for (let i = 0; i < storedOutfits.length; i++) if (outfitParts(storedOutfits[i])) addUnique(outfits, storedOutfits[i]);
    const gear: string[] = [];
    const storedGear = s.unlockedGear || [];
    for (let i = 0; i < storedGear.length; i++) if (Object.prototype.hasOwnProperty.call(GEAR, storedGear[i])) addUnique(gear, storedGear[i]);
    return { unlockedWeapons: weapons, weaponLevels: levels, unlockedHeroes: heroes, unlockedSkins: skins, unlockedOutfits: outfits, unlockedGear: gear };
}

/** Rifles without a price belong to everybody who has reached their level. */
function addFreeWeapons(inventory: Inventory, level: number) {
    for (const id in WEAPONS) {
        if (WEAPONS[id].price > 0 || WEAPONS[id].openLevel > level || inventory.unlockedWeapons.indexOf(id) >= 0) continue;
        inventory.unlockedWeapons.push(id);
        inventory.weaponLevels[id] = 0;
    }
}

/** Splits 'hero:style'; null when either half is unknown. */
function outfitParts(key: string | undefined): { hero: string, style: string } | null {
    const parts = String(key || '').split(':');
    return parts.length === 2 && heroTierOf(parts[0]) && Object.prototype.hasOwnProperty.call(OUTFITS, parts[1]) ? { hero: parts[0], style: parts[1] } : null;
}

/** Everything chosen by hand must be bought. */
function canWear(worn: string, inventory: Inventory): boolean {
    return splitGear(worn).every(id => id === '' || id === NO_GEAR || inventory.unlockedGear.indexOf(id) >= 0);
}

function readLoadout(s: Partial<Loadout>, inventory: Inventory): Loadout {
    const wanted = heroIdOrDefault(s.characterId);
    const hero = inventory.unlockedHeroes.indexOf(wanted) >= 0 ? wanted : DEFAULT_HERO_ID;
    const outfits: { [heroId: string]: string } = {};
    const worn = s.outfits || {};
    for (const id in worn) if (inventory.unlockedOutfits.indexOf(id + ':' + worn[id]) >= 0) outfits[id] = worn[id];
    const gear: { [heroId: string]: string } = {};
    const over = s.gear || {};
    for (const id in over) {
        const clean = joinGear(splitGear(over[id]));
        if (clean && heroTierOf(id) && canWear(clean, inventory)) gear[id] = clean;
    }
    return {
        gear: gear,
        outfits: outfits,
        outfitId: outfits[hero] || DEFAULT_OUTFIT_ID,
        frameId: s.frameId || DEFAULT_FRAME_ID,
        titleId: s.titleId || 'rookie',
        bannerId: s.bannerId || BANNERS[0],
        avatarId: s.avatarId || 'hero:' + hero,
        weaponId: weaponOf(s.weaponId).id,
        characterId: hero,
        skinId: s.skinId && inventory.unlockedSkins.indexOf(s.skinId) >= 0 ? s.skinId : DEFAULT_SKIN_ID,
    };
}

function readStats(s: Partial<Stats>): Stats {
    const trophies = s.trophies || 0;
    const today = utcDayNumber();
    const progress: { [id: string]: number } = {};
    const claimed: { [id: string]: boolean } = {};
    const missions = missionsOfDay(today);
    const current = s.missionDay === today;           // yesterday's progress and claims are dropped
    for (let i = 0; i < missions.length; i++) {
        const id = missions[i].id;
        progress[id] = (current && s.missionProgress && s.missionProgress[id]) || 0;
        claimed[id] = !!(current && s.missionClaimed && s.missionClaimed[id]);
    }
    return {
        trophies: trophies, bestTrophies: Math.max(trophies, s.bestTrophies || 0), wins: s.wins || 0, matches: s.matches || 0,
        winStreak: s.winStreak || 0, bestStreak: Math.max(s.winStreak || 0, s.bestStreak || 0),
        shots: s.shots || 0, hits: s.hits || 0, headshots: s.headshots || 0, damage: s.damage || 0, coverBroken: s.coverBroken || 0,
        // Players from before there were levels start at what their duels would have earned.
        xp: s.xp === undefined ? (s.wins || 0) * REWARDS.winXp + ((s.matches || 0) - (s.wins || 0)) * REWARDS.lossXp : s.xp,
        firstWinDay: s.firstWinDay || 0, crateStars: s.crateStars || 0, crateMisses: s.crateMisses || 0,
        dailyDay: s.dailyDay || 0, dailyStreak: s.dailyStreak || 0,
        missionDay: today, missionProgress: progress, missionClaimed: claimed,
    };
}

interface PlayerChange {
    loadout?: boolean;                                // which objects to write back
    inventory?: boolean;
    stats?: boolean;
    wallet?: Price;                                   // signed amounts to add
    metadata?: { [key: string]: any };                // wallet ledger entry
}

/**
 * The only way player data changes. `change` checks the rules and edits the data it is given. The storage objects are
 * then written with the versions that were read, and the wallet moves in the same transaction, so a racing request can
 * neither pay twice nor lose an update: the loser re-reads and runs `change` again.
 */
function updatePlayer(nk: nkruntime.Nakama, logger: nkruntime.Logger, userId: string, change: (p: PlayerData) => PlayerChange) {
    let lastError = '';
    for (let attempt = 0; attempt < 5; attempt++) {
        const p = readPlayer(nk, userId);
        const c = change(p);
        const writes: nkruntime.StorageWriteRequest[] = [];
        if (c.loadout) writes.push(storageWriteOf(userId, KEY_LOADOUT, p.loadout, p.versions));
        if (c.inventory) writes.push(storageWriteOf(userId, KEY_INVENTORY, p.inventory, p.versions));
        if (c.stats) writes.push(storageWriteOf(userId, KEY_STATS, p.stats, p.versions));

        const wallets: nkruntime.WalletUpdate[] = [];
        if (c.wallet && (c.wallet.coins !== 0 || c.wallet.gems !== 0)) {
            const has = readWallet(nk.accountGetId(userId));
            if (has.coins + c.wallet.coins < 0) throw error('not enough coins', 9);
            if (has.gems + c.wallet.gems < 0) throw error('not enough gems', 9);
            const changeset: { [key: string]: number } = {};
            if (c.wallet.coins !== 0) changeset['coins'] = c.wallet.coins;
            if (c.wallet.gems !== 0) changeset['gems'] = c.wallet.gems;
            wallets.push({ userId: userId, changeset: changeset, metadata: c.metadata });
        }
        try {
            nk.multiUpdate(null, writes, null, wallets, true);
            return;
        } catch (e) {
            lastError = String((e as any).message || e);
        }
    }
    logger.error('Player update failed for %s: %s', userId, lastError);
    throw error('could not save, try again', 10);
}

/** Clients may read their own objects; only the server writes (permissionWrite 0). Version '*' = must not exist yet. */
function storageWriteOf(userId: string, key: string, value: { [key: string]: any }, versions: { [key: string]: string }): nkruntime.StorageWriteRequest {
    return { collection: STORAGE_COLLECTION, key: key, userId: userId, value: value, version: versions[key] || '*', permissionRead: 1, permissionWrite: 0 };
}

function readWallet(account: nkruntime.Account): Price {
    const wallet = (account.wallet || {}) as { [k: string]: number };
    return { coins: wallet['coins'] || 0, gems: wallet['gems'] || 0 };
}

function buildProfile(nk: nkruntime.Nakama, userId: string): ProfileDto {
    const p = readPlayer(nk, userId);
    const account = nk.accountGetId(userId);
    const wallet = readWallet(account);
    const missions: MissionDto[] = [];
    const defs = missionsOfDay(p.stats.missionDay);
    for (let i = 0; i < defs.length; i++) {
        const m = defs[i];
        missions.push({
            id: m.id, metric: m.metric, target: m.target, progress: p.stats.missionProgress[m.id], claimed: p.stats.missionClaimed[m.id],
            coins: m.coins, gems: m.gems,
        });
    }
    return {
        displayName: account.user.displayName || account.user.username || 'Sniper',
        coins: wallet.coins,
        gems: wallet.gems,
        trophies: p.stats.trophies,
        bestTrophies: p.stats.bestTrophies,
        wins: p.stats.wins,
        matches: p.stats.matches,
        winStreak: p.stats.winStreak,
        bestStreak: p.stats.bestStreak,
        shots: p.stats.shots,
        hits: p.stats.hits,
        headshots: p.stats.headshots,
        damage: p.stats.damage,
        coverBroken: p.stats.coverBroken,
        weaponId: p.loadout.weaponId,
        characterId: p.loadout.characterId,
        skinId: p.loadout.skinId,
        outfits: p.loadout.outfits,
        unlockedOutfits: p.inventory.unlockedOutfits,
        gear: p.loadout.gear,
        unlockedGear: p.inventory.unlockedGear,
        frameId: p.loadout.frameId,
        titleId: p.loadout.titleId,
        bannerId: p.loadout.bannerId,
        avatarId: p.loadout.avatarId,
        unlockedWeapons: p.inventory.unlockedWeapons,
        weaponLevels: p.inventory.weaponLevels,
        unlockedHeroes: p.inventory.unlockedHeroes,
        unlockedSkins: p.inventory.unlockedSkins,
        xp: p.stats.xp,
        firstWinDay: p.stats.firstWinDay,
        crateStars: p.stats.crateStars,
        crateMisses: p.stats.crateMisses,
        dailyDay: p.stats.dailyDay,
        dailyStreak: p.stats.dailyStreak,
        day: p.stats.missionDay,
        missions: missions,
    };
}

// ------------------------------------------------------------------------- hooks & RPCs

function afterAuthenticateDevice(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, data: nkruntime.Session, _req: nkruntime.AuthenticateDeviceRequest) {
    if (!data.created) return;
    try {
        updatePlayer(nk, logger, ctx.userId!, () => ({
            loadout: true, inventory: true, stats: true,
            wallet: { coins: REWARDS.starterCoins, gems: REWARDS.starterGems }, metadata: { reason: 'starter_grant' },
        }));
        logger.info('Initialised new player %s', ctx.userId);
    } catch (e) {
        logger.error('Failed to initialise new player %s: %s', ctx.userId, String(e));
    }
}

function rpcGetProfile(ctx: nkruntime.Context, _logger: nkruntime.Logger, nk: nkruntime.Nakama, _payload: string): string {
    requireUser(ctx);
    return JSON.stringify(buildProfile(nk, ctx.userId!));
}

function rpcEquipLoadout(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    requireUser(ctx);
    const req = parsePayload(payload) as Partial<Loadout>;
    updatePlayer(nk, logger, ctx.userId!, p => {
        if (req.weaponId) {
            if (p.inventory.unlockedWeapons.indexOf(req.weaponId) < 0) throw error('weapon not unlocked', 9);
            p.loadout.weaponId = req.weaponId;
        }
        if (req.characterId) {
            if (!heroTierOf(req.characterId)) throw error('unknown character', 3);
            if (p.inventory.unlockedHeroes.indexOf(req.characterId) < 0) throw error('character not unlocked', 9);
            p.loadout.characterId = req.characterId;
        }
        if (req.skinId) {
            if (p.inventory.unlockedSkins.indexOf(req.skinId) < 0) throw error('skin not unlocked', 9);
            p.loadout.skinId = req.skinId;
        }
        return { loadout: true };
    });
    return JSON.stringify(buildProfile(nk, ctx.userId!));
}

function rpcBuyWeapon(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    requireUser(ctx);
    const weapon = findWeapon(parsePayload(payload)['weaponId']);
    if (!weapon) throw error('unknown weapon', 3);
    updatePlayer(nk, logger, ctx.userId!, p => {
        if (p.inventory.unlockedWeapons.indexOf(weapon.id) >= 0) throw error('already owned', 6);
        if (levelOf(p.stats.xp) < weapon.openLevel) throw error('level too low', 9);
        p.inventory.unlockedWeapons.push(weapon.id);
        p.inventory.weaponLevels[weapon.id] = 0;
        return { inventory: true, wallet: costOf({ coins: weapon.price, gems: 0 }), metadata: { reason: 'buy_weapon', weaponId: weapon.id } };
    });
    logger.info('%s bought %s', ctx.userId, weapon.id);
    return JSON.stringify(buildProfile(nk, ctx.userId!));
}

function rpcUpgradeWeapon(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    requireUser(ctx);
    const weapon = findWeapon(parsePayload(payload)['weaponId']);
    if (!weapon) throw error('unknown weapon', 3);
    updatePlayer(nk, logger, ctx.userId!, p => {
        if (p.inventory.unlockedWeapons.indexOf(weapon.id) < 0) throw error('weapon not unlocked', 9);
        const level = p.inventory.weaponLevels[weapon.id] || 0;
        if (level >= MAX_UPGRADE_LEVEL) throw error('max level', 9);
        p.inventory.weaponLevels[weapon.id] = level + 1;
        return {
            inventory: true, wallet: costOf({ coins: weapon.upgradeBaseCost * (level + 1), gems: 0 }),
            metadata: { reason: 'upgrade_weapon', weaponId: weapon.id, level: level + 1 },
        };
    });
    logger.info('%s upgraded %s', ctx.userId, weapon.id);
    return JSON.stringify(buildProfile(nk, ctx.userId!));
}

function rpcBuyHero(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    requireUser(ctx);
    const id = parsePayload(payload)['characterId'] as string;
    const tier = heroTierOf(id);
    if (!tier) throw error('unknown character', 3);
    updatePlayer(nk, logger, ctx.userId!, p => {
        if (p.inventory.unlockedHeroes.indexOf(id) >= 0) throw error('already owned', 6);
        p.inventory.unlockedHeroes.push(id);
        addUnique(p.inventory.unlockedSkins, id);
        return { inventory: true, wallet: costOf(tier.hero), metadata: { reason: 'buy_hero', characterId: id } };
    });
    logger.info('%s bought hero %s', ctx.userId, id);
    return JSON.stringify(buildProfile(nk, ctx.userId!));
}

function rpcBuySkin(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    requireUser(ctx);
    const id = parsePayload(payload)['skinId'] as string;
    const tier = heroTierOf(id);
    if (!tier) throw error('unknown skin', 3);
    updatePlayer(nk, logger, ctx.userId!, p => {
        if (p.inventory.unlockedSkins.indexOf(id) >= 0) throw error('already owned', 6);
        p.inventory.unlockedSkins.push(id);
        return { inventory: true, wallet: costOf(tier.skin), metadata: { reason: 'buy_skin', skinId: id } };
    });
    logger.info('%s bought skin %s', ctx.userId, id);
    return JSON.stringify(buildProfile(nk, ctx.userId!));
}

function rpcClaimDaily(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, _payload: string): string {
    requireUser(ctx);
    const today = utcDayNumber();
    updatePlayer(nk, logger, ctx.userId!, p => {
        if (p.stats.dailyDay >= today) throw error('already claimed', 9);
        p.stats.dailyStreak = p.stats.dailyDay === today - 1 ? p.stats.dailyStreak % DAILY_REWARDS.length + 1 : 1;
        p.stats.dailyDay = today;
        return { stats: true, wallet: DAILY_REWARDS[p.stats.dailyStreak - 1], metadata: { reason: 'daily_reward', day: today } };
    });
    return JSON.stringify(buildProfile(nk, ctx.userId!));
}

function rpcClaimMission(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    requireUser(ctx);
    const id = parsePayload(payload)['missionId'];
    updatePlayer(nk, logger, ctx.userId!, p => {
        const missions = missionsOfDay(p.stats.missionDay);
        for (let i = 0; i < missions.length; i++) {
            const m = missions[i];
            if (m.id !== id) continue;
            if (p.stats.missionClaimed[m.id]) throw error('already claimed', 9);
            if (p.stats.missionProgress[m.id] < m.target) throw error('mission not complete', 9);
            p.stats.missionClaimed[m.id] = true;
            return { stats: true, wallet: { coins: m.coins, gems: m.gems }, metadata: { reason: 'mission', missionId: m.id, day: p.stats.missionDay } };
        }
        throw error('not one of today\'s missions', 3);
    });
    return JSON.stringify(buildProfile(nk, ctx.userId!));
}

/** Opens a full supply crate. Returns the profile with what was in it. */
function rpcOpenCrate(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, _payload: string): string {
    requireUser(ctx);
    let found: CrateContent = { coins: 0, gems: 0, gear: '' };
    updatePlayer(nk, logger, ctx.userId!, p => {
        if (p.stats.crateStars < CRATE.stars) throw error('crate not full', 9);
        found = rollCrate(p, Math.random);
        p.stats.crateStars -= CRATE.stars;
        p.stats.crateMisses = found.gear ? 0 : p.stats.crateMisses + 1;
        if (found.gear) p.inventory.unlockedGear.push(found.gear);
        return { stats: true, inventory: true, wallet: { coins: found.coins, gems: found.gems }, metadata: { reason: 'crate', gear: found.gear } };
    });
    const profile = buildProfile(nk, ctx.userId!) as ProfileDto & { crate?: CrateContent };
    profile.crate = found;
    return JSON.stringify(profile);
}

interface CrateContent { coins: number; gems: number; gear: string; }

/** Draws in a fixed order: coins, gems, gear. Gear is one the player lacks and that costs coins. */
function rollCrate(p: PlayerData, random: () => number): CrateContent {
    const between = (a: number, b: number) => a + Math.floor(random() * (b - a + 1));
    const c: CrateContent = { coins: between(CRATE.coinsMin / 10, CRATE.coinsMax / 10) * 10, gems: 0, gear: '' };
    if (random() < CRATE.gemChance) c.gems = between(CRATE.gemsMin, CRATE.gemsMax);
    if (random() < CRATE.gearChance || p.stats.crateMisses >= CRATE.gearSureAfter) {
        const open = Object.keys(GEAR).filter(id => GEAR[id].gems === 0 && p.inventory.unlockedGear.indexOf(id) < 0);
        if (open.length > 0) c.gear = open[Math.floor(random() * open.length)];
        else c.coins += CRATE.noGearLeftCoins;
    }
    return c;
}

function rpcSetName(ctx: nkruntime.Context, _logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    requireUser(ctx);
    const name = String(parsePayload(payload)['displayName'] || '').trim();
    if (!/^[A-Za-z0-9 _-]{3,16}$/.test(name)) throw error('name must be 3 to 16 letters, digits, spaces, _ or -', 3);
    nk.accountUpdateId(ctx.userId!, null, name);
    return JSON.stringify(buildProfile(nk, ctx.userId!));
}

function rpcGetLeaderboard(ctx: nkruntime.Context, _logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    requireUser(ctx);
    const board = parsePayload(payload)['board'];
    if (board !== LEADERBOARD_TROPHIES && board !== LEADERBOARD_WEEKLY_WINS) throw error('unknown board', 3);
    const list = nk.leaderboardRecordsList(board, [ctx.userId!], 50);
    const records = list.records || [];
    const ownRecords = list.ownerRecords || [];

    // Records keep the name from when they were written; show the current one.
    const ids: string[] = [];
    for (let i = 0; i < records.length; i++) ids.push(records[i].ownerId);
    if (ownRecords.length > 0) addUnique(ids, ownRecords[0].ownerId);
    const names: { [userId: string]: string } = {};
    const users = ids.length > 0 ? nk.usersGetId(ids) : [];
    for (let i = 0; i < users.length; i++) names[users[i].userId] = users[i].displayName || users[i].username;

    const toEntry = (r: nkruntime.LeaderboardRecord): LeaderboardEntry =>
        ({ rank: Number(r.rank), userId: r.ownerId, displayName: names[r.ownerId] || r.username || 'Sniper', score: Number(r.score) });
    const entries: LeaderboardEntry[] = [];
    for (let i = 0; i < records.length; i++) entries.push(toEntry(records[i]));
    return JSON.stringify({ entries: entries, own: ownRecords.length > 0 ? toEntry(ownRecords[0]) : null });
}

function rpcBuyOutfit(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    requireUser(ctx);
    const id = parsePayload(payload)['outfitId'] as string;
    const outfit = outfitParts(id);
    if (!outfit) throw error('unknown outfit', 3);
    updatePlayer(nk, logger, ctx.userId!, p => {
        if (p.inventory.unlockedHeroes.indexOf(outfit.hero) < 0) throw error('character not unlocked', 9);
        if (p.inventory.unlockedOutfits.indexOf(id) >= 0) throw error('already owned', 6);
        p.inventory.unlockedOutfits.push(id);
        return { inventory: true, wallet: costOf(OUTFITS[outfit.style]), metadata: { reason: 'buy_outfit', outfitId: id } };
    });
    return JSON.stringify(buildProfile(nk, ctx.userId!));
}

/** 'hero:style', or 'hero:original' to go back to the hero's own clothes. */
function rpcWearOutfit(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    requireUser(ctx);
    const id = String(parsePayload(payload)['outfitId'] || '');
    const hero = id.split(':')[0];
    updatePlayer(nk, logger, ctx.userId!, p => {
        if (id === hero + ':' + DEFAULT_OUTFIT_ID && heroTierOf(hero)) delete p.loadout.outfits[hero];
        else if (p.inventory.unlockedOutfits.indexOf(id) >= 0) p.loadout.outfits[hero] = id.split(':')[1];
        else throw error('outfit not unlocked', 9);
        delete p.loadout.gear[hero];                      // the whole outfit, the way it looks in the shop
        return { loadout: true };
    });
    return JSON.stringify(buildProfile(nk, ctx.userId!));
}

function rpcBuyGear(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    requireUser(ctx);
    const id = String(parsePayload(payload)['gearId'] || '');
    if (!Object.prototype.hasOwnProperty.call(GEAR, id)) throw error('unknown gear', 3);
    updatePlayer(nk, logger, ctx.userId!, p => {
        if (p.inventory.unlockedGear.indexOf(id) >= 0) throw error('already owned', 6);
        p.inventory.unlockedGear.push(id);
        return { inventory: true, wallet: costOf(GEAR[id]), metadata: { reason: 'buy_gear', gearId: id } };
    });
    return JSON.stringify(buildProfile(nk, ctx.userId!));
}

/** gear: 'head,vest,pack,boots' for one hero; '' = as the outfit comes. */
function rpcWearGear(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    requireUser(ctx);
    const req = parsePayload(payload) as { characterId?: string, gear?: string };
    const hero = String(req.characterId || ''), worn = joinGear(splitGear(req.gear));
    updatePlayer(nk, logger, ctx.userId!, p => {
        if (p.inventory.unlockedHeroes.indexOf(hero) < 0) throw error('character not unlocked', 9);
        if (!canWear(worn, p.inventory)) throw error('gear not unlocked', 9);
        if (worn) p.loadout.gear[hero] = worn;
        else delete p.loadout.gear[hero];
        return { loadout: true };
    });
    return JSON.stringify(buildProfile(nk, ctx.userId!));
}

/** Changes the look of the profile card. Fields left out stay as they are. */
function rpcSetProfile(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    requireUser(ctx);
    const req = parsePayload(payload) as { frameId?: string, titleId?: string, bannerId?: string, avatarId?: string };
    const has = function (o: any, k: string) { return Object.prototype.hasOwnProperty.call(o, k); };
    updatePlayer(nk, logger, ctx.userId!, p => {
        if (req.frameId) {
            if (!has(FRAMES, req.frameId) || p.stats.bestTrophies < FRAMES[req.frameId]) throw error('frame not unlocked', 9);
            p.loadout.frameId = req.frameId;
        }
        if (req.titleId) {
            if (!has(TITLES, req.titleId) || p.stats[TITLES[req.titleId].metric] < TITLES[req.titleId].need) throw error('title not unlocked', 9);
            p.loadout.titleId = req.titleId;
        }
        if (req.bannerId) {
            if (BANNERS.indexOf(req.bannerId) < 0) throw error('unknown banner', 3);
            p.loadout.bannerId = req.bannerId;
        }
        if (req.avatarId) {
            const hero = req.avatarId.indexOf('hero:') === 0 ? req.avatarId.slice(5) : '';
            if (req.avatarId !== 'photo' && p.inventory.unlockedHeroes.indexOf(hero) < 0) throw error('picture not unlocked', 9);
            p.loadout.avatarId = req.avatarId;
        }
        return { loadout: true };
    });
    return JSON.stringify(buildProfile(nk, ctx.userId!));
}

function noReward(stats: MatchStats): Reward {
    return { coins: 0, gems: 0, trophies: 0, streak: 0, firstWin: 0, xp: 0, level: 0, levelsUp: 0, levelCoins: 0, levelGems: 0, stars: 0, stats: stats };
}

/** Grants rewards once per match, server-side only. Returns what was granted for the MATCH_OVER message. */
function grantMatchRewards(nk: nkruntime.Nakama, logger: nkruntime.Logger, userId: string, username: string, won: boolean, vsBot: boolean, stats: MatchStats, matchId: string | undefined): Reward {
    const base = vsBot ? (won ? REWARDS.botWin : REWARDS.botLoss) : (won ? REWARDS.pvpWin : REWARDS.pvpLoss);
    let reward = noReward(stats);
    let trophies = 0;
    try {
        updatePlayer(nk, logger, userId, p => {
            const s = p.stats;
            const trophyDelta = Math.max(-s.trophies, won ? base.trophies : lossTrophies(base.trophies, s.trophies));
            s.trophies += trophyDelta;
            s.matches += 1;
            if (won) s.wins += 1;
            s.winStreak = won ? s.winStreak + 1 : 0;
            s.bestStreak = Math.max(s.bestStreak, s.winStreak);
            s.shots += stats.shots;
            s.hits += stats.hits;
            s.headshots += stats.headshots;
            s.damage += stats.damage;
            s.coverBroken += stats.coverBroken;
            const gems = leagueGems(s.bestTrophies, s.trophies);
            s.bestTrophies = Math.max(s.bestTrophies, s.trophies);
            addMissionProgress(s, stats, won);

            const bonus = won ? Math.min(REWARDS.winStreakBonusMax, REWARDS.winStreakBonus * (s.winStreak - 1)) : 0;
            const coins = Math.round(base.coins * (1 + bonus)) + REWARDS.coinsPerHeadshot * stats.headshots;
            const today = utcDayNumber();
            const firstWin = won && s.firstWinDay < today ? REWARDS.firstWinCoins : 0;
            if (firstWin > 0) s.firstWinDay = today;
            const stars = Math.min(CRATE.maxStars - s.crateStars, won ? CRATE.winStars : CRATE.lossStars);
            s.crateStars += stars;

            const before = levelOf(s.xp), xp = (won ? REWARDS.winXp : REWARDS.lossXp) + REWARDS.headshotXp * stats.headshots;
            s.xp += xp;
            const level = levelOf(s.xp), up: Price = { coins: 0, gems: 0 };
            for (let l = before + 1; l <= level; l++) { up.coins += levelReward(l).coins; up.gems += levelReward(l).gems; }

            reward = {
                coins: coins, gems: gems, trophies: trophyDelta, streak: s.winStreak, firstWin: firstWin, xp: xp, level: level, levelsUp: level - before,
                levelCoins: up.coins, levelGems: up.gems, stars: stars, stats: stats,
            };
            trophies = s.trophies;
            return { stats: true, wallet: { coins: coins + firstWin + up.coins, gems: gems + up.gems }, metadata: { reason: 'match_reward', matchId: matchId, won: won } };
        });
    } catch (e) {
        logger.error('Reward grant failed for %s: %s', userId, String((e as any).message || e));
        return noReward(stats);
    }
    try {
        nk.leaderboardRecordWrite(LEADERBOARD_TROPHIES, userId, username, trophies, 0, undefined, nkruntime.OverrideOperator.SET);
        if (won) nk.leaderboardRecordWrite(LEADERBOARD_WEEKLY_WINS, userId, username, 1, 0, undefined, nkruntime.OverrideOperator.INCREMENTAL);
    } catch (e) {
        logger.error('Leaderboard write failed for %s: %s', userId, String(e));
    }
    return reward;
}

/** Gems for every league first reached by going from `best` to `trophies`. */
function leagueGems(best: number, trophies: number): number {
    let gems = 0;
    for (let i = 0; i < LEAGUES.length; i++) if (LEAGUES[i].trophies > best && LEAGUES[i].trophies <= trophies) gems += LEAGUES[i].gems;
    return gems;
}

function addMissionProgress(s: Stats, match: MatchStats, won: boolean) {
    const gained: { [metric in MissionMetric]: number } = {
        matches: 1, wins: won ? 1 : 0, headshots: match.headshots, coverBroken: match.coverBroken, damage: match.damage, hits: match.hits,
    };
    const missions = missionsOfDay(s.missionDay);
    for (let i = 0; i < missions.length; i++) {
        const m = missions[i];
        s.missionProgress[m.id] = Math.min(m.target, s.missionProgress[m.id] + gained[m.metric]);
    }
}

function loadLoadoutForMatch(nk: nkruntime.Nakama, userId: string): { loadout: Loadout, weaponLevel: number, trophies: number, displayName: string } {
    const p = readPlayer(nk, userId);
    return {
        loadout: p.loadout, weaponLevel: p.inventory.weaponLevels[p.loadout.weaponId] || 0, trophies: p.stats.trophies,
        displayName: nk.accountGetId(userId).user.displayName,
    };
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

function addUnique(list: string[], value: string) {
    if (list.indexOf(value) < 0) list.push(value);
}

function costOf(price: Price): Price {
    return { coins: 0 - price.coins, gems: 0 - price.gems };
}

function requireUser(ctx: nkruntime.Context) {
    if (!ctx.userId) throw error('authentication required', 16);
}

function parsePayload(payload: string): { [key: string]: any } {
    if (!payload) return {};
    let parsed: any = null;
    try { parsed = JSON.parse(payload); } catch (e) { /* rejected below */ }
    if (!parsed || typeof parsed !== 'object') throw error('invalid JSON payload', 3);
    return parsed;
}

/** Nakama maps {message, code} to a gRPC status (3 invalid arg, 6 exists, 9 failed precondition, 16 unauthenticated). */
function error(message: string, code: number): nkruntime.Error {
    return { message: message, code: code } as nkruntime.Error;
}
