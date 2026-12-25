'use strict';
// Synthesises the small sounds: interface, gadgets, clicks. Loud ones are in gen_battle.js, music in gen_music.js, places in gen_ambience.js. No samples are used.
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

// Viper: short, dry and snappy, so five in a row don't turn into mud.
// Longbow: an old hunting rifle, round and warm with a long valley echo.
// Arc: a charge that snaps, then an electric zap falling in pitch.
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
def('dry_click', 0.12, (out, r) => { clack(out, r, 0.001, 0.45, 1.5, 0.6); clack(out, r, 0.022, 1, 1.05, 0.7); });

// ---------------------------------------------------------------- impacts

/** Scatter of small debris hits whose density and level fall over time. */
function debris(out, r, { from, to, count, f, spread = 0.6, decay = 0.006, amp, q = 1.5, bias = 2 }) {
  for (let i = 0; i < count; i++) {
    const u = r() ** bias, g = (1 - u) ** 1.3 * (0.25 + 0.75 * r() ** 2);
    burst(out, r, { t: from + (to - from) * u, decay: decay * (0.5 + r()), amp: amp * g, type: 'bp', f: f * 2 ** ((r() - 0.5) * 2 * spread), q });
  }
}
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
const step = (f, scuff) => (out, r) => {
  drop(out, { f0: 150 * f, f1: 75 * f, fall: 0.02, decay: 0.022, amp: 0.9, attack: 0.002 });
  burst(out, r, { attack: 0.0015, decay: 0.014, amp: 1, type: 'lp', f: 1100 * f });
  debris(out, r, { from: 0.004, to: scuff, count: 60, f: 2600 * f, amp: 0.3, decay: 0.0025, bias: 1.4 });
  burst(out, r, { t: 0.06, attack: 0.012, decay: 0.02, amp: 0.35, type: 'bp', f: 1700 * f, q: 0.7 });
};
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

// ---------------------------------------------------------------- loops

// Menu loop: 14 bars of 4/4 in D minor at 105 bpm is exactly 32 seconds (4 + 4 + 4 bars and a 2-bar turnaround).
const names = only.length ? only : Object.keys(sounds);
for (const name of names) sounds[name]();
console.log(`Audio: ${names.length} files -> ${OUT}\\Audio`);
