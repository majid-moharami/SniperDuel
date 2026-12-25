// Arena layouts. Mirrors client ArenaLayouts.cs. The server sends walls and props in the full STATE_SYNC,
// so online clients always build exactly this geometry.
// Values are for side 0; side 1 mirrors (x, z) -> (-x, -z) with yaw 180.

interface ArenaLayout {
    trophies: number;    // bestTrophies that opens it for good
    walls: { name: string, x: number, z: number, w: number, h: number }[];
    props: { kind: string, x: number, z: number }[];
    barrels: { x: number, z: number }[];
}

const ARENAS: { [arenaId: string]: ArenaLayout } = {
    rooftop: {
        trophies: 0,
        walls: [{ name: 'tall_l', x: -2.8, z: -13, w: 2.4, h: 2.3 }, { name: 'mid_c', x: 0, z: -11.2, w: 1.6, h: 1.7 }, { name: 'low_r', x: 3.5, z: -15.4, w: 2, h: 1.4 }],
        props: [{ kind: 'sandbags', x: 2.3, z: -13.2 }, { kind: 'crate', x: 4.3, z: -13 }, { kind: 'plate', x: -0.4, z: -15.2 }, { kind: 'airunit', x: -3.6, z: -16 }],
        barrels: [{ x: 1.1, z: -12.4 }, { x: -4.6, z: -12.6 }],
    },
    harbor: {
        trophies: 15,
        walls: [{ name: 'tall_r', x: 2.9, z: -12.9, w: 2.2, h: 2.3 }, { name: 'low_l', x: -2.6, z: -13.2, w: 2.8, h: 1.4 }, { name: 'mid_b', x: -3.2, z: -16, w: 2, h: 1.7 }],
        props: [{ kind: 'crate', x: 0.2, z: -12.8 }, { kind: 'crate', x: -4.6, z: -12.4 }, { kind: 'bunker', x: 0.7, z: -15.3 }, { kind: 'barrier', x: 3.7, z: -15.7 }],
        barrels: [{ x: 1.4, z: -12.2 }, { x: 4.6, z: -12.4 }],
    },
    farm: {
        trophies: 45,
        walls: [{ name: 'tall_l', x: -3.2, z: -12.6, w: 2.2, h: 2.2 }, { name: 'mid_r', x: 2.6, z: -13.4, w: 2.2, h: 1.6 }, { name: 'low_c', x: -0.6, z: -15.8, w: 2.2, h: 1.4 }],
        props: [{ kind: 'hay', x: -0.4, z: -12.8 }, { kind: 'hay', x: 4.2, z: -12.1 }, { kind: 'logs', x: 2.6, z: -16.2 }, { kind: 'cart', x: -3.8, z: -15.3 }],
        barrels: [{ x: 1, z: -12.2 }, { x: 4.6, z: -14.6 }],
    },
    desert: {
        trophies: 80,
        walls: [{ name: 'mid_l', x: -3.4, z: -12.7, w: 2, h: 1.9 }, { name: 'mid_r', x: 1.2, z: -13.1, w: 2.4, h: 1.5 }, { name: 'mid_b', x: 0.7, z: -16.5, w: 2, h: 1.7 }],
        props: [{ kind: 'sandbags', x: -1.2, z: -14.8 }, { kind: 'sandbags', x: 3.9, z: -12.6 }, { kind: 'bunker', x: 3.4, z: -15.4 }, { kind: 'stone', x: -3.1, z: -16.5 }],
        barrels: [{ x: -1.4, z: -12.4 }, { x: -4.6, z: -14.8 }],
    },
    castle: {
        trophies: 120,
        walls: [{ name: 'tall_c', x: 0.4, z: -12.8, w: 2.2, h: 2.3 }, { name: 'mid_l', x: -3.4, z: -13.6, w: 2, h: 1.7 }, { name: 'mid_r', x: 3.4, z: -15.2, w: 2, h: 1.8 }],
        props: [{ kind: 'stone', x: 3.2, z: -12.5 }, { kind: 'stone', x: -1.2, z: -15.6 }, { kind: 'logs', x: -3.9, z: -16.4 }, { kind: 'plate', x: 1.1, z: -16.4 }],
        barrels: [{ x: -1.4, z: -12.2 }, { x: 4.7, z: -13.6 }],
    },
    snow: {
        trophies: 165,
        walls: [{ name: 'tall_c', x: 0, z: -13.2, w: 2.2, h: 2.3 }, { name: 'low_l', x: -3.5, z: -12.4, w: 2, h: 1.4 }, { name: 'mid_b', x: 1.7, z: -15.9, w: 2, h: 1.7 }],
        props: [{ kind: 'crate', x: 3.2, z: -12.6 }, { kind: 'crate', x: 4.4, z: -14.8 }, { kind: 'plate', x: -2.6, z: -15.3 }, { kind: 'logs', x: -3.9, z: -16.7 }],
        barrels: [{ x: 1.9, z: -12.9 }, { x: -4.7, z: -14 }],
    },
    train: {
        trophies: 215,
        walls: [{ name: 'mid_l', x: -2.8, z: -12.4, w: 2.4, h: 1.8 }, { name: 'tall_r', x: 3.2, z: -13.8, w: 2, h: 2.3 }, { name: 'low_c', x: 0.4, z: -16.2, w: 2.4, h: 1.4 }],
        props: [{ kind: 'cart', x: 0.3, z: -13 }, { kind: 'tires', x: 4.2, z: -12.1 }, { kind: 'barrier', x: -3.6, z: -15.3 }, { kind: 'crate', x: 3.5, z: -16.3 }],
        barrels: [{ x: -1.1, z: -12.7 }, { x: -4.6, z: -13.7 }],
    },
    jungle: {
        trophies: 270,
        walls: [{ name: 'mid_l', x: -2.2, z: -12.4, w: 1.8, h: 1.7 }, { name: 'tall_r', x: 3.4, z: -13.4, w: 2, h: 2.3 }, { name: 'mid_b', x: -2.6, z: -16, w: 2, h: 1.7 }],
        props: [{ kind: 'sandbags', x: 0.6, z: -12.9 }, { kind: 'crate', x: -4.3, z: -13.4 }, { kind: 'bunker', x: 0.2, z: -15.6 }, { kind: 'stone', x: 2.9, z: -16.3 }],
        barrels: [{ x: -0.8, z: -12.2 }, { x: 4.7, z: -12.5 }],
    },
    forge: {
        trophies: 330,
        walls: [{ name: 'tall_l', x: -2, z: -13.2, w: 2.2, h: 2.3 }, { name: 'mid_r', x: 2.4, z: -12.5, w: 2, h: 1.7 }, { name: 'mid_b', x: 0.8, z: -15.8, w: 2.2, h: 1.7 }],
        props: [{ kind: 'barrier', x: -4, z: -12.1 }, { kind: 'cart', x: 4.1, z: -14.6 }, { kind: 'bunker', x: -2.8, z: -16 }, { kind: 'tires', x: 3.6, z: -16.7 }],
        barrels: [{ x: 0.4, z: -12.3 }, { x: -4.6, z: -14.4 }],
    },
    neon: {
        trophies: 400,
        walls: [{ name: 'mid_l', x: -1.7, z: -12.6, w: 1.8, h: 2 }, { name: 'mid_r', x: 1.9, z: -13, w: 1.8, h: 1.6 }, { name: 'tall_b', x: 2.7, z: -16, w: 1.8, h: 2.2 }],
        props: [{ kind: 'airunit', x: 4.1, z: -12.8 }, { kind: 'barrier', x: -4, z: -13.6 }, { kind: 'plate', x: 0.2, z: -15.2 }, { kind: 'tires', x: -2, z: -16.7 }],
        barrels: [{ x: -3.1, z: -12.2 }, { x: -2.9, z: -14.6 }],
    },
    fair: {
        trophies: 480,
        walls: [{ name: 'mid_l', x: -3.2, z: -12.8, w: 2, h: 1.8 }, { name: 'tall_c', x: 0.2, z: -13.6, w: 2, h: 2.2 }, { name: 'low_r', x: 3.4, z: -12.7, w: 2.2, h: 1.4 }],
        props: [{ kind: 'booth', x: -1.6, z: -16 }, { kind: 'booth', x: 3.4, z: -15.6 }, { kind: 'crate', x: -4.2, z: -15.2 }, { kind: 'tires', x: 1, z: -16.7 }],
        barrels: [{ x: 1.7, z: -12.1 }, { x: -1.4, z: -12.2 }],
    },
    luna: {
        trophies: 580,
        walls: [{ name: 'mid_l', x: -2.6, z: -12.9, w: 2.2, h: 1.8 }, { name: 'tall_r', x: 2.6, z: -12.7, w: 2, h: 2.3 }, { name: 'mid_b', x: 0, z: -15.7, w: 2, h: 1.7 }],
        props: [{ kind: 'pod', x: 0, z: -12.9 }, { kind: 'pod', x: -3.9, z: -15.6 }, { kind: 'plate', x: 2.8, z: -15.6 }, { kind: 'airunit', x: 4.2, z: -14.4 }],
        barrels: [{ x: 1.2, z: -12.1 }, { x: -4.5, z: -12.5 }],
    },
};

