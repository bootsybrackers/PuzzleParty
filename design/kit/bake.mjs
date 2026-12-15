#!/usr/bin/env node
// Renders the UI kit sprites in kit.mjs to PNGs with headless Chrome, and writes
// kit-manifest.json next to them (9-slice borders + shadow margins) for the Unity importer
// (Client/Assets/Editor/UIKit/UIKitSpriteImporter.cs).
//
// Usage:  node design/kit/bake.mjs [name-filter]
// Needs:  Node 18+ and Google Chrome (override the path with CHROME=/path/to/chrome).

import { spawn } from 'node:child_process';
import { mkdtempSync, writeFileSync, mkdirSync, rmSync, existsSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { SPRITES } from './kit.mjs';

const SCALE = 3; // design px -> texture px. Unity imports these at 300 pixels per unit.
const PARALLEL = 6;
const CHROME = process.env.CHROME || '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome';
const here = dirname(fileURLToPath(import.meta.url));
const OUT = resolve(here, '../../Client/Assets/UI/Sprites/Kit');

if (!existsSync(CHROME)) {
  console.error(`Chrome not found at ${CHROME}. Set CHROME=/path/to/chrome.`);
  process.exit(1);
}

const filter = process.argv[2];
const sprites = filter ? SPRITES.filter((s) => s.name.includes(filter)) : SPRITES;

// How far a sprite's outer shadows reach past the element's box, per side (design px).
function margins(shadows = []) {
  const m = { l: 0, r: 0, t: 0, b: 0 };
  for (const s of shadows) {
    if (s.inset) continue;
    const reach = (s.blur || 0) + (s.spread || 0);
    m.l = Math.max(m.l, reach - s.x);
    m.r = Math.max(m.r, reach + s.x);
    m.t = Math.max(m.t, reach - s.y);
    m.b = Math.max(m.b, reach + s.y);
  }
  // A little slack for blur falloff, and whole pixels only.
  for (const k in m) m[k] = m[k] > 0 ? Math.ceil(m[k]) + 2 : 0;
  return m;
}

const shadowCss = (shadows = []) => shadows.length
  ? 'box-shadow:' + shadows.map((s) =>
      `${s.inset ? 'inset ' : ''}${s.x}px ${s.y}px ${s.blur || 0}px ${s.spread || 0}px ${s.color}`).join(',') + ';'
  : '';

function page(s, m) {
  return `<!doctype html><html><head><meta charset="utf-8"><style>
html,body{margin:0;background:transparent;overflow:hidden}
#el{position:absolute;left:${m.l}px;top:${m.t}px;width:${s.w}px;height:${s.h}px;box-sizing:border-box;${s.style};${shadowCss(s.shadows)}}
</style></head><body><div id="el">${s.inner || ''}</div></body></html>`;
}

function run(args) {
  return new Promise((ok, fail) => {
    const p = spawn(CHROME, args, { stdio: ['ignore', 'ignore', 'pipe'] });
    let err = '';
    p.stderr.on('data', (d) => (err += d));
    // 'exit', not 'close': Chrome's crashpad helper inherits stderr and outlives Chrome,
    // so the pipe (and 'close') may never end.
    // The helper also keeps the pipe open, so drop our end or Node never exits.
    p.on('exit', (code) => {
      p.stderr.destroy();
      code === 0 ? ok() : fail(new Error(`chrome exited ${code}: ${err}`));
    });
  });
}

const work = mkdtempSync(join(tmpdir(), 'uikit-bake-'));
mkdirSync(OUT, { recursive: true });
const manifest = { scale: SCALE, sprites: {} };

async function bake(s) {
  const m = margins(s.shadows);
  const W = s.w + m.l + m.r, H = s.h + m.t + m.b;
  const html = join(work, `${s.name}.html`);
  writeFileSync(html, page(s, m));
  await run([
    '--headless', '--disable-gpu', '--hide-scrollbars', `--user-data-dir=${join(work, 'profile-' + s.name)}`,
    '--default-background-color=00000000', `--force-device-scale-factor=${SCALE}`,
    `--window-size=${W},${H}`, `--screenshot=${join(OUT, s.name + '.png')}`, `file://${html}`,
  ]);
  manifest.sprites[s.name] = {
    name: s.name,
    size: { w: s.w, h: s.h },          // element size, design px
    margins: m,                        // transparent/shadow padding around it, design px
    // 9-slice borders in texture px, measured from the texture edges (margins included).
    border: s.slice ? {
      l: (s.slice.l + m.l) * SCALE, r: (s.slice.r + m.r) * SCALE,
      t: (s.slice.t + m.t) * SCALE, b: (s.slice.b + m.b) * SCALE,
    } : null,
  };
  console.log(`  ${s.name}  ${W}x${H} -> ${W * SCALE}x${H * SCALE}px`);
}

console.log(`Baking ${sprites.length} sprites to ${OUT}`);
const queue = [...sprites];
await Promise.all(Array.from({ length: PARALLEL }, async () => {
  while (queue.length) await bake(queue.shift());
}));

// A filtered run only refreshes its own entries in the manifest.
const manifestPath = join(OUT, 'kit-manifest.json');
if (filter && existsSync(manifestPath)) {
  const { readFileSync } = await import('node:fs');
  for (const s of JSON.parse(readFileSync(manifestPath, 'utf8')).sprites) {
    if (!(s.name in manifest.sprites)) manifest.sprites[s.name] = s;
  }
}
// Written as an array (Unity's JsonUtility can't read dictionaries), sorted by name.
manifest.sprites = Object.values(manifest.sprites).sort((a, b) => a.name.localeCompare(b.name));
writeFileSync(manifestPath, JSON.stringify(manifest, null, 2) + '\n');
rmSync(work, { recursive: true, force: true });
console.log('Done.');
