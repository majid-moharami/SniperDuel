'use strict';
// Real-sounding places: impulse responses built from band-wise decaying noise and scattered echoes, applied by
// convolution. Also stereo writing and the limiter that makes loud things sound loud.
const fs = require('fs');
const path = require('path');
const { OUT, clamp } = require('./util');
const { SR, buf, filter, mixInto, looped } = require('./synth');

function fft(re, im, inverse) {
  const n = re.length;
  for (let i = 1, j = 0; i < n; i++) { let b = n >> 1; for (; j & b; b >>= 1) j ^= b; j ^= b; if (i < j) { let t = re[i]; re[i] = re[j]; re[j] = t; t = im[i]; im[i] = im[j]; im[j] = t; } }
  for (let len = 2; len <= n; len <<= 1) {
    const a = ((inverse ? 2 : -2) * Math.PI) / len, half = len >> 1, wc = new Float64Array(half), ws = new Float64Array(half);
    for (let k = 0; k < half; k++) { wc[k] = Math.cos(a * k); ws[k] = Math.sin(a * k); }
    for (let i = 0; i < n; i += len) for (let k = 0; k < half; k++) {
      const u = i + k, v = u + half, tr = re[v] * wc[k] - im[v] * ws[k], ti = re[v] * ws[k] + im[v] * wc[k];
      re[v] = re[u] - tr; im[v] = im[u] - ti; re[u] += tr; im[u] += ti;
    }
  }
}

/** Convolution, cut to the length of x (or `length` samples). */
function convolve(x, h, length = x.length) {
  let n = 1; while (n < x.length + h.length) n <<= 1;
  const re = new Float64Array(n), im = new Float64Array(n); // two real signals at once
  re.set(x); im.set(h);
  fft(re, im);
  const pr = new Float64Array(n), pi = new Float64Array(n);
  for (let k = 0; k < n; k++) {
    const j = (n - k) & (n - 1), xr = (re[k] + re[j]) / 2, xi = (im[k] - im[j]) / 2, hr = (im[k] + im[j]) / 2, hi = (re[j] - re[k]) / 2;
    pr[k] = xr * hr - xi * hi; pi[k] = xr * hi + xi * hr;
  }
  fft(pr, pi, true);
  const y = new Float64Array(length);
  for (let i = 0; i < Math.min(length, n); i++) y[i] = pr[i] / n;
  return y;
}

/**
 * The echo of a place for one ear. rt: decay time (to -60 dB) at 125 Hz .. 8 kHz, one per octave.
 * slaps: [seconds, level, width, brightness Hz], single echoes off walls or cliffs, themselves smeared.
 */
function place(r, { len, rt, level = [1, 1, 1, 0.9, 0.7, 0.5, 0.3], build = 0.02, pre = 0.004, slaps = [], skew = 0 }) {
  const n = Math.round(len * SR), y = new Float64Array(n), white = () => { const b = new Float64Array(n); for (let i = 0; i < n; i++) b[i] = r() * 2 - 1; return b; };
  rt.forEach((t60, o) => {
    const b = filter(white(), 'bp', 125 * 2 ** o, 1.1), k = 6.9 / t60;
    for (let i = 0; i < n; i++) { const t = i / SR - pre; if (t > 0) y[i] += b[i] * level[o] * Math.exp(-k * t) * (1 - Math.exp(-t / build)); }
  });
  for (const [t, g, width, bright] of slaps) {
    const at = t * (1 + skew * (r() - 0.5)), b = new Float64Array(Math.round(width * 8 * SR));
    for (let i = 0; i < b.length; i++) { const s = i / SR; b[i] = (r() * 2 - 1) * (r() < 0.35 ? 1.8 : 0.35) * Math.min(1, s / (width * 0.4)) * Math.exp(-s / width); }
    mixInto(y, filter(b, 'lp', bright), at, g * (0.8 + 0.4 * r()));
  }
  let e = 0; for (const v of y) e += v * v;
  const g = 1 / Math.sqrt(e || 1);
  return y.map((v) => v * g);
}

/** [left, right] of a mono signal in a place. */
const inPlace = (x, r, o, wet, dry = 1) => [0, 1].map(() => { const w = convolve(x, place(r, { skew: 0.12, ...o })); return x.map((v, i) => v * dry + w[i] * wet); });

/** Brick-wall style limiter on both ears together: fast grip, slow release, so the tail swells up behind the crack. */
function limit(ears, { drive = 4, release = 0.14, knee = 0.5 } = {}) {
  let top = 1e-9; for (const e of ears) for (const v of e) top = Math.max(top, Math.abs(v));
  const n = ears[0].length, out = ears.map(() => new Float64Array(n)), fall = Math.exp(-1 / (release * SR));
  let env = 0;
  for (let i = 0; i < n; i++) {
    let p = 0; for (const e of ears) p = Math.max(p, Math.abs(e[i])); p = (p / top) * drive;
    env = p > env ? env + (p - env) * 0.35 : p + (env - p) * fall;
    const g = env > knee ? (knee + (1 - knee) * (1 - Math.exp(-(env - knee) / (1 - knee)))) / env : 1;
    ears.forEach((e, c) => { out[c][i] = Math.tanh((e[i] / top) * drive * g * 1.15); });
  }
  return out;
}

/** Writes 16-bit stereo. `half` halves the sample rate (ambiences). */
function writeStereo(name, ears, { peak = -1.5, loop = false, fade = 0.2, half = false } = {}) {
  let y = ears.map((x) => { const f = (s) => { const h = filter(s, 'hp', 24); return half ? filter(filter(h, 'lp', 9200), 'lp', 9200) : h; }; return loop ? looped(x, f) : f(x); });
  if (!loop) { const n = y[0].length, m = Math.round(n * fade); for (const e of y) for (let i = 0; i < m; i++) e[n - 1 - i] *= 0.5 - 0.5 * Math.cos((Math.PI * i) / m); for (const e of y) for (let i = 0; i < 6; i++) e[i] *= i / 6; }
  if (half) y = y.map((e) => Float64Array.from({ length: Math.floor(e.length / 2) }, (_, i) => e[i * 2]));
  let top = 1e-12; for (const e of y) for (const v of e) top = Math.max(top, Math.abs(v));
  const g = 10 ** (peak / 20) / top, n = y[0].length, rate = half ? SR / 2 : SR, b = Buffer.alloc(44 + n * 4);
  b.write('RIFF', 0); b.writeUInt32LE(36 + n * 4, 4); b.write('WAVEfmt ', 8); b.writeUInt32LE(16, 16); b.writeUInt16LE(1, 20); b.writeUInt16LE(2, 22);
  b.writeUInt32LE(rate, 24); b.writeUInt32LE(rate * 4, 28); b.writeUInt16LE(4, 32); b.writeUInt16LE(16, 34); b.write('data', 36); b.writeUInt32LE(n * 4, 40);
  for (let i = 0; i < n; i++) { b.writeInt16LE(Math.round(clamp(y[0][i] * g, -1, 1) * 32767), 44 + i * 4); b.writeInt16LE(Math.round(clamp(y[1][i] * g, -1, 1) * 32767), 46 + i * 4); }
  const dir = path.join(OUT, 'Audio'); fs.mkdirSync(dir, { recursive: true });
  fs.writeFileSync(path.join(dir, `${name}.wav`), b);
}

module.exports = { convolve, place, inPlace, limit, writeStereo };
