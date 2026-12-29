import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { KeyValueStore, readOverlay, seedIfEmpty, writeOverlay } from '../sideSettings';
import { Side } from '../coaiInstall';

/**
 * Settings a side keeps to itself.
 *
 * <p>One machine, three working environments: a Windows window on one company's subscription and two
 * WSL distros on two others, each needing its own proxy, its own CLI paths and its own login. VS
 * Code hands ONE `settings.json` to every extension host, so the separation has to happen here.</p>
 *
 * <p>The store is a fake `Memento` — the suite cannot import `vscode`, which is the reason this
 * module exists as a module rather than as lines inside the panel provider.</p>
 */

function store(initial: Record<string, unknown> = {}): KeyValueStore & { seen: Record<string, unknown> } {
  const seen = { ...initial };

  return {
    seen,
    get: <T,>(key: string) => seen[key] as T | undefined,
    update: (key: string, value: unknown) => {
      seen[key] = value;

      return Promise.resolve();
    },
  };
}

const WSL_A: Side = {
  remoteName: 'wsl',
  distro: 'Ubuntu-24.04',
  storagePath: '/home/x/.vscode-server/data/User/globalStorage/coai',
};

test('turning it off and on again does not discard what this side had configured', async () => {
  const kept = store();
  await writeOverlay(kept, WSL_A, 'credsKey', 'company-a');

  await seedIfEmpty(kept, WSL_A, () => 'shared');

  assert.equal(readOverlay(kept, WSL_A)['credsKey'], 'company-a', 'the seed overwrote a real setting');
});
