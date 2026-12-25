'use strict';
// Draws the UI: white icons with a dark outline, full-colour icons, and the shaded shapes buttons and cards are cut from.
// Icons are SVG on a 128 grid (white = solid, black = cut-out), rendered at 4x by ImageMagick and filtered down.
// Everything white is tinted in the game; the outline stays dark because tinting multiplies.
const fs = require('fs');
const os = require('os');
const path = require('path');
const { execFileSync } = require('child_process');
const { OUT, writePng, clamp } = require('./lib/util');

const W = 'fill="#fff"';
const K = 'fill="#000"';
const sw = (w, c = '#fff', extra = '') => `fill="none" stroke="${c}" stroke-width="${w}" stroke-linecap="round" stroke-linejoin="round" ${extra}`;
const solid = (w) => `fill="#fff" stroke="#fff" stroke-width="${w}" stroke-linejoin="round"`;

function polar(cx, cy, r, deg) {
  const a = (deg * Math.PI) / 180;
  return `${(cx + r * Math.cos(a)).toFixed(2)} ${(cy + r * Math.sin(a)).toFixed(2)}`;
}
function star(cx, cy, R, r) {
  const p = [];
  for (let i = 0; i < 10; i++) p.push(polar(cx, cy, i % 2 ? r : R, -90 + i * 36));
  return `M${p.join('L')}Z`;
}
function gear(cx, cy, R, r, teeth) {
  const p = [];
  const step = 360 / teeth;
  for (let i = 0; i < teeth; i++) {
    const a = i * step - 90;
    p.push(polar(cx, cy, r, a - step * 0.31), polar(cx, cy, R, a - step * 0.19), polar(cx, cy, R, a + step * 0.19), polar(cx, cy, r, a + step * 0.31));
  }
  return `M${p.join('L')}Z`;
}

