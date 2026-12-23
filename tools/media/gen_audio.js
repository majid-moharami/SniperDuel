'use strict';
// Synthesises every sound effect, the wind ambience and the menu loop. No samples are used.
const { rng, hashString, clamp, lerp, OUT } = require('./lib/util');
const S = require('./lib/synth');
const { SR, TAU, buf, midi, filter, mixInto, shape, burst, modes, drop, drive, diffuse, reverb, looped, pluck, brass, bell, writeWav } = S;

const sounds = {};
const only = process.argv.slice(2);
/** Registers a one-shot: draw(out, random) may return a replacement buffer. */
const def = (name, seconds, draw, opts = {}) => { sounds[name] = () => {
  const out = buf(seconds);
  writeWav(name, draw(out, rng(hashString(name))) || out, { ...opts, seconds });
}; };

// ---------------------------------------------------------------- weapons

function shot(o) {
  return (out, r) => {
    const n = out.length / SR;
    let dry = buf(n);
    burst(dry, r, { decay: o.crackDecay, amp: 1.5, type: 'hp', f: o.crackF, q: 0.7, attack: 0.0002 });
    burst(dry, r, { t: 0.0015, decay: 0.012, amp: 1.1, type: 'bp', f: o.crackF * 0.8, q: 0.9 });
    burst(dry, r, { t: 0.002, decay: o.bodyDecay, amp: 1.7, type: 'lp', f: (t) => o.bodyLo + (o.bodyHi - o.bodyLo) * Math.exp(-t / (o.bodyDecay * 0.7)), q: 0.8, attack: 0.001 });
    drop(dry, { f0: o.thumpHi, f1: o.thumpLo, fall: 0.035, decay: o.thumpDecay, amp: o.thump });
    dry = drive(dry, o.drive);
    mixInto(out, dry);
    // Reflections off nearby parapets and buildings: later taps are darker and more smeared.
    const report = diffuse(filter(dry, 'hp', 140));
    o.taps.forEach(([t, g], i) => mixInto(out, filter(i > 1 ? diffuse(report) : report, 'lp', o.tapF * 0.82 ** i), t, g));
    // Open-air rumble that closes down as it fades.
    burst(out, r, { t: 0.012, attack: 0.03, decay: o.tailDecay, amp: o.tail, type: 'lp', f: (t) => 220 + o.tailF * Math.exp(-t / 0.28), q: 0.6, len: n });
  };
}
def('shot_scout', 1.45, shot({ crackF: 2600, crackDecay: 0.005, bodyHi: 5200, bodyLo: 420, bodyDecay: 0.05, thumpHi: 190, thumpLo: 62, thumpDecay: 0.07, thump: 1.1, drive: 2.6, tapF: 3000, taps: [[0.085, 0.5], [0.15, 0.42], [0.24, 0.4], [0.36, 0.34], [0.52, 0.27], [0.72, 0.18], [0.93, 0.1]], tail: 1.1, tailF: 1900, tailDecay: 0.26 }), { fade: 0.35 });
def('shot_breaker', 1.8, shot({ crackF: 1700, crackDecay: 0.007, bodyHi: 3600, bodyLo: 240, bodyDecay: 0.085, thumpHi: 150, thumpLo: 42, thumpDecay: 0.15, thump: 2.1, drive: 3.4, tapF: 1900, taps: [[0.1, 0.5], [0.18, 0.45], [0.3, 0.4], [0.45, 0.34], [0.66, 0.26], [0.9, 0.18], [1.18, 0.11]], tail: 1.3, tailF: 1200, tailDecay: 0.36 }), { fade: 0.35 });
def('shot_hawk', 1.25, shot({ crackF: 4300, crackDecay: 0.006, bodyHi: 8500, bodyLo: 700, bodyDecay: 0.032, thumpHi: 260, thumpLo: 88, thumpDecay: 0.045, thump: 0.75, drive: 2.3, tapF: 4600, taps: [[0.07, 0.48], [0.125, 0.42], [0.2, 0.4], [0.31, 0.33], [0.45, 0.26], [0.6, 0.18], [0.78, 0.1]], tail: 0.95, tailF: 2900, tailDecay: 0.21 }), { fade: 0.35 });

