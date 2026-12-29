import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { triggerPlan } from '../chatTrigger';

test('the plan puts the door and the setting together', () => {
  assert.deepStrictEqual(triggerPlan([], 'keyboard'), { path: 'keyboard', send: true });
  assert.deepStrictEqual(triggerPlan([{ webview: 'x' }], 'keyboard'), { path: 'menu', send: false });
  assert.deepStrictEqual(triggerPlan([{ webview: 'x' }], 'always'), { path: 'menu', send: true });
  assert.deepStrictEqual(triggerPlan([], 'never'), { path: 'keyboard', send: false });
});