/** A random arena among those open at this many trophies. */
function randomArenaId(bestTrophies: number): string {
    const ids = Object.keys(ARENAS).filter(function (id) { return ARENAS[id].trophies <= bestTrophies; });
    return ids[Math.floor(Math.random() * ids.length)];
}

function arenaWalls(arenaId: string): WallSpec[] {
    const out: WallSpec[] = [];
    const src = ARENAS[arenaId].walls;
    for (let i = 0; i < src.length; i++) {
        for (let side = 0; side < 2; side++) {
            out.push({
                wallId: 'w' + side + '_' + src[i].name, side: side, x: mirror(src[i].x, side), z: mirror(src[i].z, side), yaw: side * 180,
                width: src[i].w, height: src[i].h, thickness: 0.3, cellCm: 10, hp: WALL_HITS, maxHp: WALL_HITS,
            });
        }
    }
    return out;
}

function arenaBarrels(arenaId: string): BarrelState[] {
    const out: BarrelState[] = [];
    const src = ARENAS[arenaId].barrels;
    for (let side = 0; side < 2; side++) {
        for (let i = 0; i < src.length; i++)
            out.push({ barrelId: 'b' + side + '_' + i, x: mirror(src[i].x, side), y: 0.55, z: mirror(src[i].z, side), blastRadius: 2.6, exploded: false });
    }
    return out;
}