// Viper: short, dry and snappy, so five in a row don't turn into mud.
def('shot_viper', 0.95, shot({ crackF: 3400, crackDecay: 0.004, bodyHi: 6400, bodyLo: 520, bodyDecay: 0.028, thumpHi: 230, thumpLo: 96, thumpDecay: 0.036, thump: 0.8, drive: 2.9, tapF: 3300, taps: [[0.06, 0.36], [0.11, 0.3], [0.18, 0.24], [0.28, 0.16], [0.41, 0.09]], tail: 0.6, tailF: 1700, tailDecay: 0.14 }), { fade: 0.25 });
// Longbow: an old hunting rifle, round and warm with a long valley echo.
def('shot_longbow', 2.1, shot({ crackF: 2100, crackDecay: 0.006, bodyHi: 4300, bodyLo: 330, bodyDecay: 0.07, thumpHi: 165, thumpLo: 54, thumpDecay: 0.11, thump: 1.6, drive: 2.2, tapF: 2300, taps: [[0.14, 0.4], [0.29, 0.42], [0.5, 0.36], [0.78, 0.3], [1.1, 0.2], [1.5, 0.12]], tail: 1.2, tailF: 1500, tailDecay: 0.42 }), { fade: 0.5 });
// Arc: a charge that snaps, then an electric zap falling in pitch.
def('shot_arc', 1.3, (out, r) => {
  let b = buf(1.3), p = 0, q = 0;
  for (let i = 0; i < b.length; i++) {
    const t = i / SR;
    const f = t < 0.05 ? 500 + 60000 * t * t * 8 : 90 + 2600 * Math.exp(-(t - 0.05) / 0.055);
    p += (TAU * f) / SR; q += (TAU * f * 1.503) / SR;
    const env = t < 0.05 ? (t / 0.05) ** 2 * 0.4 : Math.exp(-(t - 0.05) / 0.17);
    b[i] = (Math.sin(p + 1.8 * Math.sin(q)) * 0.8 + Math.sign(Math.sin(p * 0.5)) * 0.25) * env;
  }
  burst(b, r, { t: 0.05, decay: 0.012, amp: 1.6, type: 'hp', f: 3000 });
  burst(b, r, { t: 0.05, decay: 0.06, amp: 1, type: 'bp', f: (t) => 900 + 4200 * Math.exp(-t / 0.05), q: 1.4 });
  drop(b, { f0: 210, f1: 48, fall: 0.05, decay: 0.12, amp: 1.6, t: 0.05 });
  b = drive(b, 2.2);
  mixInto(out, b);
  const rep = diffuse(filter(b, 'hp', 200));
  [[0.11, 0.3], [0.22, 0.24], [0.38, 0.16], [0.6, 0.09]].forEach(([t, g], i) => mixInto(out, filter(rep, 'lp', 3600 * 0.75 ** i), t, g));
  debris(out, r, { from: 0.1, to: 0.8, count: 34, f: 5200, amp: 0.4, decay: 0.002, q: 4 }); // sparks
}, { fade: 0.35 });

/** Short steel-on-steel contact. */
function clack(out, r, t, amp, f = 1, ring = 1) {
  burst(out, r, { t, decay: 0.004, amp: amp * 0.9, type: 'bp', f: 3200 * f, q: 0.7 });
  burst(out, r, { t, decay: 0.012, amp: amp * 0.7, type: 'bp', f: 1100 * f, q: 1.2 });
  modes(out, t, [[840, 0.018, 0.5], [1730, 0.022, 0.45], [2890, 0.02, 0.35], [4310, 0.016, 0.25], [6120, 0.01, 0.15]].map(([a, d, g]) => [a * f, d * ring, g]), amp * 0.6);
}
function slide(out, r, t, len, f0, f1, amp) {
  const b = buf(len);
  for (let i = 0; i < b.length; i++) b[i] = r() * 2 - 1;
  const y = filter(b, 'bp', (s) => lerp(f0, f1, s / len), 1.3);
  let rough = 0;
  for (let i = 0; i < y.length; i++) { if (i % 90 === 0) rough = 0.6 + 0.4 * r(); y[i] *= Math.sin((Math.PI * i) / y.length) * rough; }
  mixInto(out, y, t, amp);
}
def('bolt', 0.6, (out, r) => {
  clack(out, r, 0.004, 0.5, 1.15);
  slide(out, r, 0.05, 0.13, 1900, 3000, 0.75);
  clack(out, r, 0.185, 0.95, 0.85, 1.3);
  slide(out, r, 0.29, 0.12, 3000, 1800, 0.7);
  clack(out, r, 0.405, 1, 0.75, 1.2);
  clack(out, r, 0.48, 0.55, 1.3);
}, { press: 2 });
def('casing', 0.5, (out, r) => {
  let t = 0.002, gap = 0.125, amp = 1;
  while (t < 0.4) {
    const p = 1 + (r() - 0.5) * 0.05;
    modes(out, t, [[3150, 0.03, 0.5], [4870, 0.036, 0.8], [7240, 0.028, 0.5], [9900, 0.018, 0.3]].map(([f, d, a]) => [f * p, d * (0.7 + 0.5 * amp), a * (0.7 + 0.6 * r())]), amp);
    burst(out, r, { t, decay: 0.0025, amp: amp * 0.35, type: 'hp', f: 4000 });
    t += gap; gap *= 0.7; amp *= 0.68;
    if (gap < 0.02) break;
  }
}, { press: 1.6 });
def('dry_click', 0.12, (out, r) => { clack(out, r, 0.001, 0.45, 1.5, 0.6); clack(out, r, 0.022, 1, 1.05, 0.7); });

