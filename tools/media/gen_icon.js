'use strict';
// The app icon: a sniper aiming straight at you, modelled with distance functions and ray-marched, so it is a real lit
// 3D picture made only by this code. Writes icon.png (rounded square), icon_front.png and icon_back.png (the two layers of
// Android's adaptive icon). node gen_icon.js [size, default 1024]
const { Worker, isMainThread, workerData, parentPort } = require('worker_threads');
const fs = require('fs'), path = require('path');
const { OUT, writePng, clamp } = require('./lib/util');
const SIZE = +process.argv[2] || 1024, AA = 2;

const hypot = Math.hypot, min = Math.min, max = Math.max, abs = Math.abs;
const smin = (a, b, k) => { const h = max(k - abs(a - b), 0) / k; return min(a, b) - h * h * k * 0.25; };
const smax = (a, b, k) => -smin(-a, -b, k);
const ell = (x, y, z, a, b, c) => { const k0 = hypot(x / a, y / b, z / c), k1 = hypot(x / (a * a), y / (b * b), z / (c * c)); return k1 < 1e-9 ? -min(a, b, c) : (k0 * (k0 - 1)) / k1; };
const caps = (x, y, z, ax, ay, az, bx, by, bz, r) => { const px = x - ax, py = y - ay, pz = z - az, dx = bx - ax, dy = by - ay, dz = bz - az, t = clamp((px * dx + py * dy + pz * dz) / (dx * dx + dy * dy + dz * dz)); return hypot(px - dx * t, py - dy * t, pz - dz * t) - r; };
const rbox = (x, y, z, a, b, c, r) => { const qx = abs(x) - a + r, qy = abs(y) - b + r, qz = abs(z) - c + r; return hypot(max(qx, 0), max(qy, 0), max(qz, 0)) + min(max(qx, qy, qz), 0) - r; };
/** Tube along z between z0 and z1. */
const tube = (x, y, z, r, z0, z1, e) => { const a = hypot(x, y) - r + e, b = abs(z - (z0 + z1) / 2) - (z1 - z0) / 2 + e; return min(max(a, b), 0) + hypot(max(a, 0), max(b, 0)) - e; };

const SKIN = 1, HELMET = 2, TRIM = 3, SCARF = 4, WHITE = 5, IRIS = 6, INK = 7, STEEL = 8, GLASS = 9, RUBBER = 10, COAT = 11, HOLE = 12, GLOVE = 13, BRASS = 14;
let mat = 0;
// The rifle is held slightly across: everything on it lives in its own frame.
const GX = 0.46, GY = -0.13, ca = Math.cos(0.13), sa = Math.sin(0.13), cb = Math.cos(0.07), sb = Math.sin(0.07);
function gun(x, y, z) { x -= GX; y -= GY; const X = ca * x + sa * z, Z = -sa * x + ca * z; return [X, cb * y - sb * Z, sb * y + cb * Z]; }

