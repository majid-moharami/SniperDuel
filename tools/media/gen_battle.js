'use strict';
// Everything loud in a duel: twelve rifles, explosions, impacts, breaking cover, being hurt.
// A shot is modelled the way it happens: the muzzle blast (a pressure wave with a negative tail), its bounce off the
// ground, the roar of the escaping gas, the bullet's own crack, the action of the rifle, then the echo of the open place,
// everything squeezed by the limiter a real recording would have gone through.
const { rng, hashString, clamp, lerp } = require('./lib/util');
const S = require('./lib/synth');
const { convolve, place, inPlace, limit, writeStereo } = require('./lib/space');
const { SR, TAU, buf, filter, mixInto, burst, modes, drop, drive } = S;

const sounds = {}, only = process.argv.slice(2);
const def = (name, draw) => { sounds[name] = () => draw(rng(hashString(name)), name); };

/** Friedlander wave: the pressure of a blast. width = seconds until the pressure falls below normal. */
function blast(out, t, width, amp, steep = 1.4) {
  const n = Math.round(width * 9 * SR), o = Math.round(t * SR);
  for (let i = 0; i < n && o + i < out.length; i++) { const u = i / SR / width; out[o + i] += amp * Math.min(1, (i + 1) / 3) * (1 - u) * Math.exp(-steep * u); }
}
/** Rough gas noise: the level flickers the way turbulence does. */
function roar(out, r, { t = 0, attack = 0.001, decay, amp, from, to, fall, q = 0.7, rough = 0.6, grain = 300 }) {
  const b = buf(attack + decay * 7), y0 = new Float64Array(b.length); let e = 1, w = 1;
  for (let i = 0; i < b.length; i++) y0[i] = r() * 2 - 1;
  const y = filter(filter(y0, 'lp', (s) => to + (from - to) * Math.exp(-s / fall), q), 'hp', 45);
  for (let i = 0; i < b.length; i++) { const s = i / SR; if (i % Math.round(SR / grain) === 0) w = 1 - rough + rough * 2.2 * r() ** 1.6; e += (w - e) * 0.03; b[i] = y[i] * e * Math.min(1, s / attack) * Math.exp(-Math.max(0, s - attack) / decay) * Math.min(1, (b.length - i) / 300); }
  mixInto(out, b, t, amp);
}
function scatter(out, r, { from, to, count, f, spread = 0.7, decay = 0.006, amp, q = 1.5, bias = 2 }) {
  for (let i = 0; i < count; i++) { const u = r() ** bias, g = (1 - u) ** 1.3 * (0.2 + 0.8 * r() ** 2.5); burst(out, r, { t: from + (to - from) * u, decay: decay * (0.5 + r()), amp: amp * g, type: 'bp', f: f * 2 ** ((r() - 0.5) * 2 * spread), q }); }
}
/** Bolt or slide: a few dull steel contacts, close to the ear. */
function action(out, r, t, amp, f = 1) {
  for (const [d, g, p] of [[0, 1, 1], [0.034, 0.7, 0.8], [0.071, 0.9, 1.15]]) {
    burst(out, r, { t: t + d, decay: 0.005, amp: amp * g, type: 'bp', f: 2700 * f * p, q: 0.8 });
    modes(out, t + d, [[620, 0.012, 0.6], [1480, 0.014, 0.5], [2360, 0.012, 0.4], [3890, 0.008, 0.25]].map(([a, k, g2]) => [a * f * p, k, g2]), amp * g * 0.7);
  }
}