// ---------------------------------------------------------------- impacts

/** Scatter of small debris hits whose density and level fall over time. */
function debris(out, r, { from, to, count, f, spread = 0.6, decay = 0.006, amp, q = 1.5, bias = 2 }) {
  for (let i = 0; i < count; i++) {
    const u = r() ** bias, g = (1 - u) ** 1.3 * (0.25 + 0.75 * r() ** 2);
    burst(out, r, { t: from + (to - from) * u, decay: decay * (0.5 + r()), amp: amp * g, type: 'bp', f: f * 2 ** ((r() - 0.5) * 2 * spread), q });
  }
}
def('impact_concrete', 0.55, (out, r) => {
  burst(out, r, { decay: 0.006, amp: 1.2, type: 'hp', f: 2200 });
  burst(out, r, { decay: 0.035, amp: 1.3, type: 'bp', f: 1300, q: 0.7 });
  drop(out, { f0: 230, f1: 95, fall: 0.02, decay: 0.035, amp: 0.8 });
  debris(out, r, { from: 0.03, to: 0.45, count: 46, f: 2600, amp: 1.1 });
  burst(out, r, { t: 0.01, attack: 0.02, decay: 0.09, amp: 0.22, type: 'bp', f: 3500, q: 0.6 });
}, { press: 2.6 });
def('impact_wood', 0.45, (out, r) => {
  modes(out, 0, [[185, 0.045, 1], [412, 0.034, 0.8], [735, 0.024, 0.6], [1180, 0.016, 0.45], [1890, 0.01, 0.3]], 0.9);
  burst(out, r, { decay: 0.008, amp: 1, type: 'bp', f: 1900, q: 0.7 });
  burst(out, r, { t: 0.012, decay: 0.02, amp: 0.55, type: 'bp', f: 950, q: 1.4 });
  debris(out, r, { from: 0.03, to: 0.34, count: 18, f: 1700, amp: 0.45, decay: 0.005, q: 3 });
}, { press: 1.8 });
def('impact_metal', 0.85, (out, r) => {
  modes(out, 0, [[523, 0.09, 0.5], [1187, 0.13, 0.7], [1962, 0.12, 0.65], [2831, 0.1, 0.5], [2847, 0.1, 0.35], [4210, 0.075, 0.4], [5930, 0.05, 0.3], [7710, 0.03, 0.2]], 0.7);
  burst(out, r, { decay: 0.005, amp: 1.4, type: 'hp', f: 2500 });
  drop(out, { f0: 260, f1: 130, fall: 0.02, decay: 0.03, amp: 0.6 });
}, { fade: 0.3, press: 2.6 });
def('impact_sand', 0.45, (out, r) => {
  burst(out, r, { attack: 0.003, decay: 0.045, amp: 1.4, type: 'lp', f: (t) => 350 + 1500 * Math.exp(-t / 0.04) });
  drop(out, { f0: 130, f1: 70, fall: 0.03, decay: 0.04, amp: 0.7, attack: 0.003 });
  burst(out, r, { t: 0.015, attack: 0.03, decay: 0.09, amp: 0.35, type: 'bp', f: 4200, q: 0.6 });
  debris(out, r, { from: 0.03, to: 0.38, count: 110, f: 4800, amp: 0.3, decay: 0.0016 });
}, { fade: 0.25 });
def('impact_body', 0.32, (out, r) => {
  drop(out, { f0: 170, f1: 78, fall: 0.03, decay: 0.05, amp: 1, attack: 0.002 });
  burst(out, r, { attack: 0.002, decay: 0.03, amp: 1.1, type: 'lp', f: 750 });
  burst(out, r, { attack: 0.001, decay: 0.012, amp: 0.4, type: 'bp', f: 1500, q: 0.7 });
});
def('prop_break', 1.2, (out, r) => {
  burst(out, r, { decay: 0.012, amp: 1.3, type: 'bp', f: 1800, q: 0.6 });
  burst(out, r, { decay: 0.08, amp: 1.1, type: 'lp', f: 900 });
  drop(out, { f0: 150, f1: 60, fall: 0.04, decay: 0.08, amp: 1 });
  debris(out, r, { from: 0.03, to: 0.75, count: 40, f: 480, amp: 1.7, decay: 0.022, q: 1.2, bias: 1.5 });
  debris(out, r, { from: 0.04, to: 0.95, count: 100, f: 1500, amp: 1.2, decay: 0.009, bias: 1.6 });
  debris(out, r, { from: 0.08, to: 1.1, count: 130, f: 3600, amp: 0.6, decay: 0.004, bias: 1.4 });
  burst(out, r, { t: 0.02, attack: 0.05, decay: 0.2, amp: 0.3, type: 'bp', f: 700, q: 0.5 });
}, { fade: 0.25, press: 2 });
def('explosion', 2.5, (out, r) => {
  let b = buf(2.5);
  burst(b, r, { decay: 0.01, amp: 1.2, type: 'hp', f: 1500 });
  burst(b, r, { attack: 0.002, decay: 0.16, amp: 2, type: 'lp', f: (t) => 180 + 5000 * Math.exp(-t / 0.09) });
  drop(b, { f0: 120, f1: 36, fall: 0.09, decay: 0.26, amp: 2.2 });
  b = drive(b, 3.6);
  mixInto(out, b);
  const rep = diffuse(diffuse(filter(b, 'hp', 90)));
  [[0.12, 0.35, 1600], [0.27, 0.28, 1000], [0.48, 0.2, 700], [0.8, 0.13, 480]].forEach(([t, g, f]) => mixInto(out, filter(rep, 'lp', f), t, g));
  burst(out, r, { t: 0.03, attack: 0.06, decay: 0.55, amp: 2.4, type: 'lp', f: (t) => 130 + 900 * Math.exp(-t / 0.4), len: 2.45 });
  debris(out, r, { from: 0.25, to: 1.9, count: 110, f: 1900, amp: 0.3, decay: 0.008, bias: 1.3 });
}, { fade: 0.4 });
def('smoke_hiss', 2, (out, r) => {
  drop(out, { f0: 300, f1: 120, fall: 0.02, decay: 0.03, amp: 0.5 });
  burst(out, r, { decay: 0.015, amp: 0.8, type: 'bp', f: 1500 });
  const b = buf(1.98);
  for (let i = 0; i < b.length; i++) b[i] = r() * 2 - 1;
  const hi = filter(b, 'bp', (t) => 5200 + 700 * Math.sin(t * 9) - 1200 * t, 0.7), lo = filter(b, 'bp', 1100, 0.8);
  let flutter = 1, target = 1;
  for (let i = 0; i < b.length; i++) {
    const t = i / SR;
    if (i % 1100 === 0) target = 0.75 + 0.35 * r();
    flutter += (target - flutter) * 0.002;
    b[i] = (hi[i] + lo[i] * 0.45) * flutter * Math.min(1, t / 0.04) * (0.35 + 0.65 * Math.exp(-t / 0.7));
  }
  mixInto(out, b, 0.01, 0.9);
}, { fade: 0.45 });
def('grenade_pin', 0.45, (out, r) => {
  clack(out, r, 0.002, 0.5, 1.6, 0.6);
  slide(out, r, 0.03, 0.06, 3800, 5600, 0.5);
  modes(out, 0.1, [[2960, 0.05, 0.6], [4430, 0.06, 0.8], [6870, 0.045, 0.5], [9120, 0.03, 0.25]], 0.8);
  burst(out, r, { t: 0.1, decay: 0.004, amp: 0.7, type: 'hp', f: 3000 });
  clack(out, r, 0.2, 0.55, 1.2, 0.8);
}, { fade: 0.25, press: 2 });

