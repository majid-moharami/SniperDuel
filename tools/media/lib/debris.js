'use strict';
// Things that break and fall, the way it really sounds: not filtered clicks but hundreds of separate bodies. Every one is
// struck for a fraction of a millisecond, rings in a dozen unrelated modes that die at once (stone, wood) or later
// (metal), scrapes, bounces lower and sooner each time, and comes from its own place between the ears.
const { clamp, lerp } = require('./util');
const { SR, TAU, buf, filter, mixInto } = require('./synth');

const RATIOS = [1, 1.41, 1.87, 2.13, 2.76, 3.22, 3.95, 4.61, 5.4, 6.62, 7.9, 9.3];
/** q: how long it rings, hard: brightness of the touch in Hz, grit: share of crunch, unit: note of a body one metre long. */
const STUFF = {
  brick: { q: 9, hard: 3600, grit: 1.1, unit: 230 },
  stone: { q: 7, hard: 2600, grit: 1.4, unit: 250 },
  tile: { q: 24, hard: 7000, grit: 0.6, unit: 300 },
  metal: { q: 60, hard: 5200, grit: 0.5, unit: 260 },
  wood: { q: 10, hard: 2100, grit: 0.45, unit: 210 },
};

/** Two ears that take single sounds at a place: pan -1 .. 1, a little later and duller on the far side. */
const stage = (sec) => [buf(sec), buf(sec)];
function put(ears, x, t, amp, pan) {
  const a = (clamp(pan, -1, 1) + 1) * Math.PI / 4;
  mixInto(ears[0], x, t + Math.max(0, pan) * 0.0005, amp * Math.cos(a) * 1.3);
  mixInto(ears[1], x, t + Math.max(0, -pan) * 0.0005, amp * Math.sin(a) * 1.3);
}

/** One touch. size in metres, force 0 .. 1 also makes it brighter. */
function touch(r, size, force, stuff) {
  const s = STUFF[stuff], f0 = (s.unit / size) * (0.8 + 0.45 * r()), hard = s.hard * (0.35 + 0.8 * force), out = buf(Math.min(0.35, 0.02 + (s.q * 5) / (Math.PI * f0)));
  for (const k of RATIOS) {
    const f = f0 * k * (0.94 + 0.12 * r()); if (f > 15000) break;
    const tau = Math.max(0.0012, (s.q * (0.7 + 0.6 * r())) / (Math.PI * f)), g = ((0.35 + 0.65 * r()) / (1 + (f / hard) ** 2)) / Math.sqrt(k), ph = r() * TAU, n = Math.min(out.length, Math.round(tau * 6 * SR));
    for (let i = 0; i < n; i++) { const t = i / SR; out[i] += g * Math.sin(TAU * f * t + ph) * Math.exp(-t / tau) * Math.min(1, i / 9); }
  }
  // Crunch: the surfaces crush each other in many tiny breaks.
  const n = Math.round(SR * (0.004 + 0.05 * size) * 5), b = new Float64Array(n), tau = 0.0025 + 0.03 * size; let gate = 1;
  for (let i = 0; i < n; i++) { if (i % 23 === 0) gate = r() < 0.55 ? 0.15 : 0.5 + r(); b[i] = (r() * 2 - 1) * gate * Math.exp(-i / SR / tau); }
  mixInto(out, filter(filter(b, 'lp', hard * 1.5), 'hp', Math.min(1500, f0 * 0.6)), 0, s.grit * 1.2);
  return out;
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
function tumble(ears, r, { t, size, amp, stuff = 'brick', pan = 0, bounces = 3 }) {
  let gap = 0.09 + 0.16 * r(), g = amp;
  for (let k = 0; k <= bounces; k++) {
    put(ears, touch(r, size * (0.85 + 0.3 * r()), clamp(g / amp) * (0.6 + 0.4 * r()), stuff), t, g, pan);
    if (size > 0.13) put(ears, thud(r, size), t, g * Math.min(1.6, size * 4), pan * 0.4);
    t += gap * (0.8 + 0.4 * r()); gap *= 0.45 + 0.2 * r(); g *= 0.3 + 0.25 * r(); pan += (r() - 0.5) * 0.2;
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
