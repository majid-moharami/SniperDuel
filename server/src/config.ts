// Gameplay tuning. Mirrors client DuelConfig.cs / WeaponCatalog.cs (the client copy drives offline practice).

const DUEL_CONFIG = {
    tickRate: 10,
    maxHp: 100,
    roundPrepSeconds: 3,
    hidingSeconds: 6,
    aimingSeconds: 15,
    resolveMinSeconds: 0.4,      // slower rifles wait longer (cycleSeconds)
    hitPauseSeconds: 1.3,        // a hit ends the turn; this long to see it
    chunkSettleMaxSeconds: 3,
    chainExplosionDelay: 0.15,
    disconnectGraceSeconds: 15,
    waitForOpponentSeconds: 30,
    maxRounds: 30,
    blindHiding: true,
    laneHalfWidth: 5,
    sideZ: 14.5,                 // |z| where a player starts hiding
    moveNearZ: 11.2,             // the defender may walk anywhere between these two |z|
    moveFarZ: 17.5,
    firingZ: 10.4,
    hitValidationRadius: 2.2,
    botReportTimeoutSeconds: 2,
    suddenDeathRound: 9,
    suddenDeathMultiplier: 1.5,
    fragDamage: 45,
    fragRadius: 2.6,
    fragFuseSeconds: 1.4,
    smokeSeconds: 6,
    medkitHeal: 30,
    fragsPerMatch: 1,
    smokesPerMatch: 1,
    medkitsPerMatch: 1,
    barrelCoverHits: 3,          // hits a barrel deals to cover right next to it, down to 1 at the edge
    holeGrowth: 0.35,            // every further hit on a wall tears a bigger hole
    barrelDamage: 60,            // at a player's position, falling to 5 at the edge
    barrelHurtRadius: 4.2,       // wider than the radius that breaks walls
    pierceFloor: 0.4,            // a bullet never keeps less than this share of its damage
    maxPierced: 8,
};

interface PropKind {
    hits: number;       // bullets it takes; never more than 3
    width: number;
    height: number;
    depth: number;
}

const PROP_KINDS: { [kind: string]: PropKind } = {
    crate: { hits: 2, width: 1, height: 1, depth: 1 },
    sandbags: { hits: 3, width: 1.8, height: 1, depth: 0.7 },
    barrier: { hits: 3, width: 1.8, height: 1, depth: 0.6 },
    airunit: { hits: 2, width: 1.4, height: 1.2, depth: 1 },
    plate: { hits: 3, width: 1.3, height: 1.35, depth: 0.3 },
    bunker: { hits: 3, width: 1.6, height: 1.25, depth: 0.7 },
    hay: { hits: 2, width: 1.5, height: 1.1, depth: 1.1 },
    logs: { hits: 3, width: 1.9, height: 1.05, depth: 0.8 },
    tires: { hits: 2, width: 1.2, height: 1.15, depth: 1.1 },
    stone: { hits: 3, width: 1.5, height: 1.2, depth: 0.7 },
    cart: { hits: 3, width: 1.7, height: 1.3, depth: 0.9 },
    booth: { hits: 2, width: 1.5, height: 1.35, depth: 0.9 },
    pod: { hits: 3, width: 1.5, height: 1.3, depth: 1 },
};

/** Every wall falls to its third bullet. */
const WALL_HITS = 3;

interface WeaponStats {
    id: string;
    displayName: string;
    damage: number;
    headshotMultiplier: number;
    holeRadius: number;
    shots: number;          // bullets per turn
    pierceKeep: number;     // share of the damage left after each wall or prop the bullet passes through
    cycleSeconds: number;   // time between shots
    price: number;          // 0 = comes with the level that opens it
    openLevel: number;      // player level from which it can be had
    upgradeBaseCost: number;
    breach: number;         // how many hits one bullet counts for against cover
}