const icons = {
  play: `<path d="M42 26L102 64L42 102Z" ${solid(14)}/>`,

  hero: `<path d="M12 116C12 88 30 76 48 73L64 90L80 73C98 76 116 88 116 116Z" ${solid(6)}/>
    <ellipse cx="64" cy="42" rx="24" ry="29" ${W}/>
    <path d="M36 40Q36 9 64 9Q92 9 92 40Z" ${W}/><path d="M30 44H98" ${sw(9)}/>
    <path d="M36 53H92" ${sw(5, '#000')}/>`,

  rifle: `<g transform="translate(64 66) rotate(-36) scale(.9) translate(-77 -62)">
    <path d="M90 56H140V63H90Z" ${solid(2)}/><rect x="133" y="51.500" width="20" height="16" rx="3" ${W}/>
    <path d="M44 52H84L99 55V65L84 70H44Z" ${solid(3)}/>
    <path d="M46 53L4 55V88L15 88L34 74L46 70Z" ${solid(5)}/>
    <path d="M44 68H59L53 92H39Z" ${solid(4)}/>
    <path d="M68 68H81L79 84H68Z" ${solid(3)}/>
    <path d="M36 27H50V31H82L88 25H102V47H88L82 42H50V45H36Z" ${solid(3)}/>
    <rect x="52" y="40" width="8" height="14" ${W}/><rect x="74" y="40" width="8" height="14" ${W}/></g>`,

  mission: `<rect x="20" y="20" width="88" height="100" rx="12" ${W}/><rect x="42" y="7" width="44" height="26" rx="8" ${W} stroke="#000" stroke-width="6"/>
    <path d="M33 53L40 60L52 46M33 77L40 84L52 70M33 101L40 108L52 94" ${sw(7, '#000')}/>
    <path d="M64 54H94M64 78H94M64 102H94" ${sw(8, '#000')}/>`,

  rank: `<path d="${star(64, 28, 23, 10)}" ${solid(4)}/>
    <path d="M46 62H82V118H46Z" ${solid(5)}/><path d="M10 82H37V118H10Z" ${solid(5)}/><path d="M91 94H118V118H91Z" ${solid(5)}/>
    <path d="M58 79L66 74V104" ${sw(7, '#000')}/>`,

  trophy: `<path d="M34 14H94V44C94 66 80 80 64 80C48 80 34 66 34 44Z" ${solid(5)}/>
    <path d="M33 26H15C14 46 22 58 40 60M95 26H113C114 46 106 58 88 60" ${sw(9)}/>
    <path d="M56 78H72V98H56Z" ${W}/><path d="M42 100H86L90 116H38Z" ${solid(5)}/>
    <path d="${star(64, 42, 17, 7.4)}" ${K}/>`,

  settings: `<path d="${gear(64, 64, 55, 40, 8)}" ${solid(6)}/><circle cx="64" cy="64" r="19" ${K}/>`,

  calendar: `<rect x="12" y="20" width="104" height="98" rx="14" ${W}/><rect x="22" y="48" width="84" height="60" rx="5" ${K}/>
    <path d="M38 12V28M90 12V28" ${sw(20, '#000')}/><path d="M38 12V28M90 12V28" ${sw(11)}/>
    <g ${W}><rect x="31" y="57" width="17" height="17" rx="3"/><rect x="55.500" y="57" width="17" height="17" rx="3"/><rect x="80" y="57" width="17" height="17" rx="3"/><rect x="31" y="82" width="17" height="17" rx="3"/><rect x="55.500" y="82" width="17" height="17" rx="3"/></g>`,

  coin: `<circle cx="64" cy="64" r="56" ${W}/><circle cx="64" cy="64" r="41" ${sw(6, '#000')}/>
    <path d="${star(64, 65, 25, 11.5)}" fill="#000" stroke="#000" stroke-width="3" stroke-linejoin="round"/>`,

  gem: `<path d="M34 20H94L118 50L64 112L10 50Z" ${solid(8)}/>
    <path d="M10 50H118M34 20L44 50L64 112L84 50L94 20M44 50L64 20L84 50" ${sw(5, '#000')}/>`,

  crosshair: `<circle cx="64" cy="64" r="40" ${sw(9)}/><path d="M64 8V44M64 84V120M8 64H44M84 64H120" ${sw(9)}/><circle cx="64" cy="64" r="6.500" ${W}/>`,

  zoom: `<path d="M84 84L112 112" ${sw(19)}/><circle cx="52" cy="52" r="37" ${sw(12)}/><path d="M52 35V69M35 52H69" ${sw(10)}/>`,

  frag: `<path d="M56 44C30 46 18 62 18 82C18 104 34 121 56 121C78 121 94 104 94 82C94 62 82 46 56 44Z" ${W}/>
    <path d="M20 70Q56 60 92 70M18 95Q56 105 94 95M42 44Q32 82 44 121M70 44Q80 82 68 121" ${sw(5, '#000')}/>
    <path d="M42 26H70V46H42Z" ${solid(4)}/><path d="M40 21H78C92 21 100 32 102 48L106 74" ${sw(10)}/>
    <circle cx="25" cy="25" r="13" ${sw(7)}/>`,

  smoke: `<path d="M34 96A25 25 0 0 1 28 47A29 29 0 0 1 80 32A25 25 0 0 1 106 58A20 20 0 0 1 100 96Z" ${W}/>
    <path d="M42 70A13 13 0 1 1 60 78M72 58A11 11 0 1 1 86 70" ${sw(6, '#000')}/>
    <path d="M26 112H62M80 112H102" ${sw(9)}/>`,

  medkit: `<path d="M44 34V22Q44 14 52 14H76Q84 14 84 22V34" ${sw(10)}/><rect x="10" y="32" width="108" height="82" rx="14" ${W}/>
    <path d="M55 49H73V64H88V82H73V97H55V82H40V64H55Z" fill="#000" stroke="#000" stroke-width="3" stroke-linejoin="round"/>`,

  crouch: `<circle cx="70" cy="25" r="16" ${W}/><path d="M60 54L46 82" ${sw(26)}/>
    <path d="M48 86L88 80V112H100" ${sw(15)}/><path d="M46 88L50 113H20" ${sw(15)}/>
    <path d="M66 52L84 62L106 54" ${sw(11)}/>`,

  stand: `<circle cx="64" cy="20" r="15" ${W}/><path d="M50 48H78V74H50Z" ${solid(16)}/>
    <path d="M44 48L36 80M84 48L92 80" ${sw(12)}/><path d="M53 76V114M75 76V114" ${sw(16)}/><path d="M64 84V122" ${sw(5, '#000')}/>`,

  bullet: `<path d="M50 44C50 24 57 12 64 6C71 12 78 24 78 44Z" ${solid(4)}/>
    <path d="M48 51H80V60L88 70V102H40V70L48 60Z" ${solid(4)}/><rect x="36" y="110" width="56" height="12" rx="4" ${W}/>
    <path d="M52 74V94" ${sw(6, '#000')}/>`,

  lock: `<path d="M38 58V40A26 26 0 0 1 90 40V58" ${sw(13)}/><rect x="20" y="54" width="88" height="66" rx="13" ${W}/>
    <circle cx="64" cy="80" r="10" ${K}/><path d="M64 82V101" ${sw(9, '#000')}/>`,

  check: `<path d="M22 68L52 98L108 34" ${sw(20)}/>`,
  prone: `<circle cx="100" cy="62" r="14" ${W}/><path d="M80 78L46 84" ${sw(24)}/><path d="M44 88L12 96" ${sw(15)}/><path d="M84 82L100 96H118" ${sw(11)}/><path d="M8 116H120" ${sw(6)}/>`,
  map: `<path d="M10 28L44 14V100L10 114ZM48 14L80 28V114L48 100ZM84 28L118 14V100L84 114Z" ${solid(5)}/><path d="M22 84Q34 60 56 70T104 40" ${sw(7,'#000','stroke-dasharray="3 14"')}/>`,
  photo: `<path d="M40 30L48 16H80L88 30H108Q118 30 118 40V100Q118 110 108 110H20Q10 110 10 100V40Q10 30 20 30Z" ${W}/><circle cx="64" cy="69" r="27" ${K}/><circle cx="64" cy="69" r="17" ${W}/>`,
  user: `<circle cx="64" cy="40" r="28" ${W}/><path d="M12 118C12 88 34 76 64 76C94 76 116 88 116 118Z" ${solid(6)}/>`,
  shirt: `<path d="M44 14L10 34L20 62L34 56V116H94V56L108 62L118 34L84 14Q64 34 44 14Z" ${solid(6)}/><path d="M64 34V112" ${sw(5,'#000')}/>`,
  dice: `<rect x="14" y="14" width="100" height="100" rx="20" ${W}/><g ${K}><circle cx="40" cy="40" r="10"/><circle cx="88" cy="40" r="10"/><circle cx="64" cy="64" r="10"/><circle cx="40" cy="88" r="10"/><circle cx="88" cy="88" r="10"/></g>`,
  vibrate: `<rect x="40" y="10" width="48" height="108" rx="10" ${W}/><rect x="49" y="24" width="30" height="66" ${K}/><path d="M22 42V86M6 52V76M106 42V86M122 52V76" ${sw(9)}/>`,
  target: `<circle cx="64" cy="64" r="56" ${W}/><circle cx="64" cy="64" r="42" ${K}/><circle cx="64" cy="64" r="29" ${W}/><circle cx="64" cy="64" r="13" ${K}/>`,
  gift: `<rect x="16" y="54" width="96" height="62" rx="8" ${W}/><rect x="8" y="32" width="112" height="26" rx="8" ${W}/><path d="M64 32V116M8 60H120" ${sw(9,'#000')}/><path d="M62 30C40 34 28 8 46 8C58 8 62 22 64 30C66 22 70 8 82 8C100 8 88 34 66 30Z" ${sw(9)}/>`,
  pierce: `<rect x="50" y="10" width="24" height="108" rx="4" ${W}/><path d="M4 64H112" ${sw(22,'#000')}/><path d="M4 64H92" ${sw(11)}/><path d="M88 44L120 64L88 84Z" ${solid(5)}/>`,
  shield: `<path d="M64 8L112 26V60C112 92 90 110 64 120C38 110 16 92 16 60V26Z" ${solid(5)}/><path d="M64 26V102M34 60H94" ${sw(7,'#000')}/>`,

  // Outfit cards: three layers, each in its own colour.

  close: `<path d="M30 30L98 98M98 30L30 98" ${sw(20)}/>`,
  back: `<path d="M80 22L38 64L80 106" ${sw(20)}/>`,

  skull: `<path d="M64 10C34 10 14 30 14 58C14 74 22 84 34 89V106Q34 114 42 114H86Q94 114 94 106V89C106 84 114 74 114 58C114 30 94 10 64 10Z" ${W}/>
    <ellipse cx="43" cy="60" rx="14" ry="15" ${K}/><ellipse cx="85" cy="60" rx="14" ry="15" ${K}/><path d="M64 74L56 88H72Z" fill="#000" stroke="#000" stroke-width="3" stroke-linejoin="round"/>
    <path d="M52 100V116M64 100V116M76 100V116" ${sw(5, '#000')}/>`,

  star: `<path d="${star(64, 69, 54, 24)}" ${solid(9)}/>`,

  flame: `<path d="M68 6C74 30 104 44 104 80C104 104 86 122 64 122C42 122 24 104 24 80C24 62 34 50 40 38C46 44 50 50 52 58C64 46 70 28 68 6Z" ${W}/>
    <path d="M66 66C70 80 84 84 84 98C84 109 75 116 64 116C53 116 44 109 44 98C44 90 49 85 52 80C55 83 57 86 58 89C63 83 67 76 66 66Z" ${K}/>`,

  sound: `<path d="M14 48H34L62 24V104L34 80H14Z" ${solid(8)}/><path d="M80 46A26 26 0 0 1 80 82M94 28A50 50 0 0 1 94 100" ${sw(10)}/>`,

  music: `<path d="M48 98V26L106 14V86" ${sw(10)}/><path d="M48 24L106 12V34L48 46Z" ${solid(6)}/>
    <ellipse cx="34" cy="99" rx="19" ry="15" transform="rotate(-18 34 99)" ${W}/><ellipse cx="92" cy="87" rx="19" ry="15" transform="rotate(-18 92 87)" ${W}/>`,

  wifi_off: `<path d="M12 50A74 74 0 0 1 116 50M31 71A47 47 0 0 1 97 71M49 90A22 22 0 0 1 79 90" ${sw(11)}/><circle cx="64" cy="108" r="9" ${W}/>
    <path d="M22 18L106 112" ${sw(25, '#000')}/><path d="M22 18L106 112" ${sw(11)}/>`,

  edit: `<g transform="rotate(45 64 64)"><path d="M50 32H78V98L64 122L50 98Z" ${solid(6)}/><path d="M50 8H78V20H50Z" ${solid(6)}/>
    <path d="M44 27H84M46 98H82" ${sw(5, '#000')}/></g>`,
};

