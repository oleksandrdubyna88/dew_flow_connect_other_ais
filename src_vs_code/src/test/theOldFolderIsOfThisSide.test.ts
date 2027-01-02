import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { cpSync, existsSync, mkdirSync, readdirSync, rmSync, statSync, symlinkSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { join } from 'node:path';
import { test } from 'node:test';

import { isGone, type MoveRecord, type StorageFingerprint, useRefusal } from '../dataMove';
import { SHELL_KEY } from '../hostRuntime';
import { readMove, writeMove } from '../moveRecord';
import { createRuntime } from '../runtimeState';
import { movedFromHtml } from '../setupTab';
import { ownedTemp } from './ownedTemp';
import { extensionContext, installEditor, recordingEditor, writeProbe } from './shellHarness';

/** Issue #1293: a window offered to delete the old data folder of another machine, and nothing compared that folder with the one in use. */
const HELD: StorageFingerprint = { rounds: 3, sessions: 2, usageLines: 1, read: true };
const moved = (from: string, to: string): MoveRecord => ({ from, to, verified: true, held: HELD });
const windows = process.platform === 'win32';
/** A link to a folder: a junction on Windows, which needs no special right. */
const link = (to: string, at: string): void => { symlinkSync(to, at, 'junction'); };

interface Memory { get: <T>(key: string) => T | undefined; update: (key: string, value: unknown) => Promise<void> }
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

test('a folder in use is not deleted, however the way to it goes, and a folder that cannot be looked at is taken for one', async () => {
  const root = ownedTemp('folder-in-use');
  const at = (...parts: string[]): string => join(root, ...parts);
  ['old/part', 'old2', 'live', 'elsewhere'].forEach((one) => { mkdirSync(at(one), { recursive: true }); });
  link(at('old', 'part'), at('elsewhere', 'into'));
  link(at('live'), at('old', 'current'));
  link(at('old'), at('alias'));
  link(at('old', 'current'), at('chain')); // Ends in `live`, and stands outside: only the link in the middle is in the old folder.
  link(at('circle'), at('circle'));
  ['elsewhere/child', 'elsewhere/live', 'old/live'].forEach((one) => { mkdirSync(at(one)); });
  link(at('elsewhere', 'child'), at('old', 'link'));
  if (!windows) { symlinkSync('old/link/../live', at('entry')); } // Ends in `elsewhere/live`, by way of a link in the old folder.
  const why = (folder: string): Promise<string> => useRefusal(at('old'), [{ folder, cure: 'The cure.' }]);

  for (const used of [at('old'), at('old', 'part'), at('elsewhere', 'into'), at('alias', 'current'), at('chain'), at(...(windows ? ['OLD', 'Part'] : ['entry']))]) {
    assert.match(await why(used), /is still in use\. The cure\./u, used);
  }
  assert.equal(await why(at('old2')), '', 'a longer name is another folder');
  for (const unknown of [at('live', 'away'), at('circle')]) {
    assert.match(await why(unknown), /cannot be told/u, unknown);
  }
});

test('an old folder counts as removed only when the folder above it can be read', async () => {
  const root = ownedTemp('folder-gone');
  link(join(root, 'away'), join(root, 'link'));
  assert.deepEqual(await Promise.all(['removed', 'link', join('drive', 'old')].map((one) => isGone(join(root, one)))), [true, false, false]);
});

interface Probe extends Pick<typeof import('../dataCommands'), 'moveDataDirectory'>, Pick<typeof import('../deleteOldFolder'), 'deleteTheOldDataFolder' | 'moveShown'>, Pick<typeof import('../sideConfig'), 'overlaySide' | 'saveDataFolder'>, Pick<typeof import('../coaiInstall'), 'overlayKey'>, Pick<typeof import('../installer'), 'thisSide'> {}

interface World {
  readonly probe: Probe;
  readonly context: never;
  readonly store: Memory;
  readonly old: string;
  readonly now: string;
  readonly record: () => MoveRecord | undefined;
  /** Another window of this side goes back to the old folder: it writes the stored choice, and this one still holds the new folder. */
  readonly choosesInAnotherWindow: () => Promise<void>;
  /** What happens while the question is open. */
  whileAsked: () => Promise<void>;
  whileDeleted: () => Promise<void>;
  whileCounted: () => Promise<void>;
  /** Whether the person says yes. */
  agrees: boolean;
  /** What the old folder holds, and how often it was counted. */
  holds: StorageFingerprint;
  counted: string[];
  asked: number;
  readonly said: string[];
  readonly press: (startedWith?: string) => Promise<void>;
  /** The move itself, as the person does it, into this folder. */
  readonly moveTo: (folder: string) => Promise<void>;
}

interface At { readonly fsPath: string }

/** VS Code's file calls on the real disk. */
const diskOf = (world: World): Record<string, (...at: At[]) => Promise<unknown>> => ({
  stat: async (at) => statSync(at!.fsPath),
  readDirectory: async (at) => readdirSync(at!.fsPath, { withFileTypes: true }).map((one) => [one.name, one.isDirectory() ? 2 : 1]),
  createDirectory: async (at) => mkdirSync(at!.fsPath, { recursive: true }),
  copy: async (from, to) => { cpSync(from!.fsPath, to!.fsPath, { recursive: true }); },
  delete: async (at) => {
    await world.whileDeleted();
    rmSync(at!.fsPath, { recursive: true });
  },
});

/** The commands themselves, with the real settings of a side, a real disk and a fake editor. */
async function inWorld(body: (world: World) => Promise<void>): Promise<void> {
  const dir = ownedTemp('delete-old');
  await writeProbe(dir, 'probe', "export { moveDataDirectory } from '../src/dataCommands'; export { deleteTheOldDataFolder, moveShown } from '../src/deleteOldFolder'; export { overlaySide, saveDataFolder } from '../src/sideConfig'; export { overlayKey } from '../src/coaiInstall'; export { thisSide } from '../src/installer';");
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
    const count = async (folder: string): Promise<StorageFingerprint> => {
      world.counted.push(folder);
      await world.whileCounted();

      return world.holds;
    };
    const world: World = {
      probe, context: context as never, store: context.globalState, old, now, asked: 0, said: [],
      record: () => readMove(context.globalState, probe.overlaySide(context as never)),
      choosesInAnotherWindow: () => context.globalState.update(probe.overlayKey(probe.thisSide((context as unknown as { globalStorageUri: never }).globalStorageUri)), { dataDirectory: old, dataSide: '' }),
      whileAsked: async () => undefined,
      whileDeleted: async () => undefined,
      whileCounted: async () => undefined,
      agrees: true, holds: HELD, counted: [],
      press: (startedWith = now) => probe.deleteTheOldDataFolder(context as never, count, startedWith),
      moveTo: (folder) => {
        (editor.vscode['window'] as Record<string, unknown>)['showOpenDialog'] = async () => [{ fsPath: folder }];

        return probe.moveDataDirectory(context as never, count);
      },
    };
    const ask = async (title: string, ...rest: unknown[]): Promise<unknown> => {
      if (rest.includes('Copy it')) { return 'Copy it'; }
      if (!rest.includes('Delete it')) { world.said.push(title); return undefined; }
      world.asked += 1;
      await world.whileAsked();

      return world.agrees ? 'Delete it' : undefined;
    };
    Object.assign(editor.vscode['window'] as object, { showWarningMessage: ask, showInformationMessage: ask, showErrorMessage: ask, withProgress: (_: unknown, run: (progress: unknown) => unknown) => run({ report: () => undefined }) });
    Object.assign(editor.vscode, { FileType: { File: 1, Directory: 2 }, ProgressLocation: { Notification: 15 } });
    Object.assign((editor.vscode['workspace'] as { fs: object }).fs, diskOf(world));
    await writeMove(world.store, probe.overlaySide(context as never), moved(old, now));
    await body(world);
  } finally {
    restore(); // The runtime stays: a notice that nobody waits for may still be on its way to its ledger.
    delete process.env['COAI_DATA_DIR'];
    if (environment !== undefined) { process.env['COAI_DATA_DIR'] = environment; }
  }
}

