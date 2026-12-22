'use strict';
// Checks every generated file and prints a table. Exits with 1 when something is out of range.
const fs = require('fs');
const path = require('path');
const { execFileSync } = require('child_process');
const { OUT } = require('./lib/util');

const EXPECT = {
  shot_scout: [1.2, 1.8], shot_breaker: [1.2, 1.8], shot_hawk: [1.2, 1.8], bolt: [0.6, 0.6], casing: [0.5, 0.5], dry_click: [0.05, 0.3],
  impact_concrete: [0.3, 1], impact_wood: [0.3, 1], impact_metal: [0.3, 1], impact_sand: [0.3, 1], impact_body: [0.2, 0.6], prop_break: [1.2, 1.2],
  explosion: [2.5, 2.5], smoke_hiss: [2, 2], grenade_pin: [0.2, 0.7], heal: [0.9, 0.9], hit_marker: [0.05, 0.15], headshot: [0.2, 0.7],
  footstep_1: [0.15, 0.4], footstep_2: [0.15, 0.4], ui_click: [0.04, 0.15], ui_back: [0.05, 0.25], ui_buy: [0.3, 0.8], ui_reward: [0.6, 1.2], ui_error: [0.2, 0.5],
  turn_start: [0.5, 1.2], countdown_tick: [0.05, 0.2], match_found: [0.8, 1.6], win: [3, 3], lose: [2.5, 2.5], ambience_wind: [12, 12], music_menu: [32, 32],
};
const LOOPS = ['ambience_wind', 'music_menu'];
let failures = 0;
const fail = (m) => { failures++; return `  FAIL ${m}`; };
const db = (v) => (20 * Math.log10(Math.max(v, 1e-9))).toFixed(1);

function centroid(x, at) { // spectral centre of a 4096-sample Hann window
  const n = 4096, re = new Float64Array(n), im = new Float64Array(n);
  for (let i = 0; i < n; i++) re[i] = (x[at + i] || 0) * (0.5 - 0.5 * Math.cos((2 * Math.PI * i) / n));
  for (let i = 1, j = 0; i < n; i++) { let b = n >> 1; for (; j & b; b >>= 1) j ^= b; j ^= b; if (i < j) { [re[i], re[j]] = [re[j], re[i]]; } }
  for (let len = 2; len <= n; len <<= 1) for (let i = 0; i < n; i += len) for (let k = 0; k < len / 2; k++) {
    const a = (-2 * Math.PI * k) / len, c = Math.cos(a), s = Math.sin(a), u = i + k, v = u + len / 2;
    const tr = re[v] * c - im[v] * s, ti = re[v] * s + im[v] * c;
    re[v] = re[u] - tr; im[v] = im[u] - ti; re[u] += tr; im[u] += ti;
  }
  let num = 0, den = 0;
  for (let k = 1; k < n / 2; k++) { const p = Math.hypot(re[k], im[k]); num += p * k; den += p; }
  return Math.round(((num / den) * 44100) / n);
}

console.log('file                 sec    KB    peak    rms   DC      start/end  centroidHz');
for (const [name, [lo, hi]] of Object.entries(EXPECT)) {
  const file = path.join(OUT, 'Audio', `${name}.wav`);
  if (!fs.existsSync(file)) { console.log(name + fail('missing')); continue; }
  const b = fs.readFileSync(file), n = (b.length - 44) / 2;
  const x = Float64Array.from({ length: n }, (_, i) => b.readInt16LE(44 + i * 2) / 32768);
  let peak = 0, sum = 0, dc = 0, clipped = 0, top = 0;
  x.forEach((v, i) => { if (Math.abs(v) > peak) { peak = Math.abs(v); top = i; } sum += v * v; dc += v; if (Math.abs(v) > 0.9999) clipped++; });
  const rms = Math.sqrt(sum / n), sec = n / 44100, loop = LOOPS.includes(name), want = name === 'music_menu' ? -6 : -2;
  let note = '';
  if (b.readUInt16LE(20) !== 1 || b.readUInt16LE(22) !== 1 || b.readUInt32LE(24) !== 44100 || b.readUInt16LE(34) !== 16) note += fail('format');
  if (sec < lo - 0.001 || sec > hi + 0.001) note += fail('duration');
  if (Math.abs(20 * Math.log10(peak) - want) > 0.2 || clipped) note += fail('peak');
  if (rms < 0.01) note += fail('too quiet');
  if (Math.abs(dc / n) > 0.003) note += fail('DC');
  if (loop) {
    let step = 0; // seam step must look like an ordinary sample-to-sample step
    for (let i = 1; i < n; i++) step += (x[i] - x[i - 1]) ** 2;
    step = Math.sqrt(step / n);
    const seam = Math.abs(x[0] - x[n - 1]), bend = Math.abs(x[1] - 2 * x[0] + x[n - 1]);
    note += `  seam ${(seam / step).toFixed(2)}x, bend ${(bend / step).toFixed(2)}x typical step`;
    if (seam > step * 4 || bend > step * 4) note += fail('seam');
  } else if (Math.abs(x[0]) > 0.002 || Math.abs(x[n - 1]) > 0.002) note += fail('click at end');
  console.log(`${name.padEnd(17)} ${sec.toFixed(3).padStart(7)} ${(b.length / 1024).toFixed(0).padStart(5)} ${db(peak).padStart(6)} ${db(rms).padStart(6)}  ${(dc / n).toFixed(4)}  ${x[0].toFixed(3)}/${x[n - 1].toFixed(3)} ${String(centroid(x, Math.max(0, top - 200))).padStart(6)}${note}`);
}

