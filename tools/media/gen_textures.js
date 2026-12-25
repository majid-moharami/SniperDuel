'use strict';
// Procedural 512x512 tiling materials. Every function works on a height field plus colour that wraps in
// both directions; normals are derived from the height with wrap-around and use +Y up (Unity / OpenGL).
const path = require('path');
const { OUT, rng, writePng, clamp, lerp, smooth } = require('./lib/util');

const N = 512;
const dir = path.join(OUT, 'Textures');
const wrap = (i) => ((i % N) + N) % N;

/** Periodic gradient noise in [-1, 1]; `px`, `py` are whole cells per tile. */
function perlin(seed, px, py = px) {
  const r = rng(seed);
  const g = new Float32Array(px * py * 2);
  for (let i = 0; i < px * py; i++) {
    const a = r() * Math.PI * 2;
    g[i * 2] = Math.cos(a);
    g[i * 2 + 1] = Math.sin(a);
  }
  const fade = (t) => t * t * t * (t * (t * 6 - 15) + 10);
  return (x, y) => { // x, y in pixels, any range
    const u = (x / N) * px, v = (y / N) * py;
    const iu = Math.floor(u), iv = Math.floor(v), fu = u - iu, fv = v - iv;
    const x0 = ((iu % px) + px) % px, y0 = ((iv % py) + py) % py, x1 = (x0 + 1) % px, y1 = (y0 + 1) % py;
    const d = (gx, gy, dx, dy) => { const k = (gy * px + gx) * 2; return g[k] * dx + g[k + 1] * dy; };
    const a = fade(fu), b = fade(fv);
    return 1.5 * lerp(lerp(d(x0, y0, fu, fv), d(x1, y0, fu - 1, fv), a), lerp(d(x0, y1, fu, fv - 1), d(x1, y1, fu - 1, fv - 1), a), b);
  };
}

function fbm(seed, cells, octaves, gain = 0.5, cellsY = cells) {
  const layers = Array.from({ length: octaves }, (_, o) => perlin(seed + o * 101, cells << o, cellsY << o));
  let norm = 0;
  for (let o = 0; o < octaves; o++) norm += gain ** o;
  return (x, y) => { let s = 0; for (let o = 0; o < octaves; o++) s += layers[o](x, y) * gain ** o; return s / norm; };
}

/** Periodic cellular noise: nearest distance, second distance (in cells) and nearest cell id. */
function cellular(seed, cells, jitter = 0.9) {
  const r = rng(seed);
  const p = Float32Array.from({ length: cells * cells * 2 }, () => 0.5 + (r() - 0.5) * jitter);
  return (x, y) => {
    const u = (x / N) * cells, v = (y / N) * cells, iu = Math.floor(u), iv = Math.floor(v);
    let d1 = 9, d2 = 9, id = 0;
    for (let j = -1; j <= 1; j++) for (let i = -1; i <= 1; i++) {
      const cx = (((iu + i) % cells) + cells) % cells, cy = (((iv + j) % cells) + cells) % cells, k = cy * cells + cx;
      const d = Math.hypot(iu + i + p[k * 2] - u, iv + j + p[k * 2 + 1] - v);
      if (d < d1) { d2 = d1; d1 = d; id = k; } else if (d < d2) d2 = d;
    }
    return [d1, d2, id];
  };
}

const field = () => new Float32Array(N * N);

/** Max-blends a soft dot into a wrapping mask. */
function dot(mask, cx, cy, radius, value) {
  const R = Math.ceil(radius + 1);
  for (let y = Math.floor(cy) - R; y <= cy + R; y++) for (let x = Math.floor(cx) - R; x <= cx + R; x++) {
    const v = value * clamp(radius + 0.5 - Math.hypot(x - cx, y - cy));
    const i = wrap(y) * N + wrap(x);
    if (v > mask[i]) mask[i] = v;
  }
}

/** Wandering hairline crack with occasional branches. */
function crack(mask, r, x, y, angle, length, width) {
  let heading = angle;
  for (let s = 0; s < length; s++) {
    heading += (r() - 0.5) * 0.55 + (angle - heading) * 0.06;
    x += Math.cos(heading);
    y += Math.sin(heading);
    const fade = Math.min(1, s / 12, (length - s) / 40);
    dot(mask, x, y, width * (0.7 + 0.3 * fade), fade * (0.75 + 0.25 * r()));
    if (length > 80 && r() < 0.008) crack(mask, r, x, y, heading + (r() < 0.5 ? -1 : 1) * (0.5 + r() * 0.5), length * 0.35, width * 0.8);
  }
}

