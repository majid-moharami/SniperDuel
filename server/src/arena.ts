// Arena layouts. Mirrors client ArenaLayouts.cs. The server sends walls in the full STATE_SYNC,
// so online clients always build exactly this geometry.

const DEFAULT_ARENA_ID = 'yard';

function arenaWalls(_arenaId: string): WallSpec[] {
    const walls: WallSpec[] = [];
    addMirrored(walls, 'tall_l', -2.8, -13, 2.4, 2.3);
    addMirrored(walls, 'low_r', 2.4, -13.2, 3.0, 1.2);
    addMirrored(walls, 'mid_c', 0.0, -11.2, 1.6, 1.7);
    return walls;
}

function arenaBarrels(_arenaId: string): BarrelState[] {
    return [
        { barrelId: 'b0_0', x: 0.9, y: 0.55, z: -12.4, blastRadius: 2.6, exploded: false },
        { barrelId: 'b0_1', x: -4.6, y: 0.55, z: -12.6, blastRadius: 2.6, exploded: false },
        { barrelId: 'b1_0', x: -0.9, y: 0.55, z: 12.4, blastRadius: 2.6, exploded: false },
        { barrelId: 'b1_1', x: 4.6, y: 0.55, z: 12.6, blastRadius: 2.6, exploded: false },
    ];
}

function addMirrored(walls: WallSpec[], name: string, x: number, z: number, width: number, height: number) {
    walls.push({ wallId: 'w0_' + name, side: 0, x: x, z: z, yaw: 0, width: width, height: height, thickness: 0.3, cellCm: 10 });
    walls.push({ wallId: 'w1_' + name, side: 1, x: -x, z: -z, yaw: 180, width: width, height: height, thickness: 0.3, cellCm: 10 });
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
