'use strict';
// Menu theme, match music and the win / lose endings: a rock band with an orchestra. Guitars are plucked strings
// through a distorted amplifier and a speaker cabinet, played twice (left and right); drums stand in a real room.
const { rng, hashString, clamp } = require('./lib/util');
const S = require('./lib/synth');
const { convolve, place, writeStereo } = require('./lib/space');
const { SR, TAU, buf, midi, filter, mixInto, burst, modes, drop, drive, pluck, brass, looped } = S;
const only = process.argv.slice(2);

const add = (a, b, g = 1) => { for (let i = 0; i < a.length; i++) a[i] += b[i] * g; return a; };
const rms = (x) => { let e = 0; for (const v of x) e += v * v; return Math.sqrt(e / x.length) || 1; };

function band(name, seconds, loop) {
  const r = rng(hashString(name)), n = Math.round(seconds * SR);
  const T = () => [new Float64Array(n), new Float64Array(n)];
  const put = (t, x, at, g = 1, pan = 0) => { mixInto(t[0], x, at, g * Math.SQRT1_2 * Math.sqrt(1 - pan), loop); mixInto(t[1], x, at, g * Math.SQRT1_2 * Math.sqrt(1 + pan), loop); };
  const bus = { drums: T(), guitar: [new Float64Array(n), new Float64Array(n)], bass: T(), strings: T(), horns: T(), fx: T() };

  // ---- drums
  const kick = (() => { const b = buf(0.45); drop(b, { f0: 210, f1: 49, fall: 0.022, decay: 0.12, amp: 1.2 }); burst(b, r, { decay: 0.004, amp: 0.9, type: 'bp', f: 3400, q: 0.8 }); burst(b, r, { decay: 0.012, amp: 0.4, type: 'lp', f: 700 }); return drive(b, 1.8); })();
  const snares = [0, 1, 2].map(() => { const b = buf(0.5); modes(b, 0, [[187, 0.05, 0.9], [331, 0.035, 0.55], [478, 0.02, 0.3]]); burst(b, r, { decay: 0.09, amp: 1.1, type: 'bp', f: 3600, q: 0.45 }); burst(b, r, { decay: 0.007, amp: 1.2, type: 'hp', f: 2200 }); return drive(b, 2); });
  const tom = (f) => { const b = buf(0.8); drop(b, { f0: f * 1.7, f1: f, fall: 0.03, decay: 0.17, amp: 1.2 }); modes(b, 0, [[f * 1.59, 0.06, 0.35], [f * 2.3, 0.03, 0.2]]); burst(b, r, { decay: 0.012, amp: 0.8, type: 'bp', f: 1900, q: 0.7 }); return drive(b, 1.6); };
  const taiko = (() => { const b = buf(1.2); drop(b, { f0: 118, f1: 58, fall: 0.03, decay: 0.27, amp: 1.5 }); modes(b, 0, [[92, 0.2, 0.5], [147, 0.1, 0.4], [214, 0.05, 0.25]]); burst(b, r, { decay: 0.02, amp: 0.9, type: 'lp', f: 1500 }); burst(b, r, { decay: 0.003, amp: 0.6, type: 'hp', f: 2500 }); return drive(b, 1.8); })();
  const metal = (dec, hp, amp) => { const b = buf(dec * 6); for (const f of [2053, 3696, 3044, 5227, 5400, 8000, 6713, 9421]) { let p = r(); for (let i = 0; i < b.length; i++) { p += f * 0.93 / SR; b[i] += ((p % 1) < 0.5 ? 1 : -1) * 0.12 * Math.exp(-i / SR / dec); } } burst(b, r, { decay: dec, amp: 0.9, type: 'hp', f: hp }); return filter(b, 'hp', hp).map((v) => v * amp); };
  const hatC = metal(0.022, 7200, 1), hatO = metal(0.13, 6800, 0.9), ride = metal(0.35, 5200, 0.55), crash = metal(0.75, 4200, 1.3);

  // ---- strings and brass
  /** One guitar chord, clean; the amplifier comes later for the whole track, as in life. */
  const strum = (t, notes, len, mute, side, g = 1) => notes.forEach((m, i) => { const y = pluck(r, midi(m) * (side ? 1.0012 : 0.9988), len, { t60: mute ? 0.32 : 3.2, bright: mute ? 0.25 : 0.72, tone: mute ? 1900 : 5200, pick: side ? 0.13 : 0.19, release: mute ? 0.02 : 0.05 }); mixInto(bus.guitar[side], y, t + i * 0.0035 + r() * 0.004, g * (i ? 0.8 : 1), loop); });
  const riff = (t, root, len, mute, g) => { for (const s of [0, 1]) strum(t, mute ? [root, root + 7] : [root, root + 7, root + 12], len, mute, s, g); };
  const lead = (t, m, len, g = 1) => { for (const s of [0, 1]) { const y = pluck(r, midi(m) * (s ? 1.002 : 0.998), len, { t60: 5, bright: 0.85, tone: 4200, release: 0.05 }); mixInto(bus.guitar[s], y, t, g * 0.9, loop); } };
  const saw = (f, len, { cut, open, attack = 0.01, release = 0.08, voices = 5, spread = 0.008, res = 0.8 }) => {
    const y = buf(len + release);
    for (let v = 0; v < voices; v++) { const d = (f * (1 + spread * (v / (voices - 1) - 0.5) * 2)) / SR; let p = r(); for (let i = 0; i < y.length; i++) { p += d; if (p >= 1) p -= 1; let s = 2 * p - 1; if (p < d) { const x = p / d; s -= x + x - x * x - 1; } else if (p > 1 - d) { const x = (p - 1) / d; s -= x * x + x + x + 1; } y[i] += s / voices; } }
    const z = filter(y, 'lp', (t) => cut + open * Math.exp(-t / 0.09), res);
    for (let i = 0; i < z.length; i++) { const t = i / SR; z[i] *= Math.min(1, t / attack) * (t > len ? Math.max(0, 1 - (t - len) / release) : 1); }
    return z;
  };
  const bass = (t, m, len, g = 1) => { const f = midi(m), y = saw(f, len, { cut: 420, open: 1500, voices: 2, spread: 0.002, release: 0.03 }); let p = 0; for (let i = 0; i < y.length; i++) { p += (TAU * f) / SR; y[i] = Math.tanh(y[i] * 2.2) * 0.6 + Math.sin(p) * 0.6 * Math.min(1, i / 200) * Math.min(1, (y.length - i) / 900); } put(bus.bass, y, t, g); };
  const bow = (t, m, len, g, pan) => put(bus.strings, saw(midi(m), len, { cut: 1500, open: 3200, attack: 0.012, release: 0.07, voices: 7, spread: 0.006 }), t, g, pan);
  const pad = (t, m, len, g, pan) => put(bus.strings, saw(midi(m), len, { cut: 1100, open: 300, attack: 0.25, release: 0.5, voices: 7, spread: 0.009 }), t, g, pan);
  const horn = (t, m, len, g = 1) => { for (const [d, pan] of [[0.997, -0.45], [1, 0.05], [1.004, 0.4]]) put(bus.horns, brass(midi(m) * d, len, { bright: 0.72, attack: 0.03, release: 0.16 }), t + r() * 0.012, g * 0.5, pan); };
  const riser = (t, len, g) => { const b = buf(len); for (let i = 0; i < b.length; i++) b[i] = r() * 2 - 1; const y = filter(b, 'bp', (s) => 300 + 6500 * (s / len) ** 2.2, 1.4); for (let i = 0; i < y.length; i++) y[i] *= (i / y.length) ** 2; put(bus.fx, y, t, g); };
  const impact = (t, g) => { const b = buf(2.6); drop(b, { f0: 92, f1: 30, fall: 0.14, decay: 0.45, amp: 1.6 }); burst(b, r, { attack: 0.003, decay: 0.3, amp: 0.7, type: 'lp', f: (s) => 220 + 3500 * Math.exp(-s / 0.1) }); put(bus.fx, b, t, g); };

  const D = (t, x, g, pan = 0) => put(bus.drums, x, t + (r() - 0.5) * 0.003, g * (0.92 + 0.16 * r()), pan);
  const drums = { kick: (t, g = 1) => D(t, kick, g), snare: (t, g = 1) => D(t, snares[Math.floor(r() * 3)], g * 0.85), tom: (t, f, g, pan) => D(t, tom(f), g, pan), taiko: (t, g = 1, pan = 0) => D(t, taiko, g, pan), hat: (t, g, open) => D(t, open ? hatO : hatC, g, 0.3), ride: (t, g) => D(t, ride, g, -0.35), crash: (t, g = 1, pan = 0.4) => D(t, crash, g, pan) };

  function finish(mix, { peak = -3, squash = 1.35, fade = 0.2 } = {}) {
    const room = (x, o, k) => { const h = place(rng(k), o), f = (s) => convolve(s, h); return loop ? looped(x, f) : f(x); };
    const ROOM = { len: 0.7, rt: [0.5, 0.55, 0.55, 0.5, 0.42, 0.3, 0.2], build: 0.004 }, HALL = { len: 2.2, rt: [2.1, 2.1, 1.9, 1.6, 1.2, 0.8, 0.45], build: 0.03, pre: 0.02 };
    const out = T(), wrap = (x, f) => (loop ? looped(x, f) : f(x));
    // Amplifier: tight lows in, clip hard, then what a 4x12 cabinet lets through.
    const lv = rms(bus.guitar[0]);
    const amp = bus.guitar.map((x) => wrap(x, (s) => { let y = filter(s, 'hp', 130); y = add(y, filter(s, 'bp', 900, 0.7), 0.9).map((v) => Math.tanh((v / lv) * 2.6 + 0.12)); y = filter(filter(y, 'lp', 4300, 0.9), 'lp', 5200, 0.7); return add(filter(y, 'hp', 85), filter(y, 'bp', 2500, 1), 0.5); }));
    for (let k = 0; k < 2; k++) {
      const o = 1 - k, parts = { drums: bus.drums[k], guitar: amp[k].map((v, i) => v + amp[o][i] * 0.12), bass: bus.bass[k], strings: bus.strings[k], horns: bus.horns[k], fx: bus.fx[k] };
      const wet = { drums: [ROOM, 0.5], guitar: [ROOM, 0.12], strings: [HALL, 0.9], horns: [HALL, 1], fx: [HALL, 0.5] };
      for (const [p, g] of Object.entries(mix)) { if (!parts[p]) continue; const x = parts[p]; const l = g / Math.max(rms(x), 1e-6) * 0.1; if (rms(x) < 1e-5) continue; add(out[k], x, l); if (wet[p]) { const w = room(x, wet[p][0], 77 + k * 5 + p.length); add(out[k], w, l * wet[p][1]); } }
    }
    // The kick pushes everything else down a little (glue), then a soft ceiling.
    const l = 0.17 / Math.max(rms(out[0]), rms(out[1])); let env = 0; const a = 1 - Math.exp(-1 / (0.004 * SR)), rel = Math.exp(-1 / (0.12 * SR));
    for (let i = 0; i < n; i++) { const p = Math.max(Math.abs(out[0][i]), Math.abs(out[1][i])) * l; env = p > env ? env + (p - env) * a : p + (env - p) * rel; const g = env > 0.28 ? (0.28 + (env - 0.28) * 0.4) / env : 1; for (const e of out) e[i] = Math.tanh(e[i] * l * g * squash); }
    writeStereo(name, out, { loop, peak, fade });
  }
  return { r, n, riff, lead, bass, bow, pad, horn, riser, impact, ...drums, finish };
}