function save(name, shade, height, strength) {
  const colour = Buffer.alloc(N * N * 3);
  const normal = Buffer.alloc(N * N * 3);
  const h = (x, y) => height[wrap(y) * N + wrap(x)];
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const i = y * N + x;
    const c = shade(x, y, i);
    for (let k = 0; k < 3; k++) colour[i * 3 + k] = Math.round(clamp(c[k], 0, 255));
    const dx = (h(x + 1, y - 1) + 2 * h(x + 1, y) + h(x + 1, y + 1) - h(x - 1, y - 1) - 2 * h(x - 1, y) - h(x - 1, y + 1)) / 8;
    const down = (h(x - 1, y + 1) + 2 * h(x, y + 1) + h(x + 1, y + 1) - h(x - 1, y - 1) - 2 * h(x, y - 1) - h(x + 1, y - 1)) / 8;
    const nx = -dx * strength, ny = down * strength, l = Math.hypot(nx, ny, 1);
    normal[i * 3] = Math.round(127.5 + (127.5 * nx) / l);
    normal[i * 3 + 1] = Math.round(127.5 + (127.5 * ny) / l);
    normal[i * 3 + 2] = Math.round(127.5 + 127.5 / l);
  }
  writePng(path.join(dir, `${name}_C.png`), N, N, 3, colour);
  writePng(path.join(dir, `${name}_N.png`), N, N, 3, normal);
}

const mix = (a, b, t) => [lerp(a[0], b[0], t), lerp(a[1], b[1], t), lerp(a[2], b[2], t)];
const mul = (c, s) => [c[0] * s, c[1] * s, c[2] * s];

function brick() {
  const ACROSS = 4, ROWS = 8, bw = N / ACROSS, bh = N / ROWS, joint = 3.4, radius = 5;
  const r = rng(11);
  const palette = [[172, 82, 58], [184, 92, 64], [160, 72, 52], [178, 98, 72], [150, 70, 54], [190, 104, 76]];
  // Neighbouring courses get shuffled picks so no colour clumps show when the tile repeats.
  const bricks = [];
  for (let row = 0; row < ROWS; row++) {
    const order = [0, 1, 2, 3, 4, 5].sort(() => r() - 0.5);
    for (let c = 0; c < ACROSS; c++) bricks.push({ col: palette[order[c]], val: 0.95 + r() * 0.1, tx: (r() - 0.5) * 0.0016, ty: (r() - 0.5) * 0.004, lift: r() * 0.08 });
  }
  const wx = fbm(21, 16, 3), wy = fbm(22, 16, 3), grain = fbm(23, 64, 3, 0.7), mott = fbm(24, 8, 4), sand = fbm(26, 128, 2, 0.8);
  const pits = field(), pr = rng(25);
  for (let k = 0; k < 260; k++) dot(pits, pr() * N, pr() * N, 0.4 + pr() ** 5 * 3, 0.25 + pr() * 0.6);
  const H = field(), M = field(), G = field(), P = field(), I = new Uint8Array(N * N);
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const i = y * N + x;
    const X = x + 0.5 + wx(x, y) * 1.8, Y = y + 0.5 + wy(x, y) * 1.8;
    const row = ((Math.floor(Y / bh) % ROWS) + ROWS) % ROWS;
    const sx = X + (row % 2 ? bw / 2 : 0);
    const col = ((Math.floor(sx / bw) % ACROSS) + ACROSS) % ACROSS;
    const lx = sx - Math.floor(sx / bw) * bw - bw / 2, ly = Y - Math.floor(Y / bh) * bh - bh / 2;
    const qx = Math.abs(lx) - (bw / 2 - joint - radius), qy = Math.abs(ly) - (bh / 2 - joint - radius);
    const sd = Math.hypot(Math.max(qx, 0), Math.max(qy, 0)) + Math.min(Math.max(qx, qy), 0) - radius;
    const b = bricks[row * ACROSS + col];
    const m = smooth(1.2, -1.2, sd), bevel = smooth(1.5, -5, sd);
    const hole = pits[i] * m;
    I[i] = row * ACROSS + col;
    M[i] = m;
    P[i] = hole;
    G[i] = grain(x, y);
    H[i] = lerp(0.12 + sand(x, y) * 0.1, 0.35 + b.lift + lx * b.tx + ly * b.ty + bevel * 0.55 + G[i] * 0.09 + mott(x, y) * 0.08 - hole * 0.3, m);
  }
  save('brick', (x, y, i) => {
    const b = bricks[I[i]], v = mott(x, y);
    let c = mul(b.col, b.val * (1 + v * 0.16 + G[i] * 0.16 - P[i] * 0.3));
    c = mix(c, [205, 150, 122], smooth(0.25, 0.75, v) * 0.35);
    const mortar = mul([206, 194, 176], 0.97 + sand(x, y) * 0.12 + v * 0.06);
    const edge = 1 - 0.16 * M[i] * (1 - M[i]) * 4;
    return mul(mix(mortar, c, M[i]), edge);
  }, H, 5);
}