const WEAPONS: { [id: string]: WeaponStats } = {
    rifle_scout: { id: 'rifle_scout', displayName: 'Scout', damage: 40, headshotMultiplier: 2, holeRadius: 0.25, shots: 3, pierceKeep: 0.75, cycleSeconds: 0.6, price: 0, openLevel: 1, upgradeBaseCost: 150, breach: 1 },
    rifle_ranger: { id: 'rifle_ranger', displayName: 'Ranger', damage: 34, headshotMultiplier: 2, holeRadius: 0.22, shots: 4, pierceKeep: 0.7, cycleSeconds: 0.5, price: 0, openLevel: 2, upgradeBaseCost: 160, breach: 1 },
    rifle_viper: { id: 'rifle_viper', displayName: 'Viper', damage: 28, headshotMultiplier: 1.8, holeRadius: 0.18, shots: 5, pierceKeep: 0.65, cycleSeconds: 0.4, price: 700, openLevel: 4, upgradeBaseCost: 180, breach: 1 },
    rifle_breaker: { id: 'rifle_breaker', displayName: 'Breaker', damage: 55, headshotMultiplier: 1.6, holeRadius: 0.42, shots: 2, pierceKeep: 0.9, cycleSeconds: 1.1, price: 1200, openLevel: 6, upgradeBaseCost: 250, breach: 2 },
    rifle_ghost: { id: 'rifle_ghost', displayName: 'Ghost', damage: 33, headshotMultiplier: 2.2, holeRadius: 0.17, shots: 4, pierceKeep: 0.75, cycleSeconds: 0.55, price: 1500, openLevel: 8, upgradeBaseCost: 270, breach: 1 },
    rifle_hawk: { id: 'rifle_hawk', displayName: 'Hawk', damage: 36, headshotMultiplier: 2.6, holeRadius: 0.16, shots: 3, pierceKeep: 0.65, cycleSeconds: 0.8, price: 1800, openLevel: 10, upgradeBaseCost: 300, breach: 1 },
    rifle_falcon: { id: 'rifle_falcon', displayName: 'Falcon', damage: 31, headshotMultiplier: 2, holeRadius: 0.2, shots: 5, pierceKeep: 0.7, cycleSeconds: 0.42, price: 2200, openLevel: 12, upgradeBaseCost: 320, breach: 1 },
    rifle_longbow: { id: 'rifle_longbow', displayName: 'Longbow', damage: 48, headshotMultiplier: 2, holeRadius: 0.28, shots: 2, pierceKeep: 0.75, cycleSeconds: 0.9, price: 2600, openLevel: 14, upgradeBaseCost: 350, breach: 1 },
    rifle_titan: { id: 'rifle_titan', displayName: 'Titan', damage: 62, headshotMultiplier: 1.5, holeRadius: 0.5, shots: 2, pierceKeep: 0.85, cycleSeconds: 1.3, price: 3200, openLevel: 17, upgradeBaseCost: 400, breach: 2 },
    rifle_arc: { id: 'rifle_arc', displayName: 'Arc', damage: 45, headshotMultiplier: 1.5, holeRadius: 0.12, shots: 2, pierceKeep: 1, cycleSeconds: 1.2, price: 4000, openLevel: 20, upgradeBaseCost: 450, breach: 1 },
    rifle_glacier: { id: 'rifle_glacier', displayName: 'Glacier', damage: 40, headshotMultiplier: 2.3, holeRadius: 0.24, shots: 3, pierceKeep: 0.85, cycleSeconds: 0.7, price: 5200, openLevel: 24, upgradeBaseCost: 500, breach: 1 },
    rifle_dragon: { id: 'rifle_dragon', displayName: 'Dragon', damage: 36, headshotMultiplier: 2, holeRadius: 0.3, shots: 5, pierceKeep: 0.8, cycleSeconds: 0.5, price: 6500, openLevel: 28, upgradeBaseCost: 550, breach: 1 },
};

const DEFAULT_WEAPON_ID = 'rifle_scout';
const MAX_UPGRADE_LEVEL = 5;

// ------------------------------------------------------------------------- heroes and rifle skins (cosmetic only)

interface Price {
    coins: number;
    gems: number;
}

interface HeroTier {
    hero: Price;
    skin: Price;
    heroes: string[];
}

