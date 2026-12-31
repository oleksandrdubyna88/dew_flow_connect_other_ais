import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { chmodSync, existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, realpathSync, rmdirSync, rmSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { claudesIn, LocalClaudes, makerFor, seenInput, seenIn, seenTarget } from '../localClaude';
import { createCallArgs, resumeSession } from '../sessionCommands';
import { localIdOf } from '../sessionLocalId';
import { EARLIER_MAX, SavedRecords, type SavedRecord } from '../sessionRecords';
import { ProvisionalRecords } from '../sessionRecordConfirm';
import { LocalPort, realLocalExec, type LocalHere, type LocalLaunch } from '../sessionsLocal';
import { SessionsController } from '../sessionsController';
import { buildRecordsTree } from '../sessionsTree';
import { viewItems } from '../sessionsView';
import { ownedTemp } from './ownedTemp';
import { installEditor, recordingEditor, writeProbe } from './shellHarness';

/**
 * The record of a local session follows the Claude that really runs in it (issue #1233). After a restart of the PC, Resume opened an empty conversation: the record held an id that coai had made for a session that
 * was only attached, and no folder. Critical only: a wrong id here looks like lost work.
 */

const REAL = '123e4567-e89b-12d3-a456-426614174000';
const WRONG = '99999999-e89b-12d3-a456-426614174000';
const MADE = '55555555-e89b-12d3-a456-426614174000';
const SWITCHED = '77777777-e89b-12d3-a456-426614174000';
const ID = localIdOf({ kind: 'this', machine: '0123abcd', host: 'deadbeef' });

function recordsOf(...held: readonly object[]): { readonly records: SavedRecords; readonly stored: () => readonly Record<string, unknown>[]; readonly writes: () => number; readonly store: { beforeWrite: () => Promise<void> } } {
  let stored: unknown = held;
  let writes = 0;
  const store = { beforeWrite: (): Promise<void> => Promise.resolve() };

  return { records: new SavedRecords({ get: <T>() => stored as T, update: (_key, next) => { stored = JSON.parse(JSON.stringify(next)); writes += 1; return store.beforeWrite(); } }), store, stored: () => stored as readonly Record<string, unknown>[], writes: () => writes };
}

const until = async (ready: () => boolean): Promise<void> => {
  for (let tries = 0; tries < 100 && !ready(); tries += 1) {
    await new Promise((resolve) => { setTimeout(resolve, 50); });
  }
  assert.ok(ready(), 'waited 5 s');
};

const line = (pane: number, depth: number, own: 0 | 1, start: string, file: object | undefined): string => `claude ${pane} ${depth} ${own} ${start} ${file === undefined ? '-' : JSON.stringify(file)}`;

test('what the script printed: the shallowest Claude of a pane counts; a file of an ended process, a Claude that cannot be read and two conversations name none (#1233)', () => {
  const read = (...lines: readonly string[]) => seenIn(['session other running', line(1, 0, 1, '5', { sessionId: MADE, procStart: '5' }), 'session work running', ...lines, 'session last absent', ''].join('\n'), 'work');
  const real = { sessionId: REAL, cwd: '/home/me/git', procStart: '7' };

  assert.deepEqual(read(line(10, 0, 0, '3', undefined), line(10, 1, 1, '7', real), line(10, 2, 1, '8', { sessionId: WRONG, procStart: '8' })), { kind: 'running', claude: { id: REAL, folder: '/home/me/git' } }, 'the shell before it is no Claude; the Claude that it started is deeper');
  for (const [start, file] of [['9', real], ['?', real], ['7', { sessionId: REAL }], ['7', { ...real, procStart: 7 }]] as const) {
    assert.deepEqual(read(line(10, 0, 1, start, file)), { kind: 'running', claude: undefined }, 'on Linux only a file with the start time of this process counts: a pid is used again after a restart');
  }
  assert.deepEqual(read(line(10, 0, 1, '9', undefined), line(10, 1, 1, '7', real)), { kind: 'running', claude: undefined }, 'a Claude that waits at its trust question has no file: a deeper one is another conversation');
  for (const pane of [10, 11]) {
    assert.deepEqual(read(line(10, 1, 1, '7', real), line(pane, 1, 1, '8', { sessionId: WRONG, procStart: '8' })), { kind: 'running', claude: undefined }, 'two conversations, in one pane or in two');
  }
  assert.deepEqual(read(line(10, 0, 1, '-', { sessionId: REAL, cwd: "/tmp/'x" })), { kind: 'running', claude: { id: REAL } }, 'no start time (macOS); a folder outside the class is left out');
  assert.equal(seenIn('', 'work').kind, 'unknown');
});

test('an id is made only for a session that is surely not there; a Claude that was read wins over the record and over a typed id (#1233)', async () => {
  const make = (): string => MADE;
  const typed = { hostEntryId: ID, sessionName: 'work', hostName: 'pc' };
  assert.equal(seenInput(typed, { kind: 'absent' }, undefined, make).madeId, MADE);
  // A run that failed or was stopped says nothing, whatever it printed before.
  const here: LocalHere = { machine: '0123abcd', host: 'deadbeef', hostLabel: 'pc', window: { kind: 'unix' }, home: '/home/me' };
  const cut = (await claudesIn(ID, ['work'], { here, exec: () => Promise.resolve({ code: -1, stdout: 'session work absent\n', stderr: '', ended: 'timeout' }) }))('work');
  assert.equal(cut.kind, 'unknown');
  for (const seen of [{ kind: 'running' } as const, cut]) {
    const input = seenInput(typed, seen, undefined, make);
    assert.deepEqual([input.madeId, input.resumeId, makerFor(seen, make)], [undefined, undefined, undefined], seen.kind);
  }
  const kept = { claudeSessionId: REAL, folder: '/kept' };
  const startOf = (input: ReturnType<typeof seenInput>): unknown => createCallArgs(input)?.start;
  assert.deepEqual(startOf(seenInput({ ...typed, resumeId: WRONG }, { kind: 'running', claude: { id: MADE, folder: '/live' } }, kept, make)), { program: 'claude', name: 'work', resume: MADE, folder: '/live' });
  assert.deepEqual(startOf(seenInput(typed, { kind: 'absent' }, kept, make)), { program: 'claude', name: 'work', resume: REAL, folder: '/kept' }, 'a session made again under its name goes on in its folder');
  assert.deepEqual(startOf(seenInput({ ...typed, resumeId: WRONG }, { kind: 'absent' }, kept, make)), { program: 'claude', name: 'work', resume: WRONG }, 'the folder of the kept conversation is not the one of a typed id');
  assert.deepEqual(startOf(seenInput({ ...typed, resumeId: REAL.toUpperCase() }, { kind: 'absent' }, kept, make)), { program: 'claude', name: 'work', resume: REAL, folder: '/kept' }, 'the kept id typed again keeps its folder');
  assert.deepEqual(seenTarget({ hostEntryId: ID, session: 'work', recordId: WRONG, recordFolder: '/old' }, { kind: 'running', claude: { id: REAL } }), { hostEntryId: ID, session: 'work', recordId: REAL, recordFolder: undefined });
});

test('the record: the id and its folder change together, in one write; the same Claude writes nothing; a replaced id is kept and shown (#1233)', async () => {
  const { records, stored, writes } = recordsOf({ hostEntryId: ID, sessionName: 'work', hostName: 'pc', claudeSessionId: WRONG, folder: '/old', excluded: true, future: 7 });
  assert.equal(await records.learnClaude(ID, 'work', { id: REAL }), true);
  assert.deepEqual(stored(), [{ hostEntryId: ID, sessionName: 'work', hostName: 'pc', claudeSessionId: REAL, earlier: [WRONG], excluded: true, future: 7 }], 'the folder of the other conversation went with its id');
  await records.learnClaude(ID, 'work', { id: REAL, folder: '/new' });
  assert.deepEqual([await records.learnClaude(ID, 'work', { id: REAL, folder: '/new' }), await records.learnClaude(ID, 'work', { id: REAL }), await records.learnClaude(ID, 'gone', { id: REAL }), writes()], [false, false, false, 2]);
  assert.equal(stored()[0].folder, '/new');

  // The editor revives a terminal with its old words after a restart: the older conversation is read again, and the later one must not be lost.
  await records.learnClaude(ID, 'work', { id: WRONG });
  assert.deepEqual([stored()[0].claudeSessionId, stored()[0].earlier], [WRONG, [REAL]]);
  const tree = buildRecordsTree(records.list(), []);
  const row = tree === undefined ? undefined : viewItems([], { kind: 'ready', tree, foldersNote: '' })[1].children[0].children[0];
  assert.match(row?.tooltip ?? '', new RegExp(`claude --resume ${WRONG}, claude --resume ${REAL}`, 'u'));
  for (let count = 0; count < EARLIER_MAX + 2; count += 1) {
    await records.learnClaude(ID, 'work', { id: `${count}${MADE.slice(1)}` });
  }
  assert.equal((stored()[0].earlier as readonly string[]).length, EARLIER_MAX);
});

test('a slow read that a newer one overtook writes nothing and is not answered; a new session is saved with the Claude that was read last (#1233)', async () => {
  const { records, stored, store } = recordsOf({ hostEntryId: ID, sessionName: 'work', hostName: 'pc' });
  const answers: ((stdout: string) => void)[] = [];
  const exec = () => new Promise<{ code: number; stdout: string; stderr: string }>((resolve) => { answers.push((stdout) => { resolve({ code: 0, stdout, stderr: '' }); }); });
  const runs = (id: string): string => `session work running\n${line(1, 0, 1, '-', { sessionId: id, cwd: '/live' })}\n`;
  const here: LocalHere = { machine: '0123abcd', host: 'deadbeef', hostLabel: 'pc', window: { kind: 'unix' }, home: '/home/me' };
  const claudes = new LocalClaudes({ here, exec, records, clock: { setTimeout: () => 0, clearTimeout: () => undefined }, titles: () => [], remember: () => undefined, live: () => true, changed: () => undefined });
  const slow = claudes.look(ID, 'work');
  const attach = claudes.look(ID, 'work');
  answers[1](runs(SWITCHED));
  await attach;
  answers[0](runs(REAL));
  await until(() => answers.length === 3);
  answers[2](runs(SWITCHED));
  assert.deepEqual([(await slow).claude?.id, stored()[0].claudeSessionId], [SWITCHED, SWITCHED], 'an adopt that waited for it saves the answer');

  // The same while the older one is being written.
  const during = claudes.look(ID, 'work');
  let newer: Promise<unknown> = Promise.resolve();
  store.beforeWrite = async () => {
    store.beforeWrite = () => Promise.resolve();
    newer = claudes.look(ID, 'work');
    answers[4](runs(SWITCHED));
    await newer;
  };
  answers[3](runs(REAL));
  await until(() => answers.length === 6);
  answers[5](runs(SWITCHED));
  assert.equal((await during).claude?.id, SWITCHED);

  // The record of a new session is written after 15 s, with what was known when it was opened; a terminal that was only shown again brings no id at all.
  const captured = { hostEntryId: ID, sessionName: 'work', hostName: 'pc', claudeSessionId: REAL, folder: '/old' };
  const due: (() => void)[] = [];
  const clock = { setTimeout: (action: () => void) => { due.push(action); return 0; }, clearTimeout: () => undefined };
  const written: SavedRecord[] = [];
  const provisional = new ProvisionalRecords({ window: { onDidCloseTerminal: () => ({ dispose: () => undefined }) }, clock, add: (record) => { written.push(claudes.withNewest(record)); return Promise.resolve(true); }, say: () => undefined, confirmed: () => undefined, closedWhileConfirming: () => undefined, hosts: () => [] });
  provisional.start({ record: captured, reused: false, started: true }, 'x');
  due[0]();
  provisional.start({ record: captured, reused: true, started: true }, 'x');
  assert.deepEqual(written.map((one) => [one.claudeSessionId, one.folder]), [[SWITCHED, '/live'], [SWITCHED, '/live']]);

  const gone = claudes.look(ID, 'work');
  answers[6]('session work absent\n');
  await gone;
  provisional.start({ record: captured, reused: true, started: true }, 'x');
  assert.deepEqual([claudes.withNewest(captured).claudeSessionId, written[2].claudeSessionId, written[2].folder], [REAL, undefined, undefined], 'what ran in a session that ended is not the Claude of the next one');
});

test('a window that had a local session open loads the module at its next start, with nothing of coai opened: the editor revives that terminal itself (#1233)', async () => {
  const dir = ownedTemp('local-claude-start');
  await writeProbe(dir, 'start', "export { remembersTabs } from './ids'; export { claudesOf } from './modules/sessions/adopt';");
  const editor = recordingEditor();
  const terminals = [{ name: 'coai local: WSL: Ubuntu [work]', exitStatus: undefined as object | undefined }];
  editor.vscode['window'] = { terminals };
  const restoreEditor = installEditor(editor);
  try {
    const { remembersTabs, claudesOf } = createRequire(__filename)(join(dir, 'modules', 'start.js')) as { readonly remembersTabs: (state: unknown) => boolean; readonly claudesOf: (...args: unknown[]) => LocalClaudes };
    const kept = new Map<string, unknown>();
    const state = { get: (key: string) => kept.get(key), update: (key: string, value: unknown) => { kept.set(key, value); return Promise.resolve(); } };
    const { records } = recordsOf({ hostEntryId: localIdOf({ kind: 'wsl', machine: '0123abcd', distro: 'Ubuntu' }), sessionName: 'work', hostName: 'WSL: Ubuntu' });
    // A window on Windows with no wsl.exe where it looks for it: nothing real is asked.
    const here: LocalHere = { machine: '0123abcd', host: 'deadbeef', hostLabel: 'pc', window: { kind: 'windows', system32: join(dir, 'none') }, home: dir };
    const start = (): void => { claudesOf({ workspaceState: state }, records, here, () => false, () => undefined).follow(); };

    assert.equal(remembersTabs(state), false);
    start();
    assert.equal(remembersTabs(state), true);
    terminals[0].exitStatus = {};
    start();
    assert.equal(remembersTabs(state), false, 'closed: the next start loads nothing');
  } finally {
    restoreEditor();
  }
});

const hasTmux = spawnSync('tmux', ['-V']).status === 0;

test('a restart, for real: the record of a running session is corrected by itself, and after the tmux server is gone Resume starts THAT conversation in ITS folder (#1233)', { skip: hasTmux ? false : 'tmux is not installed' }, async () => {
  delete process.env['TMUX'];
  const home = realpathSync(mkdtempSync(join(tmpdir(), 'coai-claude-')));
  const socket = join(home, 'sock');
  const work = join(home, 'project');
  const sessions = join(home, '.claude', 'sessions');
  const log = join(home, 'claude.log');
  const claude = join(home, 'bin', 'claude');
  for (const dir of [work, sessions, join(home, 'bin')]) {
    mkdirSync(dir, { recursive: true });
  }
  // A Claude that writes the file of its process, as Claude Code does, and stays.
  writeFileSync(claude, `#!/bin/sh\necho "$PWD $*" >> '${log}'\nstart=$(sed 's/^.*) //' /proc/$$/stat 2>/dev/null | cut -d' ' -f20)\nprintf '{"sessionId":"%s","cwd":"%s","procStart":"%s"}' "$FAKE_ID" "$PWD" "$start" > '${sessions}'/$$.json\nsleep 600\n`);
  chmodSync(claude, 0o755);
  writeFileSync(join(home, '.profile'), `PATH='${join(home, 'bin')}':$PATH\n`);
  const saved = { HOME: process.env['HOME'], SHELL: process.env['SHELL'], CLAUDE_CONFIG_DIR: process.env['CLAUDE_CONFIG_DIR'] };
  Object.assign(process.env, { HOME: home, SHELL: '/bin/sh' });
  delete process.env['CLAUDE_CONFIG_DIR'];
  const here: LocalHere = { machine: '0123abcd', host: 'deadbeef', hostLabel: 'pc', window: { kind: 'unix' }, home };
  const deps = { here, exec: realLocalExec, socket };
  const tmux = (...words: readonly string[]) => spawnSync('tmux', ['-S', socket, ...words], { encoding: 'utf8' });
  const { records, stored } = recordsOf({ hostEntryId: ID, sessionName: 'work', hostName: 'pc', claudeSessionId: WRONG });
  const timers: { readonly action: () => void; readonly ms: number }[] = [];
  let live = true;
  try {
    assert.equal((await claudesIn(ID, ['work'], deps))('work').kind, 'absent', 'no server at all is surely no session');
    if (process.getuid?.() !== 0) {
      const closed = join(home, 'closed');
      mkdirSync(closed, { mode: 0o000 });
      assert.equal((await claudesIn(ID, ['work'], { ...deps, socket: join(closed, 'sock') }))('work').kind, 'unknown', 'a server that cannot be asked is not "no session"');
      rmdirSync(closed);
    }
    assert.equal(tmux('new-session', '-d', '-s', 'work', '-c', work, '-e', `FAKE_ID=${REAL}`, 'sh', '-c', `'${claude}'; true`).status, 0);
    await until(() => readdirSync(sessions).length === 1);
    tmux('new-window', '-t', 'work', 'sleep 600');
    const seen = await claudesIn(ID, ['work', 'wor'], deps);
    assert.deepEqual([seen('work'), seen('wor')], [{ kind: 'running', claude: { id: REAL, folder: work } }, { kind: 'absent' }], 'every window of the session is looked at, and a name is never a prefix of another');

    let drawn = 0;
    const cleared: unknown[] = [];
    let remembered = false;
    const claudes = new LocalClaudes({ ...deps, records, clock: { setTimeout: (action, ms) => { timers.push({ action, ms }); return timers.length; }, clearTimeout: (handle) => { cleared.push(handle); } }, titles: () => ['coai local: This machine (pc) [work]', 'coai local: This machine (pc) [not-saved]'], remember: (open) => { remembered = open; }, live: () => live, changed: () => { drawn += 1; } });
    claudes.follow();
    claudes.follow();
    await until(() => timers.length > 0);
    assert.deepEqual([stored()[0].claudeSessionId, stored()[0].folder, drawn, remembered, timers.map((one) => one.ms)], [REAL, work, 1, true, [60_000]], 'found by the title of its terminal and its record: no view was drawn');

    // `/resume` or `/clear` inside Claude: the same process writes another id, and the read of the next minute takes it.
    const file = join(sessions, readdirSync(sessions)[0]);
    writeFileSync(file, readFileSync(file, 'utf8').replace(REAL, SWITCHED));
    timers[0].action();
    await until(() => timers.length === 2);
    assert.deepEqual([stored()[0].claudeSessionId, stored()[0].folder, drawn], [SWITCHED, work, 2]);

    tmux('kill-server');
    await until(() => /no server running|No such file/u.test(tmux('ls').stderr));
    const opened: LocalLaunch[] = [];
    const port = new LocalPort({ ...deps, terminals: { show: () => false, open: (launch) => { opened.push(launch); } } });
    const after = await claudes.look(ID, 'work');
    // The target is the one that the view makes of the stored record. creds gives no list here, as on a PC without it.
    const view = new SessionsController({ call: (tool) => ({ id: 1, tool, consent: false, result: Promise.resolve({ kind: 'ok', body: undefined }), cancel: () => undefined }), waiting: () => [] }, { terminalNames: () => [] }, () => undefined, () => undefined, records, () => true);
    await view.items();
    const target = view.targetOf(view.rowKeyOf(ID, 'work') ?? '');
    await resumeSession(port, { target: seenTarget(target, after), readId: () => Promise.resolve(undefined), newId: makerFor(after, () => MADE) });
    // The terminal of the editor is a client of tmux; detached it runs the very same words.
    const words = opened[0].shellArgs;
    rmSync(log, { force: true });
    assert.equal(spawnSync(opened[0].shellPath, words.flatMap((word) => (word === '-A' ? ['-d'] : [word])), { encoding: 'utf8' }).status, 0);
    await until(() => existsSync(log) && readFileSync(log, 'utf8') !== '');
    assert.equal(readFileSync(log, 'utf8'), `${work} --resume ${SWITCHED} --name work\n`);

    live = false;
    claudes.dispose();
    assert.deepEqual(cleared, [2], 'the timer of the next minute ends with the window');
    timers[1].action();
    assert.equal(timers.length, 2, 'an ended window reads nothing more');
  } finally {
    tmux('kill-server');
    for (const [name, value] of Object.entries(saved)) {
      if (value === undefined) { delete process.env[name]; } else { process.env[name] = value; }
    }
    rmSync(home, { recursive: true, force: true });
  }
});