// ---------------------------------------------------------------- feedback and UI

/** Something was heard over there: a soft two-tone sonar blip. */
def('ping', 0.6, (out) => {
  mixInto(out, bell(1320, 0.5, { attack: 0.004, sparkle: 0.1 }), 0, 0.7);
  mixInto(out, bell(1760, 0.45, { attack: 0.004, sparkle: 0.1 }), 0.07, 0.5);
}, { fade: 0.3 });

const withRoom = (x, seconds, wet, damp = 0.4) => mixInto(x, reverb(x, seconds, damp), 0, wet);
function notes(out, list, voice) { for (const [t, m, g = 1] of list) mixInto(out, voice(midi(m)), t, g); return out; }

def('heal', 0.9, (out, r) => {
  notes(out, [[0, 65, 0.7], [0.08, 69, 0.75], [0.16, 72, 0.8], [0.24, 77, 0.85], [0.32, 81, 0.8], [0.4, 84, 0.6]], (f) => bell(f, 0.16, { attack: 0.018, sparkle: 0.15 }));
  for (const m of [53, 60, 65]) {
    let p = 0;
    const f = midi(m);
    for (let i = 0; i < out.length; i++) {
      const t = i / SR;
      p += (TAU * f * (1 + 0.003 * Math.sin(TAU * 5 * t))) / SR;
      out[i] += (Math.sin(p) + 0.3 * Math.sin(2 * p)) * 0.22 * Math.sin(Math.PI * clamp(t / 0.85)) ** 1.5;
    }
  }
  burst(out, r, { t: 0.05, attack: 0.3, decay: 0.12, amp: 0.1, type: 'bp', f: (t) => 3000 + 5000 * t, q: 1.5, len: 0.8 });
  return withRoom(out, 0.7, 0.35);
}, { fade: 0.3 });
def('hit_marker', 0.09, (out, r) => {
  modes(out, 0, [[1850, 0.011, 1], [2780, 0.009, 0.7], [5200, 0.004, 0.4]], 0.8);
  burst(out, r, { decay: 0.0025, amp: 0.8, type: 'hp', f: 3500 });
}, { fade: 0.3, press: 1.8 });
def('headshot', 0.5, (out, r) => {
  burst(out, r, { decay: 0.003, amp: 0.8, type: 'hp', f: 3500 });
  modes(out, 0, [[1568, 0.07, 0.6], [2349, 0.09, 1], [4710, 0.05, 0.4], [7050, 0.025, 0.25]], 0.8);
  modes(out, 0.055, [[3136, 0.085, 0.7], [6280, 0.04, 0.25]], 0.7);
}, { fade: 0.3 });
const step = (f, scuff) => (out, r) => {
  drop(out, { f0: 150 * f, f1: 75 * f, fall: 0.02, decay: 0.022, amp: 0.9, attack: 0.002 });
  burst(out, r, { attack: 0.0015, decay: 0.014, amp: 1, type: 'lp', f: 1100 * f });
  debris(out, r, { from: 0.004, to: scuff, count: 60, f: 2600 * f, amp: 0.3, decay: 0.0025, bias: 1.4 });
  burst(out, r, { t: 0.06, attack: 0.012, decay: 0.02, amp: 0.35, type: 'bp', f: 1700 * f, q: 0.7 });
};
def('footstep_1', 0.22, step(1, 0.15), { fade: 0.3 });
def('footstep_2', 0.22, step(0.88, 0.17), { fade: 0.3 });