function concrete() {
  const r = rng(31);
  const broad = fbm(32, 3, 5), stain = fbm(33, 4, 5, 0.6), grain = fbm(34, 96, 2, 0.8), mid = fbm(35, 20, 3), streak = fbm(36, 24, 3, 0.5, 3);
  const pores = field(), cracks = field(), H = field();
  for (let k = 0; k < 420; k++) dot(pores, r() * N, r() * N, 0.5 + r() ** 4 * 2.6, 0.45 + r() * 0.55);
  crack(cracks, r, 70, 40, 0.95, 300, 0.45);
  crack(cracks, r, 330, 300, -0.5, 230, 0.4);
  crack(cracks, r, 420, 90, 2.2, 150, 0.35);
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const i = y * N + x;
    H[i] = broad(x, y) * 0.25 + mid(x, y) * 0.18 + grain(x, y) * 0.13 - pores[i] * 0.5 - cracks[i] * 0.55;
  }
  save('concrete', (x, y, i) => {
    let c = mul([186, 180, 169], 1 + broad(x, y) * 0.1 + mid(x, y) * 0.06 + grain(x, y) * 0.09);
    c = mix(c, [150, 141, 127], smooth(0.08, 0.6, stain(x, y)) * 0.5);
    c = mix(c, [204, 199, 189], smooth(0.1, 0.6, streak(x, y)) * 0.3);
    return mul(c, (1 - pores[i] * 0.3) * (1 - cracks[i] * 0.42));
  }, H, 3.2);
}

function plaster() {
  const wear = fbm(41, 4, 6, 0.55), tone = fbm(42, 3, 4), trowelA = fbm(43, 6, 4, 0.55, 14), trowelB = fbm(44, 14, 4, 0.55, 6), pick = fbm(45, 5, 2), grain = fbm(46, 110, 2, 0.8);
  const H = field(), W = field(), T = field();
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const i = y * N + x;
    T[i] = lerp(trowelA(x, y), trowelB(x, y), smooth(-0.25, 0.25, pick(x, y)));
    W[i] = smooth(0.27, 0.33, wear(x, y) + grain(x, y) * 0.03);
    H[i] = T[i] * 0.55 + tone(x, y) * 0.2 + grain(x, y) * lerp(0.05, 0.16, W[i]) - W[i] * 0.5;
  }
  save('plaster', (x, y, i) => {
    const g = grain(x, y), w0 = wear(x, y);
    let paint = mul([216, 194, 158], 1 + tone(x, y) * 0.06 + T[i] * 0.08 + g * 0.05);
    paint = mix(paint, [226, 209, 178], smooth(0.12, 0.27, w0) * 0.4); // sun-bleached halo around the worn areas
    const bare = mul([194, 178, 152], 1 + T[i] * 0.12 + g * 0.15);
    return mix(paint, bare, W[i]);
  }, H, 3);
}

function roof() {
  const big = cellular(51, 56, 0.95), small = cellular(52, 104, 0.95), broad = fbm(53, 3, 4), dirt = fbm(54, 5, 4), fine = fbm(55, 128, 1);
  const r = rng(56);
  const tint = Array.from({ length: 104 * 104 }, () => [r(), r()]);
  const H = field(), S = field(), V = field(), B = field();
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const i = y * N + x;
    const [a1, a2, ai] = big(x, y), [b1, b2, bi] = small(x, y);
    const present = tint[ai][0] > 0.35 ? 1 : 0; // only some cells hold a larger stone
    const da = present * smooth(0, 0.35, a2 - a1) * (1 - a1 * a1 * 0.7), db = smooth(0, 0.4, b2 - b1) * (1 - b1 * b1 * 0.7) * 0.62;
    const large = da > db;
    S[i] = Math.max(da, db);
    V[i] = large ? tint[ai][1] : tint[bi][1];
    B[i] = large ? tint[ai][0] : tint[bi][0];
    H[i] = S[i] * 0.85 + V[i] * 0.12 + broad(x, y) * 0.12 + fine(x, y) * 0.04;
  }
  save('roof', (x, y, i) => {
    const stone = mix(mix([168, 168, 166], [206, 205, 202], V[i]), [196, 184, 168], B[i] > 0.86 ? 0.6 : 0);
    let c = mix([126, 126, 127], stone, smooth(0.05, 0.6, S[i]));
    c = mul(c, 1 + broad(x, y) * 0.07 + fine(x, y) * 0.05);
    return mix(c, [150, 146, 140], smooth(0.1, 0.6, dirt(x, y)) * 0.3);
  }, H, 3.2);
}

/** Blown sand: long soft ripples that wander, with fine grain. */
function sand() {
  const bend = fbm(61, 3, 3), broad = fbm(62, 3, 4), fine = fbm(63, 128, 1), grain = fbm(64, 64, 2, 0.8), patch = fbm(65, 4, 3);
  const H = field(), R = field();
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const i = y * N + x;
    const wave = Math.sin(((y / N) * 16 + bend(x, y) * 1.6 + (x / N) * 2) * Math.PI * 2);
    const calm = smooth(-0.2, 0.45, patch(x, y));
    R[i] = (0.5 + 0.5 * wave) ** 1.6 * (1 - calm * 0.75);
    H[i] = R[i] * 0.55 + broad(x, y) * 0.35 + grain(x, y) * 0.08 + fine(x, y) * 0.05;
  }
  save('sand', (x, y, i) => mul(mix([212, 164, 108], [238, 200, 146], clamp(R[i] * 0.6 + 0.3 + broad(x, y) * 0.5)), 1 + grain(x, y) * 0.08 + fine(x, y) * 0.07), H, 3);
}

