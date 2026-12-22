// Gameplay tuning. Mirrors client DuelConfig.cs / WeaponCatalog.cs (the client copy drives offline practice).

const DUEL_CONFIG = {
    tickRate: 10,
    maxHp: 100,
    shotsPerTurn: 3,
    roundPrepSeconds: 3,
    hidingSeconds: 6,
    aimingSeconds: 12,
    resolveMinSeconds: 0.6,
    chunkSettleMaxSeconds: 3,
    chainExplosionDelay: 0.15,
    disconnectGraceSeconds: 15,
    waitForOpponentSeconds: 30,
    maxRounds: 30,
    blindHiding: true,
    laneHalfWidth: 5,
    sideZ: 16,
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
    barrelPropDamage: 110,
};

interface PropKind {
    hp: number;
    width: number;
    height: number;
    depth: number;
}

const PROP_KINDS: { [kind: string]: PropKind } = {
    crate: { hp: 60, width: 1.0, height: 1.0, depth: 1.0 },
    sandbags: { hp: 120, width: 1.8, height: 1.0, depth: 0.7 },
    barrier: { hp: 100, width: 1.8, height: 1.0, depth: 0.6 },
    airunit: { hp: 80, width: 1.4, height: 1.2, depth: 1.0 },
};

interface WeaponStats {
    id: string;
    displayName: string;
    damage: number;
    headshotMultiplier: number;
    holeRadius: number;
    price: number;
    upgradeBaseCost: number;
}

const WEAPONS: { [id: string]: WeaponStats } = {
    rifle_scout: { id: 'rifle_scout', displayName: 'Scout', damage: 30, headshotMultiplier: 2.0, holeRadius: 0.25, price: 0, upgradeBaseCost: 150 },
    rifle_breaker: { id: 'rifle_breaker', displayName: 'Breaker', damage: 38, headshotMultiplier: 1.6, holeRadius: 0.42, price: 1200, upgradeBaseCost: 250 },
    rifle_hawk: { id: 'rifle_hawk', displayName: 'Hawk', damage: 26, headshotMultiplier: 2.6, holeRadius: 0.18, price: 1800, upgradeBaseCost: 300 },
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
    winStreakBonus: 0.1,       // of the base coins, per consecutive win after the first
    winStreakBonusMax: 0.5,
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

function weaponHoleRadius(w: WeaponStats, level: number): number {
    return w.holeRadius * (1 + 0.05 * level);
}
