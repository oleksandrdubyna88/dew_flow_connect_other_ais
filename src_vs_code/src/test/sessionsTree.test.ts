import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { test, type TestContext } from 'node:test';
import { CredsMcpClient } from '../credsMcpClient';
import { credsSession } from '../credsSession';
import { SPIKE_FACTS } from '../credsSpikeFacts';
import type { SavedRecord } from '../sessionRecords';
import { SessionsController } from '../sessionsController';
import { readTmux } from '../sessionsTmux';
import { buildSessionsTree, NOTHING_OPENED_SENTENCE, uniqueByName, UNREADABLE_SENTENCE, type SessionLeaf, type TextLeaf, type TreeResult, type UserNode, type VmNode } from '../sessionsTree';
import { VIEW_DESCRIPTION, VIEW_NAME, viewItems, waitingCallOf, type ViewItem } from '../sessionsView';
import { ownedTemp } from './ownedTemp';

/**
 * The tree of the SAVED sessions (epoch 4 E2, s2, t3): a pure function of the answers of `creds_folders` and `creds_list`, and the controller that
 * reads them once. The controller runs against a REAL child, `fakeCredsMcp.mjs`, which records every call it receives.
 */

const entry = (over: Record<string, unknown>): Record<string, unknown> => ({ id: 'x', name: 'x', kind: 'terminal', folder: 'sessions', dependsOn: [], can: { use: true }, ...over });
const HOST = entry({ id: 'h-1', name: 'prod', kind: 'ssh', host: 'prod.example', user: 'deploy', folder: 'vms' });
const SESSION = entry({ id: 't-1', name: 'claude one', command: 'tmux new -As claude-1', dependsOn: ['prod'] });
const FOLDERS = [{ id: 'f-1', name: 'sessions' }, { id: 'f-2', name: 'prod-vm', parent: 'f-1' }];

const treeOf = (entries: unknown, folders: unknown = FOLDERS, openTerminals?: readonly string[]): TreeResult => buildSessionsTree({ entries, folders, openTerminals });

function tree(result: TreeResult): { vms: readonly VmNode[]; noVm: readonly TextLeaf[]; unreadable: number } {
  assert.equal(result.kind, 'tree', JSON.stringify(result));

  return result.kind === 'tree' ? result : { vms: [], noVm: [], unreadable: 0 };
}

const sessionsOf = (user: UserNode): readonly SessionLeaf[] => user.sessions.filter((one): one is SessionLeaf => one.kind === 'session');

test('a VM is the host entry that the terminal entry depends on, the user is the host user, the session is the tmux name', () => {
  const result = tree(treeOf([HOST, SESSION]));

  assert.deepEqual(result.vms.map((vm) => vm.label), ['prod']);
  const [user] = result.vms[0]?.users ?? [];
  assert.deepEqual([user?.label, user?.known], ['deploy', true]);
  assert.deepEqual(sessionsOf(user as UserNode).map((one) => ({ name: one.name, vm: one.vm, entry: one.entryId, terminal: one.terminal })), [
    { name: 'claude-1', vm: 'prod', entry: 't-1', terminal: 'prod [claude-1]' },
  ]);
});

test('a terminal entry in a folder of the sessions folder is grouped by that folder, and its own user wins', () => {
  const result = tree(treeOf([entry({ id: 't-2', name: 'two', command: 'tmux attach -t work', folder: 'prod-vm', user: 'alice' })]));

  assert.deepEqual(result.vms.map((vm) => vm.label), ['prod-vm']);
  assert.equal(result.vms[0]?.users[0]?.label, 'alice');
  assert.equal(sessionsOf(result.vms[0]?.users[0] as UserNode)[0]?.name, 'work');
});

test('the tree has no host it was not told: a session with no host entry and a top-level folder is text with the reason, and so is one with two hosts', () => {
  const other = entry({ id: 'h-2', name: 'stage', kind: 'ssh', user: 'deploy' });
  const result = tree(treeOf([HOST, other, entry({ id: 't-3', name: 'lost', command: 'tmux new -s a' }), entry({ id: 't-4', name: 'both', command: 'tmux new -s b', dependsOn: ['prod', 'stage'] })]));

  assert.deepEqual(result.vms, []);
  assert.deepEqual(result.noVm.map((one) => one.label).sort(), ['both', 'lost']);
  assert.match(result.noVm.find((one) => one.label === 'both')?.reason ?? '', /more than one host entry/u);
  assert.match(result.noVm.find((one) => one.label === 'lost')?.reason ?? '', /does not say which host/u);
});