const CITY = { len: 2.2, rt: [1.7, 1.6, 1.4, 1.15, 0.85, 0.55, 0.3], build: 0.03, slaps: [[0.07, 0.55, 0.007, 5200], [0.13, 0.5, 0.012, 3600], [0.21, 0.42, 0.018, 2600], [0.34, 0.34, 0.028, 1900], [0.52, 0.22, 0.04, 1300]] };
const VALLEY = { len: 3, rt: [3, 2.7, 2.3, 1.7, 1.1, 0.6, 0.3], build: 0.07, slaps: [[0.17, 0.4, 0.02, 3000], [0.38, 0.55, 0.035, 2200], [0.71, 0.42, 0.05, 1500], [1.12, 0.26, 0.07, 1000]] };
const CLOSE = { len: 0.9, rt: [0.6, 0.55, 0.5, 0.42, 0.34, 0.24, 0.15], build: 0.006, slaps: [[0.028, 0.5, 0.004, 6500], [0.06, 0.35, 0.007, 4500]] };

/** o: caliber (0.5 small .. 2 cannon), crack, bright, wet, where, bolt ... */
function rifle(o) {
  return (r, name) => {
    const c = o.caliber, len = o.len || 2.2;
    let d = buf(len);
    if (o.crack) { const w = 0.00016 + 0.00008 * c, n = Math.round(w * 2 * SR); for (let i = 0; i < n; i++) d[i] += o.crack * 1.7 * (1 - (2 * i) / n); burst(d, r, { t: 0.0002, decay: 0.0035, amp: o.crack * 1.6, type: 'hp', f: 3400, q: 0.7 }); }
    const at = o.crack ? 0.0028 : 0;
    blast(d, at, 0.0009 + 0.0011 * c, 2.2);
    blast(d, at + 0.0017, 0.0011 + 0.0013 * c, 1.1);     // off the ground
    blast(d, at + 0.0004, 0.004 + 0.005 * c, 0.9 * c);    // the push in the chest
    roar(d, r, { t: at, attack: 0.0006, decay: 0.017 + 0.012 * c, amp: 2.4, from: o.bright, to: 900, fall: 0.012, rough: 0.8, grain: 900 });
    roar(d, r, { t: at + 0.004, attack: 0.004, decay: 0.05 + 0.045 * c, amp: 1.5 * Math.sqrt(c), from: o.bright * 0.35, to: 260, fall: 0.05 + 0.02 * c, rough: 0.75, grain: 240 });
    drop(d, { t: at, f0: 170 / Math.sqrt(c), f1: 46 / Math.sqrt(c), fall: 0.03 + 0.012 * c, decay: 0.06 + 0.05 * c, amp: 1.3 * c });
    burst(d, r, { t: at, attack: 0.001, decay: 0.028 + 0.012 * c, amp: 1.6, type: 'bp', f: o.bark || 620, q: 1 });     // what a phone speaker can still show of the punch
    d = drive(d, o.drive || 2.6);
    if (o.extra) o.extra(d, r);
    const send = filter(d, 'hp', 60);
    const near = inPlace(send, r, CLOSE, 1.4, 1), wide = [0, 1].map(() => convolve(send, place(r, { skew: 0.15, ...(o.where || CITY) })));
    const metal = buf(len); if (o.bolt) action(metal, r, o.bolt, 0.16, o.steel || 1);
    const ears = near.map((e, k) => e.map((v, i) => v + wide[k][i] * o.wet * 0.3 + metal[i] * (k ? 1.1 : 0.9)));
    writeStereo(name, limit(ears, { drive: o.squeeze || 2, release: o.release || 0.13 }), { fade: 0.3 });
  };
}
def('shot_scout', rifle({ caliber: 1, crack: 1, bright: 9500, wet: 3.2 }));
def('shot_ranger', rifle({ caliber: 0.8, crack: 1.1, bright: 11000, wet: 2.6, bark: 780, bolt: 0.055, steel: 1.15, len: 1.9 }));
def('shot_viper', rifle({ caliber: 0.55, crack: 0.9, bright: 12500, wet: 1.7, bark: 980, bolt: 0.038, steel: 1.4, len: 1.2, release: 0.08, where: { ...CITY, len: 1.2 } }));
def('shot_breaker', rifle({ caliber: 1.7, crack: 0.8, bright: 7000, wet: 3.8, bark: 420, drive: 3.4, squeeze: 2.6, release: 0.2, len: 2.6 }));
def('shot_hawk', rifle({ caliber: 0.75, crack: 1.9, bright: 13500, wet: 3.4, bark: 900, drive: 2.2, where: { ...VALLEY, len: 2.2 }, len: 2.3 }));
def('shot_falcon', rifle({ caliber: 0.85, crack: 1.3, bright: 10500, wet: 2.4, bark: 700, bolt: 0.045, steel: 0.95, len: 1.7, release: 0.1 }));
def('shot_longbow', rifle({ caliber: 1.25, crack: 0.45, bright: 5600, wet: 5, bark: 480, drive: 2, where: VALLEY, len: 3, release: 0.22 }));
def('shot_titan', rifle({ caliber: 2.3, crack: 0.5, bright: 5200, wet: 4.4, bark: 330, drive: 4, squeeze: 3.2, release: 0.28, len: 3, where: { ...VALLEY, len: 2.8 }, extra: (d, r) => { modes(d, 0.004, [[312, 0.05, 0.1], [787, 0.04, 0.07], [1343, 0.03, 0.05]], 1); roar(d, r, { t: 0.03, attack: 0.03, decay: 0.24, amp: 0.9, from: 900, to: 110, fall: 0.12, grain: 70 }); } }));
// Silenced: gas hissing out behind a dull thump, the bolt louder than the shot, no echo from the walls.
def('shot_ghost', (r, name) => {
  let d = buf(0.9);
  blast(d, 0, 0.004, 1.2); drop(d, { f0: 210, f1: 70, fall: 0.02, decay: 0.05, amp: 1.2 });
  roar(d, r, { attack: 0.002, decay: 0.035, amp: 1.9, from: 3800, to: 700, fall: 0.03, rough: 0.5, grain: 500 });
  burst(d, r, { t: 0.004, attack: 0.006, decay: 0.07, amp: 0.5, type: 'bp', f: (t) => 5200 - 9000 * t, q: 0.6, len: 0.4 });
  burst(d, r, { t: 0.001, decay: 0.012, amp: 0.7, type: 'bp', f: 1250, q: 1.6 });
  d = drive(d, 1.8);
  action(d, r, 0.06, 0.4, 0.9);
  writeStereo(name, limit(inPlace(d, r, CLOSE, 1.1), { drive: 2.6, release: 0.06 }), { peak: -3, fade: 0.3 });
});
// Rail gun: coils wind up in a blink, a lightning crack, the air slams shut, sparks.
def('shot_arc', (r, name) => {
  let d = buf(2), p = 0, q = 0;
  for (let i = 0; i < d.length; i++) {
    const t = i / SR, up = t < 0.06, f = up ? 240 + 5200 * (t / 0.06) ** 3 : 60 + 1700 * Math.exp(-(t - 0.06) / 0.035);
    p += (TAU * f) / SR; q += (TAU * f * 2.41) / SR;
    d[i] = Math.sin(p + (up ? 1 : 3.2) * Math.sin(q)) * (up ? 0.16 * (t / 0.06) ** 2 : 0.8 * Math.exp(-(t - 0.06) / 0.07));
  }
  blast(d, 0.06, 0.0016, 2.6); blast(d, 0.0618, 0.007, 1.3);
  for (let k = 0; k < 46; k++) { const t = 0.06 + 0.16 * r() ** 2.2, g = Math.exp(-(t - 0.06) / 0.05); blast(d, t, 0.00012 + 0.0003 * r(), 1.6 * g * (r() < 0.5 ? -1 : 1)); burst(d, r, { t, decay: 0.002, amp: 1.2 * g, type: 'hp', f: 3800 }); }
  roar(d, r, { t: 0.06, decay: 0.09, amp: 1.5, from: 9000, to: 420, fall: 0.03, rough: 0.9, grain: 420 });
  drop(d, { t: 0.06, f0: 190, f1: 40, fall: 0.05, decay: 0.14, amp: 1.6 });
  d = drive(d, 2.8);
  for (let i = 0, a = 0; i < d.length; i++) { const t = i / SR - 0.09; if (t < 0) continue; a += (TAU * 100) / SR; d[i] += (Math.abs(Math.sin(a)) ** 12 + 0.2 * Math.sin(a * 6)) * 0.13 * Math.exp(-t / 0.28) * (r() < 0.9 ? 1 : 0.2); }
  scatter(d, r, { from: 0.15, to: 0.95, count: 60, f: 6200, amp: 0.35, decay: 0.0015, q: 4 });
  const near = inPlace(d, r, CLOSE, 1), wide = [0, 1].map(() => convolve(d, place(r, CITY)));
  writeStereo(name, limit(near.map((e, k) => e.map((v, i) => v + wide[k][i] * 1.2)), { drive: 2.2, release: 0.14 }), { fade: 0.3 });
});
def('shot_glacier', rifle({ caliber: 1.05, crack: 1.5, bright: 12500, wet: 3.2, bark: 640, len: 2.3, extra: (d, r) => { // a sheet of ice giving way
  for (let k = 0; k < 34; k++) { const t = 0.012 + 0.5 * r() ** 2.3, f = 2300 * 2 ** (r() * 1.9), g = 0.2 * (1 - t) * (0.3 + 0.7 * r()); modes(d, t, [[f, 0.03 + 0.05 * r(), g], [f * 1.51, 0.03, g * 0.6], [f * 2.27, 0.02, g * 0.4]]); }
  drop(d, { t: 0.01, f0: 2600, f1: 210, fall: 0.045, decay: 0.09, amp: 0.3 }); } }));