/** Cut sandstone blocks in uneven courses, with the layers of the rock showing. */
function sandstone() {
  const r = rng(71), strata = fbm(72, 3, 4, 0.55, 28), grain = fbm(73, 96, 2, 0.8), wear = fbm(74, 7, 4), wob = fbm(75, 12, 3);
  const rows = [0, 118, 214, 338, 430, N].slice(), cuts = rows.slice(0, -1).map(() => { const o = r() * 180; return [o, o + 150 + r() * 50, o + 330 + r() * 40]; });
  const tone = cuts.map(() => [r(), r(), r()]);
  const H = field(), M = field(), T = field();
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const i = y * N + x, Y = wrap(Math.round(y + wob(x, y) * 3));
    let row = 0;
    while (Y >= rows[row + 1]) row++;
    const c = cuts[row];
    let edge = 1e9, id = 2;
    for (let k = 0; k < 3; k++) {
      let d = x + wob(y, x) * 3 - c[k];
      d -= Math.round(d / N) * N;
      if (Math.abs(d) < Math.abs(edge)) edge = d, id = d >= 0 ? k : (k + 2) % 3;
    }
    const e = Math.min(Math.abs(edge), Y - rows[row], rows[row + 1] - Y);
    M[i] = smooth(2, 9 + wear(x, y) * 6, e);
    T[i] = tone[row][id];
    H[i] = M[i] * 0.7 + strata(x, y) * 0.22 * M[i] + grain(x, y) * 0.1 + wear(x, y) * 0.2 + T[i] * 0.08;
  }
  save('sandstone', (x, y, i) => {
    let c = mix([204, 138, 88], [226, 172, 116], T[i]);
    c = mix(c, [178, 104, 66], smooth(0.05, 0.5, strata(x, y)) * 0.55);
    return mul(mix([128, 82, 54], c, 0.25 + 0.75 * M[i]), 1 + grain(x, y) * 0.1 + wear(x, y) * 0.1);
  }, H, 4);
}

/** Packed snow with soft wind-shaped dents and a few sparkling grains. */
function snow() {
  const broad = fbm(81, 3, 5, 0.5), dents = fbm(82, 9, 3), fine = fbm(83, 110, 2, 0.7), crust = fbm(84, 5, 4, 0.55, 14);
  const r = rng(85), H = field(), G = field();
  for (let k = 0; k < 900; k++) dot(G, r() * N, r() * N, 0.4 + r() * 0.7, 0.5 + r() * 0.5);
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const i = y * N + x;
    H[i] = broad(x, y) * 0.7 + dents(x, y) * 0.3 + smooth(0, 0.4, crust(x, y)) * 0.18 + fine(x, y) * 0.05;
  }
  save('snow', (x, y, i) => {
    const c = mix([206, 222, 242], [247, 250, 255], clamp(0.55 + broad(x, y) * 0.7 + dents(x, y) * 0.35));
    return mix(mul(c, 1 + fine(x, y) * 0.03), [255, 255, 255], G[i] * 0.8);
  }, H, 3.4);
}

/** Grey-blue cinder blocks with frost in the joints. */
function cinder() {
  const ROWS = 4, bh = N / ROWS, bw = N / 2, r = rng(91), tone = Array.from({ length: 8 }, () => r());
  const grain = fbm(92, 90, 2, 0.8), mott = fbm(93, 6, 4), frost = fbm(94, 9, 4), P = field(), H = field(), M = field();
  for (let k = 0; k < 1500; k++) dot(P, r() * N, r() * N, 0.5 + r() ** 3 * 2.2, 0.3 + r() * 0.6);
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const i = y * N + x, row = Math.floor(y / bh), sx = wrap(x + (row % 2 ? bw / 2 : 0));
    const e = Math.min(sx % bw, bw - (sx % bw), y % bh, bh - (y % bh));
    M[i] = smooth(3, 7, e);
    H[i] = M[i] * 0.7 + mott(x, y) * 0.12 + grain(x, y) * 0.12 - P[i] * 0.35 * M[i];
  }
  save('cinder', (x, y, i) => {
    const row = Math.floor(y / bh), id = row * 2 + Math.floor(wrap(x + (row % 2 ? bw / 2 : 0)) / bw);
    let c = mul([142, 156, 174], 0.94 + tone[id] * 0.14 + mott(x, y) * 0.12 + grain(x, y) * 0.1 - P[i] * 0.22);
    c = mix([196, 212, 230], c, M[i]);
    return mix(c, [236, 243, 252], smooth(0.12, 0.42, frost(x, y)) * 0.7); // frost patches
  }, H, 4);
}