def('ui_click', 0.07, (out, r) => {
  modes(out, 0, [[980, 0.01, 1], [1960, 0.006, 0.4]], 1, 0.001);
  burst(out, r, { decay: 0.002, amp: 0.4, type: 'bp', f: 3500 });
}, { fade: 0.3 });
def('ui_back', 0.13, (out, r) => {
  modes(out, 0, [[880, 0.013, 0.8], [1760, 0.007, 0.25]], 1, 0.001);
  modes(out, 0.045, [[587, 0.018, 1], [1174, 0.008, 0.25]], 1, 0.001);
  burst(out, r, { decay: 0.002, amp: 0.25, type: 'bp', f: 2500 });
}, { fade: 0.3 });
def('ui_buy', 0.6, (out, r) => {
  clack(out, r, 0, 0.3, 1.3, 0.8);
  for (const [t, p, g] of [[0.05, 1, 0.7], [0.125, 1.335, 1]]) {
    modes(out, t, [[1975, 0.085, 1], [3960, 0.06, 0.45], [5320, 0.04, 0.35], [7900, 0.022, 0.2]].map(([f, d, a]) => [f * p, d, a]), g);
    burst(out, r, { t, decay: 0.002, amp: 0.3 * g, type: 'hp', f: 5000 });
  }
}, { fade: 0.3 });
def('ui_reward', 1, (out) => {
  notes(out, [[0, 72, 0.75], [0.09, 76, 0.8], [0.18, 79, 0.85], [0.27, 84, 1], [0.27, 76, 0.35], [0.4, 88, 0.5]], (f) => bell(f, 0.15, { sparkle: 0.4 }));
  return withRoom(out, 0.8, 0.3);
}, { fade: 0.35 });
def('ui_error', 0.32, (out) => {
  for (const [t, f] of [[0, 233], [0.13, 185]]) {
    const b = buf(0.13);
    for (let i = 0; i < b.length; i++) {
      const p = (TAU * f * i) / SR, s = i / SR;
      b[i] = (Math.sin(p) + 0.45 * Math.sin(3 * p) + 0.2 * Math.sin(5 * p)) * Math.min(1, s / 0.004) * Math.exp(-s / 0.07) * Math.min(1, (0.13 - s) / 0.02);
    }
    mixInto(out, b, t);
  }
}, { fade: 0.2 });
def('turn_start', 0.9, (out, r) => {
  for (const [t, m, g, d] of [[0, 62, 0.75, 0.12], [0.14, 69, 1, 0.4]]) {
    mixInto(out, brass(midi(m), d, { bright: 0.5, attack: 0.012, release: 0.2 }), t, g * 0.35);
    mixInto(out, bell(midi(m + 12), 0.14), t, g * 0.4);
  }
  drop(out, { t: 0.14, f0: 140, f1: 65, fall: 0.03, decay: 0.08, amp: 0.6 });
  burst(out, r, { t: 0.14, decay: 0.05, amp: 0.05, type: 'hp', f: 5000 });
  return withRoom(out, 0.8, 0.3);
}, { fade: 0.3 });
def('countdown_tick', 0.11, (out, r) => {
  modes(out, 0, [[1318, 0.016, 1], [2640, 0.009, 0.35], [3900, 0.005, 0.2]], 1, 0.0008);
  burst(out, r, { decay: 0.002, amp: 0.35, type: 'bp', f: 3000 });
}, { fade: 0.3 });
def('match_found', 1.3, (out, r) => {
  burst(out, r, { attack: 0.16, decay: 0.02, amp: 0.35, type: 'bp', f: (t) => 700 + 9000 * t, q: 1.2, len: 0.24 });
  for (const [t, m, d, g] of [[0, 57, 0.08, 0.6], [0.09, 62, 0.08, 0.7], [0.18, 65, 0.5, 0.8], [0.18, 69, 0.5, 0.8], [0.18, 74, 0.5, 0.9]]) {
    mixInto(out, brass(midi(m), d, { bright: 0.55, attack: 0.012, release: 0.25 }), t, g * 0.25);
  }
  for (const [t, g] of [[0.18, 1], [0.36, 0.45], [0.45, 0.6]]) drop(out, { t, f0: 150, f1: 58, fall: 0.03, decay: 0.1, amp: g });
  mixInto(out, bell(midi(86), 0.16), 0.18, 0.3);
  return withRoom(out, 1, 0.3);
}, { fade: 0.35 });

