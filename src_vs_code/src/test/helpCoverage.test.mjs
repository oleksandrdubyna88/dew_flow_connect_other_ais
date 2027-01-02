/**
 * Everything a person can press or set is written about in the help, or `not-covered.json` says why not (issue #1275).
 * A claim of an article names words of its English text, so a text that loses them loses the claim.
 */
import assert from 'node:assert/strict';
import fs from 'node:fs';
import { createRequire } from 'node:module';
import path from 'node:path';
import test from 'node:test';
import { fileURLToPath } from 'node:url';

import { readHelp } from '../../scripts/prepare-help.mjs';

const HERE = path.dirname(fileURLToPath(import.meta.url));
const EXTENSION = path.resolve(HERE, '../..');
const REPO = path.resolve(EXTENSION, '..');
const require = createRequire(import.meta.url);

function whatThereIs() {
  const { contributes } = JSON.parse(fs.readFileSync(path.join(EXTENSION, 'package.json'), 'utf8'));
  const settings = [contributes.configuration].flat().flatMap((part) => Object.keys(part.properties));
  const { MENU_SECTIONS } = require(path.join(EXTENSION, 'out/sidebarMenu.js'));
  const { CATALOG_TABS } = require(path.join(EXTENSION, 'out/catalogPlaces.js'));
  const { LOG_TABS } = require(path.join(EXTENSION, 'out/roundsLogTabs.js'));

  return [
    ...contributes.commands.map(({ command }) => `command:${command}`),
    ...settings.map((name) => `setting:${name}`),
    ...MENU_SECTIONS.map(({ id }) => `section:${id}`),
    ...CATALOG_TABS.flatMap(({ id, subs }) => [`place:${id}`, ...subs.map((sub) => `place:${id}/${sub.id}`)]),
    ...LOG_TABS.map(({ id }) => `log:${id}`),
  ];
}

test('every command, setting, section, place and tab has its words in an article, or a reason why not', () => {
  const articles = readHelp(REPO);
  const claims = articles.flatMap(({ id, meta, files }) => Object.entries(meta.covers ?? {}).map(([what, words]) => ({ what, words, id, said: files.en.includes(words) })));
  const excused = JSON.parse(fs.readFileSync(path.join(REPO, 'shared/help/not-covered.json'), 'utf8'));
  const there = whatThereIs();
  const noReason = Object.entries(excused).filter(([, why]) => typeof why !== 'string' || why.trim() === '').map(([what]) => what);
  // The tools are held against the server itself, in TheHelpAnswersAnAiTests.
  const own = (what) => !what.startsWith('tool:');

  assert.deepEqual(claims.filter(({ said }) => !said).map(({ id, what, words }) => `${id} claims ${what}, and its text has no "${words}"`), []);
  assert.deepEqual(noReason, [], 'these are left out without a reason');
  assert.deepEqual(there.filter((what) => !claims.some((claim) => claim.what === what) && !(what in excused)), [], 'nothing is written about these');
  assert.deepEqual([...claims.map(({ what }) => what), ...Object.keys(excused)].filter((what) => own(what) && !there.includes(what)), [], 'these no longer exist');
});