const tracks = {};
// E minor, 138 bpm, 28 bars. Riff - theme - half-time breath - theme again with everything.
tracks.music_menu = () => {
  const beat = 60 / 138, bars = 28, b = band('music_menu', bars * 4 * beat, true), at = (bar, q) => (bar * 4 + q) * beat;
  const prog = { A: ['E', 'E', 'G', 'A', 'E', 'E', 'C', 'D'], B: ['E', 'C', 'G', 'D', 'E', 'C', 'A', 'B'], C: ['C', 'D', 'E', 'E'] };
  const root = { E: 40, G: 43, A: 45, C: 48, D: 50, B: 47 }, low = { E: 28, G: 31, A: 33, C: 36, D: 38, B: 35 }, chord = { E: [64, 67, 71], G: [62, 67, 71], A: [64, 69, 72], C: [64, 67, 72], D: [62, 66, 69], B: [63, 66, 71] };
  const chug = [[0, 0], [0.75, 1], [1, 1], [1.5, 0], [2, 1], [2.25, 1], [2.5, 1], [3, 0], [3.5, 1], [3.75, 1]]; // [beat, muted]
  const theme = [[[0, 71, 1.5], [1.5, 76, 0.5], [2, 79, 1.5], [3.5, 78, 0.5]], [[0, 76, 2], [2, 74, 1], [3, 72, 1]], [[0, 71, 1.5], [1.5, 74, 0.5], [2, 79, 2]], [[0, 78, 1], [1, 76, 0.5], [1.5, 74, 2.5]],
    [[0, 71, 1.5], [1.5, 76, 0.5], [2, 79, 1.5], [3.5, 81, 0.5]], [[0, 83, 2], [2, 79, 1], [3, 76, 1]], [[0, 81, 1.5], [1.5, 79, 0.5], [2, 76, 2]], [[0, 75, 1], [1, 78, 1], [2, 83, 1.9]]];
  const guitars = (bar, c, full) => { for (const [q, m] of chug) b.riff(at(bar, q), root[c] - (root[c] > 45 ? 12 : 0), (m ? 0.22 : 0.62) * beat + (m ? 0 : 0.05), m, full ? 1 : 0.9); };
  const beatRock = (bar, k, fill) => {
    for (const q of [0, 1.5, 2, ...(bar % 2 ? [2.75, 3.5] : [3.25])]) b.kick(at(bar, q), k);
    if (fill) { b.snare(at(bar, 1), k); [2, 2.25, 2.5, 2.75].forEach((q, i) => b.snare(at(bar, q), k * (0.5 + i * 0.15))); [[3, 150, -0.5], [3.25, 150, -0.4], [3.5, 105, 0.1], [3.75, 82, 0.5]].forEach(([q, f, p]) => b.tom(at(bar, q), f, k * 1.1, p)); }
    else for (const q of [1, 3]) b.snare(at(bar, q), k);
    for (let i = 0; i < 8; i++) b.hat(at(bar, i / 2), (i % 2 ? 0.22 : 0.36) * k, i === 7 && bar % 4 === 3);
  };
  const strings = (bar, c, g) => { const v = chord[c], p = [0, 2, 1, 2, 0, 2, 1, 2, 0, 2, 1, 2, 2, 1, 0, 1]; for (let i = 0; i < 16; i++) b.bow(at(bar, i / 4), v[p[i]], beat * 0.17, g * (i % 4 === 0 ? 1.25 : 0.8), i % 2 ? 0.45 : -0.45); };
  const eighths = (bar, c, g = 1) => { for (let i = 0; i < 8; i++) b.bass(at(bar, i / 2), low[c] + (i === 7 ? 12 : 0), beat * 0.44, g * (i % 2 ? 0.85 : 1)); };

  prog.A.forEach((c, i) => { guitars(i, c, false); eighths(i, c); if (i >= 4) strings(i, c, 0.7); beatRock(i, i < 4 ? 0.95 : 1, i === 7); if (i % 4 === 0) b.crash(at(i, 0), 0.9, i ? -0.4 : 0.4); });
  b.impact(at(0, 0), 1);
  prog.B.forEach((c, i) => { const bar = 8 + i; guitars(bar, c, true); eighths(bar, c); strings(bar, c, 0.7); beatRock(bar, 1, i === 7); for (const [q, m, l] of theme[i]) { b.horn(at(bar, q), m - 12, l * beat * 0.95); } for (const m of chord[c]) b.pad(at(bar, 0), m - 12, 4 * beat, 0.35, m % 2 ? 0.5 : -0.5); if (i % 4 === 0) b.crash(at(bar, 0), 1, i ? 0.4 : -0.4); if (i === 0) b.impact(at(bar, 0), 1); });
  prog.C.forEach((c, i) => { const bar = 16 + i; for (const m of chord[c]) b.pad(at(bar, 0), m, 4 * beat, 0.9, m % 2 ? 0.5 : -0.5); b.bass(at(bar, 0), low[c], 3.6 * beat, 0.9); [[0, 1], [0.75, 0.5], [1.5, 0.8], [2.5, 0.6], [3, 0.9], [3.5, 0.5]].forEach(([q, g], k) => b.taiko(at(bar, q), g, k % 2 ? 0.4 : -0.4)); strings(bar, c, 0.45 + i * 0.12); b.riff(at(bar, 0), root[c] - (root[c] > 45 ? 12 : 0), 3.8 * beat, 0, 0.7); if (i === 3) for (let k = 0; k < 16; k++) b.snare(at(bar, k / 4), 0.25 + k * 0.05); });
  b.riser(at(17, 0), 12 * beat, 1);
  prog.B.forEach((c, i) => { const bar = 20 + i; guitars(bar, c, true); eighths(bar, c); strings(bar, c, 0.75); beatRock(bar, 1.05, i === 3 || i === 7); [0, 2.5].forEach((q, k) => b.taiko(at(bar, q), 0.8, k ? 0.4 : -0.4)); for (const [q, m, l] of theme[i]) { b.horn(at(bar, q), m - 12, l * beat * 0.95, 1); b.lead(at(bar, q), m, l * beat + 0.02, 0.8); } if (i % 2 === 0) b.crash(at(bar, 0), 1, i % 4 ? 0.4 : -0.4); if (i === 0) b.impact(at(bar, 0), 1.2); });
  b.finish({ drums: 1.15, guitar: 0.62, bass: 0.8, strings: 0.42, horns: 0.55, fx: 0.4 }, { peak: -3 });
};
// Under a duel: a pulse, a ticking clock, low drums. Leaves the middle free for steps and shots.
tracks.music_duel = () => {
  const beat = 60 / 112, bars = 24, b = band('music_duel', bars * 4 * beat, true), at = (bar, q) => (bar * 4 + q) * beat;
  const line = ['E', 'E', 'F', 'E', 'E', 'E', 'G', 'F#'], low = { E: 28, F: 29, G: 31, 'F#': 30 }, high = { E: [64, 67, 71], F: [65, 69, 72], G: [62, 67, 70], 'F#': [66, 69, 73] };
  for (let bar = 0; bar < bars; bar++) {
    const c = line[bar % 8], part = Math.floor(bar / 8), v = high[c];
    for (let i = 0; i < 16; i++) { if (i % 4 === 3 && bar % 2) continue; b.bass(at(bar, i / 4), low[c] + (i % 8 === 6 ? 12 : 0), beat * 0.17, (i % 4 === 0 ? 1 : 0.6)); }
    for (let i = 0; i < 8; i++) b.hat(at(bar, i / 2), i % 2 ? 0.14 : 0.26, false);
    [[0, 1], [1.75, 0.45], [2.5, 0.75], ...(bar % 4 === 3 ? [[3, 0.7], [3.25, 0.5], [3.5, 0.8], [3.75, 0.6]] : [])].forEach(([q, g], k) => b.taiko(at(bar, q), g, k % 2 ? 0.45 : -0.45));
    b.pad(at(bar, 0), low[c] + 24, 4 * beat, 0.7, 0); b.pad(at(bar, 0), low[c] + 31, 4 * beat, 0.4, 0.5);
    if (part >= 1) { [0, 0.75, 1.5, 2.25, 3].forEach((q, k) => b.bow(at(bar, q), v[k % 3], beat * 0.2, 0.8, k % 2 ? 0.5 : -0.5)); b.kick(at(bar, 0), 0.8); b.kick(at(bar, 2), 0.7); }
    if (part === 2) { b.snare(at(bar, 1), 0.45); b.snare(at(bar, 3), 0.5); for (let i = 0; i < 16; i++) b.bow(at(bar, i / 4), v[[0, 1, 2, 1][i % 4]] - 12, beat * 0.16, 0.45, i % 2 ? 0.3 : -0.3); if (bar % 4 === 0) b.horn(at(bar, 0), low[c] + 24, 2.6 * beat, 0.9); b.riff(at(bar, 0), low[c] + 12, 1.4 * beat, 0, 0.8); b.riff(at(bar, 2.5), low[c] + 12, 0.2 * beat, 1, 0.8); }
    if (bar % 8 === 0) b.impact(at(bar, 0), 0.8); if (bar % 8 === 6) b.riser(at(bar, 0), 8 * beat, 0.8);
  }
  b.finish({ drums: 0.9, guitar: 0.3, bass: 0.95, strings: 0.45, horns: 0.3, fx: 0.4 }, { peak: -4, squash: 1.2 });
};
tracks.win = () => {
  const beat = 60 / 138, b = band('win', 4.6, false), t = (q) => q * beat;
  [[0, 71, 0.4], [0.5, 71, 0.4], [1, 76, 0.9], [2, 74, 0.4], [2.5, 76, 0.4], [3, 79, 0.9], [4, 83, 3.6]].forEach(([q, m, l]) => { b.horn(t(q), m - 12, l * beat); if (q >= 3) b.lead(t(q), m, l * beat); });
  [[0, 40, 0.9], [1, 36, 1.8], [3, 38, 0.9], [4, 40, 3.8]].forEach(([q, m, l]) => { b.riff(t(q), m, l * beat, 0, 1); b.bass(t(q), m - 12 + (m < 38 ? 12 : 0), l * beat, 1); });
  for (const m of [64, 68, 71, 76]) b.pad(t(4), m, 3.4 * beat, 0.9, m % 2 ? 0.4 : -0.4); // the picardy third: it ends in major
  [0, 1, 1.5, 3, 4].forEach((q) => b.kick(t(q))); [0.5, 2, 3.5].forEach((q) => b.snare(t(q))); [2.5, 2.75, 3.25, 3.75].forEach((q, i) => b.tom(t(q), [150, 120, 100, 82][i], 1, i * 0.3 - 0.5)); b.taiko(t(4), 1); b.crash(t(0), 0.7); b.crash(t(4), 1.2, 0.3); b.crash(t(4), 1, -0.4); b.impact(t(4), 1.2);
  b.finish({ drums: 1.1, guitar: 0.6, bass: 0.7, strings: 0.45, horns: 0.75, fx: 0.4 }, { peak: -2, fade: 0.4 });
};
tracks.lose = () => {
  const beat = 60 / 84, b = band('lose', 4.4, false), t = (q) => q * beat;
  [[0, 64, 0.9], [1, 62, 0.9], [2, 59, 0.9], [3, 52, 2.6]].forEach(([q, m, l]) => b.horn(t(q), m, l * beat, 0.8)); [[0, 40], [1, 38], [2, 35], [3, 28]].forEach(([q, m]) => { b.bass(t(q), m, (q === 3 ? 2.4 : 0.95) * beat); });
  for (const m of [52, 55, 59]) b.pad(t(0), m, 2.8 * beat, 0.8, m % 2 ? 0.4 : -0.4); for (const m of [40, 47, 52, 55]) b.pad(t(3), m, 2.4 * beat, 0.9, m % 2 ? 0.4 : -0.4); b.riff(t(3), 28 + 12, 2.6 * beat, 0, 0.9); [0, 1, 2].forEach((q) => b.taiko(t(q), 0.7)); b.taiko(t(3), 1.1); b.impact(t(3), 1.2);
  b.finish({ drums: 0.8, guitar: 0.35, bass: 0.8, strings: 0.6, horns: 0.6, fx: 0.6 }, { peak: -2, fade: 0.45 });
};
const names = only.length ? only : Object.keys(tracks);
for (const n of names) tracks[n]();
console.log(`Music: ${names.join(', ')}`);