function timpani(out, r, t, m, amp) {
  const f = midi(m);
  drop(out, { t, f0: f * 1.25, f1: f, fall: 0.03, decay: 0.22, amp });
  modes(out, t, [[f * 1.5, 0.14, 0.4], [f * 1.99, 0.1, 0.25]], amp);
  burst(out, r, { t, decay: 0.012, amp: amp * 0.35, type: 'lp', f: 1500 });
}
function cymbal(out, r, t, amp, decay) { burst(out, r, { t, attack: 0.002, decay, amp, type: 'hp', f: 5200, q: 0.6 }); }

def('win', 3, (out, r) => {
  const line = [[0, 67, 0.12], [0.15, 67, 0.12], [0.3, 72, 0.26], [0.6, 71, 0.12], [0.75, 74, 0.12], [0.9, 79, 0.36], [1.32, 77, 0.12], [1.47, 76, 1.05]];
  for (const [t, m, d] of line) {
    mixInto(out, brass(midi(m), d, { bright: 0.68, attack: 0.018, release: t > 1.4 ? 0.35 : 0.12 }), t, t > 1.4 ? 0.36 : 0.3);
    if (t >= 0.9) mixInto(out, bell(midi(m + 12), 0.2), t, 0.14);
  }
  for (const [t, d, chord] of [[0.3, 0.26, [60, 64]], [0.6, 0.24, [62, 67]], [0.9, 0.36, [65, 71]], [1.47, 1.05, [60, 67, 72, 48]]]) for (const m of chord) mixInto(out, brass(midi(m), d, { bright: 0.5, attack: 0.025, release: 0.3 }), t, t > 1.4 ? 0.23 : 0.18);
  [[0, 43, 0.5], [0.3, 48, 0.6], [0.9, 43, 0.6], [1.17, 43, 0.35], [1.32, 43, 0.45], [1.47, 48, 0.7]].forEach(([t, m, g]) => timpani(out, r, t, m, g * 0.8));
  cymbal(out, r, 1.47, 0.12, 0.3);
  [[1.62, 84], [1.72, 88], [1.82, 91], [1.92, 96]].forEach(([t, m], i) => mixInto(out, bell(midi(m), 0.16), t, 0.14 - i * 0.02));
  return withRoom(out, 1.4, 0.32);
}, { fade: 0.25 });
def('lose', 2.5, (out, r) => {
  for (const [t, m, d] of [[0, 69, 0.3], [0.36, 67, 0.3], [0.72, 65, 0.3], [1.08, 62, 0.75]]) mixInto(out, brass(midi(m), d, { bright: 0.3, attack: 0.04, release: 0.3 }), t, 0.32);
  for (const [t, d, chord] of [[0, 0.66, [50, 57]], [0.72, 0.32, [46, 58]], [1.08, 0.75, [38, 50, 57]]]) for (const m of chord) mixInto(out, brass(midi(m), d, { bright: 0.25, attack: 0.05, release: 0.4 }), t, 0.22);
  timpani(out, r, 0, 38, 0.4);
  timpani(out, r, 1.08, 38, 0.8);
  return withRoom(out, 1.4, 0.35);
}, { fade: 0.3 });

// ---------------------------------------------------------------- loops