function map(x, y, z, want) {
  let d = 9, m = 0;
  const add = (v, k) => { if (v < d) { d = v; m = k; } };
  // head
  let face = ell(x, y + 0.2, z, 0.9, 0.92, 0.86);
  face = smin(face, ell(x, y + 0.2, z - 0.86, 0.13, 0.2, 0.17), 0.14);                         // nose
  face = smin(face, ell(abs(x) - 0.9, y + 0.12, z + 0.1, 0.13, 0.22, 0.16), 0.08);            // ears
  face = smax(face, -ell(x + 0.36, y + 0.02, z - 0.92, 0.3, 0.2, 0.22), 0.12);                 // eye socket
  add(face, SKIN);
  add(ell(x + 0.35, y + 0.035, z - 0.7, 0.275, 0.235, 0.155), WHITE);
  // lids: angry, half closed
  { const u = x + 0.35, v = y + 0.035, lid = smax(ell(u, v, z - 0.69, 0.305, 0.265, 0.19), -(v - 0.09 + u * 0.36), 0.03); add(lid, SKIN); }
  add(caps(x, y, z, -0.68, 0.27, 0.74, -0.1, 0.1, 0.99, 0.078), INK);                        // brow
  // helmet with a rolled rim and a strap of goggles pushed up
  { let h = ell(x, y - 0.3, z + 0.08, 1.13, 0.98, 1.14); const cut = 0.36 - y + (z > 0 ? 0.05 * z : -0.32 * z) - 0.08 * abs(x); h = smax(h, cut, 0.07); h = max(h, -ell(x, y - 0.22, z + 0.08, 0.99, 0.92, 1)); add(h, HELMET);
    const rim = hypot(ell(x, y - 0.3, z + 0.08, 1.12, 0.97, 1.13), cut) - 0.066; add(rim, TRIM);
    add(max(abs(ell(x, y - 0.3, z + 0.08, 1.155, 1.005, 1.165)) - 0.03, abs(y - 0.68 - z * 0.1) - 0.085), RUBBER);
    for (const s of [-1, 1]) { const gx = x - s * 0.33, gy = y - 0.78, gz = z - 0.94, Y = gy * 0.86 - gz * 0.51, Z = gy * 0.51 + gz * 0.86; add(max(ell(gx, Y, Z, 0.31, 0.235, 0.17), Z - 0.12), RUBBER); add(ell(gx, Y, Z - 0.03, 0.235, 0.165, 0.135), s < 0 ? GLASS + 20 : GLASS + 21); } }
  // scarf over mouth and neck, with folds
  { const f = 0.022 * Math.sin((y * 9 + x * 2.6 * (x > 0 ? 1 : -1) + z * 2) * 1.6); let s = ell(x, y + 0.42, z - 0.02, 0.985, 0.84, 0.97) - f; s = smax(s, y + 0.29 + 0.24 * abs(x) * abs(x) - 0.03 * z, 0.05); add(s, SCARF);
    add(ell(x, y + 1.13, z, 1.08, 0.33, 0.98) - 0.03 * Math.sin(x * 7 + y * 12), SCARF); }
  // shoulders
  { let c = ell(x, y + 1.95, z + 0.1, 1.75, 0.86, 0.95); add(c, COAT); }
  // rifle
  if (x > -0.45) {
    const [u, v, w] = gun(x, y, z), rr = hypot(u, v);
    let t = tube(u, v, w, 0.3, 0.75, 1.5, 0.03); t = smin(t, tube(u, v, w, 0.47, 1.42, 1.98, 0.05), 0.16); t = max(t, -tube(u, v, w, 0.385, 1.72, 2.4, 0.01)); add(t, STEEL);
    add(hypot(rr - 0.43, w - 1.97) - 0.052, TRIM); add(tube(u, v, w, 0.385, 1.6, 1.79, 0.02), GLASS);
    add(tube(u, v - 0.33, w, 0.13, 0.95, 1.18, 0.03) + 0, STEEL);
    for (const q of [0.95, 1.36]) add(rbox(u, v + 0.33, w - q, 0.12, 0.16, 0.07, 0.03), RUBBER);
    add(rbox(u, v + 0.62, w - 0.95, 0.2, 0.2, 0.85, 0.06), COAT + 10);
    let b = tube(u, v + 0.62, w, 0.115, 1.4, 2.55, 0.02); b = min(b, max(tube(u, v + 0.62, w, 0.185, 2.12, 2.62, 0.04), -(hypot(max(abs(w - 2.36) - 0.02, 0), max(abs(v + 0.62) - 0.07, 0)) - 0.035))); b = max(b, -tube(u, v + 0.62, w, 0.088, 2.3, 3, 0.01)); add(b, STEEL); add(tube(u, v + 0.62, w, 0.095, 2.2, 2.34, 0.01), HOLE);
    // hand around the fore-end
    for (let i = 0; i < 4; i++) add(caps(u, v, w, -0.27, -0.6 - 0.02 * i, 1.0 + i * 0.165, -0.13, -0.88, 1.03 + i * 0.165, 0.088), GLOVE);
    add(ell(u + 0.05, v + 0.93, w - 1.26, 0.3, 0.17, 0.36), GLOVE); add(caps(u, v, w, 0.05, -0.98, 1.15, 0.35, -1.6, 0.6, 0.24), COAT);
  }
  if (want) mat = m;
  return d;
}
const rgb = (h) => [1, 3, 5].map((i) => (parseInt(h.slice(i, i + 2), 16) / 255) ** 2.2);
const LOOK = { // colour, gloss, shine, metal
  [SKIN]: ['#E88F55', 0.25, 18], [HELMET]: ['#1450D8', 0.55, 60], [TRIM]: ['#FFA800', 0.9, 60], [SCARF]: ['#E0141E', 0.12, 10], [WHITE]: ['#FFFFFF', 0.9, 90], [INK]: ['#1A1420', 0.3, 20], [STEEL]: ['#20283C', 0.7, 45],
  [RUBBER]: ['#1B2030', 0.35, 20], [COAT]: ['#1C3A86', 0.2, 12], [HOLE]: ['#020204', 0, 5], [GLOVE]: ['#3A2A22', 0.3, 16], [COAT + 10]: ['#D9282F', 0.8, 45], [GLASS + 20]: ['#FF9A1E', 1.2, 110], [GLASS + 21]: ['#FF9A1E', 1.2, 110] };