const HERO_TIERS: { [tier: string]: HeroTier } = {
    starter: { hero: { coins: 0, gems: 0 }, skin: { coins: 200, gems: 0 }, heroes: ['rook', 'reef'] },
    common: { hero: { coins: 800, gems: 0 }, skin: { coins: 300, gems: 0 }, heroes: ['ace', 'axel', 'rivet', 'nova', 'fern'] },
    rare: { hero: { coins: 1800, gems: 0 }, skin: { coins: 600, gems: 0 }, heroes: ['cove', 'flint', 'volt', 'blaze', 'lotus', 'mint'] },
    epic: { hero: { coins: 0, gems: 60 }, skin: { coins: 0, gems: 25 }, heroes: ['frost', 'onyx', 'echo', 'kestrel', 'sol'] },
    legendary: { hero: { coins: 0, gems: 150 }, skin: { coins: 0, gems: 50 }, heroes: ['bishop', 'marshal'] },
};

/** Clothes. Every style can be bought for every hero; owned as 'hero:style'. */
const OUTFITS: { [id: string]: Price } = {
    arctic: { coins: 400, gems: 0 },
    recon: { coins: 400, gems: 0 },
    desert: { coins: 400, gems: 0 },
    woodland: { coins: 500, gems: 0 },
    airborne: { coins: 500, gems: 0 },
    field: { coins: 700, gems: 0 },
    urban: { coins: 700, gems: 0 },
    tiger: { coins: 800, gems: 0 },
    naval: { coins: 800, gems: 0 },
    night: { coins: 900, gems: 0 },
    racer: { coins: 900, gems: 0 },
    breacher: { coins: 1200, gems: 0 },
    ghillie: { coins: 0, gems: 30 },
    royal: { coins: 0, gems: 40 },
    cyber: { coins: 0, gems: 60 },
};
const DEFAULT_OUTFIT_ID = 'original';

/** Equipment over the outfit, owned for all heroes. The first part of the id is the slot. */
const GEAR: { [id: string]: Price } = {
    head_boonie: { coins: 200, gems: 0 },
    head_beanie: { coins: 200, gems: 0 },
    head_beret: { coins: 250, gems: 0 },
    head_cap: { coins: 300, gems: 0 },
    head_field: { coins: 400, gems: 0 },
    head_ballistic: { coins: 600, gems: 0 },
    head_ghillie: { coins: 700, gems: 0 },
    head_breacher: { coins: 800, gems: 0 },
    head_nvg: { coins: 1000, gems: 0 },
    head_race: { coins: 600, gems: 0 },
    head_crown: { coins: 0, gems: 25 },
    head_visor: { coins: 0, gems: 30 },
    vest_recon: { coins: 300, gems: 0 },
    vest_rig: { coins: 400, gems: 0 },
    vest_carrier: { coins: 600, gems: 0 },
    vest_ghillie: { coins: 700, gems: 0 },
    vest_heavy: { coins: 1000, gems: 0 },
    pack_hydration: { coins: 250, gems: 0 },
    pack_assault: { coins: 350, gems: 0 },
    pack_drag: { coins: 450, gems: 0 },
    pack_radio: { coins: 500, gems: 0 },
    pack_ruck: { coins: 600, gems: 0 },
    pack_cape: { coins: 0, gems: 25 },
    pack_cyber: { coins: 0, gems: 30 },
    boots_combat: { coins: 200, gems: 0 },
    boots_desert: { coins: 250, gems: 0 },
    boots_jungle: { coins: 250, gems: 0 },
    boots_winter: { coins: 350, gems: 0 },
    boots_mountain: { coins: 400, gems: 0 },
    boots_tactical: { coins: 400, gems: 0 },
    boots_armoured: { coins: 700, gems: 0 },
    boots_racer: { coins: 500, gems: 0 },
    boots_royal: { coins: 0, gems: 20 },
    boots_cyber: { coins: 0, gems: 25 },
};
const GEAR_SLOTS = ['head', 'vest', 'pack', 'boots'];
/** In place of an id: nothing in this slot. Empty = what belongs to the outfit. */
const NO_GEAR = 'none';

