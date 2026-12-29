import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { InstallWork, type InstallPorts } from '../installWork';
import type { Notice } from '../notice';
import type { SpawnServer } from '../setupClients';

/**
 * The install module's work, in the order the story fixes (v2 E4, s5-install-module): the binary check, `--setup-clients` once with the extension's own binary named,
 * and the notices — ONE for every client that failed, none for anything else. Run over fake ports: the spawn answers what a chosen binary would, the funnel records.
 */

const BINARY = '/storage/coai-mcp';
const report = (...clients: readonly Record<string, unknown>[]): string => JSON.stringify({ mode: 'setup-clients', clients });

interface World {
  readonly work: InstallWork;
  readonly said: Notice[];
  readonly logged: string[];
  /** Everything that happened, in order: `exists`, `spawn <args>`, `offer`. */
  readonly events: string[];
}

function world(options: { readonly code?: number; readonly output?: string; readonly binary?: string | undefined; readonly exists?: boolean; readonly offer?: (installed: () => void) => Promise<void>; readonly spawns?: SpawnServer } = {}): World {
  const said: Notice[] = [];
  const logged: string[] = [];
  const events: string[] = [];
  const ports: InstallPorts = {
    binary: () => ('binary' in options ? options.binary : BINARY),
    exists: () => { events.push('exists'); return Promise.resolve(options.exists ?? true); },
    offerUpdate: async (installed) => { events.push('offer'); await options.offer?.(installed); },
    spawn: () => options.spawns ?? ((args) => { events.push(`spawn ${args.join(' ')}`); return Promise.resolve({ code: options.code ?? 0, output: options.output ?? report({ cli: 'claude', result: 'unchanged' }) }); }),
    say: (notice) => { said.push(notice); return Promise.resolve(); },
    log: (message) => { logged.push(message); },
  };

  return { work: new InstallWork(ports), said, logged, events };
}

test('start checks the binary, runs --setup-clients with the binary named, then the update offer; nobody is told when every client is fine', async () => {
  const w = world();

  await w.work.start();

  assert.deepEqual(w.events, ['exists', `spawn --setup-clients --binary ${BINARY}`, 'offer']);
  assert.deepEqual(w.said, []);
  assert.deepEqual(w.logged, []);
});
