'use strict';
// Things that break and fall. A stone or brick has no note: it crushes. So every touch is a handful of tiny contacts of
// coloured noise that are over in a few thousandths of a second, dull and heavy for big pieces. Never build these from
// ringing sines: players hear a click of plastic at once (feedback of 2026-12-25; verify.js measures it).
const { clamp, lerp } = require('./util');
const { SR, TAU, buf, filter, mixInto, burst } = require('./synth');

/** Bands of noise: [centre Hz, sharpness, decay in seconds, level]. grit: share of crumbs, dull: nothing above this. */
const STUFF = {
  brick: { bands: [[210, 0.7, 0.020, 1.5], [720, 0.55, 0.0085, 1.1], [2100, 0.5, 0.0035, 0.42]], grit: 0.5, dull: 5200 },
  stone: { bands: [[150, 0.7, 0.026, 1.8], [520, 0.55, 0.011, 1.1], [1500, 0.5, 0.004, 0.36]], grit: 0.65, dull: 4300 },
  wood: { bands: [[190, 1.5, 0.026, 1.3], [560, 1.3, 0.013, 1.2], [1650, 0.7, 0.0045, 0.5]], grit: 0.22, dull: 5000 },
  metal: { bands: [[260, 0.7, 0.03, 0.9], [1100, 0.5, 0.012, 0.7], [3200, 0.5, 0.005, 0.4]], grit: 0.3, dull: 7500, sheet: true },
};

/** Two ears that take single sounds at a place: pan -1 .. 1, a little later and duller on the far side. */
const stage = (sec) => [buf(sec), buf(sec)];
function put(ears, x, t, amp, pan) {
  const a = (clamp(pan, -1, 1) + 1) * Math.PI / 4;
  mixInto(ears[0], x, t + Math.max(0, pan) * 0.0005, amp * Math.cos(a) * 1.3);
  mixInto(ears[1], x, t + Math.max(0, -pan) * 0.0005, amp * Math.sin(a) * 1.3);
}

/** One touch. size in metres: big is lower and longer. force 0 .. 1 also makes it brighter. */
function touch(r, size, force, stuff) {
  const s = STUFF[stuff], low = (0.2 / size) ** 0.45 * (0.85 + 0.3 * r()), slow = (size / 0.2) ** 0.4, span = 0.003 + 0.045 * Math.min(size, 0.6), contacts = 2 + Math.floor(r() * 5);
  const out = buf(0.05 + span + 0.16 * slow + (s.sheet ? 0.25 : 0));
  for (let c = 0; c < contacts; c++) { // it never lands on one point only
    const at = c ? span * r() ** 1.4 : 0, g = c ? 0.25 + 0.5 * r() : 1;
    for (const [f, q, d, a] of s.bands) burst(out, r, { t: at, attack: 0.0003 + 0.0006 * r(), decay: d * slow * (0.7 + 0.6 * r()), amp: g * a * (f > 1000 ? 0.4 + 0.6 * force : 1), type: 'bp', f: Math.min(9000, f * low * (0.8 + 0.4 * r())), q });
  }
  const crumbs = Math.round(26 * s.grit * (0.5 + r())); // it crushes
  for (let k = 0; k < crumbs; k++) burst(out, r, { t: 0.001 + (span + 0.03 * slow) * r() ** 1.3, decay: 0.0006 + 0.0016 * r(), amp: s.grit * 0.7 * r() ** 1.5, type: 'bp', f: 900 + 3200 * r(), q: 0.6 });
  if (s.sheet) for (let k = 0; k < 80; k++) { // sheet metal: so many modes that none of them stands out
    const f = 180 * 40 ** r(), tau = (0.012 + 0.05 * r()) * (500 / (f + 500)) ** 0.35 * slow, ph = r() * TAU, g = 0.05 * (0.3 + r()) * (f > 2500 ? 0.35 : 1), n = Math.min(out.length, Math.round(tau * 6 * SR));
    for (let i = 0; i < n; i++) out[i] += g * Math.sin((TAU * f * i) / SR + ph) * Math.exp(-i / SR / tau) * Math.min(1, i / 20);
  }
  return filter(out, 'lp', s.dull * (0.55 + 0.45 * force), 0.6);
}

/** Weight arriving on the ground: a short push of low noise, no note. */
function thud(r, size, low = 95) {
  const n = Math.round(SR * 0.32), b = new Float64Array(n), tau = 0.022 + 0.05 * size;
  for (let i = 0; i < n; i++) b[i] = (r() * 2 - 1) * Math.min(1, i / 60) * Math.exp(-i / SR / tau);
  const y = filter(filter(b, 'lp', low * 1.9), 'lp', low * 2.6), w = Math.round(SR * (0.005 + 0.006 * size));
  for (let i = 0; i < n; i++) y[i] = y[i] * 5 + (i < w * 2 ? Math.sin((Math.PI * i) / w) * 0.5 : 0);
  return y;
}

/** A body falls, bounces a few times and lies still. */
function tumble(ears, r, { t, size, amp, stuff = 'brick', pan = 0, bounces = 2 }) {
  let gap = 0.09 + 0.16 * r(), g = amp;
  for (let k = 0; k <= bounces; k++) {
    put(ears, touch(r, size * (0.85 + 0.3 * r()), clamp(g / amp) * (0.6 + 0.4 * r()), stuff), t, g, pan);
    if (size > 0.13) put(ears, thud(r, size), t, g * Math.min(1.6, size * 4), pan * 0.4);
    t += gap * (0.8 + 0.4 * r()); gap *= 0.45 + 0.2 * r(); g *= 0.2 + 0.2 * r(); pan += (r() - 0.5) * 0.2;
    if (gap < 0.012) break;
  }
}

/** Small pieces. when: () => seconds. */
function gravel(ears, r, { count, when, amp, stuff = 'stone', from = 0.012, to = 0.05, until = 9 }) {
  for (let i = 0; i < count; i++) {
    const t = when(), size = from * (to / from) ** (r() ** 1.7);
    if (t < until) tumble(ears, r, { t, size, amp: amp * (0.25 + 0.75 * r() ** 2) * Math.sqrt(size / to), stuff, pan: r() * 1.8 - 0.9, bounces: r() < 0.5 ? 1 : 2 });
  }
}

/** Air full of dust and gas: broad noise that heaves irregularly. Different for each ear, with a common core. */
function billow(ears, r, { t = 0, attack, decay, amp, from, to, fall, hp = 40, heave = 14, depth = 0.7, width = 0.5 }) {
  const n = Math.round((attack + decay * 7) * SR), core = new Float64Array(n), env = new Float64Array(n); let a = 1, b = 1, s = 1;
  for (let i = 0; i < n; i++) { core[i] = r() * 2 - 1; if (i % Math.round(SR / heave) === 0) { a = b; b = 1 - depth + depth * 2 * r(); } s = lerp(a, b, (i % Math.round(SR / heave)) / (SR / heave)); const u = i / SR; env[i] = s * (u < attack ? (u / attack) ** 1.5 : Math.exp(-(u - attack) / decay)) * Math.min(1, (n - i) / 400); }
  for (const e of ears) {
    const x = core.map((v) => v * (1 - width) + (r() * 2 - 1) * width);
    const y = filter(filter(x, 'lp', (q) => to + (from - to) * Math.exp(-q / fall), 0.6), 'hp', hp);
    for (let i = 0; i < n; i++) y[i] *= env[i];
    mixInto(e, y, t, amp);
  }
}

module.exports = { stage, put, touch, thud, tumble, gravel, billow };
