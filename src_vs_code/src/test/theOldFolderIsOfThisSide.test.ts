import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { existsSync, mkdirSync, rmSync, symlinkSync } from 'node:fs';
import { createRequire } from 'node:module';
import { join } from 'node:path';
import { test } from 'node:test';

import type { MoveRecord, StorageFingerprint } from '../dataMove';
import { SHELL_KEY } from '../hostRuntime';
import { readMove, useRefusal, writeMove } from '../moveRecord';
import { createRuntime } from '../runtimeState';
import { movedFromHtml } from '../setupTab';
import { ownedTemp } from './ownedTemp';
import { extensionContext, installEditor, recordingEditor, writeProbe } from './shellHarness';

/** Issue #1293: a window offered to delete the old data folder of another machine, and nothing compared that folder with the one in use. */
const HELD: StorageFingerprint = { rounds: 3, sessions: 2, usageLines: 1, read: true };
const moved = (from: string, to: string): MoveRecord => ({ from, to, verified: true, held: HELD });
const within = (outer: string, inner: string): boolean => inner === outer || inner.startsWith(`${outer}/`);
const linkable = process.platform !== 'win32';

interface Memory { get: (key: string) => undefined; update: (key: string, value: unknown) => Promise<void> }
const memory = (): Memory => (extensionContext('.', 3) as unknown as { globalState: Memory }).globalState;

test('a move is known to its own side only, the value without a side to none, and a wrong shape is no move', async () => {
  const store = memory();
  await store.update('coai.lastDataMove', moved('/root/old', '/new'));
  assert.equal(readMove(store, 'windows'), undefined);

  await writeMove(store, 'wsl', moved('/a', '/b'));
  await writeMove(store, 'ssh', moved('/a', '/c'));
  assert.deepEqual([readMove(store, 'windows'), readMove(store, 'wsl')?.to, readMove(store, 'ssh')?.to], [undefined, '/b', '/c']);

  await writeMove(store, 'wsl', undefined);
  assert.deepEqual([readMove(store, 'wsl'), readMove(store, 'ssh')?.to], [undefined, '/c'], 'clearing one side leaves the other, and brings nothing back');

  await store.update('coai.lastDataMove@wsl', { from: ' ', to: '/b', verified: true });
  assert.equal(readMove(store, 'wsl'), undefined);
  await store.update('coai.lastDataMove@wsl', { from: '/a', to: '/b', verified: true, held: { rounds: 'many' } });
  assert.deepEqual(readMove(store, 'wsl'), { from: '/a', to: '/b', verified: true });
});

test('a folder in use is not deleted, however the way to it is spelled, and a folder that cannot be looked at is taken for one', { skip: !linkable }, async () => {
  const root = ownedTemp('folder-in-use');
  const at = (...parts: string[]): string => join(root, ...parts);
  ['old/part', 'old2', 'live', 'elsewhere'].forEach((one) => { mkdirSync(at(one), { recursive: true }); });
  symlinkSync(at('old', 'part'), at('elsewhere', 'into'));
  symlinkSync(at('live'), at('old', 'current'));
  symlinkSync(at('old'), at('alias'));
  const why = (folder: string): Promise<string> => useRefusal(at('old'), [{ folder, cure: 'The cure.' }], within);

  for (const used of [at('old'), at('old', 'part'), at('elsewhere', 'into'), at('alias', 'current')]) {
    assert.match(await why(used), /is still in use\. The cure\./u, used);
  }
  assert.equal(await why(at('old2')), '', 'a longer name is another folder');
  assert.equal(await why(at('live', 'never-made')), '', 'a folder that was never made holds nothing');

  const unread = (code: string) => (path: string): Promise<string> => (path === at('old') ? Promise.resolve(path) : Promise.reject(Object.assign(new Error(code), { code })));
  assert.match(await useRefusal(at('old'), [{ folder: '/drive/x', cure: '' }], within, unread('EACCES')), /cannot be told/u);
  assert.match(await useRefusal(at('old'), [{ folder: '/drive/x', cure: '' }], within, unread('ENOENT')), /cannot be told/u, 'nothing of the way is there: the drive is away');
});

interface Probe extends Pick<typeof import('../deleteOldFolder'), 'deleteTheOldDataFolder' | 'moveShown'>, Pick<typeof import('../sideConfig'), 'overlaySide' | 'saveDataFolder'>, Pick<typeof import('../coaiInstall'), 'overlayKey'>, Pick<typeof import('../installer'), 'thisSide'> {}

interface World {
  readonly probe: Probe;
  readonly context: never;
  readonly store: Memory;
  readonly old: string;
  readonly now: string;
  readonly record: () => MoveRecord | undefined;
  /** What happens while the question is open; the person then says yes. */
  whileAsked: () => Promise<void>;
  whileDeleted: () => Promise<void>;
  asked: number;
  readonly said: string[];
  readonly press: (startedWith?: string) => Promise<void>;
}

