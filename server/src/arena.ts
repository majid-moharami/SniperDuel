// Arena layouts. Mirrors client ArenaLayouts.cs. The server sends walls and props in the full STATE_SYNC,
// so online clients always build exactly this geometry.
// Values are for side 0; side 1 mirrors (x, z) -> (-x, -z) with yaw 180.

interface ArenaLayout {
    walls: { name: string, x: number, z: number, w: number, h: number }[];
    props: { kind: string, x: number, z: number }[];
    barrels: { x: number, z: number }[];
}

const ARENAS: { [arenaId: string]: ArenaLayout } = {
    rooftop: {
        walls: [{ name: 'tall_l', x: -2.8, z: -13, w: 2.4, h: 2.3 }, { name: 'mid_c', x: 0, z: -11.2, w: 1.6, h: 1.7 }],
        props: [{ kind: 'sandbags', x: 2.3, z: -13.2 }, { kind: 'crate', x: 4.3, z: -13 }],
        barrels: [{ x: 1.1, z: -12.4 }, { x: -4.6, z: -12.6 }],
    },
    sunset: {
        walls: [{ name: 'tall_r', x: 2.9, z: -12.9, w: 2.2, h: 2.3 }, { name: 'low_l', x: -2.6, z: -13.2, w: 2.8, h: 1.4 }],
        props: [{ kind: 'airunit', x: 0.2, z: -12.8 }, { kind: 'crate', x: -4.6, z: -12.4 }],
        barrels: [{ x: 1.4, z: -11.8 }, { x: 4.6, z: -12.4 }],
    },
    dusk: {
        walls: [{ name: 'mid_l', x: -1.7, z: -12.6, w: 1.8, h: 2.0 }, { name: 'mid_r', x: 1.9, z: -13, w: 1.8, h: 1.6 }],
        props: [{ kind: 'barrier', x: 4.1, z: -12.8 }, { kind: 'sandbags', x: -4, z: -13 }],
        barrels: [{ x: 0.1, z: -12 }, { x: -2.9, z: -11.9 }],
    },
};

function randomArenaId(): string {
    const ids = Object.keys(ARENAS);
    return ids[Math.floor(Math.random() * ids.length)];
}

function arenaWalls(arenaId: string): WallSpec[] {
    const out: WallSpec[] = [];
    const src = ARENAS[arenaId].walls;
    for (let i = 0; i < src.length; i++) {
        for (let side = 0; side < 2; side++) {
            out.push({
                wallId: 'w' + side + '_' + src[i].name, side: side, x: mirror(src[i].x, side), z: mirror(src[i].z, side), yaw: side * 180,
                width: src[i].w, height: src[i].h, thickness: 0.3, cellCm: 10,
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
            const hp = PROP_KINDS[src[i].kind].hp;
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
