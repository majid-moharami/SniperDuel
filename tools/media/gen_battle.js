'use strict';
// Everything loud in a duel: twelve rifles, explosions, impacts, breaking cover, being hurt.
// A shot is modelled the way it happens: the muzzle blast (a pressure wave with a negative tail), its bounce off the
// ground, the roar of the escaping gas, the bullet's own crack, the action of the rifle, then the echo of the open place,
// everything squeezed by the limiter a real recording would have gone through.
const { rng, hashString, clamp, lerp } = require('./lib/util');
const S = require('./lib/synth');
const { convolve, place, inPlace, limit, writeStereo } = require('./lib/space');
const { SR, TAU, buf, filter, mixInto, burst, modes, drop, drive } = S;
const { stage, put, touch, thud, tumble, gravel, billow } = require('./lib/debris');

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
function action(out, r, t, amp, f = 1) { // steel on steel, damped by hand and stock: a click, not a ring
  for (const [d, g, p] of [[0, 1, 1], [0.03, 0.55, 0.8], [0.066, 0.8, 1.1]]) {
    burst(out, r, { t: t + d, decay: 0.0032, amp: amp * g * 1.2, type: 'bp', f: 1900 * f * p, q: 0.55 });
    burst(out, r, { t: t + d + 0.0012, decay: 0.009, amp: amp * g * 1.1, type: 'bp', f: 430 * f * p, q: 0.7 });
    burst(out, r, { t: t + d + 0.005 + 0.004 * r(), decay: 0.002, amp: amp * g * 0.5, type: 'bp', f: 3000 * f * p, q: 0.6 });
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

/** Stereo in, stereo out: the open place around a sound. */
const outdoors = (ears, r, o, wet) => ears.map((e) => { const w = convolve(e, place(r, { skew: 0.15, ...o })); return e.map((v, i) => v + w[i] * wet); });
const bell = (r, middle, spread) => middle + spread * (r() + r() + r() - 1.5);

/**
 * An explosion. The shock is so fast and strong that microphone and ear are overloaded; then the fireball grows in
 * several pushes and heaves, the ground shakes, the bang rolls back from the distance, and everything that flew up
 * comes down again.
 */
function boom(far) {
  return (r, name) => {
    const len = far ? 4.2 : 4, ears = stage(len), hot = stage(len);
    if (!far) for (const e of hot) { blast(e, 0, 0.0011, 3.4); blast(e, 0.0009, 0.0036, 3, 1.1); }
    for (const e of hot) blast(e, 0.001, 0.02, 2.6, 0.9);
    // Fire: a first tearing burst, then the ball opening in pushes.
    billow(hot, r, { attack: 0.001, decay: 0.05, amp: far ? 1.4 : 4.2, from: far ? 2600 : 15000, to: 900, fall: 0.05, heave: 420, depth: 0.95 });
    for (const [t, g, d] of [[0.012, 1, 0.12], [0.055, 0.85, 0.16], [0.12, 0.7, 0.24], [0.23, 0.45, 0.34]]) billow(hot, r, { t, attack: 0.012 + t * 0.2, decay: d, amp: g * 3.4, from: (far ? 900 : 3400) / (1 + t * 4), to: 170, fall: 0.14, heave: 34, depth: 0.85 });
    // Bass as moving air, not as a tone.
    billow(hot, r, { attack: 0.006, decay: 0.34, amp: 9, from: 120, to: 55, fall: 0.25, hp: 24, heave: 11, depth: 0.5, width: 0.2 });
    // Overload each ear: this is what makes a small speaker sound big.
    const loud = hot.map((e) => { const y = drive(e.map((v) => v * 0.9 + 0.12 * Math.abs(v)), 5); let m = 0; return y.map((v) => { m += (v - m) * 0.002; return v - m; }); });
    ears.forEach((e, k) => mixInto(e, loud[k], 0, 1));
    // Smoke and pressure rolling on.
    billow(ears, r, { t: 0.08, attack: 0.2, decay: 0.75, amp: far ? 1.5 : 1.1, from: 520, to: 120, fall: 0.9, heave: 9, depth: 0.9 });
    const rain = stage(len);
    if (!far) {
      for (let k = 0; k < 26; k++) tumble(rain, r, { t: 0.4 + 2 * r() ** 1.5, size: 0.08 + 0.2 * r() ** 2, amp: 0.2 + 0.35 * r(), stuff: 'stone', pan: r() * 1.8 - 0.9 });
      gravel(rain, r, { count: 260, when: () => 0.3 + 3 * r() ** 1.6, amp: 0.3, until: 3.5 });
    }
    const wide = [0, 1].map((k) => convolve(loud[k], place(r, { ...VALLEY, len: 3.6, skew: 0.2 })));
    writeStereo(name, limit(outdoors(ears, r, CLOSE, 0.5).map((e, k) => e.map((v, i) => v * (1 + 1.1 * Math.exp(-i / SR / 0.09)) + wide[k][i] * (far ? 2.6 : 1.5) * Math.min(1, i / SR / 0.25) + rain[k][i])), { drive: far ? 2 : 1.7, release: 0.12, knee: 0.7 }), { peak: -1, fade: 0.4 });
  };
}
def('explosion', boom(false));
def('explosion_far', boom(true));

/** A piece of wall that broke off and lands: one heavy, dull crunch and a few crumbs. */
const piece = (size) => (r, name) => {
  const ears = stage(0.9);
  put(ears, thud(r, size, 85), 0.001, 1.5, 0);
  for (let k = 0; k < 9; k++) put(ears, touch(r, size * (0.35 + 0.65 * r()), 0.55, 'stone'), 0.001 + 0.07 * r() ** 1.5, 0.75 * (0.4 + 0.6 * r()), r() * 0.8 - 0.4);
  gravel(ears, r, { count: 55, when: () => 0.02 + 0.5 * r() ** 1.7, amp: 0.3, until: 0.75 });
  writeStereo(name, limit(outdoors(ears, r, CLOSE, 0.4), { drive: 1.4, release: 0.08 }), { peak: -3, fade: 0.4 });
};
[0.4, 0.5, 0.34].forEach((s, i) => def('brick_' + (i + 1), piece(s)));

/** Impacts share one small outdoor space so they belong together. */
const hit = (len, draw, { wet = 0.8, squeeze = 1.9, peak = -2 } = {}) => (r, name) => { const d = buf(len); const y = draw(d, r) || d; writeStereo(name, limit(inPlace(y, r, CLOSE, wet), { drive: squeeze, release: 0.09 }), { peak, fade: 0.3 }); };
def('impact_concrete', (r, name) => { // the bullet bites, a puff of brick dust, chips on the ground
  const ears = stage(1);
  for (const e of ears) { blast(e, 0, 0.0005, 1.8); burst(e, r, { decay: 0.004, amp: 1.3, type: 'hp', f: 2600 }); }
  put(ears, touch(r, 0.16, 1, 'brick'), 0, 1.3, 0); put(ears, touch(r, 0.07, 1, 'stone'), 0.0012, 0.9, 0.2); put(ears, thud(r, 0.2, 130), 0, 0.8, 0);
  billow(ears, r, { attack: 0.002, decay: 0.035, amp: 1.1, from: 7000, to: 900, fall: 0.03, heave: 300, depth: 0.8 });
  gravel(ears, r, { count: 46, when: () => 0.05 + 0.6 * r() ** 1.3, amp: 0.42, until: 0.8 });
  writeStereo(name, limit(outdoors(ears, r, CLOSE, 0.5), { drive: 1.7, release: 0.07 }), { peak: -2, fade: 0.3 });
});
def('impact_wood', hit(0.7, (d, r) => {
  blast(d, 0, 0.0008, 1.6); mixInto(d, touch(r, 0.35, 1, 'wood'), 0, 1.5);
  burst(d, r, { decay: 0.007, amp: 1.5, type: 'bp', f: 2300, q: 0.6 }); for (let k = 0; k < 7; k++) burst(d, r, { t: 0.004 + 0.05 * r(), decay: 0.003, amp: 0.9 * r(), type: 'bp', f: 1400 + 1800 * r(), q: 2.4 }); // splitting fibres
  scatter(d, r, { from: 0.04, to: 0.5, count: 26, f: 1500, amp: 0.5, decay: 0.004, q: 3 }); }));
def('impact_metal', hit(1.4, (d, r) => {
  blast(d, 0, 0.0005, 1.6); burst(d, r, { decay: 0.004, amp: 1.5, type: 'bp', f: 2600, q: 0.5 });
  mixInto(d, touch(r, 0.4, 1, 'metal'), 0, 1.6); drop(d, { f0: 240, f1: 110, fall: 0.02, decay: 0.03, amp: 0.7 });
}));
def('impact_sand', hit(0.7, (d, r) => {
  roar(d, r, { attack: 0.002, decay: 0.04, amp: 2, from: 2400, to: 260, fall: 0.03, rough: 0.5 }); drop(d, { f0: 135, f1: 66, fall: 0.03, decay: 0.045, amp: 1.2, attack: 0.002 });
  burst(d, r, { t: 0.012, attack: 0.03, decay: 0.11, amp: 0.5, type: 'bp', f: 4600, q: 0.5 }); scatter(d, r, { from: 0.05, to: 0.55, count: 160, f: 5200, amp: 0.3, decay: 0.0012 }); }, { wet: 0.4 }));
def('impact_body', hit(0.5, (d, r) => {
  drop(d, { f0: 185, f1: 64, fall: 0.024, decay: 0.05, amp: 1.5 }); roar(d, r, { attack: 0.001, decay: 0.02, amp: 1.5, from: 2600, to: 420, fall: 0.012 }); burst(d, r, { t: 0.006, attack: 0.004, decay: 0.03, amp: 0.7, type: 'bp', f: 820, q: 1.1 });
  burst(d, r, { t: 0.02, attack: 0.01, decay: 0.03, amp: 0.3, type: 'bp', f: 3200, q: 0.7 }); }, { wet: 0.4 }));
def('prop_break', (r, name) => { // boards crack one after another, split along the grain and clatter to the ground
  const ears = stage(1.9);
  for (const e of ears) blast(e, 0, 0.0016, 1.1);
  for (let k = 0; k < 11; k++) {
    const t = 0.12 * r() ** 1.6, g = 1.1 - t * 4, pan = r() * 1.2 - 0.6;
    put(ears, touch(r, 0.25 + 0.5 * r(), 1, 'wood'), t, g, pan);
    for (let s = 0; s < 7; s++) put(ears, touch(r, 0.05 + 0.06 * r(), 1, 'wood'), t + 0.035 * r(), g * 0.5 * r(), pan); // splinters
  }
  put(ears, thud(r, 0.5, 100), 0.002, 1.2, 0);
  for (let k = 0; k < 13; k++) tumble(ears, r, { t: bell(r, 0.42, 0.2), size: 0.22 + 0.5 * r(), amp: 0.35 + 0.45 * r(), stuff: 'wood', pan: r() * 1.6 - 0.8 });
  gravel(ears, r, { count: 60, when: () => 0.1 + 1.1 * r() ** 1.3, amp: 0.28, stuff: 'wood', from: 0.03, to: 0.12, until: 1.5 });
  billow(ears, r, { t: 0.02, attack: 0.06, decay: 0.14, amp: 0.22, from: 3200, to: 700, fall: 0.2 });
  writeStereo(name, limit(outdoors(ears, r, CLOSE, 0.45), { drive: 1.9, release: 0.1 }), { peak: -1.5, fade: 0.3 });
});
def('prop_break_stone', (r, name) => { // one block: a dull crack, big lumps, a little rubble
  const ears = stage(1.9);
  for (const e of ears) blast(e, 0, 0.0018, 1.3);
  for (let k = 0; k < 12; k++) { const t = 0.09 * r() ** 1.7; put(ears, touch(r, 0.12 + 0.45 * r(), 1, 'stone'), t, 1.1 - t * 5, r() * 1.2 - 0.6); }
  billow(ears, r, { attack: 0.001, decay: 0.05, amp: 1, from: 5200, to: 420, fall: 0.05, heave: 260, depth: 0.9 });
  put(ears, thud(r, 0.7, 85), 0.002, 1.6, 0);
  for (let k = 0; k < 12; k++) tumble(ears, r, { t: Math.max(0.12, bell(r, 0.38, 0.2)), size: 0.16 + 0.3 * r(), amp: 0.4 + 0.5 * r(), stuff: 'stone', pan: r() * 1.6 - 0.8 });
  gravel(ears, r, { count: 190, when: () => 0.06 + 1.2 * r() ** 1.4, amp: 0.32, until: 1.6 });
  writeStereo(name, limit(outdoors(ears, r, CLOSE, 0.5), { drive: 1.9, release: 0.12 }), { peak: -1.5, fade: 0.3 });
});
def('prop_break_metal', (r, name) => { // sheet and frame give way, then clang down
  const ears = stage(2);
  for (const e of ears) blast(e, 0, 0.0014, 1.4);
  for (let k = 0; k < 7; k++) { const t = 0.1 * r() ** 1.6; put(ears, touch(r, 0.4 + 0.7 * r(), 0.9, 'metal'), t, 0.9 - t * 4, r() - 0.5); put(ears, touch(r, 0.15, 1, 'stone'), t, 0.5, 0); }
  put(ears, thud(r, 0.7, 95), 0.002, 1.5, 0);
  for (let k = 0; k < 9; k++) tumble(ears, r, { t: bell(r, 0.42, 0.2), size: 0.3 + 0.6 * r(), amp: 0.25 + 0.35 * r(), stuff: 'metal', pan: r() * 1.6 - 0.8, bounces: 2 });
  gravel(ears, r, { count: 26, when: () => 0.15 + 1.1 * r() ** 1.3, amp: 0.2, stuff: 'metal', from: 0.04, to: 0.1, until: 1.5 });
  writeStereo(name, limit(outdoors(ears, r, CLOSE, 0.5), { drive: 1.8, release: 0.1 }), { peak: -1.5, fade: 0.35 });
});
def('prop_break_sand', (r, name) => { // bags, straw, tyres: a heavy flop and a long pour
  const ears = stage(1.7);
  for (const [t, g] of [[0, 1.6], [0.16, 0.9], [0.27, 1.1], [0.41, 0.7], [0.58, 0.45]]) { put(ears, thud(r, 0.5 + 0.4 * r(), 100), t, g * 1.4, r() - 0.5); billow(ears, r, { t, attack: 0.003, decay: 0.035, amp: g * 0.8, from: 1900, to: 400, fall: 0.03, heave: 200, depth: 0.7 }); }
  billow(ears, r, { t: 0.05, attack: 0.12, decay: 0.24, amp: 0.45, from: 6500, to: 2600, fall: 0.5, hp: 900, heave: 60, depth: 0.6 });
  gravel(ears, r, { count: 240, when: () => 0.05 + 1.1 * r() ** 1.2, amp: 0.13, from: 0.006, to: 0.014, until: 1.5 });
  writeStereo(name, limit(outdoors(ears, r, CLOSE, 0.35), { drive: 1.6, release: 0.1 }), { peak: -2, fade: 0.3 });
});
/**
 * A wall coming down is one mass, not single bricks: a dull crack, then a roar that swells and rolls out, made of
 * hundreds of overlapping crushing lumps over shaking ground, with gravel trickling after it.
 */
const fallen = (late, weight) => (r, name) => {
  const len = 3, ears = stage(len);
  for (const e of ears) blast(e, 0, 0.003, 1.4);
  for (let k = 0; k < 16; k++) { const t = 0.12 * r() ** 1.7; put(ears, touch(r, 0.25 + 0.5 * r(), 0.8, 'stone'), t, 1.1 - t * 4, r() * 1.2 - 0.6); }
  put(ears, thud(r, 0.9, 75), 0.002, 2, 0);
  billow(ears, r, { attack: 0.002, decay: 0.09, amp: 1, from: 3000, to: 350, fall: 0.06, heave: 120, depth: 0.8 });
  // The mass arrives.
  for (let k = 0; k < 150; k++) { const t = Math.max(0.05, bell(r, late, 0.34)); put(ears, touch(r, 0.18 + 0.5 * r() ** 2, 0.25 + 0.5 * r(), 'stone'), t, (0.25 + 0.45 * r()) * weight, r() * 1.8 - 0.9); }
  for (let k = 0; k < 9; k++) put(ears, thud(r, 0.6 + 0.6 * r(), 70), Math.max(0.08, bell(r, late, 0.22)), 1.3 * weight, r() * 0.6 - 0.3);
  billow(ears, r, { t: 0.04, attack: late * 0.8, decay: 0.26, amp: 4.6 * weight, from: 150, to: 70, fall: 0.6, hp: 28, heave: 13 });
  billow(ears, r, { t: 0.05, attack: late * 0.85, decay: 0.2, amp: 1.5 * weight, from: 1500, to: 380, fall: 0.6, hp: 120, heave: 70, depth: 0.9 }); // lumps grinding on lumps
  gravel(ears, r, { count: 420, when: () => late * 0.6 + 1.9 * r() ** 1.9, amp: 0.24, from: 0.015, to: 0.06, until: 2.6 });
  billow(ears, r, { t: 0.2, attack: 0.35, decay: 0.45, amp: 0.2, from: 2400, to: 500, fall: 0.7, hp: 200, heave: 9 }); // dust
  writeStereo(name, limit(outdoors(ears, r, CLOSE, 0.5), { drive: 1.7, release: 0.16 }), { peak: -1, fade: 0.45 });
};
def('wall_break', fallen(0.34, 1));
def('wall_break_2', fallen(0.42, 1.1));
def('bullet_fly', (r, name) => { // slow motion: air tearing past, pitched down, swelling towards the hit
  const len = 1.5, d = buf(len), n = new Float64Array(d.length).map(() => r() * 2 - 1), a = filter(n, 'bp', (t) => 420 + 900 * (t / len) ** 2, 2.2), b = filter(n, 'bp', (t) => 1500 + 3600 * (t / len) ** 3, 3); let p = 0;
  for (let i = 0; i < d.length; i++) { const t = i / SR, u = t / len; p += (TAU * (46 + 26 * u)) / SR; d[i] = (a[i] * 1.3 + b[i] * 0.6 * (0.7 + 0.3 * Math.sin(TAU * (11 + 22 * u) * t))) * (0.15 + u ** 2) + Math.sin(p) * 0.5 * (0.35 + 0.65 * u) * Math.min(1, t / 0.1); }
  drop(d, { f0: 90, f1: 34, fall: 0.2, decay: 0.2, amp: 1.2 });
  writeStereo(name, limit(inPlace(d, r, CLOSE, 0.8), { drive: 2 }), { peak: -3, fade: 0.04 });
});
def('headshot', (r, name) => { // helmet: a hard metal knock with weight under it
  const d = buf(1.1); blast(d, 0, 0.0014, 2.2); drop(d, { f0: 200, f1: 44, fall: 0.035, decay: 0.12, amp: 1.7 }); burst(d, r, { decay: 0.006, amp: 1.6, type: 'hp', f: 2600 }); roar(d, r, { decay: 0.035, amp: 1.2, from: 5200, to: 500, fall: 0.02 });
  mixInto(d, touch(r, 0.25, 0.8, 'metal'), 0.001, 1.1);
  writeStereo(name, limit(inPlace(d, r, { ...CITY, len: 1 }, 1.6), { drive: 1.9, release: 0.12 }), { fade: 0.4 });
});

def('bolt', hit(0.6, (d, r) => { // the bolt drawn back and pushed home, heard from behind the rifle: oiled steel, no ringing
  for (const [t, g, f] of [[0.004, 0.45, 1.1], [0.12, 0.7, 0.85], [0.3, 1, 0.75]]) action(d, r, t, g * 0.7, f);
  for (const [t, l, a, b] of [[0.04, 0.08, 1500, 2300], [0.215, 0.085, 2300, 1300]]) burst(d, r, { t, attack: l * 0.6, decay: l * 0.35, amp: 0.5, type: 'bp', f: (s) => lerp(a, b, clamp(s / l)), q: 0.7, len: l * 2 });
  d.set(filter(d, 'lp', 5200)); }, { wet: 0.3, squeeze: 1.3, peak: -4 }));
def('ui_equip', hit(0.32, (d, r) => { // taking something up: a brush of cloth and a soft, low pat
  burst(d, r, { attack: 0.05, decay: 0.03, amp: 0.5, type: 'bp', f: (s) => 900 + 5000 * s, q: 0.6, len: 0.2 });
  burst(d, r, { t: 0.075, attack: 0.002, decay: 0.022, amp: 1.5, type: 'lp', f: 420 }); burst(d, r, { t: 0.076, attack: 0.001, decay: 0.008, amp: 0.45, type: 'bp', f: 1100, q: 0.5 });
  d.set(filter(d, 'lp', 4200)); }, { wet: 0.12, squeeze: 1.1, peak: -6 }));
def('casing', hit(0.5, (d, r) => { for (const [t, g] of [[0.004, 1], [0.12, 0.45], [0.19, 0.2]]) { // brass on the ground, small and short
  burst(d, r, { t, decay: 0.0025, amp: g, type: 'bp', f: 4200, q: 0.5 }); burst(d, r, { t, decay: 0.006, amp: g * 0.7, type: 'bp', f: 1500, q: 0.6 });
  modes(d, t, Array.from({ length: 60 }, () => [2000 + 6000 * r(), 0.003 + 0.006 * r(), 0.03 * r()]), g); } }, { wet: 0.4, squeeze: 1.2, peak: -5 }));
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
