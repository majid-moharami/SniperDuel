'use strict';
// Pictures of sounds, to check them without ears: node look.js out.png name... (spectrogram, 60 Hz to 16 kHz, log scale)
// and the level over time in dB.
const fs = require('fs'), path = require('path');
const { OUT, writePng, clamp } = require('./lib/util');
const [file, ...names] = process.argv.slice(2);
const W = 300, H = 150, N = 1024, cols = Math.min(4, names.length), rows = Math.ceil(names.length / cols), img = Buffer.alloc(cols * (W + 6) * rows * (H + 6) * 3), IW = cols * (W + 6);
const read = (n) => { const b = fs.readFileSync(path.join(OUT, 'Audio', n + '.wav')), c = b.readUInt16LE(22), rate = b.readUInt32LE(24), len = (b.length - 44) / 2 / c; return { rate, x: Float64Array.from({ length: len }, (_, i) => b.readInt16LE(44 + i * 2 * c) / 32768) }; };
const hot = (v) => [clamp(v * 3), clamp(v * 3 - 1), clamp(v < 0.4 ? v * 1.2 : v * 3 - 2)].map((c) => Math.round(c * 255));
names.forEach((name, k) => {
  const { x, rate } = read(name), ox = (k % cols) * (W + 6), oy = Math.floor(k / cols) * (H + 6), hop = x.length / W;
  for (let c = 0; c < W; c++) {
    const at = Math.floor(c * hop) - 200, re = new Float64Array(N), im = new Float64Array(N);
    for (let i = 0; i < N; i++) re[i] = (x[at + i] || 0) * (0.5 - 0.5 * Math.cos((2 * Math.PI * i) / N));
    for (let i = 1, j = 0; i < N; i++) { let b = N >> 1; for (; j & b; b >>= 1) j ^= b; j ^= b; if (i < j) { [re[i], re[j]] = [re[j], re[i]]; } }
    for (let len = 2; len <= N; len <<= 1) for (let i = 0; i < N; i += len) for (let q = 0; q < len / 2; q++) { const a = (-2 * Math.PI * q) / len, cs = Math.cos(a), s = Math.sin(a), u = i + q, v = u + len / 2, tr = re[v] * cs - im[v] * s, ti = re[v] * s + im[v] * cs; re[v] = re[u] - tr; im[v] = im[u] - ti; re[u] += tr; im[u] += ti; }
    for (let y = 0; y < H; y++) {
      const f = 60 * (16000 / 60) ** (1 - y / H), bin = clamp((f / rate) * N, 0, N / 2 - 1), i = Math.floor(bin), t = bin - i, p = Math.hypot(re[i], im[i]) * (1 - t) + Math.hypot(re[i + 1], im[i + 1]) * t;
      const [r, g, b] = hot(clamp((20 * Math.log10(p + 1e-6) + 45) / 85)), o = ((oy + y) * IW + ox + c) * 3; img[o] = r; img[o + 1] = g; img[o + 2] = b;
    }
  }
  const level = (t, d = 0.02) => { const a = Math.floor(t * rate), n = Math.floor(d * rate); let e = 0; for (let i = a; i < a + n; i++) e += (x[i] || 0) ** 2; return (10 * Math.log10(e / n + 1e-9)).toFixed(0); };
  console.log(name.padEnd(18), (x.length / rate).toFixed(2) + 's', [0, 0.05, 0.1, 0.2, 0.35, 0.6, 1, 1.5, 2].filter((t) => t < x.length / rate - 0.03).map((t) => `${t}:${level(t)}`).join(' '));
});
writePng(file, IW, rows * (H + 6), 3, img);
