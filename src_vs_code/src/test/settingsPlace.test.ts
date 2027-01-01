import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
import { test } from 'node:test';

import { BACKUP_PLACE } from '../backupProbe';
import { chooseSettingsTab, heldSettingsTab, moveSettingsTo } from '../settingsPlace';
import type { SettingsHost } from '../settingsPanel';
import { installEditor, recordingEditor } from './shellHarness';

const HEALTH = 'consultants/consultant';
const PLAIN = 'setup/keys';

/** Moves from one place to another on a page, and answers what the page was told and how many renders were asked for. */
function moved(from: string, to: unknown, visible = true): { readonly shown: readonly string[]; readonly renders: number } {
  assert.equal(chooseSettingsTab(from), from, `${from} is a place`);
  const shown: string[] = [];
  let renders = 0;
  // A render reads the place that is held: it must already be the new one.
  moveSettingsTo(to, { visible: () => visible, show: (place) => { shown.push(place); }, render: () => { renders += 1; assert.equal(heldSettingsTab(), to); } });

  return { shown, renders };
}

test('choosing Setup > MCP server from another tab asks for the render that shows the Backup block, and leaving it for the one that stops its reads', () => {
  for (const place of [BACKUP_PLACE, HEALTH]) {
    assert.deepEqual(moved(PLAIN, place), { shown: [place], renders: 1 }, `onto ${place}`);
    assert.deepEqual(moved(place, PLAIN), { shown: [PLAIN], renders: 1 }, `off ${place}`);
  }
  assert.equal(moved(HEALTH, BACKUP_PLACE).renders, 1, 'from one to the other');
});

test('a move that changes nothing that is read, or on a hidden page, tells the page and asks for no render', () => {
  assert.deepEqual(moved(PLAIN, 'setup/side'), { shown: ['setup/side'], renders: 0 });
  assert.deepEqual(moved(BACKUP_PLACE, BACKUP_PLACE), { shown: [BACKUP_PLACE], renders: 0 });
  assert.equal(moved(HEALTH, 'models').renders, 0, 'both show the health');
  assert.deepEqual(moved(PLAIN, BACKUP_PLACE, false), { shown: [BACKUP_PLACE], renders: 0 }, 'hidden: showing it again renders');
});

test('a command that names Setup > MCP server on a page that is open and visible asks for that render too', () => {
  const editor = recordingEditor();
  const nothing = { dispose: () => undefined };
  const page = { reveal: () => undefined, onDidDispose: () => nothing, webview: { html: '', postMessage: () => Promise.resolve(true) } };
  Object.assign(editor.vscode, { Disposable: { from: () => nothing } });
  Object.assign(editor.vscode['window'] as object, { createWebviewPanel: () => page });
  const restoreEditor = installEditor(editor);
  try {
    const { openSettings } = createRequire(__filename)('../settingsPanel') as { readonly openSettings: (host: SettingsHost, requested?: unknown) => void };
    const renderedOn: string[] = [];
    const host = {
      attachSettings: () => undefined,
      settingsResourceRoot: () => ({}),
      showPlace: (requested: unknown) => { moveSettingsTo(requested, { visible: () => true, show: () => undefined, render: () => { renderedOn.push(heldSettingsTab()); } }); },
    } as unknown as SettingsHost;
    openSettings(host, PLAIN);
    openSettings(host, BACKUP_PLACE);

    assert.deepEqual(renderedOn, [BACKUP_PLACE]);
  } finally {
    restoreEditor();
  }
});