test('a host or session name that does not pass the classes of credsSession.ts is text with the reason of that file, and has no action', () => {
  const badHost = entry({ id: 'h-3', name: '-oProxyCommand=x', kind: 'ssh', user: 'u' });
  const badSession = entry({ id: 't-5', name: 'bad session', command: 'tmux new -s "a b"', dependsOn: ['prod'] });
  const badVm = entry({ id: 't-6', name: 'bad vm', command: 'tmux new -s ok', dependsOn: ['-oProxyCommand=x'] });
  const result = tree(treeOf([HOST, badHost, badSession, badVm, SESSION]));

  const leaves = result.vms.flatMap((vm) => vm.users.flatMap((user) => user.sessions));
  const texts = leaves.filter((one): one is TextLeaf => one.kind === 'text');
  assert.deepEqual(leaves.filter((one) => one.kind === 'session').map((one) => (one as SessionLeaf).name), ['claude-1'], 'only the legal session is a session');
  const expected = credsSession('Creds: prod / a b');
  assert.equal(expected.kind, 'malformed');
  assert.equal(texts.find((one) => one.label === 'bad session')?.reason, expected.kind === 'malformed' ? expected.refusal : '', 'the reason is the refusal of credsSession.ts, read from it and not copied');
  const refusedVm = credsSession('Creds: -oProxyCommand=x / ok');
  assert.equal(refusedVm.kind, 'malformed');
  assert.equal(texts.find((one) => one.label === 'bad vm')?.reason, refusedVm.kind === 'malformed' ? refusedVm.refusal : '', 'a host name that ssh could take for an option is refused by the same file');
  assert.deepEqual(texts.map((one) => one.label).sort(), ['bad session', 'bad vm']);
});

test('a terminal entry whose command starts no tmux session is not listed, and one that starts tmux with no name is text', () => {
  const result = tree(treeOf([
    HOST, SESSION,
    entry({ id: 't-7', name: 'plain', command: 'htop', dependsOn: ['prod'] }),
    entry({ id: 't-8', name: 'list', command: 'tmux ls', dependsOn: ['prod'] }),
    entry({ id: 't-9', name: 'no name', command: 'tmux attach', dependsOn: ['prod'] }),
    entry({ id: 't-10', name: 'a script', kind: 'script', command: 'tmux new -s s', dependsOn: ['prod'] }),
  ]));

  const leaves = result.vms.flatMap((vm) => vm.users.flatMap((user) => user.sessions));
  assert.deepEqual(leaves.map((one) => (one.kind === 'session' ? one.name : `text:${one.label}`)).sort(), ['claude-1', 'text:no name']);
});

test('the state is "open in this window" or "not known", and a state that was not read is never "stopped"', () => {
  const entries = [HOST, SESSION];
  const open = tree(treeOf(entries, FOLDERS, ['bash', 'Creds SSH: prod [claude-1]']));
  const closed = tree(treeOf(entries, FOLDERS, ['bash']));
  const unread = tree(treeOf(entries, FOLDERS, undefined));

  const state = (result: ReturnType<typeof tree>): string | undefined => sessionsOf(result.vms[0]?.users[0] as UserNode)[0]?.state;
  assert.equal(state(open), 'open-here');
  assert.equal(state(closed), 'not-known');
  assert.equal(state(unread), 'not-known');
  for (const result of [open, closed, unread]) {
    assert.equal(/stopped|dead|ended|closed/iu.test(JSON.stringify(result)), false, 'no node says that a session is stopped');
  }
});

test('an empty list gives the sentence about opening entries to agents; entries with no session give another; a shape that is not known is said', () => {
  assert.deepEqual(treeOf([]), { kind: 'nothing-opened', sentence: NOTHING_OPENED_SENTENCE });
  assert.match(NOTHING_OPENED_SENTENCE, /open a host entry and a folder for sessions to agents/u);
  const none = treeOf([HOST]);
  assert.equal(none.kind, 'no-sessions');
  assert.match(none.kind === 'no-sessions' ? none.sentence : '', /creds lists 1 entry, and none of them is a saved tmux session/u);
  assert.equal(treeOf('no').kind, 'unreadable');
  assert.equal(treeOf({ nope: [] }).kind, 'unreadable');
});

test('elements without an id, a name or a kind are counted and not guessed; the object forms of both answers are read too', () => {
  const result = tree(buildSessionsTree({ entries: { entries: [HOST, SESSION, { name: 'no id', kind: 'terminal' }, 7] }, folders: { folders: FOLDERS }, openTerminals: [] }));

  assert.equal(result.unreadable, 2);
  assert.deepEqual(result.vms.map((vm) => vm.label), ['prod']);
});

test('the tree is pure: the same answers give the same tree, and the answers are not changed', () => {
  const entries = Object.freeze([Object.freeze(HOST), Object.freeze(SESSION)]);
  const folders = Object.freeze(FOLDERS.map((one) => Object.freeze(one)));

  assert.deepEqual(treeOf(entries, folders, ['x']), treeOf(entries, folders, ['x']));
});