sounds.ambience_wind = () => {
  const D = 12, n = D * SR, r = rng(hashString('ambience_wind'));
  const noise = () => Float64Array.from({ length: n }, () => r() * 2 - 1);
  // Slow movement built from whole cycles per loop so it repeats exactly.
  const drift = (cycles) => { const p = cycles.map((c) => [c, r() * TAU, 0.6 + 0.4 * r()]); return (t) => p.reduce((s, [c, ph, a]) => s + a * Math.sin((TAU * c * (t % D)) / D + ph), 0) / p.length; };
  const gust = drift([1, 2, 3, 5]), tone = drift([1, 3, 4, 7]), air = drift([2, 3, 5, 9]);
  const low = looped(noise(), (x) => filter(filter(x, 'lp', (t) => 260 + 130 * gust(t)), 'hp', 70));
  const mid = looped(noise(), (x) => filter(x, 'bp', (t) => 520 + 230 * tone(t), 1.6));
  const high = looped(noise(), (x) => filter(x, 'bp', 2400, 0.5));
  const city = looped(noise(), (x) => filter(filter(x, 'lp', 150), 'hp', 55));
  const far = looped(noise(), (x) => filter(x, 'bp', 340, 0.8));
  const out = new Float64Array(n);
  for (let i = 0; i < n; i++) {
    const t = i / SR, g = 0.6 + 0.55 * gust(t);
    out[i] = low[i] * g * 1.5 + mid[i] * Math.max(0.05, g) ** 1.5 * 0.55 + high[i] * (0.06 + 0.05 * air(t)) + city[i] * 0.45 + far[i] * 0.09;
  }
  writeWav('ambience_wind', out, { loop: true });
};

