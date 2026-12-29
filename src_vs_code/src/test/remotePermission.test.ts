import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  Against, Grant, Withdrawal, grantOf, inForce, withdrawalName,
} from '../remotePermission';

/** The pure half of E2.S1: the grant record (T1), the stamp rule (T2), the withdrawal file's parse (T19) and the question's decision (T14). */

const PREFIX = 'withdrawn-';
const UTC = '2026-11-26T10:00:00.000Z';
const grant = (stamp: number): Grant => ({ utc: UTC, stamp });
const file = (stamp: number): Withdrawal => ({ name: withdrawalName(PREFIX, stamp), kind: 'stamp', stamp, utc: UTC });
const unreadable: Withdrawal = { name: `${PREFIX}9.json`, kind: 'unreadable' };
const none: Against = { files: [], crowded: false, copy: undefined, held: false };

test('E2S1-T2: the stamp rule, every row of the table', () => {
  const rows: readonly (readonly [string, Grant | undefined, Partial<Against>, boolean])[] = [
    ['no grant', undefined, {}, false],
    ['no grant, a file', undefined, { files: [file(1)] }, false],
    ['grant 1, nothing', grant(1), {}, true],
    ['grant 1, a file 1: equal is not above', grant(1), { files: [file(1)] }, false],
    ['grant 2, a file 1', grant(2), { files: [file(1)] }, true],
    ['grant 3, files 1 and 2, copy 2', grant(3), { files: [file(1), file(2)], copy: 2 }, true],
    ['grant 3, no file, copy 3: the withdrawal is only in the copy', grant(3), { copy: 3 }, false],
    ['grant 3, a file that cannot be read', grant(3), { files: [unreadable] }, false],
    ['grant 3, file 2 and crowded', grant(3), { files: [file(2)], crowded: true }, false],
    ['grant 3, file 2, copy unreadable', grant(3), { files: [file(2)], copy: 'unreadable' }, false],
    ['grant 3, file 2, held', grant(3), { files: [file(2)], held: true }, false],
    ['a malformed grant', grantOf({ grant: { utc: UTC, stamp: 'x' } }), {}, false],
  ];
  for (const [name, one, against, want] of rows) {
    assert.equal(inForce(one, { ...none, ...against }), want, name);
  }
});
