import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import type * as SideConfig from '../sideConfig';
import { compileScript, mappedBundle } from './mappedScript';

/**
 * A setting saved into one side's own settings raises no event of VS Code, so the activation hears of it here and writes the
 * server's settings file again. Without it the folder chosen for the backup never reached the server.
 */
test('a setting kept per side is announced after it is saved; the two that move the data folder are not', async () => {
  const real = require;
  const vscode = { workspace: { onDidChangeConfiguration: () => ({ dispose: () => undefined }) }, env: { remoteName: undefined }, ConfigurationTarget: { Global: 1 }, Uri: { file: (fsPath: string) => ({ fsPath }) } };
  const loaded = { exports: {} };
  const bundle = mappedBundle(process.cwd(), 'sideConfig', 'src/sideConfig.ts', { format: 'cjs', platform: 'node', external: ['vscode'] });
  compileScript(bundle.text, ['module', 'exports', 'require'], bundle.url)(loaded, loaded.exports, (name: string) => (name === 'vscode' ? vscode : real(name) as unknown));
  const { onOverlayWritten, saveSetting } = loaded.exports as unknown as typeof SideConfig;

  const kept = new Map<string, unknown>();
  const context = { globalStorageUri: { fsPath: '/home/alex/storage' }, globalState: { get: (key: string) => kept.get(key), update: (key: string, value: unknown) => { kept.set(key, value); return Promise.resolve(); } } };
  const config = { get: () => false, update: () => Promise.resolve() };
  const heard: number[] = [];
  const save = (key: string): Promise<void> => saveSetting(context as never, config as never, key, '/mnt/backup');
  const listening = onOverlayWritten(() => { heard.push(kept.size); });

  await save('dataDirectory');
  assert.deepEqual(heard, []);
  await save('backupDirectory');
  assert.deepEqual(heard, [1], 'heard once, and after the value was kept');
  listening.dispose();
  await save('backupDirectory');
  assert.equal(heard.length, 1);
});
