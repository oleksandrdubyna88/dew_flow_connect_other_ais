/**
 * The pictures of the help hold made-up data only — the owner's rule, issue #1275: a page with anything of a real PC in it
 * stops the drawing. Each rule here is proven by something planted, and the made-up world itself must pass.
 */
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import test from 'node:test';
import { fileURLToPath } from 'node:url';

import * as world from '../../scripts/help-data.mjs';
import { leaksIn, namesOfThisPc } from '../../scripts/help-leaks.mjs';
import { readHelp, staleTranslations } from '../../scripts/prepare-help.mjs';
import { blocksOf } from '../../scripts/webp.mjs';

const EXTENSION = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../..');
const MEDIA = path.join(EXTENSION, 'media/help');

test('a page with something real in it is refused, and the made-up world is not', () => {
  const planted = {
    'a name of this PC': 'session of secretbox',
    'a home folder': '/home/maria/work', 'a home folder of Windows': 'C:\\Users\\maria\\work',
    'a mail address': 'maria@company.com', 'an address': 'https://git.company.com/x', 'a host': 'nas.local', 'an IP address': '10.1.2.3',
    'an IPv6 address': 'https://[fd00::42]/', 'an IPv6 address alone': 'at fe80::1ff:fe23:4567:890a now', 'a password in an address': 'https://alex:shortpass@example.com/',
    'a key': `sk-${'a1B2'.repeat(8)}`, 'a secret': 'a1B2c3D4'.repeat(6),
  };
  for (const [what, text] of Object.entries(planted)) { assert.notDeepEqual(leaksIn(`<p>${text}</p>`, ['secretbox']), [], `${what} got through`); }
  assert.ok(!leaksIn(planted['a key'], []).join().includes('a1B2'), 'what was found is not printed');
  assert.deepEqual(leaksIn(JSON.stringify(world), ['secretbox']), []);
  assert.deepEqual(leaksIn('at 09:41:07, command:coai.help, a::before', ['secretbox']), []);
  assert.ok(namesOfThisPc({ PATH: '/usr/bin:/mnt/c/Users/maria/AppData' }).includes('maria'), 'the user of Windows is known in WSL too');
});

test('every article shows a picture, every picture is in the package, and nothing else is', () => {
  const articles = readHelp(path.resolve(EXTENSION, '..'));
  const wanted = articles.flatMap(({ id, meta }) => Object.entries(meta.pictures ?? {}).flatMap(([name, { moving }]) => [`${id}/${name}.webp`, ...(moving ? [`${id}/${name}.moving.webp`] : [])]));
  const there = fs.readdirSync(MEDIA, { recursive: true }).map((name) => name.replaceAll('\\', '/')).filter((name) => name.endsWith('.webp'));

  assert.deepEqual(articles.filter(({ meta }) => Object.keys(meta.pictures ?? {}).length === 0).map(({ id }) => id), [], 'these have no picture');
  assert.deepEqual(there.sort(), wanted.sort());
  const size = there.reduce((sum, name) => sum + fs.statSync(path.join(MEDIA, name)).size, 0);
  for (const name of there) {
    const file = fs.readFileSync(path.join(MEDIA, name));
    assert.ok(file.length <= (name.endsWith('.moving.webp') ? 300 : 100) * 1024, `${name} takes ${file.length} bytes`);
    assert.deepEqual(blocksOf(file).map(({ name: block }) => block).filter((block) => ['EXIF', 'XMP ', 'ICCP'].includes(block)), [], `${name} says something about where it was made`);
  }
  assert.ok(size <= 6 * 1024 * 1024, `the pictures take ${size} bytes of every install`);
});

test('every article is in all five languages, translated from the English text of today', () => {
  const articles = readHelp(path.resolve(EXTENSION, '..'));
  assert.deepEqual(articles.filter(({ files }) => Object.keys(files).length !== 5).map(({ id }) => id), []);
  assert.deepEqual(staleTranslations(articles), []);
});