def('shot_dragon', rifle({ caliber: 1.35, crack: 0.7, bright: 8000, wet: 2.8, bark: 520, len: 2.4, drive: 3.4, squeeze: 2.4, release: 0.2, extra: (d, r) => { // a tongue of fire behind every round
  roar(d, r, { t: 0.02, attack: 0.05, decay: 0.2, amp: 1.1, from: 2600, to: 240, fall: 0.22, rough: 0.95, grain: 46 }); scatter(d, r, { from: 0.08, to: 0.9, count: 70, f: 2600, amp: 0.4, decay: 0.002, q: 2 }); } }));

function boom(size) {
  return (r, name) => {
    const len = 3.4; let d = buf(len);
    blast(d, 0, 0.004 * size, 2.4, 1.1); blast(d, 0.0031, 0.006 * size, 1.4); blast(d, 0.001, 0.021 * size, 1.8);
    roar(d, r, { attack: 0.001, decay: 0.055, amp: 2.6, from: 12000, to: 700, fall: 0.03, rough: 0.9, grain: 700 });
    roar(d, r, { t: 0.01, attack: 0.012, decay: 0.26 * size, amp: 2.4, from: 2600, to: 150, fall: 0.16, rough: 0.9, grain: 60 });
    drop(d, { f0: 95, f1: 29, fall: 0.11, decay: 0.34 * size, amp: 2.4 });
    burst(d, r, { t: 0.002, decay: 0.07, amp: 1.7, type: 'bp', f: 380, q: 0.9 });
    d = drive(d, 4);
    const rubble = buf(len);
    scatter(rubble, r, { from: 0.28, to: 2.4, count: 190, f: 1300, amp: 0.3, decay: 0.008, bias: 1.4, spread: 1.3 });
    for (let k = 0; k < 16; k++) { const t = 0.35 + 1.4 * r() ** 1.3; burst(rubble, r, { t, decay: 0.02, amp: 0.3 * (1 - t / 2.4), type: 'lp', f: 420 }); }
    roar(rubble, r, { t: 0.05, attack: 0.12, decay: 0.55 * size, amp: 0.55, from: 700, to: 90, fall: 0.6, rough: 1, grain: 24 });
    const near = inPlace(d.map((v, i) => v + rubble[i]), r, CLOSE, 0.9), wide = [0, 1].map(() => convolve(d, place(r, { ...VALLEY, len: 3 })));
    writeStereo(name, limit(near.map((e, k) => e.map((v, i) => v + wide[k][i] * 2.4)), { drive: 3.8, release: 0.36 }), { peak: -1, fade: 0.35 });
  };
}
def('explosion', boom(1));
def('explosion_far', boom(1.35));

