/**
 * The entries of `shared/help/ai-errors/errors.json` (issue #1275): a person's AI finds one by the words of a message, so those words must be the product's own.
 * A message that changes in the code fails here, until its entry says the new words.
 */
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import test from 'node:test';
import { fileURLToPath } from 'node:url';

const REPO = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../../..');
const HELP = path.join(REPO, 'shared/help');
const FIELDS = ['id', 'seen', 'where', 'means', 'check', 'do', 'askPersonWhen', 'article'];
const OUTSIDE = 'outside: ';
const { entries } = JSON.parse(fs.readFileSync(path.join(HELP, 'ai-errors/errors.json'), 'utf8'));
const failing = (broken) => entries.filter(broken).map(({ id, seen }) => `${id}: ${seen}`);

test('every entry has all its fields, filled, and no others', () => {
  assert.ok(entries.length > 0);
  for (const entry of entries) {
    assert.deepEqual(Object.keys(entry).sort(), [...FIELDS].sort(), entry.id);
    assert.deepEqual(FIELDS.filter((field) => typeof entry[field] !== 'string' || entry[field].trim() === ''), [], entry.id);
    assert.match(entry.id, /^[a-z0-9]+(-[a-z0-9]+)*$/);
  }
});

test('no two entries have the same id or the same words', () => {
  for (const field of ['id', 'seen']) {
    const said = entries.map((entry) => entry[field].toLowerCase());
    assert.deepEqual(said.filter((one, at) => said.indexOf(one) !== at), [], field);
  }
});

test('the words of an entry stand in the file it names, unless somebody else says them', () => {
  const missing = failing(({ seen, where }) => {
    const file = path.join(REPO, where);

    return !where.startsWith(OUTSIDE) && !(fs.existsSync(file) && fs.readFileSync(file, 'utf8').includes(seen));
  });
  assert.deepEqual(missing, [], 'the message changed or moved: give the entry its new words or its new file');
  assert.deepEqual(failing(({ where }) => where.startsWith(OUTSIDE) && where.slice(OUTSIDE.length).trim() === ''), [], 'say who says it');
});
