import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { mkdirSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { join } from 'node:path';
import { test } from 'node:test';
import { keepPlace, localUriOf, MOST_PLACES, PLACE_PREFIX, placeOf, recentPlaces, whereIs, type PlaceWindow } from '../recentWorkspaces';
import { justStarted, mayReplace, openAtStart, startRowWords, type WindowUse } from '../startWorkspace';
import { ownedTemp } from './ownedTemp';
import { bundleText, extensionContext, installEditor, LOADED, recordingEditor, writeShell } from './shellHarness';

/**
 * The workspace that comes back when VS Code starts (issue #1260). The first half runs the SHIPPED entry and modules, one window after another over one `globalState`, as the editor does; the second half is the tables
 * of the rules.
 */

/** The keys as `shell/ids.ts` has them. */
const CHOICE = 'coai.startWorkspace';
const USED = 'coai.startUsed';

const GARDEN = 'file:///d%3A/plants/garden.code-workspace';

/** The name that VS Code gives the log folder of a start at `at`: its local time. */
function startName(at: number): string {
  const date = new Date(at);
  const two = (value: number): string => String(value).padStart(2, '0');

  return `${date.getFullYear()}${two(date.getMonth() + 1)}${two(date.getDate())}T${two(date.getHours())}${two(date.getMinutes())}${two(date.getSeconds())}`;
}

/** The clock of the windows; a window reads it while it is open. */
const T0 = new Date(2027, 0, 4, 9, 30, 0).getTime();
let clock = T0;
const START = startName(T0);
const NEXT_START = startName(T0 + 60_000);

/** One start of the PC after another: the clock goes on to the next start. */
const nextStart = (): WindowOptions => { clock = T0 + 62_000; return { start: NEXT_START }; };

interface Uri { readonly scheme: string; readonly authority: string; readonly path: string }
const fileUri = (path: string): Uri => ({ scheme: 'file', authority: '', path });

interface WindowOptions {
  /** The log folder: the start and the number of the window; or any other path. */
  readonly start?: string;
  readonly number?: number;
  readonly logPath?: string;
  readonly remoteName?: string;
  readonly file?: Uri;
  readonly folders?: readonly Uri[];
  readonly sessions?: boolean;
  /** Looks at a path; rejects when it is not there. */
  readonly stat?: () => Promise<unknown>;
  readonly openFolder?: () => Promise<void>;
  /** The button of a notice that the person presses. */
  readonly press?: string;
}

/** Runs `work` as the extension of a distro does, and gives the variable back what it was. */
async function inDistro<T>(distro: string, work: () => Promise<T>): Promise<T> {
  const before = process.env['WSL_DISTRO_NAME'];
  process.env['WSL_DISTRO_NAME'] = distro;
  try {
    return await work();
  } finally {
    if (before === undefined) { delete process.env['WSL_DISTRO_NAME']; } else { process.env['WSL_DISTRO_NAME'] = before; }
  }
}

interface Row { readonly label: string; readonly description?: string; readonly tooltip?: string }

/** Waits for the first entry of `list`. */
async function comes(list: readonly string[]): Promise<readonly string[]> {
  for (let look = 0; look < 1_000 && list.length === 0; look += 1) { await new Promise((resolve) => { setTimeout(resolve, 10); }); }

  return list;
}

/** The windows of one profile: they share `globalState` and the folder of the extension, and each has its own editor. */
async function profile(name: string) {
  clock = T0 + 2_000;
  const dir = ownedTemp(name);
  await writeShell(dir);
  mkdirSync(join(dir, 'modules'), { recursive: true });
  for (const id of ['start', 'sessions']) {
    writeFileSync(join(dir, 'modules', `${id}.js`), `globalThis[Symbol.for('coai.test.loaded')].push('${id}');\n${await bundleText(id)}`);
  }
  mkdirSync(join(dir, 'data'));
  const shared = extensionContext(dir, 3)['globalState'] as { get: (key: string) => unknown; update: (key: string, value: unknown) => Promise<void>; keys: () => string[] };

  async function open(options: WindowOptions = {}) {
    process.env['COAI_DATA_DIR'] = join(dir, 'data');
    const holder = globalThis as unknown as Record<symbol, unknown>;
    holder[LOADED] = [];
    holder[Symbol.for('coai.shell')] = undefined;
    const editor = recordingEditor();
    const opened: unknown[][] = [];
    const said: string[] = [];
    const window = editor.vscode['window'] as Record<string, unknown>;
    const workspace = editor.vscode['workspace'] as Record<string, unknown>;
    const commands = editor.vscode['commands'] as Record<string, unknown>;
    (editor.vscode['env'] as Record<string, unknown>)['remoteName'] = options.remoteName;
    editor.vscode['FileSystemError'] = class extends Error { public constructor(public readonly code: string) { super(code); } };
    (editor.vscode['Uri'] as Record<string, unknown>)['parse'] = (text: string) => ({ toString: () => text });
    workspace['workspaceFile'] = options.file;
    workspace['workspaceFolders'] = options.folders?.map((uri) => ({ uri }));
    workspace['textDocuments'] = [];
    (workspace['fs'] as Record<string, unknown>)['stat'] = options.stat ?? ((uri: unknown) => (String(uri).startsWith('file:') ? Promise.resolve({}) : Promise.reject(new Error('a local window has no file system for it'))));
    const shown: string[] = [];
    const pressed: (() => void)[] = [];
    const stop = { isCancellationRequested: false, onCancellationRequested: (listener: () => void) => { pressed.push(listener); return { dispose: () => undefined }; } };
    window['withProgress'] = (shows: { readonly title: string; readonly location: number }, work: (progress: unknown, stop: unknown) => Promise<unknown>) => {
      if (shows.location === 15) { shown.push(shows.title); }
      return work({}, stop);
    };
    // A notice that nobody presses never answers, so nothing of it runs on after the window ended.
    window['showWarningMessage'] = (text: string, ...rest: readonly unknown[]) => { said.push(text); return rest.includes(options.press) ? Promise.resolve(options.press) : new Promise(() => undefined); };
    const ran: string[] = [];
    commands['executeCommand'] = async (id: string, uri: unknown, how: unknown) => {
      ran.push(id);
      if (id === 'vscode.openFolder') {
        opened.push([String(uri), how]);
        await options.openFolder?.();
      }
    };
    const context = { ...extensionContext(dir, 3), globalState: shared, logUri: fileUri(options.logPath ?? `/c:/Users/ann/Code/logs/${options.start ?? START}/window${options.number ?? 1}/exthost/remsoftdev.connect-other-ais`) };
    if (options.sessions === true) {
      await (context as unknown as { workspaceState: typeof shared }).workspaceState.update('coai.sessions.localOpen', true);
    }
    const restoreEditor = installEditor(editor);
    const realNow = Date.now;
    Date.now = () => clock;
    const require = createRequire(__filename);
    Object.keys(require.cache).filter((file) => file.startsWith(dir)).forEach((file) => { delete require.cache[file]; });
    const entry = require(join(dir, 'extension.js')) as { readonly activate: (context: unknown) => unknown; readonly deactivate: () => Thenable<void> | undefined };
    const realSetTimeout = globalThis.setTimeout;
    const timers: { readonly run: () => void; readonly ms: number }[] = [];
    /** Runs `work` with the timers of the extension kept for the test: the two of the entry, and the wait for a drive. */
    const keepingTimers = async (work: () => unknown): Promise<void> => {
      globalThis.setTimeout = ((run: () => void, ms: number) => (ms === 0 || ms >= 1_000 ? timers.push({ run, ms }) : realSetTimeout(run, ms))) as unknown as typeof setTimeout;
      try { await work(); } finally { globalThis.setTimeout = realSetTimeout; }
    };
    await keepingTimers(() => entry.activate(context));
    const settle = async (): Promise<void> => { for (let turn = 0; turn < 40; turn += 1) { await new Promise((resolve) => { setImmediate(resolve); }); } };
    const fire = (ms: number): Promise<void> => keepingTimers(async () => { timers.filter((timer) => timer.ms === ms).forEach((timer) => { timer.run(); }); await settle(); });

    return {
      editor, opened, said, shown, settle,
      /** The person presses Cancel on the notice. */
      cancel: () => { stop.isCancellationRequested = true; pressed.forEach((listener) => { listener(); }); },
      /** Waits for the notice, which goes through the ledger on the disk. */
      heard: () => comes(said),
      /** Waits for the first command that the window ran. */
      commandRan: () => comes(ran),
      window, workspace, loaded: () => holder[LOADED] as string[],
      /** The window is there, and its marks are written. */
      begins: () => fire(0),
      /** A second later. */
      step: () => fire(1_000),
      /** Half a minute later. */
      waited: () => fire(30_000),
      end: async (): Promise<void> => { try { await entry.deactivate(); } finally { Date.now = realNow; restoreEditor(); delete process.env['COAI_DATA_DIR']; } },
    };
  }

  /** A whole start of a window, and its end. */
  async function runs(options: WindowOptions = {}) {
    const one = await open(options);
    try {
      await one.begins();
      await one.step();
    } finally {
      await one.end();
    }

    return one;
  }

  return { shared, open, runs };
}

test('with nothing chosen an empty window loads no module and opens nothing, and its start counts as used: a choice made in it opens nothing at Close Folder, only at the next start', async () => {
  const { shared, runs } = await profile('start-nothing');
  const first = await runs();
  assert.deepEqual([first.loaded(), first.opened, shared.get(USED)], [[], [], START]);

  await shared.update(CHOICE, { uri: GARDEN });
  assert.deepEqual((await runs()).opened, [], 'the same window again, made empty by Close Folder');
  assert.deepEqual((await runs(nextStart())).opened, [[GARDEN, { forceReuseWindow: true }]]);
});

test('the chosen workspace opens once for a start, in its first window only', async () => {
  const { shared, runs } = await profile('start-once');
  await shared.update(CHOICE, { uri: GARDEN });

  const second = await runs({ number: 2 });
  const first = await runs();
  const again = await runs();

  assert.deepEqual([second.opened, first.opened, again.opened], [[], [[GARDEN, { forceReuseWindow: true }]], []]);
});

test('a first window that VS Code brought back with a folder or a workspace stays alone: the chosen one is not opened beside it', async () => {
  for (const held of [{ folders: [fileUri('/d:/plants/orchard')] }, { file: fileUri('/d:/plants/orchard.code-workspace') }]) {
    const { shared, runs } = await profile('start-restored');
    await shared.update(CHOICE, { uri: GARDEN });
    const one = await runs(held);

    assert.deepEqual([one.opened, one.shown], [[], []], JSON.stringify(held));
  }
});

test('a first window that held a folder, or was a remote one, and is closed to an empty window within the first second opens nothing', async () => {
  for (const held of [{ folders: [fileUri('/d:/plants/orchard')] }, { remoteName: 'wsl' }, { remoteName: 'ssh-remote', folders: [fileUri('/srv')] }]) {
    const { shared, open, runs } = await profile('start-closed');
    await shared.update(CHOICE, { uri: GARDEN });
    const before = await open(held);
    await before.begins();
    await before.end();

    assert.deepEqual((await runs()).opened, [], JSON.stringify(held));
  }
});

test('a window that has saved sessions of its own stays, and the workspace opens in a new one', async () => {
  const { shared, runs } = await profile('start-sessions');
  await shared.update(CHOICE, { uri: GARDEN });

  assert.deepEqual((await runs({ sessions: true })).opened, [[GARDEN, { forceNewWindow: true }]]);
});

test('the window is looked at after the path was checked: a terminal opened meanwhile keeps it, and a folder opened, a Cancel or Nothing chosen meanwhile opens nothing', async () => {
  const { shared, open } = await profile('start-slow-drive');
  const startWith = async (meanwhile: (one: Awaited<ReturnType<typeof open>>) => unknown, options: WindowOptions = {}) => {
    let there: (value: unknown) => void = () => undefined;
    await shared.update(CHOICE, { uri: GARDEN });
    const one = await open({ ...options, stat: () => new Promise((resolve) => { there = resolve; }) });
    try {
      await one.begins();
      await one.step();
      assert.deepEqual([one.opened, one.shown], [[], ['Opening garden…']], 'the drive has not answered, and the window says what it waits for');
      await meanwhile(one);
      there({});
      await one.settle();
    } finally {
      await one.end();
    }

    return one.opened;
  };

  assert.deepEqual(await startWith((one) => { one.window['terminals'] = [{}]; }), [[GARDEN, { forceNewWindow: true }]]);
  assert.deepEqual(await startWith(() => shared.update(CHOICE, undefined), nextStart()), []);
  clock += 60_000;
  assert.deepEqual(await startWith((one) => { one.workspace['workspaceFolders'] = [{ uri: fileUri('/d:/x') }]; }, { start: startName(clock) }), []);
  clock += 60_000;
  assert.deepEqual(await startWith((one) => { one.cancel(); }, { start: startName(clock) }), []);
});

test('a place that is not there is not spoken of when the person chose something else while the drive was asked', async () => {
  const unused: WindowUse = { empty: true, unsaved: false, tabs: [], terminals: 0, sessions: false };
  for (const [after, expected] of [[GARDEN, ['garden: gone']], ['file:///d%3A/plants/orchard', []]] as const) {
    let chosen: string = GARDEN;
    const said: string[] = [];
    await openAtStart({ start: START, remoteAt: undefined }, {
      now: () => T0 + 2_000, chosen: () => placeOf(chosen), use: () => unused, showing: (_place, work) => work({ isCancellationRequested: false }),
      missing: async () => { chosen = after; return 'gone'; },
      open: async () => { said.push('opened'); },
      say: (place, why) => { said.push(`${place.label}: ${why}`); },
    });
    assert.deepEqual(said, expected);
  }
});

test('a workspace that is not there, one on a drive that never answers, and one that VS Code refuses, are said once, with a button that opens the choice; the choice stays and the window goes on', async () => {
  const { shared, open } = await profile('start-missing');
  await shared.update(CHOICE, { uri: GARDEN });
  const gone = await open({ press: 'Choose another' });
  try {
    const NotFound = gone.editor.vscode['FileSystemError'] as new (code: string) => Error;
    (gone.workspace['fs'] as Record<string, unknown>)['stat'] = () => Promise.reject(new NotFound('FileNotFound'));
    await gone.begins();
    await gone.step();
    assert.deepEqual([await gone.heard(), gone.opened], [['“garden” was not opened: D:\\plants\\garden.code-workspace is not there.'], []]);
    assert.deepEqual(await gone.commandRan(), ['coai.chooseStartWorkspace'], 'its button opens the choice');
  } finally {
    await gone.end();
  }

  const refused = await open({ ...nextStart(), openFolder: () => Promise.reject(new Error('no')) });
  try {
    await refused.begins();
    await refused.step();
    assert.deepEqual([await refused.heard(), refused.opened.length], [['“garden” was not opened: VS Code answered “no”.'], 1]);
  } finally {
    await refused.end();
  }
  clock += 60_000;
  const silent = await open({ start: startName(clock), stat: () => new Promise(() => undefined) });
  try {
    await silent.begins();
    await silent.step();
    await silent.waited();
    assert.deepEqual([await silent.heard(), silent.opened], [['“garden” was not opened: D:\\plants\\garden.code-workspace did not answer in 30 seconds.'], []]);
  } finally {
    await silent.end();
  }
  assert.deepEqual(shared.get(CHOICE), { uri: GARDEN });
});

test('the first row of Saved Sessions says the choice, and its press offers the workspaces opened last, Nothing and a dialog; what is chosen there opens at the next start', async () => {
  const { shared, open, runs } = await profile('start-choice');
  await runs({ file: fileUri('/d:/plants/garden.code-workspace') });
  clock += 1_000;
  await inDistro('Ubuntu', () => runs({ remoteName: 'wsl', folders: [fileUri('/home/ann/greenhouse')] }));
  const view = await open({ number: 3, folders: [fileUri('/d:/x')], logPath: '/somewhere/else' });
  const rows = async (): Promise<Row> => {
    const tree = view.editor.treeProviders.get('coai.sessions') as { readonly getChildren: () => Promise<readonly object[]>; readonly getTreeItem: (row: object) => Promise<Row & { readonly command?: { readonly command: string } }> };
    const item = await tree.getTreeItem((await tree.getChildren())[0] ?? {});
    assert.equal(item.command?.command, 'coai.chooseStartWorkspace');

    return item;
  };
  const choose = async (label: string): Promise<readonly Row[]> => {
    let offered: readonly Row[] = [];
    view.window['showQuickPick'] = async (picks: readonly Row[]) => { offered = picks; return picks.find((pick) => pick.label.includes(label)); };
    await view.editor.commands.get('coai.chooseStartWorkspace')?.();

    return offered;
  };
  try {
    await view.begins();
    assert.equal((await rows()).label, 'When VS Code starts: nothing');

    let drawn = 0;
    (view.editor.treeProviders.get('coai.sessions') as { readonly onDidChangeTreeData: (listener: () => void) => unknown }).onDidChangeTreeData(() => { drawn += 1; });
    const offered = await choose('garden');
    assert.deepEqual([shared.get(CHOICE), drawn], [{ uri: GARDEN }, 1], 'the view is asked to draw the row again');
    await choose('Nothing');
    assert.deepEqual([shared.get(CHOICE), (await rows()).label, drawn], [undefined, 'When VS Code starts: nothing', 2], 'Nothing switches it off');
    await choose('garden');
    assert.deepEqual(offered.map((row) => [row.label, row.description]), [
      ['$(window) greenhouse', '/home/ann/greenhouse · WSL: Ubuntu'], ['$(window) garden', 'D:\\plants\\garden.code-workspace'], ['', undefined],
      ['$(circle-slash) Nothing', '✓ chosen'], ['$(folder-opened) Browse for a folder…', undefined], ['$(file) Browse for a workspace file…', undefined],
    ]);
    const row = await rows();
    assert.equal(row.label, 'When VS Code starts: garden');
    assert.match(row.tooltip ?? '', /cannot tell a start/u, 'this VS Code names its log folders in another way');
    assert.deepEqual((await choose('nobody')).filter((one) => one.description?.includes('✓ chosen')).map((one) => one.label), ['$(window) garden']);
    assert.deepEqual(shared.get(CHOICE), { uri: GARDEN }, 'a closed list changes nothing');

    clock += 1_000;
    view.window['showOpenDialog'] = async () => [fileUri('/d:/plants/orchard')];
    await choose('Browse for a folder');
    assert.equal((await choose('nobody'))[0]?.label, '$(window) orchard', 'what a dialog named is in the list at once');
    assert.deepEqual(shared.get(CHOICE), { uri: 'file:///d%3A/plants/orchard' });

    (view.editor.vscode['env'] as Record<string, unknown>)['remoteName'] = 'ssh-remote';
    await choose('Browse for a folder');
    assert.match((await view.heard())[0] ?? '', /is not on this PC/u);
    assert.deepEqual(shared.get(CHOICE), { uri: 'file:///d%3A/plants/orchard' }, 'a folder of an SSH host is refused, and the choice stays');
    await choose('greenhouse');
  } finally {
    await view.end();
  }

  const next = await runs(nextStart());
  assert.deepEqual(next.opened, [['vscode-remote://wsl+Ubuntu/home/ann/greenhouse', { forceReuseWindow: true }]], 'a workspace of a distro, which the local window cannot look at');
  assert.doesNotMatch(startRowWords(placeOf(GARDEN), shared.get('coai.startUnknown') === true).tooltip, /cannot tell/u, 'a start that is told again takes the sentence back');
});

test('a start of VS Code counts for five minutes, and not when a remote window started after it; a time of another clock that is ahead says nothing', () => {
  const now = T0;
  const at = (ago: number, remoteAt?: unknown): boolean => justStarted({ start: startName(now - ago), remoteAt }, now);

  assert.deepEqual([at(2_000), at(4 * 60_000), at(6 * 60_000), at(-60_000)], [true, true, false, false]);
  assert.deepEqual([at(60_000, now - 30_000), at(60_000, now - 90_000), at(60_000, now + 3_600_000), at(60_000, 'x')], [false, true, true, true]);
  assert.equal(justStarted({ start: '20271399T999999', remoteAt: undefined }, now), false);
});

test('a window is taken only when nothing of the person is in it', () => {
  const unused: WindowUse = { empty: true, unsaved: false, tabs: [{ label: 'Welcome', known: false }], terminals: 0, sessions: false };
  assert.equal(mayReplace(unused), true);
  assert.equal(mayReplace({ ...unused, tabs: [{ label: 'Willkommen', known: false }] }), true);

  const used: readonly Partial<WindowUse>[] = [
    { empty: false }, { unsaved: true }, { terminals: 1 }, { sessions: true }, { tabs: [{ label: 'notes.md', known: true }] }, { tabs: [{ label: 'Chat', known: false }] },
  ];
  used.forEach((one) => { assert.equal(mayReplace({ ...unused, ...one }), false, JSON.stringify(one)); });
});

test('a place is named the way a local window opens it, and what such a window cannot open has no name', () => {
  const local: PlaceWindow = { remoteName: undefined, distro: '' };
  const wsl: PlaceWindow = { remoteName: 'wsl', distro: 'Ubuntu-22.04' };
  const ssh: PlaceWindow = { remoteName: 'ssh-remote', distro: 'Ubuntu-22.04' };
  const windowsPath = { scheme: 'vscode-local', authority: '', path: '/D:/plants/my garden' };

  assert.equal(localUriOf(fileUri('/D:/plants/my garden'), local), 'file:///d%3A/plants/my%20garden');
  assert.equal(localUriOf(windowsPath, wsl), 'file:///d%3A/plants/my%20garden');
  assert.equal(localUriOf(windowsPath, ssh), 'file:///d%3A/plants/my%20garden');
  assert.equal(localUriOf(fileUri('/home/ann/100%'), wsl), 'vscode-remote://wsl+Ubuntu-22.04/home/ann/100%25');
  assert.deepEqual([localUriOf(fileUri('/srv/app'), ssh), localUriOf({ ...fileUri('Untitled-1'), scheme: 'untitled' }, local), localUriOf(fileUri('/home/ann'), { ...wsl, distro: '' })], [undefined, undefined, undefined]);

  const shown = (uri: string): string => { const place = placeOf(uri); return place === undefined ? '' : `${place.label} | ${whereIs(place)}`; };
  assert.equal(shown('vscode-remote://wsl+Ubuntu/home/ann/100%25'), '100% | /home/ann/100% · WSL: Ubuntu');
  assert.equal(shown('file://nas/plants/garden.code-workspace'), 'garden | \\\\nas\\plants\\garden.code-workspace');
  for (const bad of [undefined, 7, 'https://a/b', 'vscode-remote://ssh-remote+rose/srv', 'vscode-remote://wsl+a b/x', 'file:///a%zz', 'file:///a b', 'command:x']) {
    assert.equal(placeOf(bad), undefined, String(bad));
  }
});

test('windows that start together keep each other\'s workspace; the oldest over twenty and the unreadable go, the chosen one stays among them', async () => {
  const held = new Map<string, unknown>([[`${PLACE_PREFIX}bad`, { uri: 'command:x', opened: 1 }], ['coai.other', 1]]);
  const store = { keys: () => [...held.keys()], get: (key: string) => held.get(key), update: async (key: string, value: unknown) => { await Promise.resolve(); if (value === undefined) { held.delete(key); } else { held.set(key, value); } } };
  const uri = (index: number): string => `file:///d%3A/p${index}`;
  await Promise.all([keepPlace(store, uri(0), 1, uri(0)), keepPlace(store, uri(1), 2, uri(0))]);
  assert.deepEqual(recentPlaces(store).map((place) => place.label), ['p1', 'p0']);

  for (let index = 2; index < MOST_PLACES + 3; index += 1) { await keepPlace(store, uri(index), index + 1, uri(0)); }
  const labels = recentPlaces(store).map((place) => place.label);
  assert.deepEqual([labels.length, labels[0], labels.at(-2), labels.at(-1)], [MOST_PLACES, `p${MOST_PLACES + 2}`, 'p4', 'p0']);
  assert.deepEqual([held.has(`${PLACE_PREFIX}bad`), held.has('coai.other')], [false, true]);
});