test('what tmux command starts which named session: the name flag is read as tmux reads it, and words after the shell command are not flags', () => {
  const named = (name: string) => ({ kind: 'named', name });
  const table: readonly (readonly [string, unknown])[] = [
    ['tmux new -As claude-1', named('claude-1')],
    ['tmux new-session -d -s "my-s" claude --resume abc', named('my-s')],
    ["tmux attach -t 'foo'", named('foo')],
    ['tmux a -t foo', named('foo')],
    ['tmux new -sglued', named('glued')],
    ['cd work && tmux -f my.conf new -A -s alpha', named('alpha')],
    ['cd work && tmux -L sock new -A -s alpha', { kind: 'own-socket' }],
    ['/usr/bin/tmux attach-session -t beta', named('beta')],
    ['tmux attach', { kind: 'unnamed' }],
    ["tmux new 'claude -s evil'", { kind: 'unnamed' }],
    ['tmux ls', { kind: 'none' }],
    ['tmux kill-session -t foo', { kind: 'none' }],
    ['tmux constructor -s x', { kind: 'none' }],
    ['htop', { kind: 'none' }],
    ['', { kind: 'none' }],
  ];
  for (const [command, reading] of table) {
    assert.deepEqual(readTmux(command), reading, command);
  }
});

// --- the controller, against the fake creds MCP child ---

const b64 = (value: unknown): string => Buffer.from(JSON.stringify(value), 'utf8').toString('base64');

interface Rig {
  readonly controller: SessionsController;
  readonly calls: () => readonly string[];
  readonly changes: () => number;
  readonly terminals: string[];
}

function rig(t: TestContext, extra: readonly string[], facts: { road?: boolean } = {}): Rig {
  const record = join(ownedTemp('coai-sessions-tree'), 'record.jsonl');
  const road = facts.road === false ? undefined : { target: process.execPath, args: [join(process.cwd(), 'src', 'test', 'fakeCredsMcp.mjs'), `--record=${record}`, ...extra] };
  const client = new CredsMcpClient({ facts: { ...SPIKE_FACTS, road } });
  t.after(() => { client.dispose(); });
  const terminals: string[] = [];
  let changed = 0;
  const controller = new SessionsController(client, { terminalNames: () => terminals }, () => { changed += 1; });
  const calls = (): readonly string[] => (existsSync(record)
    ? readFileSync(record, 'utf8').split('\n').filter((line) => line !== '').map((line) => JSON.parse(line) as { method: string; tool?: string }).filter((one) => one.method === 'tools/call').map((one) => String(one.tool))
    : []);

  return { controller, calls, changes: () => changed, terminals };
}

const flat = (rows: readonly ViewItem[]): readonly ViewItem[] => rows.flatMap((row) => [row, ...flat(row.children)]);

test('opening the view makes one creds_folders call and one creds_list call and nothing else; a second read of the rows asks creds nothing', async (t) => {
  const { controller, calls } = rig(t, [`--list=${b64([HOST, SESSION])}`, `--folders=${b64(FOLDERS)}`]);

  const first = await controller.items();
  const second = await controller.items();

  assert.deepEqual([...calls()].sort(), ['creds_folders', 'creds_list'], 'two calls, and neither of them an exec, a run or a terminal (no ssh connection)');
  assert.deepEqual(second, first);
  const names = flat(first).map((row) => row.label);
  assert.ok(names.includes('prod') && names.includes('deploy') && names.includes('claude-1'), names.join(' | '));
});

test('a refresh reads again, and a change of the open terminals draws again from what was read, without asking creds', async (t) => {
  const { controller, calls, changes, terminals } = rig(t, [`--list=${b64([HOST, SESSION])}`, `--folders=${b64(FOLDERS)}`]);
  await controller.items();

  terminals.push('Creds SSH: sessions host / prod [claude-1]');
  controller.terminalsChanged();
  const drawn = flat(await controller.items()).find((row) => row.label === 'claude-1');
  assert.equal(drawn?.description, 'open in this window');
  assert.equal(calls().length, 2, 'the terminal change asked creds nothing');

  controller.refresh();
  await controller.items();
  assert.equal(calls().length, 4, 'the refresh read both answers again');
  assert.equal(changes(), 2, 'both asked the view to draw again');
});

test('the terminal that creds answers for a call by entry ID carries the entry NAME, and the row of that session reads "open in this window" from the title built of it', async (t) => {
  const client = new CredsMcpClient({ facts: { ...SPIKE_FACTS, road: { target: process.execPath, args: [join(process.cwd(), 'src', 'test', 'fakeCredsMcp.mjs'), `--list=${b64([HOST, SESSION])}`, `--folders=${b64(FOLDERS)}`] } } });
  t.after(() => { client.dispose(); });

  const answered = await client.call('creds_open_terminal', { entry: 'h-1', session: 'claude-1', sessionMode: 'create-or-attach' }).result;

  assert.equal(answered.kind, 'ok', JSON.stringify(answered));
  const terminal = answered.kind === 'ok' ? (answered.body as { readonly terminal?: unknown }).terminal : undefined;
  assert.equal(terminal, 'prod [claude-1]', 'the host entry is named `prod`; its id `h-1` is what was sent');
  const states = (names: readonly string[]): string | undefined => sessionsOf(tree(treeOf([HOST, SESSION], FOLDERS, names)).vms[0]?.users[0] as UserNode)[0]?.state;
  assert.equal(states([`Creds SSH: ssh connections / ${String(terminal)}`]), 'open-here');
  assert.equal(states(['Creds SSH: ssh connections / h-1 [claude-1]']), 'not-known', 'a title built of the entry id is no title that creds gives');
});