for (const k in LOOK) LOOK[k][0] = rgb(LOOK[k][0]);
const norm = (a) => { const l = hypot(...a); return a.map((v) => v / l); }, dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const KEY = norm([-0.62, 0.78, 0.72]), RIM = norm([0.95, 0.35, -0.55]), RIM2 = norm([-0.95, 0.1, -0.5]);
const EYE = [-0.35, -0.12, 6.4], AT = [0.04, -0.13, 0.3], FOV = 0.262;
const F = norm(AT.map((v, i) => v - EYE[i])), R = norm([-F[2], 0, F[0]]), U = [R[1] * F[2] - R[2] * F[1], R[2] * F[0] - R[0] * F[2], R[0] * F[1] - R[1] * F[0]];

function shade(o, dir) {
  let t = 3, hit = false;
  for (let i = 0; i < 110 && t < 9; i++) { const d = map(o[0] + dir[0] * t, o[1] + dir[1] * t, o[2] + dir[2] * t); if (d < 0.0012) { hit = true; break; } t += d * 0.8; }
  if (!hit) return null;
  const p = dir.map((v, i) => o[i] + v * t); map(...p, true); const m = mat, e = 0.0015;
  let n = norm([0, 1, 2].map((i) => { const a = p.slice(), b = p.slice(); a[i] += e; b[i] -= e; return map(...a) - map(...b); }));
  if (m === GLASS) { // the lens: deep blue-green light with a red-hot reticle, brightest thing in the picture
    const [u, v] = gun(...p), r = hypot(u, v) / 0.385, sweep = clamp(0.5 - v * 1.3 - u * 0.6);
    let c = [0.0 + 0.1 * sweep, 0.3 + 1.15 * sweep, 1 + 1.1 * sweep].map((q) => q * (1.2 - 0.85 * r * r));
    const arm = min(abs(u), abs(v)), far = max(abs(u), abs(v)), g = (d, s) => clamp(1 - d / s), line = max(far > 0.1 ? clamp((0.036 - arm) / 0.008) : 0, clamp((0.034 - abs(r * 0.385 - 0.215)) / 0.008), clamp((0.045 - r * 0.385) / 0.01)), halo = max(clamp((far - 0.04) / 0.09) * g(arm - 0.02, 0.1), g(abs(r * 0.385 - 0.215) - 0.02, 0.1)) ** 2;
    c = [c[0] + halo * 0.55, c[1] * (1 - halo * 0.55), c[2] * (1 - halo * 0.4)]; c = c.map((q, i) => q * (1 - line) + [3.4, 0.05, 0.05][i] * line);
    const shine = clamp((0.055 - abs(hypot(u + 0.1, v + 0.1) - 0.4)) / 0.03) * (u < -0.02 && v > -0.05 ? 1 : 0), spark = clamp((0.05 - hypot((u + 0.2) * 0.9, v - 0.21)) / 0.02);
    return c.map((q) => q + shine * 0.0 + spark * 3 + 0.5 * clamp((v - u - 0.12) * 3) * clamp((0.42 - r * 0.385) * 30) * 0.5);
  }
  let [base, gloss, power] = LOOK[m];
  if (m === WHITE) { const u = p[0] + 0.31, v = p[1] + 0.05, r = hypot(u, v); base = r < 0.062 ? [0.01, 0.01, 0.015] : r < 0.135 ? [0.03, 0.2 + 0.25 * clamp(-v * 6), 0.55 + 0.4 * clamp(-v * 6)] : r < 0.15 ? [0.01, 0.03, 0.09] : base; if (hypot(u + 0.05, v - 0.055) < 0.034) return [4, 4, 4]; }
  if (m === SKIN && p[1] < 0.02) base = base.map((v, i) => v * [1, 0.82, 0.78][i] ** clamp(1 - hypot(p[0] + 0.62, p[1] + 0.2) / 0.3)); // cheeks
  let shadow = 1;
  for (let s = 0.03, i = 0; i < 40 && s < 4; i++) { const d = map(p[0] + n[0] * 0.01 + KEY[0] * s, p[1] + n[1] * 0.01 + KEY[1] * s, p[2] + n[2] * 0.01 + KEY[2] * s); shadow = min(shadow, clamp(0.5 + (0.5 * d) / (0.09 * s))); if (shadow <= 0.005) break; s += clamp(d, 0.025, 0.3); }
  shadow = shadow * shadow * (3 - 2 * shadow);
  let ao = 0; for (let i = 1; i <= 5; i++) { const h = 0.055 * i; ao += (h - map(p[0] + n[0] * h, p[1] + n[1] * h, p[2] + n[2] * h)) * 0.62 ** i; } ao = clamp(1 - 2.6 * ao);
  const key = clamp(dot(n, KEY) * 0.9 + 0.1) * shadow, sky = 0.5 + 0.5 * n[1], v = dir.map((q) => -q), h = norm(KEY.map((q, i) => q + v[i])), fres = (1 - clamp(dot(n, v))) ** 3;
  const spec = clamp(dot(n, h)) ** power * gloss * shadow * 1.5, rim = clamp(dot(n, RIM)) * fres * 2.3 * ao, rim2 = clamp(dot(n, RIM2)) * fres * 1.3 * ao;
  const wrap = m === SKIN ? clamp(0.25 - abs(key - 0.2)) * 0.5 : 0, ref = dir.map((q, i) => q - 2 * dot(dir, n) * n[i]), env = clamp(ref[1] * 0.8 + 0.25) ** 2 * gloss * (0.12 + 0.6 * fres) * ao;
  return base.map((b, i) => b * (key * [2.5, 2.3, 2.0][i] + ao * ([0.3, 0.42, 0.72][i] * sky + [0.42, 0.22, 0.08][i] * (1 - sky)) + wrap * [1, 0.2, 0.05][i]) + spec * [1, 0.96, 0.88][i] + rim * [1, 0.62, 0.2][i] + rim2 * [0.35, 0.65, 1][i] + env * [0.8, 0.9, 1][i]);
}
const tone = (v) => { v = max(0, v) * 0.56; v = (v * (2.51 * v + 0.03)) / (v * (2.43 * v + 0.59) + 0.14); return clamp(v) ** (1 / 2.2); };

