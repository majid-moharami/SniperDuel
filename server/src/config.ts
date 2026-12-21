// Gameplay tuning. Mirrors client DuelConfig.cs / WeaponCatalog.cs (the client copy drives offline practice).

const DUEL_CONFIG = {
    tickRate: 10,
    maxHp: 100,
    shotsPerTurn: 2,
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
const CHARACTERS = ['operator', 'rival'];

const REWARDS = {
    pvpWin: { coins: 100, trophies: 30 },
    pvpLoss: { coins: 20, trophies: -20 },
    botWin: { coins: 60, trophies: 15 },
    botLoss: { coins: 15, trophies: -10 },
    starterCoins: 500,
    starterGems: 10,
};

function weaponOf(id: string | undefined): WeaponStats {
    return (id && WEAPONS[id]) || WEAPONS[DEFAULT_WEAPON_ID];
}

/** Upgrade levels add 8% damage and 5% hole radius each (same formula as the client). */
function weaponDamage(w: WeaponStats, level: number): number {
    return Math.round(w.damage * (1 + 0.08 * level));
}

function weaponHoleRadius(w: WeaponStats, level: number): number {
    return w.holeRadius * (1 + 0.05 * level);
}