test('an empty list shows the sentence of creds about opening entries; a refusal shows error and hint; a missing creds MCP shows its sentence, not an empty tree', async (t) => {
  const empty = await rig(t, [`--list=${b64([])}`]).controller.items();
  assert.ok(flat(empty).some((row) => row.label === NOTHING_OPENED_SENTENCE));

  const refused = await rig(t, ['--refuse=creds_list']).controller.items();
  const problem = refused.find((row) => row.contextValue === 'coai.problem');
  assert.equal(problem?.label, 'No CredsForDevs window answered.');
  assert.match(problem?.description ?? '', /Open the folder in VS Code with the CredsForDevs extension/u);

  const absent = await rig(t, [], { road: false }).controller.items();
  const sentence = absent.find((row) => row.contextValue === 'coai.problem');
  assert.match(sentence?.label ?? '', /Install the CredsForDevs extension/u);
  assert.equal(absent.some((row) => row.contextValue === 'coai.vm'), false);
});

test('when only the folders cannot be read, the sessions of the host entries are still listed, with a line that says so', async (t) => {
  const rows = flat(await rig(t, [`--list=${b64([HOST, SESSION])}`, '--refuse=creds_folders']).controller.items());

  assert.ok(rows.some((row) => row.label === 'claude-1'));
  assert.ok(rows.some((row) => row.contextValue === 'coai.text' && /folders could not be read/u.test(row.label)));
});

// --- the words of the view ---

test('the view is named "Saved sessions", says that it lists what is saved in creds and that another tmux session is not listed, and no text says "all sessions"', async (t) => {
  const manifest = JSON.parse(readFileSync(join(process.cwd(), 'package.json'), 'utf8')) as { contributes: { views: Record<string, { id: string; name: string }[]>; commands: { title: string }[] } };
  const view = Object.values(manifest.contributes.views).flat().find((one) => one.id === 'coai.sessions');
  assert.equal(view?.name, 'Saved sessions');
  assert.equal(VIEW_NAME, 'Saved sessions');
  assert.match(VIEW_DESCRIPTION, /sessions saved in creds/u);
  assert.match(VIEW_DESCRIPTION, /tmux session started in another way is not listed/u);

  const { controller } = rig(t, [`--list=${b64([HOST, SESSION, entry({ id: 't-9', name: 'no name', command: 'tmux attach', dependsOn: ['prod'] })])}`, `--folders=${b64(FOLDERS)}`]);
  const rows = flat(await controller.items());
  assert.equal(rows[0]?.tooltip, VIEW_DESCRIPTION, 'the first row is the description');
  const strings = [JSON.stringify(rows), JSON.stringify(manifest.contributes.views), JSON.stringify(manifest.contributes.commands), readFileSync(join(process.cwd(), 'src', 'sessionsView.ts'), 'utf8')];
  const ALL = /all\s+(?:the\s+)?(?:tmux\s+)?sessions/iu;
  assert.deepEqual(strings.filter((text) => ALL.test(text)), []);
  assert.equal(ALL.test('Lists all sessions'), true, 'the scan finds a known case');
});

test('a text node has no action: no menu is bound to a text, note or problem row; the waiting row has the cancel button, a session row (excluded or not) has attach, resume, end and remove, and a VM or user row has resume all', () => {
  const manifest = JSON.parse(readFileSync(join(process.cwd(), 'package.json'), 'utf8')) as { contributes: { menus: Record<string, { command: string; when?: string }[]> } };
  const onRows = Object.values(manifest.contributes.menus).flat().filter((one) => /viewItem/u.test(one.when ?? '') && /coai\.sessions/u.test(one.when ?? ''));

  assert.deepEqual(onRows.map((one) => [one.command, one.when]), [
    ['coai.cancelSessionsWait', 'view == coai.sessions && viewItem == coai.waiting'],
    ['coai.attachSession', 'view == coai.sessions && viewItem =~ /^coai\\.session/'],
    ['coai.resumeSession', 'view == coai.sessions && viewItem =~ /^coai\\.session/'],
    ['coai.excludeSession', 'view == coai.sessions && viewItem == coai.session'],
    ['coai.includeSession', 'view == coai.sessions && viewItem == coai.session.excluded'],
    ['coai.endSession', 'view == coai.sessions && viewItem =~ /^coai\\.session/'],
    ['coai.removeSession', 'view == coai.sessions && viewItem =~ /^coai\\.session/'],
    ['coai.resumeAllSessions', 'view == coai.sessions && viewItem =~ /^coai\\.(vm|user)$/'],
  ]);
  assert.equal(/viewItem\s*==\s*coai\.(?:text|note|problem)/u.test('viewItem == coai.text'), true, 'the scan finds a known case');
});

