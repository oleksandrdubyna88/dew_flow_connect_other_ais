import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { readFileSync, readdirSync } from 'node:fs';
import { createRequire } from 'node:module';
import { join } from 'node:path';
import { test } from 'node:test';
import type { Notice } from '../notice';
import { ownedTemp } from './ownedTemp';
import { installEditor, recordingEditor } from './shellHarness';

/**
 * What the toast says (epoch 4 E2, security verify E2S-17): the title, then the words of another program (`shown`), on the screen only.
 *
 * <p>`notify.ts` imports `vscode`, so it is loaded here through the recording editor of the shell harness, with a window that records the text each of the three message calls was given.
 * The ledger is a folder of this test's own (`COAI_DATA_DIR`). What this does NOT prove: how the real editor draws the text; only that the real `notify` hands the right text to the right call.</p>
 */

const require_ = createRequire(__filename);

interface Shown { readonly call: string; readonly text: string }

/** `notify` from a fresh load of `notify.js` against an editor whose message calls record what they were given. */
function notifier(): { readonly notify: (notice: Notice) => Promise<void>; readonly shown: Shown[]; readonly ledger: () => string; readonly restore: () => void } {
  const data = ownedTemp('coai-notice-toast');
  const previous = process.env['COAI_DATA_DIR'];
  process.env['COAI_DATA_DIR'] = data;
  const editor = recordingEditor();
  const shown: Shown[] = [];
  const window = editor.vscode['window'] as Record<string, unknown>;
  for (const call of ['showErrorMessage', 'showWarningMessage', 'showInformationMessage']) {
    window[call] = (text: string): Thenable<undefined> => { shown.push({ call, text }); return Promise.resolve(undefined); };
  }
  const restoreEditor = installEditor(editor);
  const path = require_.resolve('../notify');
  delete require_.cache[path];
  const loaded = require_(path) as { readonly notify: (notice: Notice) => Promise<void> };
  const restore = (): void => {
    delete require_.cache[path];
    restoreEditor();
    if (previous === undefined) { delete process.env['COAI_DATA_DIR']; } else { process.env['COAI_DATA_DIR'] = previous; }
  };
  const ledger = (): string => Object.values(readAll(data)).join('\n');

  return { notify: loaded.notify, shown, ledger, restore };
}

/** Every file of the ledger folder (flat or one level down) as text; a folder that was never written is empty. */
function readAll(root: string): Record<string, string> {
  const out: Record<string, string> = {};
  const walk = (dir: string, depth: number): void => {
    for (const entry of readdirSync(dir, { withFileTypes: true })) {
      const full = join(dir, entry.name);
      if (entry.isDirectory()) { if (depth < 3) { walk(full, depth + 1); } } else { out[full] = readFileSync(full, 'utf8'); }
    }
  };
  walk(root, 0);

  return out;
}

const NOTICE: Notice = { as: 'error', class: 'failure', source: 'sessionsModule', code: 'sessions-toast-test', title: 'Saved sessions, not done:' };

test('E2S-17: a toast with `shown` says the title and then the words, on the call of its surface; a title-only toast says the title; the ledger has the title and not the words', async (t) => {
  const { notify, shown, ledger, restore } = notifier();
  t.after(restore);

  await notify({ ...NOTICE, shown: 'creds said: the vault is locked' });
  await notify({ ...NOTICE, as: 'warning', code: 'sessions-toast-test-2' });
  await notify({ ...NOTICE, as: 'information', code: 'sessions-toast-test-3', title: 'Opened.', shown: 'in a terminal' });

  assert.deepEqual(shown, [
    { call: 'showErrorMessage', text: 'Saved sessions, not done: creds said: the vault is locked' },
    { call: 'showWarningMessage', text: 'Saved sessions, not done:' },
    { call: 'showInformationMessage', text: 'Opened. in a terminal' },
  ]);
  assert.ok(ledger().includes('Saved sessions, not done:'), 'the title is in the ledger: the test reads what it claims to read');
  assert.ok(!ledger().includes('the vault is locked'), 'the words of another program are on the screen only');
  assert.ok(ledger().includes('Opened.') && !ledger().includes('in a terminal'), 'the same for an information notice');
});
