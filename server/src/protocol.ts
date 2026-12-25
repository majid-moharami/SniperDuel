// Wire contract shared with the Unity client (client/Assets/_Project/Scripts/Core/Protocol/OpCodes.cs).
// Payloads are camelCase JSON.

const OpCode = {
    STATE_SYNC: 1,
    PLAYER_MOVE: 2,
    AIM_UPDATE: 3,
    SHOT_FIRED: 4,
    SHOT_RESULT: 5,
    WALL_IMPACT: 6,
    BARREL_EXPLODE: 7,
    CHUNK_TRANSFORM: 8,
    CHUNK_SETTLED: 9,
    TURN_TIMEOUT: 10,
    MATCH_OVER: 11,
    BOT_SHOT: 12,
    BOT_SHOT_REPORT: 13,
    USE_GADGET: 14,
    GADGET_EVENT: 15,
    PROP_STATE: 16,
};

const Phase = {
    WAITING_FOR_PLAYERS: 'WAITING_FOR_PLAYERS',
    ROUND_PREP: 'ROUND_PREP',
    HIDING_PHASE: 'HIDING_PHASE',
    AIMING_SHOOTING_PHASE: 'AIMING_SHOOTING_PHASE',
    RESOLVE_SHOT: 'RESOLVE_SHOT',
    MATCH_END: 'MATCH_END',
};

const HitType = {
    BODY: 'BODY',
    HEAD: 'HEAD',
    BARREL: 'BARREL',
    // Only inside ShotFiredMsg.pierced: these never stop a bullet.
    WALL: 'WALL',
    PROP: 'PROP',
    COVER: 'COVER',
    MISS: 'MISS',
};

const Gadget = {
    FRAG: 'FRAG',
    SMOKE: 'SMOKE',
    MEDKIT: 'MEDKIT',
};

const GadgetStage = {
    USED: 'USED',
    DETONATED: 'DETONATED',
    DENIED: 'DENIED',
};

const Stance = {
    STAND: 'STAND',
    CROUCH: 'CROUCH',
    PRONE: 'PRONE',
};

interface PlayerStateMsg {
    userId: string;
    displayName: string;
    side: number;
    hp: number;
    maxHp: number;
    x: number;
    z: number;
    stance: string;
    weaponId: string;
    characterId: string;
    skinId: string;     // rifle paint
    outfitId: string;
    gear: string;                                     // 'head,vest,pack,boots', see splitGear
    frameId: string;    // profile picture frame
    isBot: boolean;
    connected: boolean;
    trophies: number;
    frags: number;      // gadget charges left
    smokes: number;
    medkits: number;
}

interface PropState {
    propId: string;
    kind: string;
    side: number;
    x: number;
    z: number;
    yaw: number;
    hp: number;
    maxHp: number;
    broken: boolean;
}

interface PropStateMsg {
    propId: string;
    hp: number;
    broken: boolean;
}

interface GadgetEventMsg {
    userId: string;
    gadget: string;
    stage: string;
    x: number;
    z: number;
    seconds: number;    // fuse or smoke time
    playerDamages: PlayerDamage[];
    hp: number;         // the user's HP
    reason?: string;    // DENIED only
}

interface BarrelState {
    barrelId: string;
    x: number;
    y: number;
    z: number;
    blastRadius: number;
    exploded: boolean;
}

interface WallSpec {
    wallId: string;
    side: number;
    x: number;
    z: number;
    yaw: number;
    width: number;
    height: number;
    thickness: number;
    cellCm: number;
    hp: number;         // hits left; 0 = gone
    maxHp: number;
}

interface WallImpactMsg {
    wallId: string;
    localX: number;
    localY: number;
    radius: number;
    seed: number;
    impactIndex: number;
    shatter: boolean;   // the last hit: the whole wall comes down
}

interface ChunkTransformMsg {
    chunkId: string;
    wallId: string;
    pos: number[];
    rot: number[];
}

/** Something a bullet went through on its way, in order. */
interface PierceMsg {
    kind: string;           // WALL, PROP or COVER
    id?: string;
    localHit?: number[];    // [x,y] wall-local metres (WALL only)
    worldHit?: number[];
}

interface ShotFiredMsg {
    hitType?: string;       // where it ended: BODY, HEAD, BARREL or MISS
    targetId?: string;
    barrelId?: string;
    pierced?: PierceMsg[];
    worldHit?: number[];
    origin?: number[];
    dir?: number[];
}

interface ShotResultMsg {
    shooterId: string;
    valid: boolean;
    hitType?: string;
    targetId?: string;
    damageDealt?: number;
    remainingHp?: number;
    isHeadshot?: boolean;
    turnOver?: boolean;     // the hit ended the turn
    pierced?: PierceMsg[];
    shotsLeft: number;
    origin?: number[];
    worldHit?: number[];
    reason?: string;
}

interface PlayerDamage {
    userId: string;
    damage: number;
    remainingHp: number;
}

interface BarrelExplodeMsg {
    barrelId: string;
    blastRadius: number;
    seed: number;
    pos: number[];
    affectedWalls: WallImpactMsg[];
    playerDamages: PlayerDamage[];
}

interface MatchStats {
    shots: number;
    hits: number;
    headshots: number;
    damage: number;
    coverBroken: number;
}

interface Reward {
    coins: number;
    gems: number;
    trophies: number;
    streak: number;
    firstWin: number;             // extra coins for the first win of the day, on top of coins
    xp: number;
    level: number;                // after the duel
    levelsUp: number;
    levelCoins: number;           // on top of coins and gems
    levelGems: number;
    stars: number;                // towards the supply crate
    stats: MatchStats;
}