test('a saved command is read into the start of the session: claude with its folder and id, none for an attach, other for any other program', () => {
  const claude = entry({ id: 't-5', name: 'five', command: "tmux new-session -A -s five -c '/srv/app' -- claude --resume 123e4567-e89b-12d3-a456-426614174000", dependsOn: ['prod'] });
  const plain = entry({ id: 't-6', name: 'six', command: 'tmux attach -t six', dependsOn: ['prod'] });
  const other = entry({ id: 't-7', name: 'seven', command: 'tmux new-session -A -s seven bash', dependsOn: ['prod'] });
  const [user] = tree(treeOf([HOST, claude, plain, other])).vms[0]?.users ?? [];
  const byName = Object.fromEntries(sessionsOf(user as UserNode).map((one) => [one.name, one.saved]));

  assert.deepEqual(byName, {
    five: { kind: 'claude', folder: '/srv/app', resume: '123e4567-e89b-12d3-a456-426614174000' },
    six: { kind: 'none' },
    seven: { kind: 'other' },
  });
});

test('"open in this window" is the terminal that creds titled for the host entry and the session: the answer\'s name, with or without a folder in the title', () => {
  const open = (names: readonly string[]): string | undefined => {
    const [user] = tree(treeOf([HOST, SESSION], FOLDERS, names)).vms[0]?.users ?? [];

    return sessionsOf(user as UserNode)[0]?.state;
  };

  assert.equal(open(['Creds SSH: vms / prod [claude-1]']), 'open-here');
  assert.equal(open(['Creds SSH: prod [claude-1]']), 'open-here');
  assert.equal(open(['Creds SSH: vms / prod [other]']), 'not-known');
  assert.equal(open(['Creds SSH: vms / xprod [claude-1]']), 'not-known', 'an entry whose name only ends like the host');
  assert.equal(open(['Creds: prod / claude-1']), 'not-known', 'the old name shape is no creds terminal any more');
  assert.equal(open(['bash']), 'not-known');
});

// ── The saved record in coai's own storage (owner decision 2026-12-12, option b) ────────────────────────────────────────────────────────────────────────────────

const REC: SavedRecord = { hostEntryId: 'h-1', sessionName: 'mine', hostName: 'prod', user: 'deploy' };
const withRecords = (entries: unknown, records: readonly SavedRecord[], openTerminals?: readonly string[]): TreeResult => buildSessionsTree({ entries, folders: FOLDERS, openTerminals, records });

test('a record is a session under the VM of its host entry, with the user of that entry; it is a coai record that starts Claude Code in a new session', () => {
  const result = tree(withRecords([HOST], [REC]));

  assert.deepEqual(result.vms.map((vm) => vm.label), ['prod']);
  const [user] = result.vms[0]?.users ?? [];
  assert.equal(user?.label, 'deploy');
  const [leaf] = sessionsOf(user as UserNode);
  assert.deepEqual([leaf?.name, leaf?.id, leaf?.source, leaf?.hostEntryId, leaf?.terminal, leaf?.saved], ['mine', 'record:h-1/mine', 'coai', 'h-1', 'prod [mine]', { kind: 'claude' }]);
});

test('a record is de-duplicated against an entry of creds by (host entry id, session name): one row, from creds, marked as in both', () => {
  const twin = { ...REC, sessionName: 'claude-1' };
  const result = tree(withRecords([HOST, SESSION], [twin, REC]));

  const leaves = result.vms.flatMap((vm) => vm.users.flatMap(sessionsOf));
  assert.deepEqual(leaves.map((one) => [one.name, one.source, one.entryId]).sort(), [['claude-1', 'both', 't-1'], ['mine', 'coai', '']]);
});

test('the same session name on another host is another session', () => {
  const stage = entry({ id: 'h-2', name: 'stage', kind: 'ssh', user: 'deploy' });
  const result = tree(withRecords([HOST, stage, SESSION], [{ ...REC, hostEntryId: 'h-2', hostName: 'stage', sessionName: 'claude-1' }]));

  assert.deepEqual(result.vms.flatMap((vm) => vm.users.flatMap(sessionsOf)).map((one) => `${one.vm}/${one.name}/${one.source}`).sort(), ['prod/claude-1/creds', 'stage/claude-1/coai']);
});

test('records are shown when creds lists nothing, no session, or not their host: the host name of the record is the label, and nothing is dropped', () => {
  for (const entries of [[], [HOST], [entry({ id: 'x-9', name: 'plain', kind: 'password' })]]) {
    const result = tree(withRecords(entries, [REC]));
    const leaves = result.vms.flatMap((vm) => vm.users.flatMap(sessionsOf));

    assert.deepEqual(leaves.map((one) => [one.vm, one.name]), [['prod', 'mine']], JSON.stringify(entries));
  }
});

