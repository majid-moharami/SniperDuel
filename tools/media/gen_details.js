'use strict';
// Surface details for everything built in code (rifles, cover, scenery): 20 tiling 512x512 layers in one sheet, 4 across,
// imported as a texture array. R = albedo factor (0.5 is neutral), G/B = normal x/y, A = smoothness factor (0.5 is neutral).
// V runs along the grain. Layer numbers match the Detail enum in MeshKit.cs.
const path = require('path');
const { OUT, rng, writePng, clamp, lerp, smooth } = require('./lib/util');
const N = 512, SHEET = 4, DOWN = 5;
const wrap = (i) => ((i % N) + N) % N;

function perlin(seed, px, py = px) {
  const r = rng(seed), g = new Float32Array(px * py * 2);
  for (let i = 0; i < px * py; i++) { const a = r() * Math.PI * 2; g[i * 2] = Math.cos(a); g[i * 2 + 1] = Math.sin(a); }
  const fade = (t) => t * t * t * (t * (t * 6 - 15) + 10);
  return (x, y) => {
    const u = (x / N) * px, v = (y / N) * py, iu = Math.floor(u), iv = Math.floor(v), fu = u - iu, fv = v - iv;
    const x0 = ((iu % px) + px) % px, y0 = ((iv % py) + py) % py, x1 = (x0 + 1) % px, y1 = (y0 + 1) % py;
    const d = (gx, gy, dx, dy) => { const k = (gy * px + gx) * 2; return g[k] * dx + g[k + 1] * dy; };
    const a = fade(fu), b = fade(fv);
    return 1.5 * lerp(lerp(d(x0, y0, fu, fv), d(x1, y0, fu - 1, fv), a), lerp(d(x0, y1, fu, fv - 1), d(x1, y1, fu - 1, fv - 1), a), b);
  };
}
function fbm(seed, cx, oct, gain = 0.5, cy = cx) {
  const l = Array.from({ length: oct }, (_, o) => perlin(seed + o * 101, cx << o, cy << o));
  let norm = 0; for (let o = 0; o < oct; o++) norm += gain ** o;
  return (x, y) => { let s = 0; for (let o = 0; o < oct; o++) s += l[o](x, y) * gain ** o; return s / norm; };
}
function cellular(seed, cx, cy = cx, jitter = 0.9) {
  const r = rng(seed), p = Float32Array.from({ length: cx * cy * 2 }, () => 0.5 + (r() - 0.5) * jitter);
  return (x, y) => {
    const u = (x / N) * cx, v = (y / N) * cy, iu = Math.floor(u), iv = Math.floor(v);
    let d1 = 9, d2 = 9, id = 0;
    for (let j = -1; j <= 1; j++) for (let i = -1; i <= 1; i++) {
      const gx = (((iu + i) % cx) + cx) % cx, gy = (((iv + j) % cy) + cy) % cy, k = gy * cx + gx;
      const d = Math.hypot(iu + i + p[k * 2] - u, iv + j + p[k * 2 + 1] - v);
      if (d < d1) { d2 = d1; d1 = d; id = k; } else if (d < d2) d2 = d;
    }
    return [d1, d2, id];
  };
}
const field = () => new Float32Array(N * N);
/** Straight soft strokes: scratches, fibres, straw. */
function strokes(mask, seed, count, len, width, angle, spread, value = 1) {
  const r = rng(seed);
  for (let k = 0; k < count; k++) {
    const a = angle + (r() - 0.5) * spread, l = len * (0.4 + r() * 0.9), v = value * (0.35 + r() * 0.65), w = width * (0.6 + r() * 0.8);
    let x = r() * N, y = r() * N, bend = (r() - 0.5) * 0.004;
    let h = a;
    for (let s = 0; s < l; s++) {
      h += bend; x += Math.cos(h); y += Math.sin(h);
      const f = v * Math.min(1, s / 6, (l - s) / 6), R = Math.ceil(w + 1);
      for (let j = -R; j <= R; j++) for (let i = -R; i <= R; i++) {
        const q = f * clamp(w + 0.5 - Math.hypot(i, j)), n = wrap(Math.floor(y) + j) * N + wrap(Math.floor(x) + i);
        if (q > mask[n]) mask[n] = q;
      }
    }
  }
  return mask;
}
/** Rounded cells in rows (blocks, bricks, panels): returns [edge mask 0..1, cell id]. */
function rows(cols, count, joint, radius, shift = 0.5, wob = null, wobble = 0) {
  const bw = N / cols, bh = N / count;
  return (x, y) => {
    const X = x + (wob ? wob(x, y) * wobble : 0), Y = y + (wob ? wob(y, x) * wobble : 0);
    const row = ((Math.floor(Y / bh) % count) + count) % count, sx = X + (row % 2 ? bw * shift : 0);
    const col = ((Math.floor(sx / bw) % cols) + cols) % cols;
    const lx = sx - Math.floor(sx / bw) * bw - bw / 2, ly = Y - Math.floor(Y / bh) * bh - bh / 2;
    const qx = Math.abs(lx) - (bw / 2 - joint - radius), qy = Math.abs(ly) - (bh / 2 - joint - radius);
    return [Math.hypot(Math.max(qx, 0), Math.max(qy, 0)) + Math.min(Math.max(qx, qy), 0) - radius, row * cols + col, lx / bw, ly / bh];
  };
}