/** Old temple stone: big worn slabs, moss creeping out of the joints. */
function moss() {
  const cells = cellular(101, 4, 0.7), mossy = fbm(102, 5, 5, 0.55), leaf = fbm(103, 60, 2, 0.8), grain = fbm(104, 90, 2, 0.8), broad = fbm(105, 3, 4), r = rng(106);
  const tone = Array.from({ length: 16 }, () => r()), H = field(), M = field(), G = field(), T = field(), wob = fbm(107, 14, 3);
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const i = y * N + x, [a, b, id] = cells(x + wob(x, y) * 7, y + wob(y, x) * 7);
    M[i] = smooth(0.03, 0.12, b - a);
    T[i] = tone[id];
    G[i] = smooth(0.02, 0.32, mossy(x, y) + (1 - M[i]) * 0.5 - 0.1);
    H[i] = M[i] * 0.55 + grain(x, y) * 0.09 + broad(x, y) * 0.2 + G[i] * (0.18 + leaf(x, y) * 0.22);
  }
  save('moss', (x, y, i) => {
    const stone = mul(mix([134, 136, 122], [172, 170, 150], T[i]), 1 + grain(x, y) * 0.12 + broad(x, y) * 0.12);
    const green = mix([70, 104, 44], [128, 162, 66], clamp(0.5 + leaf(x, y) * 0.9 + broad(x, y) * 0.4));
    return mix(mix([82, 84, 70], stone, 0.3 + 0.7 * M[i]), green, G[i] * 0.88);
  }, H, 4);
}

/** Corrugated container steel, neutral so it can be tinted; rust runs down from the scratches. */
function corrugated() {
  const rust = fbm(111, 6, 5, 0.55), run = fbm(112, 40, 3, 0.55, 3), grain = fbm(113, 100, 2, 0.8), H = field(), R = field(), W = field();
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const i = y * N + x, u = ((x / N) * 10) % 1;
    W[i] = smooth(0.08, 0.2, u) * smooth(0.62, 0.5, u);
    R[i] = smooth(0.2, 0.42, rust(x, y) * 0.75 + run(x, y) * 0.45);
    H[i] = W[i] * 1.6 + grain(x, y) * 0.05 + R[i] * (0.05 + grain(x, y) * 0.1);
  }
  save('corrugated', (x, y, i) => {
    const paint = mul([222, 222, 220], 0.86 + W[i] * 0.14 + rust(x, y) * 0.05 + grain(x, y) * 0.04);
    return mix(paint, mul([140, 74, 40], 1 + grain(x, y) * 0.3), R[i] * 0.8);
  }, H, 4);
}

/** Dark wet-looking square tiles for the night map. */
function tile() {
  const C = 4, s = N / C, r = rng(121), tone = Array.from({ length: C * C }, () => r()), grain = fbm(122, 90, 2, 0.8), dirt = fbm(123, 5, 4), H = field(), M = field();
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const i = y * N + x, e = Math.min(x % s, s - (x % s), y % s, s - (y % s));
    M[i] = smooth(2, 6, e);
    H[i] = M[i] * 0.6 + grain(x, y) * 0.05 + dirt(x, y) * 0.1;
  }
  save('tile', (x, y, i) => {
    const id = Math.floor(y / s) * C + Math.floor(x / s);
    const c = mix([84, 90, 120], [112, 118, 152], tone[id]);
    return mul(mix([46, 48, 68], c, M[i]), 1 + dirt(x, y) * 0.22 + grain(x, y) * 0.07);
  }, H, 3.4);
}

/** Terrace slabs of a flat roof: big, level, tidy joints, rain stains, a chipped corner here and there. */
function paver() {
  const C = 4, s = N / C, r = rng(191), tone = Array.from({ length: C * C }, () => r()), chip = Array.from({ length: C * C }, () => [r() < 0.3, r() < 0.5, r() < 0.5, 5 + r() * 9]);
  const grain = fbm(192, 110, 2, 0.8), pores = cellular(193, 90, 0.95), mott = fbm(194, 7, 5, 0.55), stain = fbm(195, 4, 4, 0.55), H = field(), M = field();
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const i = y * N + x, id = Math.floor(y / s) * C + Math.floor(x / s), u = x % s, v = y % s, e = Math.min(u, s - u, v, s - v), [on, a, b, size] = chip[id];
    const corner = on ? smooth(size - 2, size + 2, Math.hypot(a ? u : s - u, b ? v : s - v) + grain(x, y) * 3) : 1;
    M[i] = smooth(1.2, 4.5, e) * (0.35 + 0.65 * corner);
    H[i] = M[i] * 0.7 + tone[id] * 0.05 + mott(x, y) * 0.07 + grain(x, y) * 0.07 - smooth(0.25, 0.1, pores(x, y)[0]) * 0.1;
  }
  save('paver', (x, y, i) => {
    const id = Math.floor(y / s) * C + Math.floor(x / s);
    let c = mul(mix([168, 163, 156], [204, 198, 189], tone[id]), 1 + mott(x, y) * 0.16 + grain(x, y) * 0.1);
    c = mix(c, [138, 132, 124], smooth(0.05, 0.5, stain(x, y)) * 0.38);
    return mix([84, 80, 76], c, 0.1 + 0.9 * M[i]);
  }, H, 3.2);
}

