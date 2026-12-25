'use strict';
// Checks every generated file and prints a table. Exits with 1 when something is out of range.
const fs = require('fs');
const path = require('path');
const { execFileSync } = require('child_process');
const { OUT } = require('./lib/util');

const RIFLES = ['scout', 'ranger', 'viper', 'breaker', 'ghost', 'hawk', 'falcon', 'longbow', 'titan', 'arc', 'glacier', 'dragon'].map((n) => 'shot_' + n);
const PLACES = ['rooftop', 'harbor', 'farm', 'desert', 'castle', 'snow', 'train', 'jungle', 'forge', 'neon', 'fair', 'luna'].map((n) => 'ambience_' + n);
const NEEDED = [...RIFLES, ...PLACES, 'music_menu', 'music_duel', 'win', 'lose', 'explosion', 'explosion_far', 'wall_break', 'wall_break_2', 'prop_break_stone', 'prop_break_metal', 'prop_break_sand', ...[1, 2, 3, 4, 5].map((n) => 'brick_' + n), ...[1, 2, 3].map((n) => 'plank_' + n), 'prop_break', 'headshot', 'bullet_fly', 'bolt', 'casing',
  ...['concrete', 'wood', 'metal', 'sand', 'body'].map((n) => 'impact_' + n), ...['m1', 'm2', 'm3', 'f1', 'f2', 'f3'].map((n) => 'hurt_' + n), 'down_m', 'down_f', ...[1, 2, 3, 4].map((n) => 'footstep_' + n),
  'dry_click', 'smoke_hiss', 'grenade_pin', 'heal', 'hit_marker', 'turn_start', 'countdown_tick', 'match_found', 'ui_click', 'ui_back', 'ui_buy', 'ui_reward', 'ui_error'];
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
const voices = {};
for (const name of NEEDED) {
  const file = path.join(OUT, 'Audio', `${name}.wav`);
  if (!fs.existsSync(file)) { console.log(name + fail('missing')); continue; }
  const b = fs.readFileSync(file), ch = b.readUInt16LE(22), rate = b.readUInt32LE(24), n = (b.length - 44) / 2 / ch, loop = /^(music|ambience)_/.test(name);
  let line = '', bad = '';
  for (let c = 0; c < ch; c++) {
    const x = Float64Array.from({ length: n }, (_, i) => b.readInt16LE(44 + (i * ch + c) * 2) / 32768);
    let peak = 0, sum = 0, dc = 0, step = 0;
    for (let i = 0; i < n; i++) { peak = Math.max(peak, Math.abs(x[i])); sum += x[i] * x[i]; dc += x[i]; if (i) step += (x[i] - x[i - 1]) ** 2; }
    const rms = Math.sqrt(sum / n); step = Math.sqrt(step / n);
    if (peak > 0.95) bad += fail('peak'); if (rms < 0.008) bad += fail('too quiet'); if (Math.abs(dc / n) > 0.004) bad += fail('DC');
    if (loop) { const seam = Math.abs(x[0] - x[n - 1]); if (seam > step * 5) bad += fail('seam'); } else if (Math.abs(x[0]) > 0.01 || Math.abs(x[n - 1]) > 0.003) bad += fail('click at an end');
    if (c === 0) { let top = 0; for (let i = 0; i < n; i++) if (Math.abs(x[i]) > Math.abs(x[top])) top = i; const tone = centroid(x, Math.max(0, top - 200)) * rate / 44100; voices[name] = [tone, n / rate, rms / peak];
      line = `${name.padEnd(17)} ${(n / rate).toFixed(2).padStart(6)} ${(b.length / 1024).toFixed(0).padStart(6)} ${db(peak).padStart(6)} ${db(rms).padStart(6)}  ${(dc / n).toFixed(4)}  ${x[0].toFixed(3)}/${x[n - 1].toFixed(3)} ${tone.toFixed(0).padStart(6)}`; }
  }
  console.log(line + bad);
}

function pixels(file, format) {
  const [w, h] = [16, 20].map((o) => fs.readFileSync(file).readUInt32BE(o));
  return { w, h, d: execFileSync('magick', [file, '-depth', '8', `${format}:-`], { maxBuffer: 1 << 28 }) };
}
console.log('\ntexture        size      KB  seam step / inner step (x, y)');
for (const t of [...new Set((fs.existsSync(path.join(OUT, 'Textures')) ? fs.readdirSync(path.join(OUT, 'Textures')) : []).filter((f) => /_[CN]\.png$/.test(f)).map((f) => f.slice(0, -6)))]) for (const k of ['C', 'N']) {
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

const ui = fs.readdirSync(path.join(OUT, 'UI')).filter((f) => f.endsWith('.png'));
console.log(`\nUI: ${ui.length} files`);
for (const f of ui) {
  const name = f.slice(0, -4), { w, h, d } = pixels(path.join(OUT, 'UI', f), 'rgba');
  let note = '', cover = 0, border = 0;
  for (let i = 0; i < w * h; i++) {
    const a = d[i * 4 + 3], x = i % w, y = Math.floor(i / w);
    cover += a / 255;
    if (x === 0 || y === 0 || x === w - 1 || y === h - 1) border = Math.max(border, a);
  }
  if (cover < w * h * 0.02) note += fail('empty');
  if (name.startsWith('icon_') && border > 0) note += fail('touches the edge');
  if (note) console.log(name + note);
}
console.log(failures ? `\n${failures} problem(s)` : '\nAll checks passed');
process.exit(failures ? 1 : 0);