/** Impacts share one small outdoor space so they belong together. */
const hit = (len, draw, { wet = 0.8, squeeze = 1.9, peak = -2 } = {}) => (r, name) => { const d = buf(len); const y = draw(d, r) || d; writeStereo(name, limit(inPlace(y, r, CLOSE, wet), { drive: squeeze, release: 0.09 }), { peak, fade: 0.3 }); };
def('impact_concrete', hit(0.9, (d, r) => {
  blast(d, 0, 0.0007, 2.2); burst(d, r, { decay: 0.007, amp: 2, type: 'hp', f: 1900 }); roar(d, r, { decay: 0.03, amp: 1.5, from: 5200, to: 700, fall: 0.012, grain: 900 });
  drop(d, { f0: 210, f1: 88, fall: 0.02, decay: 0.032, amp: 1 }); scatter(d, r, { from: 0.02, to: 0.6, count: 95, f: 2300, amp: 1, decay: 0.004, spread: 1.1 });
  burst(d, r, { t: 0.01, attack: 0.03, decay: 0.12, amp: 0.25, type: 'bp', f: 2600, q: 0.5 }); }));
def('impact_wood', hit(0.7, (d, r) => {
  blast(d, 0, 0.0008, 1.6); modes(d, 0, [[173, 0.03, 1], [391, 0.022, 0.9], [702, 0.016, 0.7], [1130, 0.011, 0.5], [1810, 0.008, 0.35]], 1);
  burst(d, r, { decay: 0.007, amp: 1.5, type: 'bp', f: 2300, q: 0.6 }); for (let k = 0; k < 7; k++) burst(d, r, { t: 0.004 + 0.05 * r(), decay: 0.003, amp: 0.9 * r(), type: 'bp', f: 1400 + 1800 * r(), q: 2.4 }); // splitting fibres
  scatter(d, r, { from: 0.04, to: 0.5, count: 26, f: 1500, amp: 0.5, decay: 0.004, q: 3 }); }));