test('an unreadable answer of creds keeps its sentence AND the records; a state is read from the open terminals as for any session', () => {
  const unreadable = withRecords('not a list', [REC]);

  assert.equal(unreadable.kind, 'tree');
  assert.equal(unreadable.kind === 'tree' && unreadable.notice, UNREADABLE_SENTENCE);
  assert.equal(tree(unreadable).vms[0]?.users[0]?.sessions.length, 1);
  const open = tree(withRecords([HOST], [REC], ['Creds SSH: prod [mine]']));
  assert.equal(open.vms[0]?.users[0] === undefined ? '' : sessionsOf(open.vms[0].users[0])[0]?.state, 'open-here');
});

test('with no records the tree is what it was: the same result, record for record', () => {
  assert.deepEqual(buildSessionsTree({ entries: [HOST, SESSION], folders: FOLDERS, openTerminals: undefined, records: [] }), buildSessionsTree({ entries: [HOST, SESSION], folders: FOLDERS, openTerminals: undefined }));
});

test('a record that holds a Claude session id is a row that carries it (the row\'s claudeSessionId, apart from the saved command); one with none carries none; a session in both keeps the id of the record and the saved command of the creds entry', () => {
  const held = tree(withRecords([HOST], [{ ...REC, claudeSessionId: '123e4567-e89b-12d3-a456-426614174000' }, { ...REC, sessionName: 'other' }])).vms.flatMap((vm) => vm.users.flatMap(sessionsOf));

  assert.deepEqual(held.map((one) => [one.name, one.claudeSessionId, one.saved]).sort(), [['mine', '123e4567-e89b-12d3-a456-426614174000', { kind: 'claude' }], ['other', undefined, { kind: 'claude' }]]);
  const both = tree(buildSessionsTree({ entries: [HOST, SESSION], folders: FOLDERS, openTerminals: undefined, records: [{ ...REC, sessionName: 'claude-1', claudeSessionId: '123e4567-e89b-12d3-a456-426614174000' }] })).vms.flatMap((vm) => vm.users.flatMap(sessionsOf));
  assert.deepEqual(both.map((one) => [one.source, one.claudeSessionId]), [['both', '123e4567-e89b-12d3-a456-426614174000']]);
});

test('re-review 8: a record whose host entry creds does not list (a synced record on a machine without that host, a partial list, nothing opened) is a row marked hostMissing; one whose host is listed, or whose list could not be read at all, is not', () => {
  const gone: SavedRecord = { ...REC, hostEntryId: 'h-gone', hostName: 'old-host' };
  const leaves = (result: TreeResult): readonly SessionLeaf[] => tree(result).vms.flatMap((vm) => vm.users.flatMap(sessionsOf));

  assert.deepEqual(leaves(withRecords([HOST], [REC, gone])).map((one) => [one.hostEntryId, one.hostMissing]).sort(), [['h-1', false], ['h-gone', true]]);
  assert.deepEqual(leaves(withRecords([], [REC])).map((one) => one.hostMissing), [true], 'nothing is opened to agents here: the host is not found');
  assert.deepEqual(leaves(withRecords('not a list', [REC])).map((one) => one.hostMissing), [false], 'a list that could not be read says nothing about the host');
  const [creds] = leaves(treeOf([HOST, SESSION]));
  assert.equal(creds?.hostMissing, false);
});

test('a session in a folder that is named like ONE ssh entry has that host entry\'s id, so the record of the same host and session is the same row (and its Claude id is on it)', () => {
  const folderHost = entry({ id: 'h-9', name: 'prod-vm', kind: 'ssh', user: 'deploy', folder: 'vms' });
  const inFolder = entry({ id: 't-9', name: 'in folder', command: 'tmux new -As claude-1', folder: 'prod-vm', user: 'alice' });
  const id = '123e4567-e89b-12d3-a456-426614174000';
  const record: SavedRecord = { hostEntryId: 'h-9', sessionName: 'claude-1', hostName: 'prod-vm', user: 'deploy', claudeSessionId: id };

  const leaves = tree(withRecords([folderHost, inFolder], [record])).vms.flatMap((vm) => vm.users.flatMap(sessionsOf));

  assert.deepEqual(leaves.map((one) => [one.name, one.source, one.hostEntryId, one.claudeSessionId]), [['claude-1', 'both', 'h-9', id]], 'one row for the target, carrying the saved id');
  const twin = tree(withRecords([folderHost, entry({ ...folderHost, id: 'h-10' }), inFolder], [record])).vms.flatMap((vm) => vm.users.flatMap(sessionsOf));
  assert.ok(twin.every((one) => one.hostEntryId !== 'h-9' || one.source === 'coai'), 'two ssh entries with that name: no host is guessed for the creds row');
});

