import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { bodyOf, sourceOf } from './sourceReading';
import { credsSession, walksLocalHome } from '../credsSession';
import { sourceOfFile, sourceOfSession, sourceOfTerminal } from '../chatStore';

test('the hostile names never pass', () => {
  const hostile = [';', '`', '$(x)', '\'', '"', '\\', '|', '&', '>', '*', ' ', '\t', '\u0000', '\n', '\u00e9', '.'];
  const names: string[] = [];
  for (const bit of hostile) {
    names.push(`Creds: a${bit}b / s`);
    names.push(`Creds: h / a${bit}b`);
  }
  // Leading, an option for ssh or for tmux: only a LEADING `-` is dangerous, and the pattern refuses it.
  for (const lead of ['-o', '--', '-']) {
    names.push(`Creds: ${lead}x / s`, `Creds: h / ${lead}x`);
  }
  names.push('Creds: -o ProxyCommand=x / s');
  // The one legal control: a `.` inside a HOST is allowed (and not inside a session), which proves the generator is not making every name bad.
  const passed = names.filter((name) => credsSession(name).kind !== 'malformed');

  assert.deepEqual(passed, ['Creds: a.b / s'], `a hostile name was read as a session, or the legal control was refused: ${JSON.stringify(passed)}`);
  assert.ok(names.length >= 30, `only ${names.length} names were tried`);
});

test('a Creds terminal conversation never walks the local home, through the seam', () => {
  assert.equal(walksLocalHome(sourceOfTerminal('Creds: h / s'), true), false, 'a terminal conversation walked the local home');
  assert.equal(walksLocalHome(sourceOfTerminal('bash'), true), false, 'a terminal conversation walked the local home');
  assert.equal(walksLocalHome({ kind: 'none' }, true), true);
  assert.equal(walksLocalHome(sourceOfSession('9f1c-uuid'), true), true);
  assert.equal(walksLocalHome(sourceOfFile('file:///a/b.md'), true), true);
  assert.equal(walksLocalHome({ kind: 'none' }, false), false);
  assert.equal(walksLocalHome(sourceOfSession('9f1c-uuid'), false), false);

  // The companion, the only source check: the FIRST statement of the pin asks the seam, before any walk.
  const pin = bodyOf(sourceOf('chatSessionJoin.ts'), 'export function pinSession(');
  assert.match(
    pin,
    /^export function pinSession\([^)]*\): void \{\n(?: {2}\/\/[^\n]*\n)* {2}if \(!walksLocalHome\(source, fromSession\) \|\| /u,
    'the first statement of pinSession is not the walksLocalHome guard',
  );
  assert.ok(pin.indexOf('walksLocalHome(') < pin.indexOf('findSessionIn('), 'the guard comes after the walk');
});