if (!isMainThread) {
  const { y0, y1 } = workerData, out = new Float32Array((y1 - y0) * SIZE * 4);
  for (let y = y0; y < y1; y++) for (let x = 0; x < SIZE; x++) {
    let c = [0, 0, 0], a = 0;
    for (let j = 0; j < AA; j++) for (let i = 0; i < AA; i++) {
      const u = ((x + (i + 0.5) / AA) / SIZE) * 2 - 1, v = 1 - ((y + (j + 0.5) / AA) / SIZE) * 2, s = shade(EYE, norm(F.map((f, k) => f + (R[k] * u + U[k] * v) * FOV)));
      if (s) { a++; for (let k = 0; k < 3; k++) c[k] += tone(s[k]); }
    }
    const o = ((y - y0) * SIZE + x) * 4; if (a) for (let k = 0; k < 3; k++) out[o + k] = c[k] / a; out[o + 3] = a / (AA * AA);
  }
  parentPort.postMessage({ y0, out }, [out.buffer]);
} else (async () => {
  const front = new Float32Array(SIZE * SIZE * 4), rows = max(4, Math.ceil(SIZE / 64)), jobs = []; for (let y = 0; y < SIZE; y += rows) jobs.push(y);
  await Promise.all(Array.from({ length: Math.min(12, require('os').cpus().length >> 1) }, async () => { for (let y0; (y0 = jobs.pop()) !== undefined;) await new Promise((ok, no) => { const w = new Worker(__filename, { argv: [String(SIZE)], workerData: { y0, y1: min(SIZE, y0 + rows) } }); w.on('message', (m) => { front.set(m.out, m.y0 * SIZE * 4); ok(); }); w.on('error', no); }); }));
  // Dark outline around the figure, like everything else in the game's interface.
  const N = SIZE, W = N * 0.0125, ink = new Float32Array(N * N), solid = (x, y) => (x < 0 || y < 0 || x >= N ? 0 : y >= N ? 1 : front[(y * N + x) * 4 + 3]);
  const ring = Math.ceil(W); for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) { let b = solid(x, y); if (b < 1) for (let j = -ring; j <= ring && b < 1; j++) for (let i = -ring; i <= ring; i++) { const d = hypot(i, j); if (d < W + 0.5) { const s = solid(x + i, y + j) * clamp(W + 0.5 - d); if (s > b) b = s; } } ink[y * N + x] = b; }
  const back = (x, y) => { const u = x / N - 0.5, v = y / N - 0.46, r = hypot(u, v), a = (((Math.atan2(v, u) / (Math.PI * 2) + 1.02) * 14) % 1 + 1) % 1, ray = clamp((0.25 - abs(a - 0.5)) * r * 90 + 0.5) * clamp(r * 5 - 0.6); const t = clamp(r * 1.45); return [255, 214 - 118 * t + ray * 22, 62 - 40 * t + ray * 22].map((q) => q * (1 - 0.16 * clamp(r * 2 - 0.75))); };
  const shadow = (x, y) => { const sx = Math.round(x - N * 0.014), sy = Math.round(y - N * 0.03); return sx < 0 || sy < 0 || sx >= N ? 0 : ink[min(N - 1, sy) * N + sx] * 0.3; };
  const dir = path.join(OUT, 'Icon'); fs.mkdirSync(dir, { recursive: true });
  const compose = (n, scale, dx, dy, mode) => { // mode: whole | front | back
    const px = Buffer.alloc(n * n * 4), K = 2;
    for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) {
      const s = [0, 0, 0, 0];
      for (let j = 0; j < K; j++) for (let i = 0; i < K; i++) {
        const X = (x + (i + 0.5) / K) / n, Y = (y + (j + 0.5) / K) / n, fx = Math.floor(((X - 0.5) / scale + 0.5 + dx) * N), fy = Math.floor(((Y - 0.5) / scale + 0.5 + dy) * N), inside = fx >= 0 && fx < N && fy >= 0 && fy < N, o = (fy * N + fx) * 4;
        let c = mode === 'front' ? [11, 19, 34] : back(X * N, Y * N), a = 1; const k = inside ? ink[fy * N + fx] : 0, f = inside ? front[o + 3] : 0;
        if (mode === 'front') a = k; else if (mode === 'whole') { const sh = shadow(clamp(fx, 0, N - 1), clamp(fy, 0, N - 1)); c = c.map((q, m) => q * (1 - sh) + [120, 40, 10][m] * sh); c = c.map((q, m) => q * (1 - k) + [11, 19, 34][m] * k); }
        if (mode !== 'back') c = c.map((q, m) => q * (1 - f) + front[o + m] * 255 * f || q * (1 - f));
        if (mode === 'whole') { const q = max(abs(X - 0.5), abs(Y - 0.5)); a = 1; }
        for (let m = 0; m < 3; m++) s[m] += c[m] * a; s[3] += a;
      }
      const o = (y * n + x) * 4; if (s[3] > 0) for (let m = 0; m < 3; m++) px[o + m] = clamp(s[m] / s[3] / 255) * 255; px[o + 3] = (s[3] / (K * K)) * 255;
    }
    return px;
  };
  const whole = SIZE > 600 ? 1024 : SIZE; writePng(path.join(dir, 'icon.png'), whole, whole, 4, compose(whole, 1, 0, 0, 'whole'));
  writePng(path.join(dir, 'icon_front.png'), 432, 432, 4, compose(432, 0.72, 0, 0, 'front')); writePng(path.join(dir, 'icon_back.png'), 432, 432, 4, compose(432, 1, 0, 0, 'back'));
  console.log(`Icon ${whole}`);
})();
