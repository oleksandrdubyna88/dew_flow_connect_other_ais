import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { ALWAYS_PER_SIDE, keptPerSide } from '../settingsShape';
import { KeyValueStore, readOverlay, seedIfEmpty, sideConfigReader, writeOverlay } from '../sideSettings';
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

test('what is saved into a side is what that side reads, whether its settings are separate or not', async () => {
  for (const perSide of [false, true]) {
    for (const key of [...ALWAYS_PER_SIDE, 'credsKey']) {
      const kept = store();
      const user: Record<string, unknown> = {};
      await (keptPerSide(perSide, key) ? writeOverlay(kept, WSL_A, key, '/mnt/backup') : Promise.resolve(void (user[key] = '/mnt/backup')));

      assert.equal(sideConfigReader((section) => user[section], perSide, kept, WSL_A)(key), '/mnt/backup', `${key}, separate settings: ${perSide}`);
    }
  }
});

test('with separate settings off, a side still reads the shared value of a key it once kept for itself', async () => {
  const kept = store();
  await writeOverlay(kept, WSL_A, 'credsKey', 'company-a');

  assert.equal(sideConfigReader(() => 'shared', false, kept, WSL_A)('credsKey'), 'shared');
});

test('a side that only kept its backup folder is still given the rest when its settings become separate', async () => {
  const kept = store();
  await writeOverlay(kept, WSL_A, 'backupDirectory', '/mnt/backup');

  await seedIfEmpty(kept, WSL_A, () => 'shared');

  assert.deepEqual([readOverlay(kept, WSL_A)['credsKey'], readOverlay(kept, WSL_A)['backupDirectory']], ['shared', '/mnt/backup']);
});
