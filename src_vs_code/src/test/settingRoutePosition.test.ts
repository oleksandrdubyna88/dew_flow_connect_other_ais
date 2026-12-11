import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { settingMessageFrom, settingWrite } from '../settingRoute';

/**
 * The place of a caller's consultant (E2.S3 of todo/PLAN_cons_asks_several_consultants.md): a picker of the Consultant tab says which of the
 * caller's consultants it is about, and the route carries it to the host without changing any other control's message.
 */

test('a picker\'s place crosses the route as a whole number, from the digits a data attribute gives or a JSON number', () => {
  for (const position of ['2', 2]) {
    const write = settingWrite(settingMessageFrom({ key: 'consultantRow', value: 'agy-2', caller: 'claude', position }));

    assert.deepEqual(write, { kind: 'caller', key: 'consultantRow', value: 'agy-2', caller: 'claude', position: 2 });
  }
});

test('a message with no place, or one that is not a whole number, carries none — the message of every other control is unchanged', () => {
  for (const position of [undefined, '', '-1', '1.5', 'x', Number.NaN, -1, 1.5, null, {}]) {
    const message = settingMessageFrom({ key: 'consultantRow', value: 'a', caller: 'claude', position });

    assert.equal('position' in message, false, `a place of ${JSON.stringify(position)} was believed`);
  }
  assert.deepEqual(settingWrite(settingMessageFrom({ key: 'consultantRow', value: 'a', caller: 'claude' })), { kind: 'caller', key: 'consultantRow', value: 'a', caller: 'claude' });
  assert.deepEqual(settingWrite(settingMessageFrom({ key: 'turns', value: 3 })), { kind: 'plain', key: 'turns', value: 3 });
});