def('impact_metal', hit(1.4, (d, r) => {
  blast(d, 0, 0.0005, 2); burst(d, r, { decay: 0.004, amp: 2, type: 'hp', f: 2600 });
  modes(d, 0, [[417, 0.05, 0.6], [983, 0.09, 0.55], [1621, 0.08, 0.5], [2467, 0.075, 0.4], [2489, 0.07, 0.35], [3718, 0.05, 0.3], [5310, 0.035, 0.22], [7420, 0.02, 0.14]], 0.9); drop(d, { f0: 240, f1: 110, fall: 0.02, decay: 0.035, amp: 0.9 });
  let p = 0; const f0 = 3300; for (let i = Math.round(0.02 * SR); i < d.length; i++) { const t = i / SR - 0.02, f = f0 * Math.exp(-t / 0.75) * (1 + 0.012 * Math.sin(TAU * 27 * t)); p += (TAU * f) / SR; d[i] += (Math.sin(p) + 0.35 * Math.sin(2.01 * p) + (r() * 2 - 1) * 0.25) * 0.2 * Math.min(1, t / 0.02) * Math.exp(-t / 0.17) * (0.65 + 0.35 * Math.sin(TAU * 31 * t)); } // ricochet
}));
def('impact_sand', hit(0.7, (d, r) => {
  roar(d, r, { attack: 0.002, decay: 0.04, amp: 2, from: 2400, to: 260, fall: 0.03, rough: 0.5 }); drop(d, { f0: 135, f1: 66, fall: 0.03, decay: 0.045, amp: 1.2, attack: 0.002 });
  burst(d, r, { t: 0.012, attack: 0.03, decay: 0.11, amp: 0.5, type: 'bp', f: 4600, q: 0.5 }); scatter(d, r, { from: 0.05, to: 0.55, count: 160, f: 5200, amp: 0.3, decay: 0.0012 }); }, { wet: 0.4 }));
