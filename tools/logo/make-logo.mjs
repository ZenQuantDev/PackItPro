// Builds the PackItPro logo files from one description: node tools/logo/make-logo.mjs
// Needs ImageMagick (magick) on PATH. Output: docs/logo/, PackItPro/PackItPro.ico (StubInstaller uses the same .ico)
// and the pictures of the portable version in packaging/portableapps/.
import { writeFileSync, mkdirSync, mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { execFileSync } from 'node:child_process';
import { tmpdir } from 'node:os';
import { join, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..', '..');

// Squircle (superellipse n=5), the same shape as the NullWave logo. The steps are shorter where the curve moves fast.
function squircle() {
  const pts = new Set(), at = (v) => +(32 + 32 * Math.sign(v) * Math.abs(v) ** 0.4).toFixed(2);
  for (let i = 0; i < 360; i++) {
    const u = (i % 90) / 90, t = (Math.floor(i / 90) + (u < 0.5 ? 4 * u ** 3 : 1 - 4 * (1 - u) ** 3)) * Math.PI / 2;
    pts.add(`${at(Math.cos(t))} ${at(Math.sin(t))}`);
  }
  return `M${[...pts].join('L')}Z`;
}

const tape = '<path d="M24 0V64H40V0Z" fill="#FFFFFF" fill-opacity="0.07"/>';
const installers = [19.8, 28.6, 37.4].map((x) => `<rect x="${x}" y="38.2" width="6.8" height="6.8" rx="1.9" fill="#FFFFFF" stroke="none"/>`).join('');
const box = `<g transform="translate(32 32) scale(0.92) translate(-32 -29.5)" stroke-width="4.2">
<path d="M15 29V45Q15 50 20 50H44Q49 50 49 45V29M15 29L8.5 22M49 29L55.5 22M32 9V29M24.8 22.6L32 29.8L39.2 22.6"/>${installers}</g>`;
// For 16 and 24 px: thicker lines and no installers, they would blur.
const smallBox = '<path d="M12 32V44Q12 51 19 51H45Q52 51 52 44V32M32 12V36M22 27L32 37L42 27" stroke-width="6.6"/>';

const mark = (id, content, hidden) => `<g id="${id}" fill="none" stroke="#FFFFFF" stroke-linecap="round" stroke-linejoin="round"${hidden ? ' display="none"' : ''}>${content}</g>`;
const svg = (body, style = '') => `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64">
<defs><linearGradient id="g" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#4A4F58"/><stop offset="1" stop-color="#1A1D22"/></linearGradient></defs>${style}
<path d="${squircle()}" fill="url(#g)"/>
${body}
</svg>
`;
// The file for the web and for print: one SVG for every size, it drops details by itself when it is shown small.
// A program that ignores the style shows the full logo.
const adaptive = svg(`${tape.replace('<path', '<path id="tape"')}\n${mark('box', box)}\n${mark('small', smallBox, true)}`,
  '\n<style>@media (max-width:48px){#tape{display:none}}@media (max-width:24px){#box{display:none}#small{display:inline}}</style>');
const fixed = (size) => svg((size > 48 ? tape : '') + mark('box', size > 24 ? box : smallBox));

const out = join(root, 'docs', 'logo'), tmp = mkdtempSync(join(tmpdir(), 'packitpro-logo-'));
mkdirSync(out, { recursive: true });
const png = (size) => {
  const source = join(tmp, `${size}.svg`), target = join(tmp, `${size}.png`);
  writeFileSync(source, fixed(size));
  execFileSync('magick', ['-background', 'none', '-density', String(96 * size / 64 * 4), source, '-resize', `${size}x${size}`, '-strip', `PNG32:${target}`]);
  return readFileSync(target);
};

try {
  writeFileSync(join(out, 'packitpro.svg'), adaptive);
  writeFileSync(join(out, 'packitpro-512.png'), png(512));
  for (const size of [16, 32, 75, 128, 256]) // the sizes PortableApps.com asks for
    writeFileSync(join(root, 'packaging/portableapps/PackItProPortable/App/AppInfo', `appicon_${size}.png`), png(size));

  // Windows takes no SVG as an app icon, so the .ico has every size it uses at 100 to 400 % display scaling
  const sizes = [16, 20, 24, 28, 30, 32, 36, 40, 48, 60, 64, 72, 80, 96, 128, 256], images = sizes.map(png);
  const head = Buffer.alloc(6 + 16 * images.length);
  head.writeUInt16LE(1, 2); head.writeUInt16LE(images.length, 4);
  let offset = head.length;
  images.forEach((image, i) => {
    const entry = 6 + i * 16;
    head[entry] = head[entry + 1] = sizes[i] % 256; // 0 means 256
    head.writeUInt16LE(1, entry + 4); head.writeUInt16LE(32, entry + 6);
    head.writeUInt32LE(image.length, entry + 8); head.writeUInt32LE(offset, entry + 12);
    offset += image.length;
  });
  writeFileSync(join(root, 'PackItPro', 'PackItPro.ico'), Buffer.concat([head, ...images]));
} finally {
  rmSync(tmp, { recursive: true, force: true });
}
console.log('done');
