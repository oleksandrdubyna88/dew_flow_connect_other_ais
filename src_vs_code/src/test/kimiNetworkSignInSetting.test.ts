import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { type Side } from '../coaiInstall';
import { type Inspected, userLayerReader } from '../modelKeys';
import { envBlock, settingsFrom } from '../settingsShape';
import { sideConfigReader } from '../sideSettings';

const KEY = 'COAI_KIMI_ALLOW_NETWORK_SIGNIN';

// ---------------------------------------------------------------- who may switch it on (the review of 2026-10-18, A)

/**
 * This override admits a sign-in folder that another machine may refresh. A cloned repository's `.vscode/settings.json` — or a
 * Settings Sync copy from another machine — must never switch the refusal off for the person. Two layers hold that line, and
 * each has its own test: the manifest `scope` (VS Code does not apply a machine-scoped value from a workspace, and Settings Sync
 * does not carry it; a WSL remote window reads its own machine's value), and the reader (the user layer only — the same door the
 * model keys go through, so a value a workspace did write is not read).
 */
const WSL: Side = { remoteName: 'wsl', distro: 'Ubuntu', storagePath: '/home/x/.vscode-server/data/User/globalStorage/coai' };

/** A window's configuration as VS Code answers it: `get` merges a workspace value over the user one, `inspect` names each layer. */
function readerOver(layers: Inspected, perSide: boolean, overlay: Record<string, unknown> = {}) {
  const merged = layers.workspaceFolderValue ?? layers.workspaceValue ?? layers.globalValue ?? layers.defaultValue;
  const inspect = (key: string) => (key === 'kimiAllowNetworkSignIn' ? layers : undefined);
  const store = { get: <T,>() => overlay as T, update: () => Promise.resolve() };

  return sideConfigReader(userLayerReader((key) => (key === 'kimiAllowNetworkSignIn' ? merged : undefined), inspect), perSide, store, WSL);
}

const allowedBy = (reader: (key: string) => unknown) => settingsFrom(reader).kimiAllowNetworkSignIn;

test('a workspace or folder value does not switch it on, whether this side keeps its own settings or not', () => {
  for (const layer of ['workspaceValue', 'workspaceFolderValue'] as const) {
    for (const globalValue of [undefined, false]) {
      const layers: Inspected = { defaultValue: false, globalValue, [layer]: true };

      assert.equal(allowedBy(readerOver(layers, false)), false, `${layer}, user ${String(globalValue)}, one shared layer`);
      assert.equal(allowedBy(readerOver(layers, true)), false, `${layer}, user ${String(globalValue)}, per side with an EMPTY overlay`);
      assert.equal(envBlock(settingsFrom(readerOver(layers, true)))[KEY], undefined, `${layer}: nothing crosses to the server`);
    }
  }
});
