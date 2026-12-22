'use strict';
// Small offline synthesis toolkit. Signals are Float64Array at 44.1 kHz; times are in seconds.
const fs = require('fs');
const path = require('path');
const { OUT, clamp } = require('./util');

const SR = 44100;
const TAU = Math.PI * 2;
const buf = (sec) => new Float64Array(Math.round(sec * SR));
const midi = (m) => 440 * 2 ** ((m - 69) / 12);
const valueAt = (v, t) => (typeof v === 'function' ? v(t) : v);

/** State-variable filter with an optionally moving cutoff. type: lp | hp | bp (unity peak). */
function filter(x, type, cutoff, q = 0.707) {
  const y = new Float64Array(x.length), k = 1 / q, moving = typeof cutoff === 'function';
  let s1 = 0, s2 = 0, g = 0, a1 = 0;
  for (let i = 0; i < x.length; i++) {
    if (i === 0 || (moving && i % 16 === 0)) {
      g = Math.tan((Math.PI * clamp(valueAt(cutoff, i / SR), 10, SR * 0.45)) / SR);
      a1 = 1 / (1 + g * (g + k));
    }
    const v3 = x[i] - s2, v1 = a1 * (s1 + g * v3), v2 = s2 + g * v1;
    s1 = 2 * v1 - s1;
    s2 = 2 * v2 - s2;
    y[i] = type === 'lp' ? v2 : type === 'bp' ? k * v1 : x[i] - k * v1 - v2;
  }
  return y;
}

function mixInto(out, src, at = 0, gain = 1, loop = false) {
  const o = Math.round(at * SR), n = out.length;
  for (let i = 0; i < src.length; i++) {
    let j = o + i;
    if (loop) j %= n; else if (j >= n) break;
    if (j >= 0) out[j] += src[i] * gain;
  }
  return out;
}

const shape = (t, attack, decay) => (t < attack ? t / attack : Math.exp(-(t - attack) / decay));

/** Filtered noise burst. */
function burst(out, r, { t = 0, attack = 0.0004, decay, amp = 1, type = 'bp', f, q = 0.8, len }) {
  const b = buf(len || attack + decay * 7);
  for (let i = 0; i < b.length; i++) b[i] = r() * 2 - 1;
  const y = filter(b, type, f, q);
  for (let i = 0; i < y.length; i++) y[i] *= shape(i / SR, attack, decay) * Math.min(1, (y.length - i) / 200);
  return mixInto(out, y, t, amp);
}

/** Decaying sine partials: [frequency, decay seconds, amplitude]. */
function modes(out, t, list, amp = 1, attack = 0.0005) {
  for (const [f, d, a] of list) {
    if (f > SR * 0.45) continue;
    const b = buf(attack + d * 7);
    for (let i = 0; i < b.length; i++) b[i] = a * Math.sin((TAU * f * i) / SR) * shape(i / SR, attack, d);
    mixInto(out, b, t, amp);
  }
  return out;
}

/** Sine whose pitch falls from f0 to f1. */
function drop(out, { t = 0, f0, f1, fall, attack = 0.001, decay, amp = 1 }) {
  const b = buf(attack + decay * 7);
  let p = 0;
  for (let i = 0; i < b.length; i++) {
    const s = i / SR;
    p += (TAU * (f1 + (f0 - f1) * Math.exp(-s / fall))) / SR;
    b[i] = Math.sin(p) * shape(s, attack, decay);
  }
  return mixInto(out, b, t, amp);
}

function drive(x, amount) {
  const y = new Float64Array(x.length), n = Math.tanh(amount);
  let peak = 1e-9;
  for (const v of x) peak = Math.max(peak, Math.abs(v));
  for (let i = 0; i < x.length; i++) y[i] = Math.tanh((x[i] / peak) * amount) / n;
  return y;
}

function allpass(x, delay, g) {
  const line = new Float64Array(delay), y = new Float64Array(x.length);
  for (let i = 0; i < x.length; i++) {
    const d = line[i % delay], v = x[i] + d * g;
    line[i % delay] = v;
    y[i] = d - v * g;
  }
  return y;
}
const diffuse = (x) => [[113, 0.6], [337, 0.6], [241, 0.55], [571, 0.5]].reduce((s, [d, g]) => allpass(s, d, g), x);

/** Damped comb reverb, wet signal only. */
function reverb(x, seconds, damp = 0.35) {
  const y = new Float64Array(x.length);
  for (const d of [1553, 1733, 1879, 2069, 2251, 2393]) {
    const line = new Float64Array(d), g = 10 ** ((-3 * d) / SR / seconds);
    let lp = 0;
    for (let i = 0; i < x.length; i++) {
      const v = line[i % d];
      lp = v * (1 - damp) + lp * damp;
      line[i % d] = x[i] + lp * g;
      y[i] += v / 6;
    }
  }
  return allpass(allpass(y, 225, 0.6), 556, 0.6);
}

/** Runs a causal effect over two loop passes and keeps the second, so state wraps cleanly. */
function looped(x, effect) {
  const two = new Float64Array(x.length * 2);
  two.set(x);
  two.set(x, x.length);
  return effect(two).slice(x.length);
}