test('the id of a waiting row is read back as the id of its call; a row that is not a waiting row has none', () => {
  const rows = viewItems([{ id: 7, tool: 'creds_exec', phase: 'consent' }, { id: 12, tool: 'creds_run', phase: 'queued' }], { kind: 'failed', sentence: 'x', hint: '', records: undefined });

  const waits = rows.filter((row) => row.contextValue === 'coai.waiting');
  assert.deepEqual(waits.map((row) => waitingCallOf(row)), [7, 12], 'what the row says is the call that the button cancels');
  assert.equal(waitingCallOf(rows.find((row) => row.contextValue === 'coai.problem')), undefined);
  assert.equal(waitingCallOf({ id: 'waiting:x' }), undefined);
  assert.equal(waitingCallOf(undefined), undefined);
});

test('uniqueByName: the one entry that has the name, and nothing when none or several have it (no host is guessed)', () => {
  const hosts = [{ id: 'h-1', name: 'prod' }, { id: 'h-2', name: 'stage' }, { id: 'h-3', name: 'dup' }, { id: 'h-4', name: 'dup' }];

  assert.equal(uniqueByName(hosts, 'prod')?.id, 'h-1');
  assert.equal(uniqueByName(hosts, 'dup'), undefined, 'two entries of one name');
  assert.equal(uniqueByName(hosts, 'none'), undefined);
  assert.equal(uniqueByName([], 'prod'), undefined);
});

test('SESSIONS-10: a saved command with a quote that never closes is a text row with the reason and no action; text that is no tmux command at all is not a row; "echo tmux new" is not a session', () => {
  const broken = entry({ id: 't-7', name: 'broken', command: 'tmux new -s work "claude', dependsOn: ['prod'] });
  const unrelated = entry({ id: 't-8', name: 'unrelated', command: 'echo "no tmux here', dependsOn: ['prod'] });
  const echoed = entry({ id: 't-9', name: 'echoed', command: 'echo tmux new -s work claude', dependsOn: ['prod'] });
  const result = tree(treeOf([HOST, SESSION, broken, unrelated, echoed]));

  const leaves = result.vms.flatMap((vm) => vm.users.flatMap((user) => user.sessions));
  assert.deepEqual(leaves.filter((one) => one.kind === 'session').map((one) => (one as SessionLeaf).name), ['claude-1']);
  assert.deepEqual(leaves.filter((one) => one.kind === 'text').map((one) => [(one as TextLeaf).label, (one as TextLeaf).reason.includes('not closed')]), [['broken', true]]);
});

test('SESSIONS-12: two creds entries that save the same host and tmux session are both marked by the record of that session, and both carry its Claude session id; no row of the record is left over', () => {
  const id = '123e4567-e89b-12d3-a456-426614174000';
  const second = entry({ id: 't-2', name: 'attach one', command: 'tmux attach -t claude-1', dependsOn: ['prod'] });
  const other = entry({ id: 't-3', name: 'another session', command: 'tmux new -As elsewhere', dependsOn: ['prod'] });

  const rows = tree(buildSessionsTree({ entries: [HOST, SESSION, second, other], folders: FOLDERS, openTerminals: undefined, records: [{ ...REC, sessionName: 'claude-1', claudeSessionId: id }] })).vms.flatMap((vm) => vm.users.flatMap(sessionsOf));

  assert.deepEqual(rows.map((one) => [one.id, one.source, one.claudeSessionId]).sort(), [
    ['session:t-1', 'both', id],
    ['session:t-2', 'both', id],
    ['session:t-3', 'creds', undefined],
  ], 'the second entry is the same session as the first, so the record marks it too');
});

// ── SESSIONS-4: a terminal title is not a host entry id ────────────────────────────────────────────────────────────────────────────────────────────────────────

test('SESSIONS-4: two host entries with the same name and a session of the same name are told apart by the folder in the title; only the one whose folder is in the title is open here', () => {
  const staging = entry({ id: 'h-s', name: 'prod', kind: 'ssh', user: 'deploy', folder: 'staging' });
  const live = entry({ id: 'h-l', name: 'prod', kind: 'ssh', user: 'deploy', folder: 'live' });
  const records: SavedRecord[] = [{ hostEntryId: 'h-s', sessionName: 'work', hostName: 'prod' }, { hostEntryId: 'h-l', sessionName: 'work', hostName: 'prod' }];
  const openOf = (titles: readonly string[]): [string, string][] =>
    tree(buildSessionsTree({ entries: [staging, live], folders: [], openTerminals: titles, records })).vms.flatMap((vm) => vm.users.flatMap(sessionsOf)).map((one): [string, string] => [one.hostEntryId, one.state]).sort();

  assert.deepEqual(openOf(['Creds SSH: staging / prod [work]']), [['h-l', 'not-known'], ['h-s', 'open-here']], 'the staging terminal is the staging row\'s only');
  assert.deepEqual(openOf(['Creds SSH: live / prod [work]']), [['h-l', 'open-here'], ['h-s', 'not-known']]);
  assert.deepEqual(openOf(['Creds SSH: prod [work]']), [['h-l', 'not-known'], ['h-s', 'not-known']], 'a title with no folder names neither host entry: not known, never open for both');
  assert.deepEqual(openOf(['Creds SSH: staging / prod [work]', 'Creds SSH: live / prod [work]']), [['h-l', 'open-here'], ['h-s', 'open-here']], 'both terminals open: both rows are open');
});