def('impact_body', hit(0.5, (d, r) => {
  drop(d, { f0: 185, f1: 64, fall: 0.024, decay: 0.05, amp: 1.5 }); roar(d, r, { attack: 0.001, decay: 0.02, amp: 1.5, from: 2600, to: 420, fall: 0.012 }); burst(d, r, { t: 0.006, attack: 0.004, decay: 0.03, amp: 0.7, type: 'bp', f: 820, q: 1.1 });
  burst(d, r, { t: 0.02, attack: 0.01, decay: 0.03, amp: 0.3, type: 'bp', f: 3200, q: 0.7 }); }, { wet: 0.4 }));
def('prop_break', hit(1.6, (d, r) => {
  blast(d, 0, 0.002, 1.6); for (let k = 0; k < 12; k++) { const t = 0.16 * r() ** 1.5; modes(d, t, [[150 + 260 * r(), 0.03, 0.6], [520 + 600 * r(), 0.018, 0.5], [1300 + 900 * r(), 0.009, 0.35]], 1 - t * 3); burst(d, r, { t, decay: 0.005, amp: 1.1 * (1 - t * 3), type: 'bp', f: 1900 + 1500 * r(), q: 1.2 }); }
  drop(d, { f0: 140, f1: 55, fall: 0.04, decay: 0.09, amp: 1.2 }); scatter(d, r, { from: 0.05, to: 1.1, count: 60, f: 620, amp: 1.3, decay: 0.014, q: 2, bias: 1.5 }); scatter(d, r, { from: 0.05, to: 1.3, count: 170, f: 2200, amp: 0.7, decay: 0.004, bias: 1.4, spread: 1 }); }, { squeeze: 2.2 }));
def('wall_break', hit(2.2, (d, r) => { // a wall coming down: the crack, slabs hitting the ground, gravel, dust
  blast(d, 0, 0.003, 2); roar(d, r, { decay: 0.09, amp: 1.8, from: 4200, to: 260, fall: 0.05, grain: 300 }); drop(d, { f0: 120, f1: 42, fall: 0.05, decay: 0.14, amp: 1.8 });
  for (let k = 0; k < 15; k++) { const t = 0.08 + 0.95 * r() ** 1.25, g = 1.3 * (1 - t * 0.75) * (0.4 + 0.6 * r()); drop(d, { t, f0: 160 + 60 * r(), f1: 60, fall: 0.02, decay: 0.045, amp: g }); burst(d, r, { t, decay: 0.022, amp: g * 1.2, type: 'bp', f: 420 + 700 * r(), q: 0.8 }); burst(d, r, { t, decay: 0.004, amp: g, type: 'hp', f: 2400 }); }
  scatter(d, r, { from: 0.05, to: 1.8, count: 330, f: 1900, amp: 0.65, decay: 0.005, spread: 1.2, bias: 1.3 }); roar(d, r, { t: 0.1, attack: 0.16, decay: 0.35, amp: 0.45, from: 3000, to: 900, fall: 0.5, rough: 0.5 }); }, { squeeze: 2.6, wet: 1.2 }));