/** Plucked string (Karplus-Strong with fractional tuning). */
function pluck(r, freq, len, { t60 = 2, bright = 0.5, tone = 3000, pick = 0.18, release = 0.05 } = {}) {
  const y = buf(len), period = SR / freq, b = 0.5 * (1 - bright);
  let L = Math.floor(period - b), frac = period - b - L;
  if (frac < 0.1) { frac += 1; L--; }
  const c = (1 - frac) / (1 + frac), g = 10 ** (-3 / freq / t60);
  let ex = new Float64Array(L + 1);
  let mean = 0;
  for (let i = 0; i < ex.length; i++) { ex[i] = r() * 2 - 1; mean += ex[i] / ex.length; }
  ex = filter(ex.map((v) => v - mean), 'lp', tone);
  const off = Math.max(1, Math.round(L * pick));
  let apIn = 0, apOut = 0;
  for (let i = 0; i < y.length; i++) {
    const d0 = i > L ? y[i - L] : 0, d1 = i > L + 1 ? y[i - L - 1] : 0;
    const s = g * ((1 - b) * d0 + b * d1);
    apOut = c * s + apIn - c * apOut;
    apIn = s;
    y[i] = apOut + (i < ex.length ? (ex[i] - (i >= off ? ex[i - off] : 0) * 0.8) * Math.min(1, i / 12) : 0);
  }
  const rel = Math.round(release * SR);
  for (let i = 0; i < rel; i++) y[y.length - 1 - i] *= i / rel;
  return y;
}

/** Additive brass-like tone; brightness follows the attack. */
function brass(freq, len, { bright = 0.6, attack = 0.03, release = 0.12, vib = 0.004 } = {}) {
  const y = buf(len + release), H = Math.min(18, Math.floor(9000 / freq));
  for (const det of [0.998, 1.0025]) {
    let p = det * 3;
    for (let i = 0; i < y.length; i++) {
      const t = i / SR;
      p += (TAU * freq * det * (1 + vib * clamp((t - 0.25) * 4) * Math.sin(TAU * 5.4 * t))) / SR;
      const e = Math.min(1, t / attack) * (t > len ? Math.max(0, 1 - (t - len) / release) ** 2 : 1) * (0.78 + 0.22 * Math.exp(-t / 0.12));
      const roll = Math.exp(-(1.25 - bright * e));
      let s = 0, a = 1;
      for (let h = 1; h <= H; h++) { s += a * Math.sin(p * h); a *= roll; }
      y[i] += s * e * 0.5;
    }
  }
  return y;
}

/** Soft bell / vibraphone tone. */
function bell(freq, decay, { attack = 0.002, sparkle = 0.35 } = {}) {
  const y = buf(attack + decay * 7);
  modes(y, 0, [[freq, decay, 1], [freq * 2.001, decay * 0.6, 0.3], [freq * 3.0, decay * 0.35, sparkle * 0.6], [freq * 5.41, decay * 0.18, sparkle * 0.4]], 1, attack);
  return y;
}

/** Removes DC, optionally soft-limits, fades, normalises to `peak` dBFS and writes 16-bit mono. */
function writeWav(name, x, { peak = -2, loop = false, fade = 0.15, seconds, press = 0 } = {}) {
  let y = loop ? looped(x, (s) => filter(s, 'hp', 22)) : filter(x, 'hp', 22);
  if (press) y = drive(y, press); // rounds off a lone transient so the body is audible at equal peak
  if (seconds) y = y.slice(0, Math.round(seconds * SR));
  if (!loop) {
    const inN = 12, outN = Math.round(y.length * fade);
    for (let i = 0; i < inN; i++) y[i] *= i / inN;
    for (let i = 0; i < outN; i++) y[y.length - 1 - i] *= 0.5 - 0.5 * Math.cos((Math.PI * i) / outN);
  }
  let top = 1e-12;
  for (const v of y) top = Math.max(top, Math.abs(v));
  const g = 10 ** (peak / 20) / top, b = Buffer.alloc(44 + y.length * 2);
  b.write('RIFF', 0); b.writeUInt32LE(36 + y.length * 2, 4); b.write('WAVEfmt ', 8); b.writeUInt32LE(16, 16);
  b.writeUInt16LE(1, 20); b.writeUInt16LE(1, 22); b.writeUInt32LE(SR, 24); b.writeUInt32LE(SR * 2, 28);
  b.writeUInt16LE(2, 32); b.writeUInt16LE(16, 34); b.write('data', 36); b.writeUInt32LE(y.length * 2, 40);
  for (let i = 0; i < y.length; i++) b.writeInt16LE(Math.round(y[i] * g * 32767), 44 + i * 2);
  const dir = path.join(OUT, 'Audio');
  fs.mkdirSync(dir, { recursive: true });
  fs.writeFileSync(path.join(dir, `${name}.wav`), b);
}

module.exports = { SR, TAU, buf, midi, filter, mixInto, shape, burst, modes, drop, drive, diffuse, reverb, looped, pluck, brass, bell, writeWav };
