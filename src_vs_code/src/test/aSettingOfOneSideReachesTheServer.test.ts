import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { existsSync, mkdirSync, readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { join, resolve as absolute } from 'node:path';
import { test } from 'node:test';

import { ownedTemp } from './ownedTemp';
import { bundleText, extensionContext, installEditor, recordingEditor, writeProbe, writeShell } from './shellHarness';

/** Both files are written by the real disk, so this waits on the clock, bounded. */
async function until(done: () => boolean, what: string): Promise<void> {
  const end = Date.now() + 20_000;
  while (!done()) {
    assert.ok(Date.now() < end, `never reached: ${what}`);
    await new Promise((resolve) => { setTimeout(resolve, 20); });
  }
}

/**
 * Issue #1280: the folder a person chose for the backup was kept for this side and read by nobody, so no backup was ever made. The whole
 * extension runs here against a fake editor, with the default settings, and the file the server reads is the proof, also after the data moved.
 */
test('the backup folder a person chooses is in the file the server reads, with the default settings, and goes along to another data folder', async () => {
  const dir = ownedTemp('backup-folder');
  const data = join(dir, 'coai-mcp');
  const chosen = join(dir, 'other-drive');
  mkdirSync(data, { recursive: true });
  mkdirSync(chosen);
  await writeShell(dir);
  writeFileSync(join(dir, 'modules', 'legacy.js'), await bundleText('legacy'));
  const before = { COAI_DATA_DIR: process.env['COAI_DATA_DIR'], LOCALAPPDATA: process.env['LOCALAPPDATA'] };
  // COAI_DATA_DIR would win over every choice of a person, so the default folder itself is moved into this test's own.
  process.env['LOCALAPPDATA'] = dir;
  delete process.env['COAI_DATA_DIR'];
  (globalThis as unknown as Record<symbol, unknown>)[Symbol.for('coai.shell')] = undefined;
  const file = join(data, 'settings.json');
  const said = (at = file): string => (existsSync(at) ? readFileSync(at, 'utf8') : '');
  const backsUpInto = (at = file): string | undefined => (said(at) === '' ? undefined : (JSON.parse(said(at)) as Record<string, string>)['COAI_BACKUP_DIR']);
  const press = async (command: string): Promise<void> => {
    const run = editor.commands.get(command);
    assert.ok(run !== undefined, command);
    await run();
  };
  const editor = recordingEditor();
  (editor.vscode['window'] as Record<string, unknown>)['showOpenDialog'] = async () => {
    // The person chooses after the start has written the file, so only the choice itself can bring the folder into it.
    await until(() => said() !== '', 'the first settings file');
    assert.equal(backsUpInto(), undefined);

    return [{ fsPath: chosen }];
  };
  const gone = class extends Error { readonly code = 'FileNotFound'; };
  editor.vscode['FileSystemError'] = gone;
  const disk = (editor.vscode['workspace'] as { fs: Record<string, unknown> }).fs;
  disk['readDirectory'] = async () => [];
  disk['readFile'] = async (at: { fsPath: string }) => {
    if (!existsSync(at.fsPath)) { throw new gone(at.fsPath); }

    return new Uint8Array(readFileSync(at.fsPath));
  };
  const restore = installEditor(editor);
  const entry = createRequire(__filename)(join(dir, 'extension.js')) as { activate: (context: unknown) => unknown; deactivate: () => Thenable<void> | undefined };
  const context = extensionContext(dir, 3);
  const state = context['globalState'] as { update: (key: string, value: unknown) => Promise<void> };
  try {
    entry.activate(context);
    await press('coai.changeBackupDirectory');
    await until(() => backsUpInto() === chosen, 'the chosen folder in the settings file');

    const [moved, refused] = [join(dir, 'moved'), join(dir, 'refused')];
    [moved, refused].forEach((folder) => { mkdirSync(folder); });
    Object.assign(editor.vscode['window'] as Record<string, unknown>, {
      showQuickPick: async () => 'Choose a folder…',
      showOpenDialog: async () => [{ fsPath: moved }],
      showInputBox: async () => '',
      showInformationMessage: async (...said: unknown[]) => said.find((one) => one === 'Use this folder'),
    });
    await press('coai.changeDataDirectory');
    await until(() => backsUpInto(join(moved, 'settings.json')) === chosen, 'the same settings in the new data folder');

    const askedToKeep: string[] = [];
    state.update = async (key) => { askedToKeep.push(key); throw new Error('refused'); };
    (editor.vscode['window'] as Record<string, unknown>)['showOpenDialog'] = async () => [{ fsPath: refused }];
    await press('coai.changeDataDirectory');
    assert.ok(askedToKeep.length > 0, 'the choice came as far as the refusal');
    await entry.deactivate();
    await new Promise((resolve) => { setTimeout(resolve, 300); });
    assert.deepEqual(readdirSync(refused), [], 'nothing is written into a folder that was refused');
  } finally {
    await entry.deactivate();
    restore();
    for (const [name, value] of Object.entries(before)) {
      if (value === undefined) { delete process.env[name]; } else { process.env[name] = value; }
    }
  }
});

test('a chosen data folder is kept whole and announced once; a refused one changes nothing', async () => {
  const dir = ownedTemp('data-folder-announced');
  await writeProbe(dir, 'probe', "export { saveChoice } from '../src/dataCommands'; export { onOverlayWritten } from '../src/sideConfig'; export { coaiDataDir } from '../src/dataDir';");
  const editor = recordingEditor();
  const restore = installEditor(editor);
  try {
    const probe = createRequire(__filename)(join(dir, 'modules', 'probe.js')) as Pick<typeof import('../dataCommands'), 'saveChoice'>
      & Pick<typeof import('../sideConfig'), 'onOverlayWritten'> & Pick<typeof import('../dataDir'), 'coaiDataDir'>;
    const context = extensionContext(dir, 3) as unknown as { globalState: { update: (key: string, value: unknown) => Promise<void> } };
    const keep = context.globalState.update;
    let left = 1;
    context.globalState.update = (key, value) => {
      left -= 1;

      return left < 0 ? Promise.reject(new Error('refused')) : keep(key, value);
    };
    const heard: [string, string][] = [];
    const kept = join(absolute('/mnt/new'), 'wsl');
    probe.onOverlayWritten(() => { throw new Error('a listener that fails'); });
    probe.onOverlayWritten((what) => { heard.push([what, probe.coaiDataDir()]); });

    assert.equal(await probe.saveChoice(context as never, '/mnt/new', 'wsl'), 'saved');
    assert.deepEqual(heard, [['data-folder', kept]], 'one write for both, and who hears of it reads the new folder already');

    assert.equal(await probe.saveChoice(context as never, '/mnt/other', 'pc'), 'refused');
    assert.deepEqual([heard.length, probe.coaiDataDir()], [1, kept]);
  } finally {
    restore();
  }
});
