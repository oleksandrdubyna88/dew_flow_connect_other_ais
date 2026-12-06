import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { CredsCall } from '../credsMcpClient';
import type { CredsOutcome } from '../credsMcpWire';
import { SessionsController } from '../sessionsController';

/**
 * What the controller of the saved-sessions view hands to the commands and to the reconnect (epoch 4 E2, story s3): the KEY of a session (the id of its row), whether it is still
 * saved, and its attach target — the host entry and the tmux session name that `creds_open_terminal` takes. The client is a stub; nothing is started.
 */

const HOSTS = [{ id: 'h1', name: 'vm1', kind: 'ssh', folder: 'f0', user: 'dev' }];
const SAVED = { id: 't1', name: 'work', kind: 'terminal', folder: 'f1', command: 'tmux new-session -A -s work claude', dependsOn: ['vm1'], user: 'dev' };
const FOLDERS = [{ id: 'f1', name: 'coai sessions' }];

function controller(entries: readonly unknown[]): SessionsController {
  const answer = (tool: string): CredsOutcome => ({ kind: 'ok', body: tool === 'creds_list' ? entries : FOLDERS });
  const call = (tool: string): CredsCall => ({ id: 1, tool, consent: false, result: Promise.resolve(answer(tool)), cancel: () => undefined });

  return new SessionsController({ call, waiting: () => [] }, { terminalNames: () => [] }, () => undefined);
}

test('a saved session has a key, an attach target (its host entry and its tmux name), and is saved until the list no longer has it', async () => {
  const one = controller([...HOSTS, SAVED]);
  await one.items();
  assert.equal(one.isSaved('session:t1'), true);
  assert.equal(one.isSaved('session:other'), false);
  assert.deepEqual(one.targetOf('session:t1'), { hostEntryId: 'h1', session: 'work', saved: { kind: 'claude' } }, 'the saved command is read into what a new session starts');
  assert.equal(one.targetOf('session:other'), undefined);
});

test('two ssh entries with the host\'s name: the tree does not guess one, so the session is no leaf, is not saved for the reconnect, and has no attach target', async () => {
  const twins = controller([...HOSTS, { ...HOSTS[0], id: 'h2' }, SAVED]);
  await twins.items();
  assert.equal(twins.isSaved('session:t1'), false);
  assert.equal(twins.targetOf('session:t1'), undefined, 'two ssh entries are named vm1');
});