/** Old boards with nail heads and split ends; neutral grey-brown so it takes any paint. */
function planks() {
  const C = 8, w = N / C, r = rng(131), tone = Array.from({ length: C * 2 }, () => r()), cut = Array.from({ length: C }, () => Math.floor(r() * N));
  const grain = fbm(132, 60, 3, 0.6, 3), streak = fbm(133, 22, 3, 0.55, 2), worn = fbm(134, 5, 4), H = field(), M = field(), K = field();
  for (let c = 0; c < C; c++) for (const y of [cut[c] + 12, cut[c] - 12]) for (const x of [0.25, 0.75]) dot(K, (c + x) * w, y, 3.2, 1);
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const i = y * N + x, c = Math.floor(x / w), e = Math.min(x % w, w - (x % w)), k = Math.abs(((y - cut[c] + N * 1.5) % N) - N / 2);
    M[i] = smooth(0.8, 3.4, e) * smooth(0.5, 2.5, k);
    H[i] = M[i] * 0.8 + grain(x, y) * 0.22 + streak(x, y) * 0.12 - K[i] * 0.15;
  }
  save('planks', (x, y, i) => {
    const c = Math.floor(x / w), id = c;
    let p = mul(mix([176, 160, 140], [214, 200, 182], tone[id]), 1 + grain(x, y) * 0.28 + streak(x, y) * 0.2);
    p = mix(p, [138, 128, 118], smooth(0.12, 0.5, worn(x, y)) * 0.5);
    p = mix([58, 48, 40], p, 0.1 + 0.9 * M[i]);
    return mix(p, [70, 62, 58], K[i] * 0.85);
  }, H, 4);
}

/** Farm earth: crumbs, pebbles, bits of straw and grass creeping in. */
function earth() {
  const broad = fbm(141, 4, 5, 0.55), crumb = fbm(142, 40, 3, 0.7), fine = fbm(143, 110, 2, 0.8), grass = fbm(144, 6, 5, 0.6), warp = fbm(145, 26, 2, 0.6), r = rng(146);
  const S = field(), H = field(), T = field(), P = field();
  for (let k = 0; k < 420; k++) { // straw
    let x = r() * N, y = r() * N; const a = r() * Math.PI * 2, l = 8 + r() * 26;
    for (let s = 0; s < l; s++) { x += Math.cos(a); y += Math.sin(a); dot(S, x, y, 0.8, 0.55 + r() * 0.45); }
  }
  for (let k = 0; k < 2600; k++) { // blades of grass where it grows
    let x = r() * N, y = r() * N; if (grass(x, y) < 0.12) continue; const a = r() * Math.PI * 2, l = 5 + r() * 12;
    for (let s = 0; s < l; s++) { x += Math.cos(a); y += Math.sin(a); dot(T, x, y, 1.1 - s / l * 0.6, 0.45 + r() * 0.55); }
  }
  for (let k = 0; k < 95; k++) { // pebbles, few big ones, never round
    const cx = r() * N, cy = r() * N, big = 2 + r() ** 3 * 9, sq = 0.6 + r() * 0.4, a = r() * Math.PI, ca = Math.cos(a), sa = Math.sin(a), R = Math.ceil(big * 1.6);
    for (let y = -R; y <= R; y++) for (let x = -R; x <= R; x++) {
      const u = (x * ca + y * sa) / big, v = (y * ca - x * sa) / (big * sq), d = Math.hypot(u, v) + warp(cx + x, cy + y) * 0.35, i = wrap(Math.floor(cy) + y) * N + wrap(Math.floor(cx) + x);
      P[i] = Math.max(P[i], smooth(1.05, 0.8, d));
    }
  }
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const i = y * N + x;
    H[i] = broad(x, y) * 0.35 + crumb(x, y) * 0.22 + fine(x, y) * 0.08 + P[i] * 0.35 + S[i] * 0.16 + T[i] * 0.3;
  }
  save('earth', (x, y, i) => {
    let c = mul(mix([122, 90, 60], [164, 128, 86], clamp(0.5 + broad(x, y))), 1 + crumb(x, y) * 0.28 + fine(x, y) * 0.12);
    c = mix(c, mul([172, 162, 148], 1 + fine(x, y) * 0.2), P[i] * 0.9);
    c = mix(c, [222, 190, 110], S[i] * 0.8);
    return mix(c, mix([70, 104, 40], [134, 160, 62], clamp(0.5 + fine(x, y) + crumb(x, y) * 0.5)), T[i] * 0.95);
  }, H, 4);
}