test('SESSIONS-4: a title that cannot be told from another host entry\'s (hosts that are not listed, so their folders are not known) leaves both rows "not known"; a host entry that is alone with its name is open by the plain title match as before', () => {
  const records: SavedRecord[] = [{ hostEntryId: 'h-s', sessionName: 'work', hostName: 'prod' }, { hostEntryId: 'h-l', sessionName: 'work', hostName: 'prod' }];
  const states = (entries: readonly unknown[], open: readonly string[]): string[] =>
    tree(buildSessionsTree({ entries, folders: [], openTerminals: open, records })).vms.flatMap((vm) => vm.users.flatMap(sessionsOf)).map((one) => one.state);

  assert.deepEqual(states([entry({ id: 'x', name: 'unrelated', kind: 'ssh' })], ['Creds SSH: staging / prod [work]']), ['not-known', 'not-known']);
  const alone = entry({ id: 'h-s', name: 'prod', kind: 'ssh', folder: 'staging' });
  assert.deepEqual(tree(buildSessionsTree({ entries: [alone], folders: [], openTerminals: ['Creds SSH: staging / prod [work]'], records: [records[0] as SavedRecord] })).vms.flatMap((vm) => vm.users.flatMap(sessionsOf)).map((one) => one.state), ['open-here']);
});

test('a saved session is not "open here" because of the terminal of another host entry of the same name whose session is not saved', () => {
  const eu = entry({ id: 'h-eu', name: 'prod', kind: 'ssh', folder: 'eu' });
  const us = entry({ id: 'h-us', name: 'prod', kind: 'ssh', folder: 'us' });
  const states = (title: string): string[] =>
    tree(buildSessionsTree({ entries: [eu, us], folders: [], openTerminals: [title], records: [{ hostEntryId: 'h-eu', sessionName: 'work', hostName: 'prod' }] })).vms.flatMap((vm) => vm.users.flatMap(sessionsOf)).map((one) => one.state);

  assert.deepEqual(states('Creds SSH: us / prod [work]'), ['not-known']);
  assert.deepEqual(states('Creds SSH: eu / prod [work]'), ['open-here']);
});

test('the row of a call that waits for the creds MCP to start says that nothing was asked of the person yet, and can be cancelled like the others', () => {
  const row = viewItems([{ id: 7, tool: 'creds_open_terminal', phase: 'starting' }], { kind: 'failed', sentence: 'x', hint: '' }).find((one) => waitingCallOf(one) === 7);

  assert.equal(row?.label, 'Waiting for creds to start');
  assert.equal(row?.contextValue, 'coai.waiting');
});

// ── READER-5 and 6 ────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

test('READER-5: a session in a folder that resolves to one host entry is under the user of that host entry; its own user still wins', () => {
  const folderHost = entry({ id: 'h-9', name: 'prod-vm', kind: 'ssh', user: 'deploy', folder: 'vms' });
  const bare = entry({ id: 't-9', name: 'bare', command: 'tmux new -As claude-1', folder: 'prod-vm' });
  const own = entry({ id: 't-10', name: 'own', command: 'tmux new -As claude-2', folder: 'prod-vm', user: 'alice' });
  const [vm] = tree(treeOf([folderHost, bare, own])).vms;

  assert.deepEqual(vm?.users.map((user) => [user.label, user.known]).sort(), [['alice', true], ['deploy', true]]);
});

test('READER-6: an answer whose elements are all unreadable still says so, with no session row; an empty list says what it said', () => {
  const none = treeOf([7]);

  assert.equal(none.kind, 'no-sessions');
  assert.match(none.kind === 'no-sessions' ? none.sentence : '', /1 entry could not be read/u);
  const some = treeOf([HOST, 7, 8]);
  assert.match(some.kind === 'no-sessions' ? some.sentence : '', /creds lists 3 entries, and none that could be read is a saved tmux session.*2 entries could not be read/u);
  const withRecord = withRecords([HOST, 7], [REC]);
  assert.equal(tree(withRecord).unreadable, 1, 'with a record shown, the tree itself carries the count');
  assert.doesNotMatch((treeOf([HOST]) as { sentence: string }).sentence, /could not be read/u, 'the control: no skipped entry says nothing of it');
});

test('a saved command with a tmux socket of its own (-L or -S) is a text row with no action: an attach would go to the default server', () => {
  for (const options of ['-L side', '-S /tmp/side.sock', '-Lside']) {
    const text = JSON.stringify(tree(treeOf([HOST, { ...SESSION, command: `tmux ${options} new -s work claude` }])));

    assert.match(text, /tmux server of its own/u, options);
    assert.doesNotMatch(text, /"kind":"session"/u, options);
  }
  assert.equal(readTmux('tmux -f /etc/tmux.conf new -s work claude').kind, 'named', 'the control: another option of tmux changes nothing');
});
