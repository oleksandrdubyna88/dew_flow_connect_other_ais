import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { roleEdit } from '../rolesMessages';

test('every message the page can post is parsed into a command', () => {
  assert.deepStrictEqual(roleEdit({ type: 'add' }), { kind: 'add' });
  assert.deepStrictEqual(roleEdit({ type: 'remove', id: 'Requirements' }), { kind: 'remove', id: 'Requirements' });
  assert.deepStrictEqual(roleEdit({ type: 'addPrompt', id: 'Requirements' }), { kind: 'addPrompt', id: 'Requirements' });
  assert.deepStrictEqual(
    roleEdit({ type: 'edit', id: 'Requirements', field: 'name', value: 'New' }),
    { kind: 'edit', id: 'Requirements', field: 'name', value: 'New' },
  );
  assert.deepStrictEqual(
    roleEdit({ type: 'edit', id: 'Requirements', field: 'active', value: false }),
    { kind: 'edit', id: 'Requirements', field: 'active', value: false },
  );
  assert.deepStrictEqual(
    roleEdit({ type: 'editPrompt', id: 'R', promptId: 'r-general', field: 'text', value: 'ask this' }),
    { kind: 'editPrompt', id: 'R', promptId: 'r-general', field: 'text', value: 'ask this' },
  );
  assert.deepStrictEqual(
    roleEdit({ type: 'removePrompt', id: 'R', promptId: 'r-general' }),
    { kind: 'removePrompt', id: 'R', promptId: 'r-general' },
  );
  assert.deepStrictEqual(
    roleEdit({ type: 'restorePrompt', id: 'R', promptId: 'r-general' }),
    { kind: 'restorePrompt', id: 'R', promptId: 'r-general' },
  );
  assert.deepStrictEqual(roleEdit({ type: 'zoom', delta: 1 }), { kind: 'zoom', delta: 1 });
});

// ---------- what a shipped role may NOT be told, on the page as on the server ----------