/** Meadow: thousands of blades over dark soil, some dry, some clover. */
function grass() {
  const broad = fbm(151, 4, 4, 0.55), fine = fbm(152, 90, 2, 0.8), r = rng(153), T = field(), H = field(), D = field(), C = field();
  for (let k = 0; k < 15000; k++) {
    let x = r() * N, y = r() * N; const a = r() * Math.PI * 2, bend = (r() - 0.5) * 0.12, l = 9 + r() * 17, v = 0.3 + 0.7 * r(), dry = r() < 0.1 ? 1 : 0; let b = a;
    for (let s = 0; s < l; s++) {
      b += bend; x += Math.cos(b); y += Math.sin(b); const u = s / l;
      const i = wrap(Math.floor(y)) * N + wrap(Math.floor(x)), h = v * (0.45 + 0.55 * u);
      if (h > T[i]) { D[i] = dry; }
      dot(T, x, y, 1.25 - u * 0.7, h);
    }
  }
  for (let k = 0; k < 70; k++) { const cx = r() * N, cy = r() * N, a = r() * 6.28; for (let q = 0; q < 3; q++) dot(C, cx + Math.cos(a + q * 2.09) * 4, cy + Math.sin(a + q * 2.09) * 4, 3.6, 0.9); }
  for (let i = 0; i < N * N; i++) H[i] = Math.max(T[i], C[i]);
  save('grass', (x, y, i) => {
    let c = mix([44, 62, 24], mix([112, 142, 54], [146, 168, 70], clamp(0.5 + broad(x, y) * 1.2)), T[i]);
    c = mix(c, [186, 176, 98], D[i] * T[i] * 0.7);
    c = mix(c, [84, 132, 58], C[i] * 0.85);
    return mul(c, 1 + fine(x, y) * 0.16);
  }, H, 3.4);
}

/** Castle paving: long worn slabs in rows. */
function flag() {
  const ROWS = 5, bh = N / ROWS, r = rng(151), rows = [];
  for (let k = 0; k < ROWS; k++) { const cuts = []; let x = r() * 60; while (x < N - 50) { cuts.push(x); x += 95 + r() * 85; } rows.push(cuts); }
  const wob = fbm(152, 12, 3), grain = fbm(153, 80, 3, 0.75), mott = fbm(154, 6, 5, 0.55), lichen = fbm(155, 12, 4, 0.6), cracks = field(), H = field(), M = field(), T = field();
  for (let k = 0; k < 9; k++) crack(cracks, r, r() * N, r() * N, r() * 6.28, 60 + r() * 90, 0.9);
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const i = y * N + x, X = x + wob(x, y) * 5, Y = wrap(Math.floor(y + wob(y, x) * 5)), row = Math.min(ROWS - 1, Math.floor(Y / bh)), cuts = rows[row];
    let d = 99, id = 0;
    cuts.forEach((c, k) => { const dx = X - c, w = Math.min(Math.abs(dx), Math.abs(dx - N), Math.abs(dx + N)); if (w < d) d = w; if (dx >= 0) id = k + 1; });
    const e = Math.min(d, Y % bh, bh - (Y % bh));
    M[i] = smooth(1.5, 7, e);
    T[i] = (((id % cuts.length) * 37 + row * 61) % 23) / 23;
    H[i] = M[i] * 0.75 + T[i] * 0.12 + mott(x, y) * 0.2 + grain(x, y) * 0.1 - cracks[i] * 0.25;
  }
  save('flag', (x, y, i) => {
    let c = mul(mix([118, 122, 132], [160, 162, 166], T[i]), 1 + mott(x, y) * 0.26 + grain(x, y) * 0.16 - cracks[i] * 0.35);
    c = mix(c, [150, 156, 130], smooth(0.2, 0.42, lichen(x, y)) * 0.4);
    return mix([62, 64, 66], c, 0.12 + 0.88 * M[i]);
  }, H, 4.4);
}

/** Foundry floor: riveted plates with raised lozenges, soot and worn metal. */
function plate() {
  const C = 2, s = N / C, r = rng(161), soot = fbm(162, 5, 5, 0.55), scratch = fbm(163, 70, 2, 0.6, 5), grain = fbm(164, 100, 2, 0.8), L = field(), H = field(), M = field(), V = field();
  for (let k = 0; k < 16; k++) for (let j = 0; j < 16; j++) {
    const cx = (k + 0.5) * 32, cy = (j + 0.5) * 32, a = (k + j) % 2 ? 0.785 : -0.785;
    for (let t = -9; t <= 9; t++) dot(L, cx + Math.cos(a) * t, cy + Math.sin(a) * t, 3.4 * (1 - (t / 11) ** 2), 1);
  }
  for (let k = 0; k < C; k++) for (let j = 0; j < C; j++) for (let e = 0; e < 5; e++) for (const [u, v] of [[14, 14 + e * (s - 28) / 4], [s - 14, 14 + e * (s - 28) / 4], [14 + e * (s - 28) / 4, 14], [14 + e * (s - 28) / 4, s - 14]]) dot(V, k * s + u, j * s + v, 6, 1);
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const i = y * N + x, e = Math.min(x % s, s - (x % s), y % s, s - (y % s));
    M[i] = smooth(1.5, 4, e);
    if (e < 26) L[i] = 0;
    H[i] = M[i] * 0.6 + L[i] * 0.5 + V[i] * 0.6 + grain(x, y) * 0.03 + soot(x, y) * 0.05;
  }
  save('plate', (x, y, i) => {
    let c = mul([116, 112, 112], 1 + scratch(x, y) * 0.22 + grain(x, y) * 0.1);
    c = mix(c, [186, 180, 174], (L[i] * 0.6 + V[i] * 0.5) * (0.6 + scratch(x, y)));
    c = mix(c, [52, 44, 42], smooth(-0.05, 0.5, soot(x, y)) * 0.7);
    c = mix(c, [128, 70, 40], smooth(0.25, 0.5, -soot(x, y)) * 0.5);
    return mix([28, 25, 26], c, M[i]);
  }, H, 3.6);
}