test('a move is remembered for its side, and its old folder is deleted after the question, and the record with it', () => inWorld(async (world) => {
  const third = join(world.now, '..', 'third');
  writeFileSync(join(world.now, 'usage.jsonl'), 'one');
  await world.store.update('coai.lastDataMove', 'of an older version');
  await world.moveTo(third);
  assert.deepEqual([world.record(), existsSync(join(third, 'usage.jsonl'))], [moved(world.now, third), true]);

  world.counted = [];
  world.whileAsked = async () => { assert.deepEqual(world.counted, [], 'the counts are read after the question'); };
  await world.press(third);
  assert.deepEqual([world.asked, existsSync(world.now), existsSync(third), world.record(), world.counted], [1, false, true, undefined, [world.now]]);
  assert.equal(world.store.get('coai.lastDataMove'), 'of an older version');
}));

test('a no, a round that came after the copy and a delete that fails keep the folder and the record', () => inWorld(async (world) => {
  const record = world.record();
  const stays = async (asked: number, why: string): Promise<void> => {
    await world.press();
    assert.deepEqual([world.asked, existsSync(world.old), world.record()], [asked, true, record], why);
  };
  world.agrees = false;
  await stays(1, 'the person said no');
  world.agrees = true;
  world.whileAsked = async () => { world.holds = { ...HELD, rounds: HELD.rounds + 1 }; };
  await stays(2, 'a round came while the question was open');
  world.whileAsked = async () => { world.holds = HELD; };
  world.whileDeleted = () => Promise.reject(new Error('a file is open'));
  await stays(3, 'the folder could not be deleted');
}));

