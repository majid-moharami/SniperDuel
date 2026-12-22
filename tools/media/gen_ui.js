'use strict';
// Draws the white UI icons and panel sprites. Icons are authored as SVG on a 128 grid where white is
// solid and black is a cut-out, rendered at 4x by ImageMagick, then box-filtered into the alpha channel.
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
  names.forEach((n, i) => {
    const px = Buffer.alloc(128 * 128 * 4, 255);
    const ox = (i % COLS) * 128 * SS;
    const oy = Math.floor(i / COLS) * 128 * SS;
    for (let y = 0; y < 128; y++) for (let x = 0; x < 128; x++) {
      let s = 0;
      for (let j = 0; j < SS; j++) for (let k = 0; k < SS; k++) s += g[(oy + y * SS + j) * w * SS + ox + x * SS + k];
      px[(y * 128 + x) * 4 + 3] = Math.round(s / (SS * SS));
    }
    writePng(path.join(uiDir, `icon_${n}.png`), 128, 128, 4, px);
  });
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

sprite('panel_round', 96, 96, (x, y) => {
  const qx = Math.abs(x - 48) - 24, qy = Math.abs(y - 48) - 24;
  return 0.5 - (Math.hypot(Math.max(qx, 0), Math.max(qy, 0)) + Math.min(Math.max(qx, qy), 0) - 24);
});

{ // Parallelogram: the top edge sits 20 px right of the bottom edge; corners rounded by insetting then growing.
  const r = 5, slope = 20 / 96, inset = r * Math.hypot(1, slope);
  const left = (y) => 20 - slope * y + inset;
  const poly = [[left(r), r], [172 + left(r) - 2 * inset, r], [172 + left(96 - r) - 2 * inset, 96 - r], [left(96 - r), 96 - r]];
  sprite('panel_slant', 192, 96, (x, y) => 0.5 - (sdPolygon(x, y, poly) - r));
}

sprite('glow', 256, 256, (x, y) => {
  const t = clamp(1 - Math.hypot(x - 128, y - 128) / 127);
  return t * t * (3 - 2 * t) * (0.35 + 0.65 * t);
});
sprite('gradient_v', 8, 256, (x, y) => 1 - (y - 0.5) / 255);
sprite('ring', 256, 256, (x, y) => 0.5 - (Math.abs(Math.hypot(x - 128, y - 128) - 121) - 5));

console.log(`UI: ${names.length} icons + 5 sprites -> ${uiDir}`);