/** Cleans 'head,vest,pack,boots': anything unknown or in the wrong slot reads as empty. */
function splitGear(worn: string | undefined): string[] {
    const parts = String(worn || '').split(',');
    return GEAR_SLOTS.map((slot, i) => {
        const id = parts[i] || '';
        const ok = id === NO_GEAR ? slot !== 'boots' : Object.prototype.hasOwnProperty.call(GEAR, id) && id.indexOf(slot + '_') === 0;
        return ok ? id : '';
    });
}

function joinGear(parts: string[]): string {
    const s = parts.join(',');
    return s === ',,,' ? '' : s;
}

/** Profile picture frames open with bestTrophies, titles with lifetime stats. Banner colours are free. */
const FRAMES: { [id: string]: number } = { steel: 0, silver: 200, gold: 500, platinum: 900, diamond: 1400, legend: 2000 };
const DEFAULT_FRAME_ID = 'steel';

type TitleMetric = 'matches' | 'wins' | 'headshots' | 'coverBroken' | 'bestStreak';

const TITLES: { [id: string]: { metric: TitleMetric, need: number } } = {
    rookie: { metric: 'matches', need: 0 },
    duelist: { metric: 'matches', need: 10 },
    winner: { metric: 'wins', need: 10 },
    headhunter: { metric: 'headshots', need: 25 },
    demolisher: { metric: 'coverBroken', need: 40 },
    unstoppable: { metric: 'bestStreak', need: 5 },
    veteran: { metric: 'matches', need: 100 },
};
const BANNERS = ['sky', 'ember', 'forest', 'violet', 'sand', 'night'];

const DEFAULT_HERO_ID = 'rook';
/** Means "the equipped hero's own skin"; always allowed. */
const DEFAULT_SKIN_ID = 'default';

function heroTierOf(id: string | undefined): HeroTier | null {
    if (!id) return null;
    const tiers = Object.keys(HERO_TIERS);
    for (let i = 0; i < tiers.length; i++) if (HERO_TIERS[tiers[i]].heroes.indexOf(id) >= 0) return HERO_TIERS[tiers[i]];
    return null;
}

/** Old ids ('operator', 'rival') and anything unknown read as the default hero. */
function heroIdOrDefault(id: string | undefined): string {
    return id && heroTierOf(id) ? id : DEFAULT_HERO_ID;
}

function randomHeroId(): string {
    let all: string[] = [];
    const tiers = Object.keys(HERO_TIERS);
    for (let i = 0; i < tiers.length; i++) all = all.concat(HERO_TIERS[tiers[i]].heroes);
    return all[Math.floor(Math.random() * all.length)];
}

// ------------------------------------------------------------------------- rewards

const REWARDS = {
    pvpWin: { coins: 100, trophies: 30 },
    pvpLoss: { coins: 20, trophies: -20 },
    botWin: { coins: 60, trophies: 15 },
    botLoss: { coins: 15, trophies: -10 },
    starterCoins: 500,
    starterGems: 10,
    coinsPerHeadshot: 5,
    firstWinCoins: 100,        // extra for the first win of a UTC day
    winXp: 100,
    lossXp: 50,                // a lost duel still moves the player forward
    headshotXp: 10,
    winStreakBonus: 0.1,       // of the base coins, per consecutive win after the first
    winStreakBonusMax: 0.5,
};

/** Trophies a loss costs: nothing until the first maps are open, half before the first league, then the full amount. */
function lossTrophies(full: number, trophies: number): number {
    return trophies < 100 ? 0 : trophies < 200 ? Math.ceil(full / 2) : full;
}

// Player level. XP only ever grows, so a level is never lost.

/** XP from this level to the next: quick at first, the same from level 11 on. */
function xpToNext(level: number): number {
    return Math.min(600, 50 + 50 * level);
}

function levelOf(xp: number): number {
    let level = 1;
    while (xp >= xpToNext(level)) { xp -= xpToNext(level); level++; }
    return level;
}