// Menu loop: 14 bars of 4/4 in D minor at 105 bpm is exactly 32 seconds (4 + 4 + 4 bars and a 2-bar turnaround).
sounds.music_menu = () => {
  const BEAT = 60 / 105, n = 32 * SR, r = rng(hashString('music_menu'));
  const track = () => new Float64Array(n);
  const lead = track(), comp = track(), bass = track(), drums = track(), vibes = track();
  const swing = (b) => { const s = b * 4, w = Math.floor(s + 1e-6); return ((w + (w % 2 ? 0.14 : 0)) / 4 + (s - w) / 4) * BEAT; };
  const put = (dst, src, bar, beat, g) => mixInto(dst, src, bar * 4 * BEAT + swing(beat) + r() * 0.004, g, true);

  const CH = {
    Dm: { root: 38, fifth: 45, v: [57, 62, 65], top: 77 }, Bb: { root: 34, fifth: 41, v: [58, 62, 65], top: 74 }, A7: { root: 33, fifth: 40, v: [57, 61, 67], top: 73 },
    F: { root: 41, fifth: 36, v: [57, 60, 65], top: 72 }, Gm: { root: 43, fifth: 38, v: [58, 62, 67], top: 74 }, C: { root: 36, fifth: 43, v: [55, 60, 64], top: 76 },
  };
  const bars = ['Dm', 'Dm', 'Bb', 'A7', 'Dm', 'F', 'Gm', 'A7', 'Gm', 'Dm', 'Bb', 'C', 'Bb', 'A7'];

  // [beat, midi, length in beats]
  const melody = [
    [[0, 62, 1.5], [1.5, 65, 0.5], [2, 69, 1.5], [3.5, 67, 0.5]],
    [[0, 65, 1], [1, 64, 0.5], [1.5, 62, 1.5], [3, 57, 1]],
    [[0, 58, 1.5], [1.5, 62, 0.5], [2, 65, 1.5], [3.5, 64, 0.5]],
    [[0, 64, 1.5], [1.5, 61, 0.5], [2, 57, 2]],
    [[0, 62, 1.5], [1.5, 65, 0.5], [2, 69, 1], [3, 72, 1]],
    [[0, 69, 1.5], [1.5, 67, 0.5], [2, 65, 1], [3, 69, 1]],
    [[0, 70, 1.5], [1.5, 69, 0.5], [2, 67, 1], [3, 62, 1]],
    [[0, 61, 1], [1, 64, 0.5], [1.5, 67, 1.5], [3, 64, 1]],
    [[0.5, 74, 1], [1.5, 70, 0.5], [2, 67, 1.5], [3.5, 69, 0.5]],
    [[0, 65, 1.5], [1.5, 62, 0.5], [2, 57, 2]],
    [[0.5, 62, 0.5], [1, 65, 0.5], [1.5, 70, 1.5], [3, 69, 1]],
    [[0, 67, 1.5], [1.5, 64, 0.5], [2, 60, 1], [3, 64, 1]],
    [[0, 65, 1.5], [1.5, 62, 0.5], [2, 58, 2]],
    [[0, 57, 1], [1, 61, 1], [2, 64, 1.5], [3.5, 61, 0.5]],
  ];

  function bassNote(m, len) {
    const f = midi(m), b = buf(len + 0.05), dt = f / SR;
    let p = 0;
    for (let i = 0; i < b.length; i++) { // band-limited saw plus sine sub
      p += dt; if (p >= 1) p -= 1;
      let s = 2 * p - 1;
      if (p < dt) { const x = p / dt; s -= x + x - x * x - 1; } else if (p > 1 - dt) { const x = (p - 1) / dt; s -= x * x + x + x + 1; }
      b[i] = -s * 0.5 + Math.sin(TAU * p) * 0.55;
    }
    const y = filter(b, 'lp', (t) => 240 + 700 * Math.exp(-t / 0.09), 1.1);
    for (let i = 0; i < y.length; i++) { const t = i / SR; y[i] *= Math.min(1, t / 0.005) * (0.55 + 0.45 * Math.exp(-t / 0.2)) * Math.min(1, (len + 0.05 - t) / 0.05); }
    return y;
  }
  const hit = (len, fn) => { const b = buf(len); fn(b); return b; };
  const kick = () => hit(0.4, (b) => { drop(b, { f0: 130, f1: 50, fall: 0.025, decay: 0.09 }); burst(b, r, { decay: 0.003, amp: 0.2, type: 'lp', f: 2500 }); });
  const snare = () => hit(0.25, (b) => { burst(b, r, { attack: 0.002, decay: 0.045, amp: 0.55, type: 'bp', f: 2300, q: 0.5 }); modes(b, 0, [[205, 0.03, 0.4], [430, 0.012, 0.25]]); });
  const hat = (d) => hit(0.12, (b) => burst(b, r, { attack: 0.001, decay: d, amp: 0.5, type: 'bp', f: 8200, q: 0.8 }));

  bars.forEach((name, bar) => {
    const c = CH[name], next = CH[bars[(bar + 1) % bars.length]];
    for (const [beat, m, len] of melody[bar]) {
      const y = pluck(r, midi(m), Math.min(len * BEAT + 0.5, 1.7), { t60: 2.6, bright: 0.6, tone: 3200, release: 0.25 });
      for (let i = 0; i < y.length; i++) y[i] *= 1 - 0.16 * (0.5 - 0.5 * Math.cos(TAU * 5.25 * (i / SR))); // amp tremolo
      put(lead, y, bar, beat, beat % 1 ? 0.8 : 1);
    }
    for (const [beat, g] of [[1, 1], [3, 1], [3.5, bar % 2 ? 0.6 : 0]]) if (g) c.v.forEach((m, i) => put(comp, pluck(r, midi(m), 0.2, { t60: 0.5, bright: 0.45, tone: 2400, release: 0.09 }), bar, beat + i * 0.012, g));
    const approach = next.root + (next.root > c.root ? -1 : 1);
    for (const [beat, m, len] of [[0, c.root, 0.7], [0.75, c.root, 0.2], [1.5, c.fifth, 0.4], [2, c.root, 0.45], [2.5, c.root + 12, 0.35], [3.5, approach === c.root ? c.fifth : approach, 0.4]]) put(bass, bassNote(m, len * BEAT), bar, beat, beat === 0 ? 1 : 0.8);
    c.v.forEach((m, i) => put(vibes, bell(midi(m + 12), 0.5, { attack: 0.006, sparkle: 0.08 }), bar, i * 0.02, 0.5));
    if (bar % 4 === 3) put(vibes, bell(midi(c.top), 0.4, { sparkle: 0.1 }), bar, 2.5, 0.35);

    const fill = bar === 7 || bar === 13;
    for (const [beat, g] of [[0, 1], [1.75, 0.45], [2, 0.8], ...(bar % 2 ? [[2.75, 0.4]] : [])]) put(drums, kick(), bar, beat, g * 1.2);
    for (const beat of [1, 3]) put(drums, snare(), bar, beat, 0.75);
    if (fill) for (const [beat, g] of [[3.25, 0.25], [3.5, 0.4], [3.75, 0.5]]) put(drums, snare(), bar, beat, g);
    for (let s = 0; s < 16; s++) put(drums, hat(s % 4 === 2 ? 0.028 : 0.012), bar, s / 4, (s % 4 === 2 ? 0.42 : s % 2 ? 0.12 : 0.24) * (0.85 + 0.3 * r()));
  });

  const level = (x, rms) => { let e = 0; for (const v of x) e += v * v; const g = rms / Math.sqrt(e / x.length); return x.map((v) => v * g); };
  const L = level(filter(lead, 'hp', 120), 0.1), C = level(comp, 0.035), B = level(bass, 0.095), D = level(drums, 0.075), V = level(vibes, 0.032);
  const send = track();
  for (let i = 0; i < n; i++) send[i] = L[i] * 0.55 + C[i] * 0.5 + V[i] * 0.6 + D[i] * 0.12;
  const wet = looped(send, (x) => filter(filter(reverb(x, 1.6, 0.45), 'hp', 200), 'lp', 4200));
  const slap = looped(L, (x) => filter(x, 'lp', 2200)), echo = track();
  mixInto(echo, slap, BEAT * 0.75, 0.24, true);
  mixInto(echo, slap, BEAT * 1.5, 0.09, true);
  const out = track();
  for (let i = 0; i < n; i++) out[i] = Math.tanh((L[i] + C[i] + B[i] + D[i] + V[i] + echo[i] + wet[i] * 0.5) * 1.15);
  writeWav('music_menu', looped(out, (x) => filter(x, 'lp', 11000, 0.6)), { loop: true, peak: -6 });
};

const names = only.length ? only : Object.keys(sounds);
for (const name of names) sounds[name]();
console.log(`Audio: ${names.length} files -> ${OUT}\\Audio`);
