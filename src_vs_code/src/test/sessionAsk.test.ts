import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { join } from 'node:path';
import { test, type TestContext } from 'node:test';
import { CredsMcpClient } from '../credsMcpClient';
import { SPIKE_FACTS } from '../credsSpikeFacts';
import { hostPicks, hostsForNew, nameBoxProblem, NAME_BOX_SENTENCE, resumeBoxProblem, RESUME_BOX_SENTENCE } from '../sessionAsk';
import { isSessionNameOfRecord } from '../sessionRecords';
import { SessionsController } from '../sessionsController';

/**
 * What "New saved session" asks (epoch 4 E2 code gate, findings 9 and 10): the name box and the resume box use the checker of the record, and the host list is READ before it is asked for, so the
 * command works from the palette before the view has loaded. The controller runs against the fake creds MCP child.
 */

const b64 = (value: unknown): string => Buffer.from(JSON.stringify(value), 'utf8').toString('base64');
const HOST = { id: 'h-1', name: 'prod', kind: 'ssh', host: 'prod.example', user: 'deploy', folder: 'vms', dependsOn: [], can: { use: true } };

function controllerOf(t: TestContext, extra: readonly string[]): SessionsController {
  const road = { target: process.execPath, args: [join(process.cwd(), 'src', 'test', 'fakeCredsMcp.mjs'), ...extra] };
  const client = new CredsMcpClient({ facts: { ...SPIKE_FACTS, road } });
  t.after(() => { client.dispose(); });

  return new SessionsController(client, { terminalNames: () => [] }, () => undefined);
}

test('code gate 10: the name box accepts exactly what the record accepts, the 64-character limit included', () => {
  const longest = 'a'.repeat(64);
  const tooLong = 'a'.repeat(65);
  for (const name of ['work', 'claude-1', 'a_b', longest, 'A9']) {
    assert.equal(nameBoxProblem(name), undefined, name);
  }
  for (const name of ['', '-x', '_x', 'a b', 'a.b', tooLong, 'a;b']) {
    assert.equal(nameBoxProblem(name), NAME_BOX_SENTENCE, name);
  }
  for (const name of ['work', longest, tooLong, '', '-x', 'a.b']) {
    assert.equal(nameBoxProblem(name) === undefined, isSessionNameOfRecord(name), `the box and the record agree on "${name}"`);
  }
});

test('code gate 10: the resume box accepts empty or a Claude session id of the record, and nothing that looks like one', () => {
  assert.equal(resumeBoxProblem(''), undefined);
  assert.equal(resumeBoxProblem('123e4567-e89b-12d3-a456-426614174000'), undefined);
  for (const text of ['------------------------------------', '123e4567-e89b-12d3-a456-42661417400', 'not an id', '123e4567-e89b-12d3-a456-42661417400g']) {
    assert.equal(resumeBoxProblem(text), RESUME_BOX_SENTENCE, text);
  }
});

test('code gate 9: before the view has loaded, the host list is READ first (the loading state is shown while it is), and then the host entries are offered', async (t) => {
  const controller = controllerOf(t, [`--list=${b64([HOST])}`]);
  assert.deepEqual(controller.hostChoices(), [], 'nothing has been read yet: this is the palette before the view loaded');
  let shown = 0;

  const answer = await hostsForNew(controller, async (work) => { shown += 1; return work; });

  assert.equal(shown, 1, 'the loading state was shown once');
  assert.deepEqual(answer.kind === 'hosts' && answer.hosts.map((one) => one.name), ['prod']);
});

test('code gate 9: a read that fails is said with creds\' sentence, not as "no host entry"; an empty list is the "no host entry" sentence', async (t) => {
  const failed = await hostsForNew(controllerOf(t, ['--refuse=creds_list']), (work) => work);
  assert.equal(failed.kind, 'none');
  assert.match(failed.kind === 'none' ? failed.sentence : '', /could not be read from creds/u);
  assert.doesNotMatch(failed.kind === 'none' ? failed.sentence : '', /No host entry is open/u);

  const empty = await hostsForNew(controllerOf(t, [`--list=${b64([])}`]), (work) => work);
  assert.equal(empty.kind === 'none' && /No host entry is open to agents/u.test(empty.sentence), true);
});

test('code gate 9: after the view has loaded, the host entries are offered as they were read', async (t) => {
  const controller = controllerOf(t, [`--list=${b64([HOST])}`]);
  await controller.items();

  const again = await hostsForNew(controller, (work) => work);

  assert.equal(again.kind, 'hosts');
});

test('the host picker shows the folder and the user beside the name, so two host entries of one name can be told apart', () => {
  const picks = hostPicks([{ id: 'a', name: 'prod', folder: 'eu', user: 'deploy' }, { id: 'b', name: 'prod', folder: 'us' }, { id: 'c', name: 'solo', folder: '' }]);

  assert.deepEqual(picks.map((one) => [one.id, one.label, one.description]), [['a', 'prod', 'eu · deploy'], ['b', 'prod', 'us'], ['c', 'solo', '']]);
});