test('what another window did while the question was open keeps the folder', async () => {
  await inWorld(async (world) => {
    process.env['COAI_DATA_DIR'] = world.now; // What this window alone is told does not hide what is stored for the side.
    world.whileAsked = world.choosesInAnotherWindow;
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
    world.whileCounted = () => world.probe.saveDataFolder(world.context, world.old + '-other', '').then(() => undefined);
    mkdirSync(world.old + '-other');
    await world.press(world.old + '-other');
    assert.deepEqual([world.asked, existsSync(world.old)], [1, true], 'a folder was chosen while the disk was read');

    world.whileCounted = async () => undefined;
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
    assert.deepEqual([world.asked, existsSync(world.old)], [0, true], 'the window still reads the old folder');

    mkdirSync(join(world.old, 'wsl'));
    writeFileSync(join(world.old, 'wsl', 'coai.db'), '');
    await world.press();
    assert.deepEqual([world.asked, existsSync(world.old)], [0, true], 'another side keeps its data in it');
    rmSync(join(world.old, 'wsl'), { recursive: true });

    const { held: _held, ...uncounted } = moved(world.old, world.now);
    await writeMove(world.store, world.probe.overlaySide(world.context), uncounted);
    await world.press();
    assert.deepEqual([world.asked, existsSync(world.old)], [0, true], 'nothing to compare with');
  });
});

test('Setup shows the move of this side, and not when the old folder is the one in use again or the one in use cannot be told', () => inWorld(async (world) => {
  const page = (): string => movedFromHtml(world.probe.moveShown(world.context));
  assert.match(page(), /Delete the old folder…/u);

  process.env['COAI_DATA_DIR'] = world.old;
  assert.equal(page(), '', 'the environment of this window names it');
  await world.press();
  assert.deepEqual([world.asked, existsSync(world.old)], [0, true]);
  delete process.env['COAI_DATA_DIR'];

  for (const back of [world.old, join(world.old, 'inner')]) {
    await world.probe.saveDataFolder(world.context, back, '');
    assert.equal(page(), '', back);
  }
  await world.probe.saveDataFolder(world.context, world.now, '');
  await world.choosesInAnotherWindow();
  assert.equal(page(), '', 'another window of this side went back to it');
  await world.probe.saveDataFolder(world.context, world.now, 'not/a/name');
  assert.equal(page(), '');
  await world.press();
  assert.deepEqual([world.asked, existsSync(world.old)], [0, true], 'no folder can be told from that name');

  await world.probe.saveDataFolder(world.context, world.now, '');
  rmSync(world.old, { recursive: true });
  await world.press();
  assert.deepEqual([world.asked, page()], [0, ''], 'removed by hand: the notice goes with the press');
}));