const names = Object.keys(icons);
const COLS = 6;
const ROWS = Math.ceil(names.length / COLS);
const SS = 4;
const INK = [11, 19, 34];
const uiDir = path.join(OUT, 'UI');
fs.mkdirSync(uiDir, { recursive: true });

function renderIcons() {
  const cells = names.map((n, i) => `<svg x="${(i % COLS) * 128}" y="${Math.floor(i / COLS) * 128}" width="128" height="128" viewBox="0 0 128 128">${icons[n]}</svg>`);
  const w = COLS * 128;
  const h = ROWS * 128;
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="${w * SS}" height="${h * SS}" viewBox="0 0 ${w} ${h}"><rect width="${w}" height="${h}" fill="#000"/>${cells.join('\n')}</svg>`;
  const tmp = fs.mkdtempSync(path.join(os.tmpdir(), 'sd-ui-'));
  const svgFile = path.join(tmp, 'icons.svg');
  const rawFile = path.join(tmp, 'icons.gray');
  fs.writeFileSync(svgFile, svg);
  execFileSync('magick', ['-background', 'black', svgFile, '-alpha', 'off', '-colorspace', 'sRGB', '-depth', '8', rawFile]);
  const g = fs.readFileSync(rawFile);
  fs.rmSync(tmp, { recursive: true });
  if (g.length !== w * h * SS * SS) throw new Error(`Unexpected render size ${g.length}`);
  const big = 128 * SS, R = 6.5 * SS, near = [];
  for (let y = -Math.ceil(R); y <= R; y += 2) for (let x = -Math.ceil(R); x <= R; x += 2) { const d = Math.hypot(x, y); if (d <= R && d > R - 4) near.push([x, y]); }
  names.forEach((n, i) => {
    // Shrunk a little so the outline fits inside the picture.
    const ox = (i % COLS) * big, oy = Math.floor(i / COLS) * big, S = 0.87, src = new Uint8Array(big * big), ink = new Uint8Array(big * big);
    for (let y = 0; y < big; y++) for (let x = 0; x < big; x++) {
      const u = Math.round((x - big / 2) / S + big / 2), v = Math.round((y - big / 2) / S + big / 2);
      if (u >= 0 && v >= 0 && u < big && v < big) src[y * big + x] = g[(oy + v) * w * SS + ox + u];
    }
    for (let y = 0; y < big; y++) for (let x = 0; x < big; x++) {
      if (src[y * big + x] > 127) { ink[y * big + x] = 1; continue; }
      for (const [a, b] of near) { const u = x + a, v = y + b; if (u >= 0 && v >= 0 && u < big && v < big && src[v * big + u] > 127) { ink[y * big + x] = 1; break; } }
    }
    const px = Buffer.alloc(128 * 128 * 4);
    for (let y = 0; y < 128; y++) for (let x = 0; x < 128; x++) {
      let s = 0, k = 0;
      for (let j = 0; j < SS; j++) for (let l = 0; l < SS; l++) { const at = (y * SS + j) * big + x * SS + l; s += src[at] / 255; k += ink[at]; }
      const f = k > 0 ? clamp(s / k) : 0, o = (y * 128 + x) * 4;
      for (let c = 0; c < 3; c++) px[o + c] = Math.round(INK[c] + (255 - INK[c]) * f);
      px[o + 3] = Math.round((255 * k) / (SS * SS));
    }
    writePng(path.join(uiDir, n.startsWith('wear_') ? `${n}.png` : `icon_${n}.png`), 128, 128, 4, px);
  });
}

/** Full-colour icons: money, trophies, rewards. The crate also fills its own screen, so it is drawn twice as large. */
const O = 'stroke="#0B1322" stroke-width="7" stroke-linejoin="round" stroke-linecap="round"';
const colour = {
  coin: `<circle cx="64" cy="68" r="52" fill="#B8690A" ${O}/><circle cx="64" cy="61" r="52" fill="#FFC62B" ${O}/><circle cx="64" cy="61" r="37" fill="#F0A00F"/><path d="${star(64, 63, 27, 12.5)}" fill="#FFE88A"/><path d="M27 45A41 41 0 0 1 58 21" fill="none" stroke="#FFF3BF" stroke-width="7" stroke-linecap="round"/>`,
  gem: `<path d="M36 18H92L118 50L64 114L10 50Z" fill="#24C6F2" ${O}/><path d="M36 18H92L84 50H44Z" fill="#A8F3FF"/><path d="M36 18L44 50H10Z" fill="#6BE0FF"/><path d="M92 18L118 50H84Z" fill="#3FCDF7"/><path d="M44 50H84L64 114Z" fill="#12A3DE"/><path d="M10 50H44L64 114Z" fill="#1DB4E8"/><path d="M36 18H92L118 50L64 114L10 50Z" fill="none" ${O}/>`,
  trophy: `<path d="M34 28H16C14 48 24 60 42 62M94 28H112C114 48 104 60 86 62" fill="none" stroke="#0B1322" stroke-width="22" stroke-linecap="round"/><path d="M34 28H16C14 48 24 60 42 62M94 28H112C114 48 104 60 86 62" fill="none" stroke="#F0A00F" stroke-width="9" stroke-linecap="round"/><path d="M54 76H74V98H54Z" fill="#D07C08" ${O}/><path d="M40 98H88L92 117H36Z" fill="#8A4FE0" ${O}/><path d="M32 12H96V44C96 68 82 82 64 82C46 82 32 68 32 44Z" fill="#FFC62B" ${O}/><path d="${star(64, 43, 20, 9)}" fill="#FFF0A8"/>`,
  gift: `<rect x="18" y="54" width="92" height="62" rx="6" fill="#FF4D6A" ${O}/><rect x="54" y="54" width="20" height="62" fill="#FFD54A"/><rect x="10" y="34" width="108" height="26" rx="6" fill="#FF7088" ${O}/><rect x="54" y="34" width="20" height="26" fill="#FFE27A"/><path d="M62 32C38 34 28 8 46 9C57 10 62 22 64 32C66 22 71 10 82 9C100 8 90 34 66 32Z" fill="#FFD54A" ${O}/>`,
  crate: `<path d="M12 40L64 14L116 40V94L64 120L12 94Z" fill="#3E8E4A" ${O}/><path d="M12 40L64 14L116 40L64 66Z" fill="#7FD468"/><path d="M12 40L64 66V120L12 94Z" fill="#4CB050"/><path d="M12 40L64 14L116 40L64 66Z M64 66V120" fill="none" ${O}/><path d="M31 30.5L45 23.5L97 49.5V69L83 76V56.5Z" fill="#FFD54A" stroke="#0B1322" stroke-width="5" stroke-linejoin="round"/><path d="${star(38, 82, 15, 7)}" fill="#FFF0A8"/><path d="M12 40L64 14L116 40V94L64 120L12 94Z" fill="none" ${O}/>`,
  star: `<path d="${star(64, 69, 54, 25)}" fill="#FFC62B" ${O}/><path d="${star(64, 69, 30, 14)}" fill="#FFE88A"/>`,
};
function renderColour() {
  const ids = Object.keys(colour), tmp = fs.mkdtempSync(path.join(os.tmpdir(), 'sd-ui-'));
  for (const id of ids) {
    const file = path.join(tmp, id + '.svg');
    fs.writeFileSync(file, `<svg xmlns="http://www.w3.org/2000/svg" width="512" height="512" viewBox="0 0 128 128">${colour[id]}</svg>`);
    execFileSync('magick', ['-background', 'none', file, '-filter', 'Box', '-resize', id === 'crate' ? '256x256' : '128x128', '-define', 'png:color-type=6', '-depth', '8', path.join(uiDir, `color_${id}.png`)]);
  }
  fs.rmSync(tmp, { recursive: true });
}

/** Rasterises alpha(x, y) at pixel centres on white. */
function sprite(name, w, h, alpha) {
  const px = Buffer.alloc(w * h * 4, 255);
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) px[(y * w + x) * 4 + 3] = Math.round(255 * clamp(alpha(x + 0.5, y + 0.5)));
  writePng(path.join(uiDir, `${name}.png`), w, h, 4, px);
}

function sdPolygon(px, py, v) {
  let d = Infinity;
  let sign = 1;
  for (let i = 0, j = v.length - 1; i < v.length; j = i++) {
    const [ax, ay] = v[i];
    const [bx, by] = v[j];
    const ex = bx - ax, ey = by - ay, wx = px - ax, wy = py - ay;
    const t = clamp((wx * ex + wy * ey) / (ex * ex + ey * ey));
    d = Math.min(d, Math.hypot(wx - ex * t, wy - ey * t));
    if ((ay > py) !== (by > py) && px < ((bx - ax) * (py - ay)) / (by - ay) + ax) sign = -sign;
  }
  return sign * d;
}

renderIcons();
renderColour();

/** Shaded shape: tone(x, y) returns [grey 0..1 or -1 for ink, alpha]. */
function shaded(name, w, h, tone) {
  const px = Buffer.alloc(w * h * 4), N = 4;
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    const sum = [0, 0, 0, 0];
    for (let j = 0; j < N; j++) for (let i = 0; i < N; i++) {
      const [v, a] = tone(x + (i + 0.5) / N, y + (j + 0.5) / N);
      for (let c = 0; c < 3; c++) sum[c] += (v < 0 ? INK[c] : 255 * clamp(v)) * a;
      sum[3] += a;
    }
    const o = (y * w + x) * 4;
    if (sum[3] > 0) for (let c = 0; c < 3; c++) px[o + c] = Math.round(sum[c] / sum[3]);
    px[o + 3] = Math.round((255 * sum[3]) / (N * N));
  }
  writePng(path.join(uiDir, `${name}.png`), w, h, 4, px);
}
const roundBox = (x, y, x0, y0, x1, y1, r) => {
  const qx = Math.abs(x - (x0 + x1) / 2) - (x1 - x0) / 2 + r, qy = Math.abs(y - (y0 + y1) / 2) - (y1 - y0) / 2 + r;
  return Math.hypot(Math.max(qx, 0), Math.max(qy, 0)) + Math.min(Math.max(qx, qy), 0) - r;
};

// Everything is lit from above: a bright rim, a body that falls off smoothly, a darker lip that reads as height.
const ease = (t) => { t = clamp(t); return t * t * (3 - 2 * t); };
shaded('btn', 128, 128, (x, y) => {
  if (roundBox(x, y, 1, 1, 127, 127, 34) > 0) return [0, 0];
  if (roundBox(x, y, 5, 5, 123, 123, 30) > 0) return [-1, 1];
  if (roundBox(x, y, 5, 5, 123, 111, 29) > 0) return [0.5, 1];
  if (roundBox(x, y, 5, 9, 123, 170, 29) > 0) return [1, 1];                       // rim light
  const inner = roundBox(x, y, 5, 5, 123, 111, 29);
  return [0.95 - 0.19 * ease((y - 34) / 60) + (inner > -3.4 ? 0.07 * ease((y - 74) / 24) : 0), 1]; // body, with light bouncing back from the lip
});
shaded('card', 128, 128, (x, y) => {
  if (roundBox(x, y, 1, 1, 127, 127, 32) > 0) return [0, 0];
  if (roundBox(x, y, 4.5, 4.5, 123.5, 123.5, 28.5) > 0) return [-1, 1];
  if (roundBox(x, y, 4.5, 4.5, 123.5, 118, 28) > 0) return [0.62, 1];
  if (roundBox(x, y, 4.5, 7, 123.5, 170, 28) > 0) return [1, 1];
  return [0.93 - 0.15 * ease((y - 36) / 56), 1];
});
shaded('btn_round', 256, 256, (x, y) => {
  const d = (cy, r) => Math.hypot(x - 128, y - cy) - r;
  if (d(128, 126) > 0) return [0, 0];
  if (d(128, 118) > 0) return [-1, 1];
  if (d(119, 109) > 0) return [0.5, 1];
  if (d(122.5, 105.5) > 0) return [1, 1];
  const gloss = Math.hypot((x - 128) / 1.25, y - 74) < 58 ? 0.06 * ease((104 - y) / 50) : 0;
  return [0.94 - 0.2 * ease((y - 50) / 150) + gloss, 1];
});
// Hollow frame for profile pictures.
shaded('frame', 128, 128, (x, y) => {
  if (roundBox(x, y, 1, 1, 127, 127, 30) > 0 || roundBox(x, y, 19, 19, 109, 109, 14) < 0) return [0, 0];
  if (roundBox(x, y, 5, 5, 123, 123, 26) > 0 || roundBox(x, y, 15, 15, 113, 113, 17) < 0) return [-1, 1];
  return [y < 64 ? 1 : 0.76, 1];
});
// Bar with round ends; the game scales it so the ends always fit the height.
shaded('pill', 128, 64, (x, y) => (roundBox(x, y, 0.5, 0.5, 127.5, 63.5, 31.5) > 0 ? [0, 0] : [1, 1]));
shaded('pill_shine', 128, 64, (x, y) => (roundBox(x, y, 0.5, 0.5, 127.5, 63.5, 31.5) > 0 ? [0, 0] : [y < 26 ? 1 : 0.8, 1]));
{ // Slanted ribbon for banners and titles.
  const make = (inset, r) => { const m = inset + r, k = 26 / 96, e = m * Math.hypot(1, k) ; const L = (y) => 26 - k * y + e; return [[L(m), m], [230 - 0 + L(m) - 2 * e, m], [230 + L(96 - m) - 2 * e, 96 - m], [L(96 - m), 96 - m]]; };
  const outer = make(1, 7), inner = make(6, 4);
  shaded('ribbon', 256, 96, (x, y) => {
    if (sdPolygon(x, y, outer) > 7) return [0, 0];
    if (sdPolygon(x, y, inner) > 4) return [-1, 1];
    return [y < 10 ? 1 : y > 83 ? 0.55 : 0.95 - 0.15 * ease((y - 24) / 50), 1];
  });
}
sprite('shadow', 96, 96, (x, y) => { const d = roundBox(x, y, 24, 24, 72, 72, 16); return d < 0 ? 1 : Math.pow(clamp(1 - d / 24), 2); });
sprite('edge', 256, 256, (x, y) => { const d = Math.max(Math.abs(x - 128), Math.abs(y - 128)) / 128, r = Math.hypot(x - 128, y - 128) / 181; return Math.pow(clamp((0.5 * d + 0.5 * r - 0.45) / 0.55), 1.8); });
sprite('stripes', 128, 128, (x, y) => { const t = ((x + y) % 64) / 64; return clamp(Math.min(t * 64, (0.5 - t) * 64) + 0.5); });
// Wallpaper of the menu pages: small scope marks on a slanted grid.
sprite('marks', 256, 256, (x, y) => {
  let a = 0;
  for (const [cx, cy] of [[64, 64], [192, 192]]) {
    const dx = x - cx, dy = y - cy, r = Math.hypot(dx, dy), near = Math.min(Math.abs(dx), Math.abs(dy));
    a = Math.max(a, clamp(2.4 - Math.abs(r - 26)), clamp(2.4 - near) * clamp(39 - r) * clamp(r - 13), clamp(3.6 - r));
  }
  for (const [cx, cy] of [[192, 64], [64, 192]]) a = Math.max(a, clamp(4 - Math.abs(x - cx) - Math.abs(y - cy)));
  return a;
});
sprite('rays', 512, 512, (x, y) => {
  const dx = x - 256, dy = y - 256, r = Math.hypot(dx, dy), a = ((Math.atan2(dy, dx) / (Math.PI * 2) + 1) * 14) % 1;
  return clamp((0.5 - Math.abs(a - 0.5) - 0.25) * r * 0.45 + 0.5) * clamp((250 - r) / 170) * clamp((r - 10) / 40);
});
shaded('stick_ring', 256, 256, (x, y) => {
  const r = Math.hypot(x - 128, y - 128);
  if (r > 126) return [0, 0];
  if (r > 121 || (r < 114 && r > 110)) return [-1, 0.6];
  if (r >= 114) return [1, 0.9];
  const ax = Math.abs(x - 128), ay = Math.abs(y - 128), far = Math.max(ax, ay), side = Math.min(ax, ay), w = far - 84 + side; // chevrons
  if (far > 74 && far < 101 && side < 15 && w > 8 && w < 15) return [1, 0.85];
  return [-1, 0.34 + 0.22 * clamp((r - 40) / 70)];
});
shaded('stick_knob', 128, 128, (x, y) => {
  const d = (cy, r) => Math.hypot(x - 64, y - cy) - r;
  if (d(64, 63) > 0) return [0, 0];
  if (d(64, 58) > 0) return [-1, 1];
  if (d(59, 53) > 0) return [0.52, 1];
  if (d(60.5, 51.5) > 0) return [1, 1];
  const r = Math.hypot(x - 64, y - 58);
  return [r < 31 ? 0.74 + 0.12 * ease((y - 36) / 44) : 0.96 - 0.12 * ease((y - 30) / 60), 1];
});
sprite('danger_arc', 512, 512, (x, y) => {
  const dx = x - 256, dy = 256 - y, r = Math.hypot(dx, dy), a = Math.abs((Math.atan2(dx, dy) * 180) / Math.PI);
  const band = clamp((r - 196) / 6) * clamp((246 - r) / 34), side = clamp((40 - a) / 22);
  return band * side;
});
sprite('panel_round', 96, 96, (x, y) => {
  const qx = Math.abs(x - 48) - 24, qy = Math.abs(y - 48) - 24;
  return 0.5 - (Math.hypot(Math.max(qx, 0), Math.max(qy, 0)) + Math.min(Math.max(qx, qy), 0) - 24);
});

sprite('glow', 256, 256, (x, y) => {
  const t = clamp(1 - Math.hypot(x - 128, y - 128) / 127);
  return t * t * (3 - 2 * t) * (0.35 + 0.65 * t);
});
sprite('gradient_v', 8, 256, (x, y) => 1 - (y - 0.5) / 255);
sprite('ring', 256, 256, (x, y) => 0.5 - (Math.abs(Math.hypot(x - 128, y - 128) - 121) - 5));

console.log(`UI: ${names.length} icons -> ${uiDir}`);
