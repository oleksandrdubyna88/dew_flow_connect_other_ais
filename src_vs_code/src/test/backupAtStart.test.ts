import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { IF_DUE_ARGS, backupIfDue } from '../backupAtStart';
import { InstallWork, type InstallPorts } from '../installWork';
import type { SpawnServer } from '../setupClients';

/**
 * E4.S5.T1 of `research/PLAN_data_folder_backup.md`: the install module's one spawn of `--backup --detach --if-due`, after its work. It exits at once when nothing is due (no spawn of a supervisor, no wait),
 * and an older binary (exit 64) is silent. Everything the server has to say about a failed backup it says itself, as a notice; the extension never tells a person about this spawn.
 */

const BINARY = '/storage/coai-mcp';

test('the spawn is exactly --backup --detach --if-due, as an argument list', async () => {
  const seen: (readonly string[])[] = [];
  const spawn: SpawnServer = (args) => { seen.push(args); return Promise.resolve({ code: 0, output: '{"result":"nothingDue"}' }); };

  assert.deepEqual(await backupIfDue(spawn), { kind: 'quiet' });
  assert.deepEqual(seen, [['--backup', '--detach', '--if-due']]);
  assert.deepEqual(IF_DUE_ARGS, ['--backup', '--detach', '--if-due']);
});

test('started, nothing due, an older binary, a lease held and a setup problem are all quiet: the page, not a toast, says what a setting stops', async () => {
  for (const code of [0, 64, 75, 78]) {
    assert.deepEqual(await backupIfDue(() => Promise.resolve({ code, output: '' })), { kind: 'quiet' }, `exit ${code}`);
  }
});

test('a child that ended with a failure, an odd exit, and a spawn that throws are for the console, with the reason', async () => {
  const failed = await backupIfDue(() => Promise.resolve({ code: 74, output: '' }));
  const odd = await backupIfDue(() => Promise.resolve({ code: 137, output: '' }));
  const thrown = await backupIfDue(() => Promise.reject(new Error('spawn EACCES')));

  assert.equal(failed.kind, 'unread');
  assert.match(failed.kind === 'unread' ? failed.why : '', /exited 74/u);
  assert.equal(odd.kind, 'unread');
  assert.match(thrown.kind === 'unread' ? thrown.why : '', /spawn EACCES/u);
});

function world(options: { readonly exists?: boolean; readonly check?: InstallPorts['backupIfDue'] | undefined; readonly binary?: string | undefined } = {}): { readonly work: InstallWork; readonly events: string[]; readonly logged: string[] } {
  const events: string[] = [];
  const logged: string[] = [];
  const ports: InstallPorts = {
    binary: () => ('binary' in options ? options.binary : BINARY),
    exists: () => Promise.resolve(options.exists ?? true),
    offerUpdate: () => { events.push('offer'); return Promise.resolve(); },
    spawn: () => (args) => { events.push(`spawn ${args.join(' ')}`); return Promise.resolve({ code: 69, output: '' }); },
    say: () => Promise.resolve(),
    log: (message) => { logged.push(message); },
    ...(options.check === undefined ? {} : { backupIfDue: options.check }),
  };

  return { work: new InstallWork(ports), events, logged };
}

test('the install work asks the backup check once, after --setup-clients and before the update offer', async () => {
  const w = world({ check: (binary) => { return Promise.resolve(void w.events.push(`backup ${binary}`)).then(() => ({ kind: 'quiet' as const })); } });

  await w.work.start();
  await w.work.start();
  await w.work.serverInstalled();

  assert.deepEqual(w.events, [`spawn --setup-clients --binary ${BINARY}`, `backup ${BINARY}`, 'offer', `spawn --setup-clients --binary ${BINARY}`]);
});

test('no installed server, no backup check', async () => {
  const w = world({ exists: false, check: () => Promise.reject(new Error('must not run')) });

  await w.work.start();

  assert.deepEqual(w.logged, []);
});

test('an unread check is logged, never told, and the offer still comes; a check that throws is logged too', async () => {
  const unread = world({ check: () => Promise.resolve({ kind: 'unread' as const, why: 'coai-mcp exited 74 on --backup --detach --if-due' }) });
  await unread.work.start();
  assert.ok(unread.logged.some((line) => line.includes('exited 74')));
  assert.ok(unread.events.includes('offer'));

  const thrown = world({ check: () => Promise.reject(new Error('boom')) });
  await thrown.work.start();
  assert.ok(thrown.logged.some((line) => line.includes('the backup check failed')));
  assert.ok(thrown.events.includes('offer'));
});