def('bullet_fly', (r, name) => { // slow motion: air tearing past, pitched down, swelling towards the hit
  const len = 1.5, d = buf(len), n = new Float64Array(d.length).map(() => r() * 2 - 1), a = filter(n, 'bp', (t) => 420 + 900 * (t / len) ** 2, 2.2), b = filter(n, 'bp', (t) => 1500 + 3600 * (t / len) ** 3, 3); let p = 0;
  for (let i = 0; i < d.length; i++) { const t = i / SR, u = t / len; p += (TAU * (46 + 26 * u)) / SR; d[i] = (a[i] * 1.3 + b[i] * 0.6 * (0.7 + 0.3 * Math.sin(TAU * (11 + 22 * u) * t))) * (0.15 + u ** 2) + Math.sin(p) * 0.5 * (0.35 + 0.65 * u) * Math.min(1, t / 0.1); }
  drop(d, { f0: 90, f1: 34, fall: 0.2, decay: 0.2, amp: 1.2 });
  writeStereo(name, limit(inPlace(d, r, CLOSE, 0.8), { drive: 2 }), { peak: -3, fade: 0.04 });
});
def('headshot', (r, name) => { // helmet: a hard metal knock with weight under it
  const d = buf(1.1); blast(d, 0, 0.0014, 2.2); drop(d, { f0: 200, f1: 44, fall: 0.035, decay: 0.12, amp: 1.7 }); burst(d, r, { decay: 0.006, amp: 1.6, type: 'hp', f: 2600 }); roar(d, r, { decay: 0.035, amp: 1.2, from: 5200, to: 500, fall: 0.02 });
  modes(d, 0.001, [[1240, 0.05, 0.5], [1873, 0.06, 0.5], [2790, 0.045, 0.45], [4130, 0.035, 0.3], [6020, 0.02, 0.2]], 0.7);
  writeStereo(name, limit(inPlace(d, r, { ...CITY, len: 1 }, 1.6), { drive: 1.9, release: 0.12 }), { fade: 0.4 });
});

def('bolt', hit(0.75, (d, r) => { // up, back, forward, down
  for (const [t, g, f] of [[0.004, 0.5, 1.25], [0.11, 0.8, 0.9], [0.3, 1, 0.8], [0.41, 0.7, 1.1]]) { action(d, r, t, g * 0.8, f); drop(d, { t, f0: 230, f1: 120, fall: 0.01, decay: 0.016, amp: g * 0.5 }); }
  for (const [t, l, a, b] of [[0.05, 0.075, 2300, 3300], [0.225, 0.075, 3300, 2100]]) burst(d, r, { t, attack: l * 0.6, decay: l * 0.35, amp: 0.4, type: 'bp', f: (s) => lerp(a, b, clamp(s / l)), q: 1.6, len: l * 2 }); }, { wet: 0.5, squeeze: 1.6 }));
def('casing', hit(0.8, (d, r) => { for (const [t, g] of [[0.004, 1], [0.13, 0.6], [0.215, 0.4], [0.268, 0.28], [0.3, 0.2], [0.322, 0.14]]) { modes(d, t, [[3340, 0.05, 0.6], [5230, 0.045, 0.7], [7610, 0.03, 0.5], [9870, 0.02, 0.3]].map(([f, k, a]) => [f * (0.98 + 0.04 * r()), k * (0.5 + g * 0.5), a]), g * 0.6); burst(d, r, { t, decay: 0.002, amp: g, type: 'hp', f: 3500 }); } }, { wet: 0.5, squeeze: 1.4 }));
const step = (f) => hit(0.32, (d, r) => { drop(d, { f0: 150 * f, f1: 70 * f, fall: 0.02, decay: 0.028, amp: 1 }); burst(d, r, { decay: 0.012, amp: 0.8, type: 'lp', f: 1300 * f }); burst(d, r, { t: 0.045, attack: 0.02, decay: 0.03, amp: 0.45, type: 'bp', f: 2300 * f, q: 0.6 }); scatter(d, r, { from: 0.005, to: 0.16, count: 26, f: 3300 * f, amp: 0.55, decay: 0.0016 }); }, { wet: 0.35, squeeze: 1.3 });
def('footstep_1', step(1)); def('footstep_2', step(0.9)); def('footstep_3', step(1.1)); def('footstep_4', step(0.96));