/** The command itself, with the real settings of a side, a real disk and a fake editor. */
async function inWorld(body: (world: World) => Promise<void>): Promise<void> {
  const dir = ownedTemp('delete-old');
  await writeProbe(dir, 'probe', "export { deleteTheOldDataFolder, moveShown } from '../src/deleteOldFolder'; export { overlaySide, saveDataFolder } from '../src/sideConfig'; export { overlayKey } from '../src/coaiInstall'; export { thisSide } from '../src/installer';");
  const editor = recordingEditor();
  const restore = installEditor(editor);
  const runtime = createRuntime();
  const host = globalThis as unknown as Record<symbol, unknown>;
  host[SHELL_KEY] = { runtime: () => runtime, module: () => Promise.reject(new Error('no module here')) };
  const environment = process.env['COAI_DATA_DIR'];
  delete process.env['COAI_DATA_DIR'];
  try {
    const probe = createRequire(__filename)(join(dir, 'modules', 'probe.js')) as Probe;
    const context = extensionContext(dir, 3) as unknown as { globalState: Memory };
    const [old, now] = [join(dir, 'old'), join(dir, 'now')];
    [old, now].forEach((folder) => { mkdirSync(folder); });
    await probe.saveDataFolder(context as never, now, '');
    const world: World = {
      probe, context: context as never, store: context.globalState, old, now, asked: 0, said: [],
      record: () => readMove(context.globalState, probe.overlaySide(context as never)),
      whileAsked: async () => undefined,
      whileDeleted: async () => undefined,
      press: (startedWith = now) => probe.deleteTheOldDataFolder(context as never, async () => HELD, startedWith),
    };
    const ask = async (title: string, ...rest: unknown[]): Promise<unknown> => {
      if (!rest.includes('Delete it')) { world.said.push(title); return undefined; }
      world.asked += 1;
      await world.whileAsked();

      return 'Delete it';
    };
    Object.assign(editor.vscode['window'] as object, { showWarningMessage: ask, showInformationMessage: ask, showErrorMessage: ask });
    (editor.vscode['workspace'] as { fs: Record<string, unknown> }).fs['delete'] = async (at: { fsPath: string }) => {
      await world.whileDeleted();
      rmSync(at.fsPath, { recursive: true });
    };
    await writeMove(world.store, probe.overlaySide(context as never), moved(old, now));
    await body(world);
  } finally {
    restore(); // The runtime stays: a notice that nobody waits for may still be on its way to its ledger.
    if (environment !== undefined) { process.env['COAI_DATA_DIR'] = environment; }
  }
}

test('the old folder of this side is deleted after the question, and its record with it', () => inWorld(async (world) => {
  await world.press();
  assert.deepEqual([world.asked, existsSync(world.old), existsSync(world.now), world.record()], [1, false, true, undefined]);
}));

test('what another window did while the question was open keeps the folder', async () => {
  await inWorld(async (world) => {
    // Another window writes the stored choice; this one still holds the new folder.
    world.whileAsked = () => world.store.update(world.probe.overlayKey(world.probe.thisSide((world.context as { globalStorageUri: never }).globalStorageUri)), { dataDirectory: world.old, dataSide: '' });
    await world.press();
    assert.deepEqual([world.asked, existsSync(world.old)], [1, true], 'the side went back to the old folder');
  });
  await inWorld(async (world) => {
    const newer = moved(world.old, join(world.now, 'again'));
    world.whileAsked = () => Promise.resolve(writeMove(world.store, world.probe.overlaySide(world.context), newer));
    await world.press();
    assert.deepEqual([existsSync(world.old), world.record()], [true, newer], 'the side moved again');
  });
  await inWorld(async (world) => {
    const newer = moved(world.now, join(world.now, '..', 'third'));
    world.whileDeleted = () => Promise.resolve(writeMove(world.store, world.probe.overlaySide(world.context), newer));
    await world.press();
    assert.deepEqual([existsSync(world.old), world.record()], [false, newer], 'a move that ends during the delete keeps its own record');
  });
});

test('without a move of this side, or before the window was reloaded, nobody is asked and nothing is deleted', async () => {
  await inWorld(async (world) => {
    const record = world.record();
    await writeMove(world.store, world.probe.overlaySide(world.context), undefined);
    await world.store.update('coai.lastDataMove', record);
    await world.press();
    assert.deepEqual([world.asked, existsSync(world.old), world.probe.moveShown(world.context)], [0, true, undefined]);
  });
  await inWorld(async (world) => {
    await world.press(world.old);
    assert.deepEqual([world.asked, existsSync(world.old)], [0, true]);
  });
});

test('Setup shows the move of this side, and not when the old folder is the one in use again or the one in use cannot be told', () => inWorld(async (world) => {
  const page = (): string => movedFromHtml(world.probe.moveShown(world.context));
  assert.match(page(), /Delete the old folder…/u);

  for (const back of [world.old, join(world.old, 'inner')]) {
    await world.probe.saveDataFolder(world.context, back, '');
    assert.equal(page(), '', back);
  }
  await world.probe.saveDataFolder(world.context, world.now, 'not/a/name');
  assert.equal(page(), '');

  await world.probe.saveDataFolder(world.context, world.now, '');
  rmSync(world.old, { recursive: true });
  await world.press();
  assert.deepEqual([world.asked, page()], [0, ''], 'removed by hand: the notice goes with the press');
}));