function arenaProps(arenaId: string): PropState[] {
    const out: PropState[] = [];
    const src = ARENAS[arenaId].props;
    for (let side = 0; side < 2; side++) {
        for (let i = 0; i < src.length; i++) {
            const hp = PROP_KINDS[src[i].kind].hits;
            out.push({
                propId: 'p' + side + '_' + i, kind: src[i].kind, side: side, x: mirror(src[i].x, side), z: mirror(src[i].z, side), yaw: side * 180,
                hp: hp, maxHp: hp, broken: false,
            });
        }
    }
    return out;
}

function mirror(v: number, side: number): number {
    return side === 0 ? v : 0 - v;   // 0 - v rather than -v, so 0 never becomes -0
}

const PLAYER_RADIUS = 0.32;

/** Moves a wanted position to the nearest free spot in the zone on that side. Same as MoveRules.Resolve. */
function resolveMove(side: number, x: number, z: number, walls: WallSpec[], props: PropState[], barrels: BarrelState[]): { x: number, z: number } {
    const s = side === 0 ? -1 : 1, lane = DUEL_CONFIG.laneHalfWidth, near = DUEL_CONFIG.moveNearZ, far = DUEL_CONFIG.moveFarZ;
    x = clamp(x, -lane, lane);
    z = s * clamp(z * s, near, far);
    const boxes: { x: number, z: number, hx: number, hz: number }[] = [];
    const add = function (cx: number, cz: number, hx: number, hz: number) { boxes.push({ x: cx, z: cz, hx: hx + PLAYER_RADIUS, hz: hz + PLAYER_RADIUS }); };
    for (let i = 0; i < walls.length; i++) if (walls[i].side === side && walls[i].hp > 0) add(walls[i].x, walls[i].z, walls[i].width * 0.5, walls[i].thickness * 0.5);
    for (let i = 0; i < props.length; i++) if (props[i].side === side && !props[i].broken) add(props[i].x, props[i].z, PROP_KINDS[props[i].kind].width * 0.5, PROP_KINDS[props[i].kind].depth * 0.5);
    for (let i = 0; i < barrels.length; i++) if (!barrels[i].exploded && barrels[i].z * s > 0) add(barrels[i].x, barrels[i].z, 0.3, 0.3);
    const free = function (px: number, pz: number) {
        for (let i = 0; i < boxes.length; i++) if (Math.abs(px - boxes[i].x) < boxes[i].hx - 0.001 && Math.abs(pz - boxes[i].z) < boxes[i].hz - 0.001) return false;
        return true;
    };
    const at = { x: x, z: z };
    if (free(x, z)) return at;
    // The nearest free spot is on an edge of some box, or where the edges of two boxes cross.
    let best = Infinity;
    const attempt = function (px: number, pz: number) {
        const d = (px - x) * (px - x) + (pz - z) * (pz - z);
        if (d >= best || Math.abs(px) > lane || pz * s < near || pz * s > far || !free(px, pz)) return;
        best = d;
        at.x = px;
        at.z = pz;
    };
    for (let a = 0; a < boxes.length; a++) {
        for (let e = -1; e <= 1; e += 2) {
            const edge = boxes[a].x + e * boxes[a].hx;
            attempt(edge, z);
            attempt(x, boxes[a].z + e * boxes[a].hz);
            for (let b = 0; b < boxes.length; b++) {
                attempt(edge, boxes[b].z - boxes[b].hz);
                attempt(edge, boxes[b].z + boxes[b].hz);
            }
        }
    }
    return at;
}

/** Closest point on a wall (wall-local metres from bottom-left) to a world point, and its distance. */
function closestPointOnWall(wall: WallSpec, px: number, py: number, pz: number): { localX: number, localY: number, distance: number } {
    const yaw = wall.yaw * Math.PI / 180;
    const rx = Math.cos(yaw), rz = -Math.sin(yaw);
    const fx = Math.sin(yaw), fz = Math.cos(yaw);
    const ox = px - wall.x, oz = pz - wall.z;
    const along = ox * rx + oz * rz;
    const depth = ox * fx + oz * fz;
    const localX = clamp(along + wall.width * 0.5, 0, wall.width);
    const localY = clamp(py, 0, wall.height);
    const cx = localX - wall.width * 0.5 - along;
    const cy = localY - py;
    const cd = Math.max(0, Math.abs(depth) - wall.thickness * 0.5);
    return { localX: localX, localY: localY, distance: Math.sqrt(cx * cx + cy * cy + cd * cd) };
}

function clamp(v: number, min: number, max: number): number {
    return v < min ? min : (v > max ? max : v);
}

function round2(v: number): number {
    return Math.round(v * 100) / 100;
}