// ---------------------------------------------------------------- voices
/** A grunt: pulses of the vocal folds through throat and mouth, with breath, strain and a falling pitch. */
function grunt(o) {
  return (r, name) => {
    const len = o.len + 0.25, n = Math.round(len * SR), src = new Float64Array(n), air = new Float64Array(n);
    let p = 0, period = 1, amp = 1, wob = 0;
    for (let i = 0; i < n; i++) {
      const t = i / SR, u = clamp(t / o.len);
      wob += (r() - 0.5) * 0.004; wob *= 0.9995;
      const f0 = o.pitch * (1 + o.jump * Math.exp(-t / 0.045)) * (1 - o.fall * u) * (1 + wob);
      p += f0 / SR; if (p >= 1) { p -= 1; period = 1 + (r() - 0.5) * 0.09 * o.strain; amp = (0.8 + 0.4 * r()) * (r() < 0.16 * o.strain ? 0.5 : 1); }
      const g = p * period, open = 0.58; // Rosenberg pulse, differentiated: sharp closing edge
      src[i] = (g < 0.4 ? Math.sin((Math.PI * g) / 0.4) * 0.35 : g < open ? -1.6 * Math.sin((Math.PI * (g - 0.4)) / (open - 0.4) / 2) : 0) * amp;
      const e = Math.min(1, t / o.attack) * (u < 1 ? (1 - u) ** o.shape : 0);
      src[i] *= e; air[i] = (r() * 2 - 1) * (0.1 + o.breath * (0.4 + 0.6 * (g < open ? 1 : 0.3))) * (e + 0.5 * o.breath * Math.min(1, t / 0.03) * Math.exp(-Math.max(0, t - o.len * 0.7) / 0.06));
    }
    const mouth = src.map((v, i) => v + air[i] * 0.55), out = buf(len);
    o.from.forEach((f, k) => { const g = o.to[k], y = filter(mouth, 'bp', (t) => lerp(f, g, clamp(t / o.len)), [5, 8, 11, 12, 12][k]); mixInto(out, y, 0, [1, 0.75, 0.42, 0.26, 0.14][k]); });
    mixInto(out, filter(mouth, 'lp', 260), 0, 0.5);
    let y = drive(out, 1.4 + o.strain);
    drop(y, { f0: 170, f1: 70, fall: 0.02, decay: 0.035, amp: 0.45 }); burst(y, r, { decay: 0.018, amp: 0.5, type: 'lp', f: 1100 }); // the hit itself
    writeStereo(name, limit(inPlace(y, r, CLOSE, 0.35), { drive: 1.8, release: 0.08 }), { peak: -3, fade: 0.12 });
  };
}
const M = { pitch: 138, jump: 0.42, fall: 0.38, attack: 0.012, shape: 0.9, breath: 0.35, strain: 1, len: 0.3, from: [690, 1180, 2500, 3400, 4300], to: [520, 1020, 2400, 3300, 4200] };
const W = { ...M, pitch: 262, jump: 0.36, fall: 0.34, breath: 0.45, strain: 0.8, len: 0.28, from: [820, 1420, 2850, 3900, 4900], to: [590, 1260, 2750, 3800, 4800] };
def('hurt_m1', grunt(M)); def('hurt_m2', grunt({ ...M, pitch: 124, len: 0.24, from: [560, 1010, 2450, 3400, 4300], to: [430, 940, 2350, 3300, 4200] })); def('hurt_m3', grunt({ ...M, pitch: 156, len: 0.4, jump: 0.3, strain: 1.3 }));
def('hurt_f1', grunt(W)); def('hurt_f2', grunt({ ...W, pitch: 238, len: 0.23, from: [640, 1250, 2800, 3900, 4900], to: [500, 1150, 2700, 3800, 4800] })); def('hurt_f3', grunt({ ...W, pitch: 292, len: 0.36, strain: 1 }));
def('down_m', grunt({ ...M, pitch: 146, len: 0.85, fall: 0.52, shape: 1.3, breath: 0.6, strain: 1.3 })); def('down_f', grunt({ ...W, pitch: 270, len: 0.8, fall: 0.46, shape: 1.3, breath: 0.65 }));

const names = only.length ? only : Object.keys(sounds);
for (const n of names) sounds[n]();
console.log(`Battle: ${names.length} files`);