function pixels(file, format) {
  const [w, h] = [16, 20].map((o) => fs.readFileSync(file).readUInt32BE(o));
  return { w, h, d: execFileSync('magick', [file, '-depth', '8', `${format}:-`], { maxBuffer: 1 << 28 }) };
}
console.log('\ntexture        size      KB  seam step / inner step (x, y)');
for (const t of ['brick', 'concrete', 'plaster', 'roof']) for (const k of ['C', 'N']) {
  const file = path.join(OUT, 'Textures', `${t}_${k}.png`), { w, h, d } = pixels(file, 'rgb');
  const at = (x, y, c) => d[(((y + h) % h) * w + ((x + w) % w)) * 3 + c];
  // Mean step across the seam against the 95th percentile of the mean steps between inner neighbours.
  const ratio = (dx, dy) => {
    const line = (p) => { let s = 0; for (let q = 0; q < 512; q++) for (let c = 0; c < 3; c++) s += Math.abs(dx ? at(p, q, c) - at(p - 1, q, c) : at(q, p, c) - at(q, p - 1, c)); return s; };
    const inner = Array.from({ length: 511 }, (_, i) => line(i + 1)).sort((a, b) => a - b);
    return line(0) / inner[485];
  };
  const rx = ratio(1, 0), ry = ratio(0, 1);
  console.log(`${`${t}_${k}`.padEnd(12)} ${w}x${h} ${(fs.statSync(file).size / 1024).toFixed(0).padStart(6)}  ${rx.toFixed(2)}, ${ry.toFixed(2)}${w !== 512 || h !== 512 ? fail('size') : ''}${Math.max(rx, ry) > 1.3 ? fail('seam') : ''}`);
}

const SPRITES = { panel_round: [96, 96], panel_slant: [192, 96], glow: [256, 256], gradient_v: [8, 256], ring: [256, 256] };
const ui = fs.readdirSync(path.join(OUT, 'UI')).filter((f) => f.endsWith('.png'));
console.log(`\nUI: ${ui.length} files`);
for (const f of ui) {
  const name = f.slice(0, -4), [ew, eh] = SPRITES[name] || [128, 128], { w, h, d } = pixels(path.join(OUT, 'UI', f), 'rgba');
  let note = '', cover = 0, border = 0;
  for (let i = 0; i < w * h; i++) {
    const a = d[i * 4 + 3], x = i % w, y = Math.floor(i / w);
    cover += a / 255;
    if (d[i * 4] !== 255 || d[i * 4 + 1] !== 255 || d[i * 4 + 2] !== 255) note = note || fail('not white');
    if (x === 0 || y === 0 || x === w - 1 || y === h - 1) border = Math.max(border, a);
  }
  if (w !== ew || h !== eh) note += fail('size');
  if (cover < w * h * 0.05) note += fail('empty');
  if (name.startsWith('icon_') && border > 0) note += fail('touches the edge');
  if (note) console.log(name + note);
}
console.log(failures ? `\n${failures} problem(s)` : '\nAll checks passed');
process.exit(failures ? 1 : 0);