const layers = [];
/** shade(x, y, i) -> [height, tone, gloss]; tone and gloss are around 0.5. */
function layer(strength, shade) {
  const H = field(), T = field(), G = field();
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) { const i = y * N + x, s = shade(x, y, i); H[i] = s[0]; T[i] = s[1]; G[i] = s[2]; }
  layers.push({ strength, H, T, G });
}

{ // 0 plain: worn paint, faint mottling and pores
  const a = fbm(1, 6, 5, 0.6), b = fbm(2, 64, 2, 0.7), s = strokes(field(), 3, 60, 60, 0.6, 0.6, 3, 0.6);
  layer(1.6, (x, y, i) => [a(x, y) * 0.25 + b(x, y) * 0.14 - s[i] * 0.12, 0.5 + a(x, y) * 0.07 + b(x, y) * 0.03 + s[i] * 0.05, 0.5 + a(x, y) * 0.16 - s[i] * 0.1]);
}
{ // 1 wood: long fibres, growth rings, a few knots
  const warp = fbm(11, 3, 3, 0.5, 1), fine = fbm(12, 64, 3, 0.7, 2), wide = fbm(13, 5, 3, 0.5, 1), pores = strokes(field(), 14, 900, 26, 0.55, Math.PI / 2, 0.06);
  const knots = [[130, 170, 26], [390, 400, 19]];
  layer(3.2, (x, y, i) => {
    let u = x + warp(x, y) * 34;
    let k = 0;
    for (const [kx, ky, kr] of knots) { let dx = x - kx, dy = (y - ky) * 0.42; const d = Math.hypot(dx, dy); u += Math.sign(dx || 1) * kr * 1.3 * Math.exp(-d / (kr * 1.1)); k = Math.max(k, smooth(kr * 0.62, kr * 0.3, d)); }
    const ring = Math.pow(0.5 + 0.5 * Math.sin((u / N) * Math.PI * 2 * 11), 2.2), f = fine(x, y);
    const t = 0.58 - ring * 0.17 + f * 0.1 + wide(x, y) * 0.12 - pores[i] * 0.16 - k * 0.24;
    return [f * 0.3 - ring * 0.18 - pores[i] * 0.5 - k * 0.2, t, 0.52 + f * 0.12 - ring * 0.1 - pores[i] * 0.2];
  });
}
{ // 2 metal: fine brushing with scratches and dings
  const brush = fbm(21, 128, 2, 0.8, 2), mott = fbm(22, 4, 4), s = strokes(field(), 23, 90, 90, 0.5, 1.2, 2.6), d = cellular(24, 14);
  layer(1.5, (x, y, i) => { const c = smooth(0.13, 0.03, d(x, y)[0]) * (d(x, y)[2] % 5 === 0 ? 1 : 0); return [brush(x, y) * 0.22 - s[i] * 0.35 - c * 0.7, 0.5 + brush(x, y) * 0.06 + mott(x, y) * 0.07 + s[i] * 0.14 - c * 0.05, 0.5 + mott(x, y) * 0.22 + brush(x, y) * 0.12 - s[i] * 0.1]; });
}
{ // 3 concrete: pores, stains, form-work lines
  const a = fbm(31, 4, 6, 0.6), g = fbm(32, 96, 2, 0.8), c = cellular(33, 26), big = fbm(34, 2, 3);
  layer(3, (x, y) => { const [d, , id] = c(x, y), p = id % 3 === 0 ? smooth(0.22, 0.08, d) : 0, line = smooth(2.2, 0.6, Math.abs((y % 256) - 128)); return [a(x, y) * 0.35 + g(x, y) * 0.16 - p * 0.75 - line * 0.35, 0.5 + a(x, y) * 0.1 + g(x, y) * 0.05 + big(x, y) * 0.1 - p * 0.13 - line * 0.07, 0.48 + big(x, y) * 0.12 - p * 0.2]; });
}
{ // 4 rock: broken facets with cracks and grain
  const w = fbm(41, 5, 4), c = cellular(42, 7), e = cellular(43, 19), g = fbm(44, 48, 3, 0.7);
  layer(4.5, (x, y) => { const X = x + w(x, y) * 34, Y = y + w(y + 91, x) * 34, [d1, d2, id] = c(X, Y), [f1, f2] = e(X, Y), crack = smooth(0.09, 0.0, d2 - d1), chip = smooth(0.12, 0, f2 - f1); const face = ((id * 37) % 11) / 11; return [face * 0.5 - d1 * 0.5 - crack * 0.7 - chip * 0.16 + g(x, y) * 0.16, 0.5 + (face - 0.5) * 0.14 - crack * 0.17 - chip * 0.05 + g(x, y) * 0.09 + w(x, y) * 0.07, 0.48 + g(x, y) * 0.1 - crack * 0.15]; });
}
{ // 5 chipped paint: low tones (< 0.4) are bare rusty steel, see Kit.shader
  const a = fbm(51, 5, 6, 0.62), b = fbm(52, 24, 4, 0.6), m = fbm(53, 3, 4), s = strokes(field(), 54, 40, 70, 1.1, 1.4, 2.4);
  layer(3, (x, y, i) => { const v = a(x, y) + b(x, y) * 0.35 + s[i] * 0.45, chip = smooth(0.27, 0.34, v), rim = smooth(0.18, 0.28, v) * (1 - chip); return [-chip * 0.6 + b(x, y) * 0.18 * chip + rim * 0.12 + m(x, y) * 0.08, chip > 0.5 ? 0.24 + b(x, y) * 0.16 : 0.53 + m(x, y) * 0.07 - rim * 0.03, 0.55 + m(x, y) * 0.12 - chip * 0.34]; });
}
{ // 6 cloth: plain weave with slubs and folds
  const slub = fbm(61, 8, 4), fold = fbm(62, 3, 2), q = (Math.PI * 2 * 48) / N;
  layer(2.6, (x, y) => { const over = Math.floor((x * 48) / N) + Math.floor((y * 48) / N), h = over % 2 ? Math.abs(Math.sin((x * q) / 2)) : Math.abs(Math.sin((y * q) / 2)); return [h * 0.5 + fold(x, y) * 1.4 + slub(x, y) * 0.12, 0.44 + h * 0.12 + slub(x, y) * 0.07, 0.42 + h * 0.06]; });
}
{ // 7 stone blocks
  const w = fbm(71, 10, 3), g = fbm(72, 28, 4, 0.65), b = rows(3, 6, 5, 9, 0.5, w, 7), r = rng(73), v = Array.from({ length: 18 }, () => r()), moss = fbm(74, 4, 4);
  layer(5, (x, y) => { const [sd, id, lx, ly] = b(x, y), m = smooth(2.5, -3, sd), e = smooth(0, -16, sd); return [m * (0.45 + v[id] * 0.18 + e * 0.35 + lx * 0.1 * (v[id] - 0.5) + ly * 0.12) + g(x, y) * 0.26, lerp(0.3, 0.5 + (v[id] - 0.5) * 0.17 + g(x, y) * 0.12, m) + moss(x, y) * 0.04, 0.46 + g(x, y) * 0.08 - (1 - m) * 0.15]; });
}
{ // 8 straw
  const layersOf = [81, 82, 83].map((s, i) => strokes(field(), s, 1500, 90, 1.5 - i * 0.2, Math.PI / 2, 0.9)), n = fbm(84, 4, 3);
  layer(4, (x, y, i) => { const h = Math.max(layersOf[0][i] * 0.5, layersOf[1][i] * 0.75, layersOf[2][i]); return [h, 0.27 + h * 0.36 + n(x, y) * 0.07, 0.4 + h * 0.18]; });
}
{ // 9 checkering for grips: pointed diamonds
  const g = fbm(91, 24, 3);
  layer(4.5, (x, y) => { const c = N / 32, u = Math.abs((((x + y) / c) % 1) - 0.5) * 2, v = Math.abs((((((x - y) / c) % 1) + 1) % 1) - 0.5) * 2, h = Math.min(1 - u, 1 - v); return [smooth(0, 0.8, h) * 0.8, 0.38 + smooth(0, 0.6, h) * 0.15 + g(x, y) * 0.04, 0.42 + h * 0.18]; });
}
{ // 10 bark: deep plates along the trunk
  const w = fbm(101, 6, 4, 0.55, 2), c = cellular(102, 12, 4), g = fbm(103, 40, 3, 0.7, 10);
  layer(6, (x, y) => { const [d1, d2] = c(x + w(x, y) * 40, y + w(y, x) * 26), gap = smooth(0.26, 0.02, d2 - d1); return [-gap * 1.1 + g(x, y) * 0.3 + (0.6 - d1) * 0.3, 0.54 - gap * 0.26 + g(x, y) * 0.13, 0.42 - gap * 0.12]; });
}
{ // 11 snow and ice: soft drifts, sparkling grain
  const a = fbm(111, 3, 4), g = fbm(112, 128, 1), f = fbm(113, 20, 3);
  layer(3, (x, y) => [a(x, y) * 1.1 + g(x, y) * 0.1 + f(x, y) * 0.16, 0.51 + a(x, y) * 0.05 + f(x, y) * 0.025, 0.5 + g(x, y) * 0.35]);
}
{ // 12 leaves
  const H = field(), T = field(), r = rng(121);
  for (let k = 0; k < 900; k++) {
    const cx = r() * N, cy = r() * N, a = r() * 6.283, L = 14 + r() * 13, W = L * 0.42, top = k / 900, tone = 0.4 + r() * 0.2, ca = Math.cos(a), sa = Math.sin(a);
    for (let j = -30; j <= 30; j++) for (let i = -30; i <= 30; i++) {
      const u = (i * ca + j * sa) / L, v = (-i * sa + j * ca) / W, d = Math.abs(v) - (1 - u * u);
      if (Math.abs(u) > 1 || d > 0) continue;
      const n = wrap(Math.floor(cy) + j) * N + wrap(Math.floor(cx) + i);
      H[n] = top + (1 - Math.abs(v)) * 0.25; T[n] = tone * (0.72 + 0.4 * Math.min(1, -d)) * (Math.abs(v) < 0.09 ? 1.18 : 1);
    }
  }
  layer(3, (x, y, i) => [H[i], T[i] || 0.2, 0.52]);
}
{ // 13 hull panels: seams, rivets, vents
  const b = rows(2, 3, 2.2, 5, 0.5), g = fbm(131, 5, 4), s = strokes(field(), 132, 40, 60, 0.5, 0.4, 3);
  layer(3, (x, y, i) => { const [sd, id, lx, ly] = b(x, y), m = smooth(1.2, -1.2, sd), px = Math.abs(Math.abs(lx) * 256 - 112), py = Math.abs(Math.abs(ly) * 170.67 - 70), rivet = smooth(4.5, 3, Math.hypot(px, py)), vent = id % 3 === 1 && Math.abs(lx) < 0.25 && Math.abs(ly) < 0.22 ? smooth(0.3, 0.7, Math.abs(Math.sin(ly * 46))) : 0; return [m * 0.6 + rivet * 0.35 - vent * 0.5 + g(x, y) * 0.04, lerp(0.24, 0.5 + ((id * 7) % 5 - 2) * 0.018 + g(x, y) * 0.05 + s[i] * 0.05, m) - vent * 0.15, 0.52 + g(x, y) * 0.16 - (1 - m) * 0.2]; });
}
{ // 14 planks: boards side by side along V, nailed
  const fine = fbm(141, 64, 3, 0.7, 2), warp = fbm(142, 4, 3, 0.5, 1), r = rng(143), v = Array.from({ length: 6 }, () => [r(), r()]);
  layer(4, (x, y) => { const w = N / 6, b = Math.floor(x / w), lx = x - b * w, gap = smooth(3.2, 1, Math.min(lx, w - lx)), off = v[b][1] * N, ring = Math.pow(0.5 + 0.5 * Math.sin(((lx + warp(x + off, y) * 26 + v[b][0] * 40) / w) * Math.PI * 6), 2), f = fine(x + off, y), end = smooth(2.4, 0.8, Math.abs(y - off)), nail = smooth(3.6, 2.4, Math.min(Math.hypot(lx - 14, wrap(y - off - 16) ), Math.hypot(lx - w + 14, wrap(y - off - 16)))); return [(1 - gap) * (1 - end) * 0.7 + v[b][0] * 0.12 + f * 0.2 - ring * 0.1 - nail * 0.2, lerp(0.55 + (v[b][0] - 0.5) * 0.14 - ring * 0.12 + f * 0.1, 0.17, Math.max(gap, end)) - nail * 0.25, 0.48 + f * 0.1 - gap * 0.2]; });
}
{ // 15 rubber and leather: small irregular pebbles
  const c = cellular(151, 44), g = fbm(152, 5, 4);
  layer(3, (x, y) => { const [d1, d2] = c(x, y), h = smooth(0, 0.35, d2 - d1); return [h * 0.45 + g(x, y) * 0.2, 0.44 + h * 0.07 + g(x, y) * 0.08, 0.44 + h * 0.12 + g(x, y) * 0.1]; });
}

