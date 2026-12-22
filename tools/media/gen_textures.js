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

brick();
concrete();
plaster();
roof();
console.log(`Textures: 4 materials -> ${dir}`);
