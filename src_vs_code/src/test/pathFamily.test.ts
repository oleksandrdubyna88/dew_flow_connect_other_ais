import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import fs from 'node:fs';
import path from 'node:path';

import { executableHere, pathForThisSide, qualified, type ExecutableSide, type FilePresence } from '../pathFamily';

/**
 * The TS half of `shared/path-family-vectors.json` — which roots are the OTHER operating system's. The server skips
 * exactly those (`QuestionRoots.OtherSide`, answered by `QuestionConsultSettingsTests.cs`); the Settings page says
 * "the other side's" beside exactly those. Two self-consistent loaders cannot notice they disagree, so both answer one
 * file. The JSON is validated into shape rather than cast.
 */

/** One vector row, checked: every field read through its type, a missing or mistyped one failing with where it is. */
interface Row {
  readonly where: string;
  text(name: string): string;
  flag(name: string): boolean;
  /** A flag a row may leave out — false when absent, and a boolean when present. */
  optionalFlag(name: string): boolean;
}

/** A parsed JSON value as a vector row — a non-null, non-array object, or a failure naming the row (never a TypeError). */
function rowOf(value: unknown, where: string): Row {
  assert.ok(typeof value === 'object' && value !== null && !Array.isArray(value), `${where} is a vector row — a JSON object, not ${JSON.stringify(value)}`);
  const fields = new Map(Object.entries(value));
  const field = (name: string, kind: 'string' | 'boolean'): unknown => {
    const one = fields.get(name);
    assert.equal(typeof one, kind, `${where}.${name} is a ${kind}, not ${JSON.stringify(one)}`);

    return one;
  };

  return {
    where,
    text: (name) => String(field(name, 'string')),
    flag: (name) => field(name, 'boolean') === true,
    optionalFlag: (name) => fields.has(name) && field(name, 'boolean') === true,
  };
}

/** A section of `shared/path-family-vectors.json`, every row checked. */
function rowsOf(section: string): readonly Row[] {
  const file = path.join(__dirname, '..', '..', '..', 'shared', 'path-family-vectors.json');
  const parsed: unknown = JSON.parse(fs.readFileSync(file, 'utf8'));
  assert.ok(typeof parsed === 'object' && parsed !== null && !Array.isArray(parsed), 'shared/path-family-vectors.json is not a JSON object');
  const rows = new Map(Object.entries(parsed)).get(section);
  assert.ok(Array.isArray(rows), `shared/path-family-vectors.json carries no \`${section}\` array`);

  return rows.map((row: unknown, at: number) => rowOf(row, `${section}[${at}]`));
}

test('a CLI path of the other OS is skipped — the PATH lookup — and named; answers the shared executable vectors as the server does', () => {
  // research/PLAN_paths_per_side.md E1.2: a Windows `codex.cmd` read in a WSL window was probed as a file there, and the card
  // said "cannot review". It is the Windows side's CLI: this side runs the runtime's own name from PATH instead.
  const all = rowsOf('executable');
  assert.ok(all.length > 5, 'the file is read, not an empty array');
  assert.ok(all.some((v) => v.flag('otherSide')) && all.some((v) => !v.flag('otherSide')), 'both answers are in the file');

  assert.ok(all.some((v) => v.flag('existsHere') && !v.flag('otherSide')), 'an existing root-relative file is pinned in the file');
  assert.ok(all.some((v) => v.optionalFlag('unknownHere')), 'the unknown state is pinned in the file');

  for (const vector of all) {
    const family = vector.flag('windows') ? 'windows' : 'posix';
    const asked: string[] = [];
    const presence: FilePresence = vector.flag('existsHere') ? 'here' : vector.optionalFlag('unknownHere') ? 'unknown' : 'absent';
    const side: ExecutableSide = { family, systemDrive: vector.text('systemDrive'), fileAt: (path) => { asked.push(path); return presence; } };
    const answer = pathForThisSide({ executablePath: vector.text('path') }, side);
    const said = `${family}: ${JSON.stringify(vector.text('path'))} — ${vector.text('why')}`;
    assert.equal(answer.path, vector.text('here'), said);
    assert.equal(answer.otherSide, vector.flag('otherSide') ? vector.text('path').trim() : '', said);
    assert.equal(executableHere(vector.text('path'), side), vector.text('here'), said);
    assert.ok(asked.every((path) => path === qualified(vector.text('path'), family === 'windows', vector.text('systemDrive'))), `${said}: asked the disk about ${JSON.stringify(asked)}`);
  }
});