{ // 16 leather: fine creased grain with worn high spots
  const c = cellular(161, 70, 70, 1), big = fbm(162, 4, 4), w = fbm(163, 9, 3), s = strokes(field(), 164, 130, 46, 0.7, 0.3, 1.3, 0.7);
  layer(2.6, (x, y, i) => { const [d1, d2] = c(x + w(x, y) * 16, y + w(y, x) * 16), h = smooth(0, 0.4, d2 - d1); return [h * 0.3 + big(x, y) * 0.35 - s[i] * 0.4, 0.46 + h * 0.05 + big(x, y) * 0.1 - s[i] * 0.05, 0.47 + h * 0.08 + big(x, y) * 0.22 - s[i] * 0.12]; });
}
{ // 17 webbing: ribbed nylon straps, ribs across V
  const g = fbm(171, 40, 2), n = 40;
  layer(4, (x, y) => { const row = Math.floor((y * n) / N), t = ((y * n) / N) % 1, u = (((x * n * 0.5) / N) + (row % 2) * 0.5) % 1; const rib = Math.sin(t * Math.PI), tw = Math.sin(u * Math.PI); return [rib * 0.6 + tw * 0.25, 0.42 + rib * 0.1 + tw * 0.05 + g(x, y) * 0.05, 0.42 + rib * 0.08]; });
}
{ // 18 knit: columns of V stitches
  const g = fbm(181, 12, 3), n = 26;
  layer(5, (x, y) => { const c = (x * n) / N, u = c % 1 - 0.5, v = ((y * n * 0.9) / N * (Math.round(n * 0.9) / (n * 0.9)) + Math.abs(u) * 1.1) % 1; const h = Math.pow(Math.sin(v * Math.PI), 0.7) * Math.pow(Math.max(0, Math.cos((Math.abs(u) - 0.25) * Math.PI * 1.7)), 0.8); return [h * 0.9 + g(x, y) * 0.15, 0.4 + h * 0.17 + g(x, y) * 0.05, 0.36 + h * 0.06]; });
}
{ // 19 ripstop: tight nylon weave with a square grid of thicker threads, slightly creased
  const fold = fbm(191, 3, 4, 0.55), n = 96, big = 12;
  layer(3, (x, y) => { const a = Math.floor((x * n) / N) + Math.floor((y * n) / N), h = a % 2 ? Math.abs(Math.sin((x * n * Math.PI) / N)) : Math.abs(Math.sin((y * n * Math.PI) / N)); const gx = Math.abs((((x * big) / N) % 1) - 0.5), gy = Math.abs((((y * big) / N) % 1) - 0.5), rib = Math.max(smooth(0.06, 0.02, gx), smooth(0.06, 0.02, gy)); return [h * 0.18 + rib * 0.5 + fold(x, y) * 1.8, 0.46 + h * 0.06 + rib * 0.05 + fold(x, y) * 0.05, 0.45 + rib * 0.08]; });
}

const size = N * SHEET, out = Buffer.alloc(size * N * DOWN * 4);
layers.forEach(({ strength, H, T, G }, l) => {
  const h = (x, y) => H[wrap(y) * N + wrap(x)], ox = (l % SHEET) * N, oy = Math.floor(l / SHEET) * N;
  let mean = 0; for (const t of T) mean += t; mean /= N * N;
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const dx = (h(x + 1, y) - h(x - 1, y)) / 2, dy = (h(x, y + 1) - h(x, y - 1)) / 2, nx = -dx * strength, ny = dy * strength, k = Math.hypot(nx, ny, 1);
    const o = ((oy + y) * size + ox + x) * 4, i = y * N + x;
    out[o] = Math.round(clamp(T[i] + 0.5 - mean, 0, 1) * 255); // neutral on average, so paints keep their colour
    out[o + 1] = Math.round(127.5 + (127.5 * nx) / k);
    out[o + 2] = Math.round(127.5 + (127.5 * ny) / k);
    out[o + 3] = Math.round(clamp(G[i], 0, 1) * 255);
  }
});
writePng(path.join(OUT, 'Textures', 'details.png'), size, N * DOWN, 4, out);
