#!/usr/bin/env node
/**
 * Draws the pictures of the help (issue #1275): the product's own pages with made-up data, in headless Chromium, dark
 * theme, twice the size, cut to the part that matters.
 *
 *   npm run compile && node scripts/help-pictures.mjs [<article>[/<picture>] …] [--browser <path>] [--check]
 *
 * `--check` draws nothing and needs no browser: it names the pictures whose page is another one than when they were made.
 *
 * <p>An article's `shared/help/<id>/pictures.mjs` exports `pictures(kit)`, an object of picture id to
 * `{ html, width, height, cut?, frames? }`: `cut` is a selector of the part that is kept, and `frames` is a list of
 * `{ html, ms }` of a moving picture, whose first state is stored as a still beside it.</p>
 *
 * <p><b>Nothing of this PC gets in.</b> The drawing runs in a child process with an empty home and an environment of its
 * own, and `help-identity.mjs` replaces what the system itself would answer. Then `help-leaks.mjs` reads the page as it is
 * after its scripts ran, and a page with a find in it gets no picture. The picture itself is a second load of the same
 * file, in a browser with an empty profile and no network: a page has nothing but that file to read from. The check knows
 * forms and the names of this PC, not every real name, so somebody looks at each picture as well.</p>
 */
import { spawnSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

import { browserOrExit } from './browserLayout.mjs';
import { leaksIn, namesOfThisPc } from './help-leaks.mjs';
import { startOwnedRun } from './ownedRun.mjs';
import { bare, moving } from './webp.mjs';

const HERE = path.dirname(fileURLToPath(import.meta.url));
const REPO = path.resolve(HERE, '../..');
const SOURCE = path.join(REPO, 'shared/help');
const MEDIA = path.join(HERE, '../media/help');
const LIMITS = { still: 100 * 1024, moving: 300 * 1024 };
const SCALE = 2;

const shortHash = (text) => createHash('sha256').update(text).digest('hex').slice(0, 16);
const hashOf = (drawn) => shortHash(JSON.stringify([drawn.html ?? '', drawn.width, drawn.height, drawn.cut ?? '', drawn.frames ?? []]));

/** The pages of one article, drawn in a child that knows nothing of this PC. */
function pagesOf(id, run) {
  const home = fs.mkdtempSync(path.join(run, 'home-'));
  const out = path.join(home, 'pages.json');
  const env = { PATH: path.dirname(process.execPath), HOME: home, USERPROFILE: home, TMPDIR: home, TEMP: home, TMP: home, TZ: 'UTC', LANG: 'en_US.UTF-8', SystemRoot: process.env.SystemRoot ?? '' };
  const child = spawnSync(process.execPath, ['--import', pathToFileURL(path.join(HERE, 'help-identity.mjs')).href, path.join(HERE, 'help-pages.mjs'), path.join(SOURCE, id, 'pictures.mjs'), out], { env, cwd: home, encoding: 'utf8', timeout: 60_000 });
  if (child.status !== 0) { throw new Error(`${id}: its pages were not drawn: ${(child.stderr ?? '').slice(0, 1500)}`); }

  return JSON.parse(fs.readFileSync(out, 'utf8'));
}

/** The browser over one page; `args` say what it does with it. */
function browse(browser, run, html, args, size) {
  const dir = fs.mkdtempSync(path.join(run, 'page-'));
  const file = path.join(dir, 'page.html');
  fs.writeFileSync(file, html);
  const done = spawnSync(browser, ['--headless=new', '--disable-gpu', '--hide-scrollbars', '--lang=en-US', '--host-resolver-rules=MAP * ~NOTFOUND', `--user-data-dir=${path.join(dir, 'profile')}`,
    `--force-device-scale-factor=${SCALE}`, `--window-size=${Math.max(500, size.width)},${size.height}`, '--virtual-time-budget=2000', ...args, pathToFileURL(file).href], { encoding: 'utf8', timeout: 90_000, maxBuffer: 64 * 1024 * 1024 });

  return { dir, said: done.stdout ?? '', error: (done.stderr ?? '').slice(0, 300) };
}

/** Runs after the page's own scripts, for `--dump-dom`: where the kept part is, and what stands in the fields, which the page's own HTML does not say. */
const probe = (cut) => `<script nonce="render">addEventListener('load', () => setTimeout(() => {
  const part = ${JSON.stringify(cut ?? 'body')}; const box = document.querySelector(part)?.getBoundingClientRect();
  const out = document.createElement('pre'); out.id = 'help-cut'; out.hidden = true;
  const typed = document.createElement('pre'); typed.id = 'help-typed'; typed.hidden = true;
  typed.textContent = [...document.querySelectorAll('input, textarea, select')].map((field) => field.value).join('\\n'); document.body.append(typed);
  out.textContent = box ? JSON.stringify([box.left, box.top, box.width, box.height]) : 'no such part'; document.body.append(out);
}, 300));</script>`;

/** A window of the browser is never under 500 pixels wide, a sidebar is: the page itself is held to its width. */
const framed = ({ html, width, cut }) => html.replace('</body>', `<style>html { width: ${width}px; overflow-x: hidden; }</style>${probe(cut)}</body>`);

/** Cuts the screenshot and answers it as WebP: the browser is the encoder, so the package needs none. */
const cutter = (png, box, quality) => `<!DOCTYPE html><html><body><pre id="webp"></pre><script>const i = new Image(); i.onload = () => { const c = document.createElement('canvas');
  const [x, y, w, h] = ${JSON.stringify(box)}; c.width = w; c.height = h; c.getContext('2d').drawImage(i, x, y, w, h, 0, 0, w, h);
  document.getElementById('webp').textContent = c.toDataURL('image/webp', ${quality}); }; i.src = 'data:image/png;base64,${png.toString('base64')}';</script></body></html>`;

/** One state of a page as a WebP file, when nothing in it looks real. */
function still(browser, run, page, name, names) {
  const html = framed(page);
  const seen = browse(browser, run, html, ['--dump-dom'], page);
  const found = /<pre id="help-cut"[^>]*>([^<]*)<\/pre>/.exec(seen.said)?.[1];
  if (found === undefined || !found.startsWith('[')) { throw new Error(`${name}: ${found ?? `the browser answered no page: ${seen.error}`}`); }
  const leaks = leaksIn(seen.said, names);
  if (leaks.length > 0) { throw new Error(`${name}: not taken, this looks real:\n  ${leaks.join('\n  ')}`); }
  const pad = page.cut === undefined ? 0 : 8;
  const [left, top, width, height] = JSON.parse(found);
  const x = Math.max(0, Math.floor(left - pad)); const y = Math.max(0, Math.floor(top - pad));
  const box = [x, y, Math.min(page.width, Math.ceil(left + width + pad)) - x, Math.min(page.height, Math.ceil(top + height + pad)) - y];
  const shot = path.join(fs.mkdtempSync(path.join(run, 'shot-')), 'shot.png');
  browse(browser, run, html, [`--screenshot=${shot}`], page);
  for (const quality of [0.86, 0.74, 0.6]) {
    const made = browse(browser, run, cutter(fs.readFileSync(shot), box.map((n) => n * SCALE), quality), ['--dump-dom'], { width: 800, height: 600 }).said;
    const data = /data:image\/webp;base64,([A-Za-z0-9+/=]+)/.exec(made)?.[1];
    if (data === undefined) { throw new Error(`${name}: the browser made no WebP`); }
    const file = bare(Buffer.from(data, 'base64'));
    if (file.length <= LIMITS.still || quality === 0.6) { return { file, width: box[2], height: box[3] }; }
  }
}

function store(id, name, file, limit) {
  if (file.length > limit) { throw new Error(`${id}/${name}: ${file.length} bytes, the limit is ${limit}: cut it smaller`); }
  fs.mkdirSync(path.join(MEDIA, id), { recursive: true });
  fs.writeFileSync(path.join(MEDIA, id, name), file);
  console.log(`${id}/${name} ${Math.round(file.length / 1024)} KB`);
}

/** Draws one picture and says what `article.json` keeps of it. */
function draw(browser, run, id, picture, page, names) {
  const states = page.frames ?? [{ html: page.html, ms: 0 }];
  const made = states.map(({ html, ms }, i) => ({ ms, ...still(browser, run, { ...page, html }, `${id}/${picture}#${i + 1}`, names) }));
  const [first] = made;
  store(id, `${picture}.webp`, first.file, LIMITS.still);
  if (page.frames !== undefined) {
    if (made.some(({ width, height }) => width !== first.width || height !== first.height)) { throw new Error(`${id}/${picture}: its states are not of one size; cut a part that does not change`); }
    store(id, `${picture}.moving.webp`, moving(made, first.width * SCALE, first.height * SCALE), LIMITS.moving);
  }

  return { width: first.width, height: first.height, ...(page.frames === undefined ? {} : { moving: true }), page: hashOf(page) };
}

const given = process.argv.slice(2).filter((arg, i, all) => !arg.startsWith('--') && all[i - 1] !== '--browser');
const wanted = (id, picture) => given.length === 0 || given.includes(id) || given.includes(`${id}/${picture}`);
const check = process.argv.includes('--check');

const run = await startOwnedRun({ what: 'help-pictures' });
const names = namesOfThisPc();
const browser = check ? '' : browserOrExit();
let bad = 0;
for (const id of fs.readdirSync(SOURCE).filter((name) => fs.existsSync(path.join(SOURCE, name, 'pictures.mjs')) && (given.length === 0 || given.some((one) => one.split('/')[0] === name)))) {
  try {
    const file = path.join(SOURCE, id, 'article.json');
    const meta = JSON.parse(fs.readFileSync(file, 'utf8'));
    meta.pictures ??= {};
    for (const [picture, page] of Object.entries(pagesOf(id, run.folder))) {
      if (!wanted(id, picture)) { continue; }
      if (!check) { meta.pictures[picture] = draw(browser, run.folder, id, picture, page, names); }
      else if (meta.pictures[picture]?.page !== hashOf(page)) { bad += 1; console.log(`${id}/${picture}: the page changed since the picture was made`); }
    }
    if (!check) { fs.writeFileSync(file, `${JSON.stringify(meta, null, 2)}\n`); }
  } catch (error) { bad += 1; console.error(error.message); }
}
process.exit(bad === 0 ? 0 : 1);