/** Moon dust with small craters and glittering grains. */
function regolith() {
  const broad = fbm(171, 4, 5, 0.55), dust = fbm(172, 60, 3, 0.75), r = rng(173), H = field(), G = field();
  const bowls = Array.from({ length: 46 }, () => [r() * N, r() * N, 5 + r() ** 3 * 46]);
  for (let k = 0; k < 500; k++) dot(G, r() * N, r() * N, 0.5 + r() * 0.8, 0.4 + r() * 0.6);
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const i = y * N + x; let h = broad(x, y) * 0.5 + dust(x, y) * 0.12;
    for (const [cx, cy, R] of bowls) {
      const dx = ((x - cx + N * 1.5) % N) - N / 2, dy = ((y - cy + N * 1.5) % N) - N / 2, d = Math.hypot(dx, dy) / R;
      if (d < 1.6) h += (d < 1 ? (d * d - 1) * 0.5 + 0.16 * d : 0.16 * (1 - (d - 1) / 0.6) ** 2) * Math.min(1, R / 26);
    }
    H[i] = h + G[i] * 0.1;
  }
  save('regolith', (x, y, i) => mix(mul([172, 172, 176], 1 + broad(x, y) * 0.3 + dust(x, y) * 0.2 + clamp(H[i], -0.5, 0.3) * 0.35), [236, 238, 246], G[i] * 0.5), H, 5);
}

/** White hull panels: seams, bolts, hatches and warning marks. */
function panel() {
  const r = rng(181), grain = fbm(182, 90, 2, 0.8), dirt = fbm(183, 6, 5, 0.55), drip = fbm(184, 40, 3, 0.55, 3), H = field(), M = field(), T = field(), B = field(), D = field();
  const cells = [[0, 0, 256, 192], [256, 0, 256, 96], [256, 96, 128, 96], [384, 96, 128, 96], [0, 192, 128, 320], [128, 192, 256, 160], [384, 192, 128, 160], [128, 352, 384, 160]];
  cells.forEach(([x0, y0, w, h], k) => {
    const tone = r(), hatch = k === 5 || k === 0;
    for (let y = y0; y < y0 + h; y++) for (let x = x0; x < x0 + w; x++) {
      const i = y * N + x, e = Math.min(x - x0, x0 + w - 1 - x, y - y0, y0 + h - 1 - y);
      M[i] = smooth(1, 4, e);
      T[i] = tone;
      if (hatch) { const q = Math.max(Math.abs(x - x0 - w / 2) - w / 2 + 34, Math.abs(y - y0 - h / 2) - h / 2 + 34); D[i] = smooth(3, 0.5, Math.abs(q)); }
    }
    for (const [u, v] of [[12, 12], [w - 12, 12], [12, h - 12], [w - 12, h - 12]]) dot(B, x0 + u, y0 + v, 4.2, 1);
  });
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) { const i = y * N + x; H[i] = M[i] * 0.7 - D[i] * 0.4 + B[i] * 0.3 + grain(x, y) * 0.02; }
  save('panel', (x, y, i) => {
    let c = mul(mix([206, 210, 216], [236, 238, 240], T[i]), 1 + grain(x, y) * 0.04 + dirt(x, y) * 0.07);
    c = mix(c, [150, 146, 140], smooth(0.1, 0.5, drip(x, y)) * 0.35);
    c = mix(c, [120, 124, 132], D[i] * 0.7 + B[i] * 0.5);
    if (y > 368 && y < 384 && x > 140 && x < 500) c = ((x + y) >> 4) % 2 ? [226, 120, 40] : c;
    return mix([70, 74, 82], c, M[i]);
  }, H, 3.6);
}

const all = { brick, concrete, plaster, roof, sand, sandstone, snow, cinder, moss, corrugated, tile, paver, planks, earth, grass, flag, plate, regolith, panel };
const wanted = process.argv.slice(2);
for (const [name, make] of Object.entries(all)) if (!wanted.length || wanted.includes(name)) make();
console.log(`Textures: ${wanted.length || Object.keys(all).length} materials -> ${dir}`);