/** Paid on reaching a level. Every fifth one also pays gems. */
function levelReward(level: number): Price {
    return { coins: Math.min(300, 40 + 20 * level), gems: level % 5 === 0 ? 10 : 0 };
}

/**
 * Supply crate. Duels fill it with stars, five open it. It is earned only, never sold, and the shares are shown in the
 * game. Every crate holds coins; the fifth one in a row without gear holds gear for certain.
 */
const CRATE = {
    stars: 5, winStars: 2, lossStars: 1, maxStars: 15,
    coinsMin: 80, coinsMax: 160,
    gemChance: 0.3, gemsMin: 3, gemsMax: 6,
    gearChance: 0.2, gearSureAfter: 4,
    noGearLeftCoins: 200,      // instead of gear when the player owns all of it
};

/** `gems` is paid once, the first time bestTrophies reaches the league. */
const LEAGUES: { id: string, trophies: number, gems: number }[] = [
    { id: 'bronze', trophies: 0, gems: 0 },
    { id: 'silver', trophies: 200, gems: 10 },
    { id: 'gold', trophies: 500, gems: 15 },
    { id: 'platinum', trophies: 900, gems: 20 },
    { id: 'diamond', trophies: 1400, gems: 30 },
    { id: 'legend', trophies: 2000, gems: 50 },
];

/** 7-day cycle; index = dailyStreak - 1. */
const DAILY_REWARDS: Price[] = [
    { coins: 100, gems: 0 },
    { coins: 150, gems: 0 },
    { coins: 0, gems: 10 },
    { coins: 250, gems: 0 },
    { coins: 300, gems: 0 },
    { coins: 0, gems: 15 },
    { coins: 500, gems: 25 },
];

type MissionMetric = 'matches' | 'wins' | 'headshots' | 'coverBroken' | 'damage' | 'hits';

interface MissionDef {
    id: string;
    metric: MissionMetric;
    target: number;
    coins: number;
    gems: number;
}

const MISSION_POOL: MissionDef[] = [
    { id: 'play_3', metric: 'matches', target: 3, coins: 120, gems: 0 },
    { id: 'win_2', metric: 'wins', target: 2, coins: 200, gems: 0 },
    { id: 'headshots_3', metric: 'headshots', target: 3, coins: 0, gems: 5 },
    { id: 'break_5', metric: 'coverBroken', target: 5, coins: 150, gems: 0 },
    { id: 'damage_300', metric: 'damage', target: 300, coins: 180, gems: 0 },
    { id: 'hits_6', metric: 'hits', target: 6, coins: 0, gems: 5 },
];

/** Days since the epoch, UTC. */
function utcDayNumber(): number {
    return Math.floor(Date.now() / 86400000);
}

function missionsOfDay(day: number): MissionDef[] {
    const n = MISSION_POOL.length;
    return [MISSION_POOL[day % n], MISSION_POOL[(day + 2) % n], MISSION_POOL[(day + 4) % n]];
}

function findWeapon(id: string | undefined): WeaponStats | null {
    return id && Object.prototype.hasOwnProperty.call(WEAPONS, id) ? WEAPONS[id] : null;
}

function weaponOf(id: string | undefined): WeaponStats {
    return findWeapon(id) || WEAPONS[DEFAULT_WEAPON_ID];
}

/** Upgrade levels add 8% damage and 5% hole radius each (same formula as the client). */
function weaponDamage(w: WeaponStats, level: number): number {
    return Math.round(w.damage * (1 + 0.08 * level));
}

/** Damage of a hit after passing through some cover (same formula as the client). */
function weaponHitDamage(w: WeaponStats, level: number, head: boolean, layers: number): number {
    const keep = Math.max(DUEL_CONFIG.pierceFloor, Math.pow(w.pierceKeep, layers));
    return Math.round(weaponDamage(w, level) * (head ? w.headshotMultiplier : 1) * keep);
}

function weaponHoleRadius(w: WeaponStats, level: number): number {
    return w.holeRadius * (1 + 0.05 * level);
}
