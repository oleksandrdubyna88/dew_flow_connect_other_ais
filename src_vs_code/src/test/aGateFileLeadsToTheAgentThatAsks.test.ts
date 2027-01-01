import assert from 'node:assert/strict';
import { test } from 'node:test';
import { textCopier } from '../copyText';
import { type GateSession, gateSession, goToGateSession } from '../gateSession';
import { type GateRow, gatesBody, readGates } from '../gatesList';
import type { SavedRecord } from '../sessionRecords';
import type { LocalHere } from '../sessionsLocal';
import { rowAsked } from '../sessionRowAsked';
import { DomDocument } from './pageDom';

/**
 * Issue #1254: several agents work at once and one of them asks at a gate. A miss sends the person to another agent, where they talk about a file that agent never drew, so nothing here may guess.
 */

const CONVERSATION = '11111111-2222-3333-4444-555555555555';
const OTHER = '99999999-2222-3333-4444-555555555555';
const MACHINE = '0a0a0a0a';
const WINDOWS: LocalHere = { machine: MACHINE, host: '0b0b0b0b', hostLabel: 'pc', window: { kind: 'windows', system32: 'C:\\Windows\\System32' }, home: 'C:\\home' };
const WSL: LocalHere = { ...WINDOWS, window: { kind: 'wsl', distro: 'Ubuntu' }, home: '/home/me' };
const UBUNTU = { key: 'wsl:Ubuntu', label: 'WSL: Ubuntu' };
const SERVER = { key: 'server:me@rose.example:22', label: 'plants / rose' };

const file = (over: Partial<GateRow> = {}): GateRow => ({
  fileId: 'abc123.design-1', gate: 'design', repo: '/work/garden', branch: 'feat/plants', title: 'Where the plants live', created: '2026-12-30T10:00:00Z', state: 'waiting', path: '/p/gate.html', sha256: 'a'.repeat(64),
  pageScriptHash: `sha256-${'A'.repeat(43)}=`, frameScriptHash: `sha256-${'B'.repeat(43)}=`, cards: [], recommended: 'v1', ...over,
});
const saved = (sessionName: string, over: Partial<SavedRecord> = {}): SavedRecord => ({ hostEntryId: `wsl:${MACHINE}:Ubuntu`, sessionName, hostName: 'WSL: Ubuntu', ...over });
const rose = (sessionName: string, over: Partial<SavedRecord> = {}): SavedRecord => saved(sessionName, { hostEntryId: 'entry-1', hostName: 'rose', ...over });
const nameFor = (row: GateRow, records: readonly SavedRecord[], here = WINDOWS): string | undefined => gateSession(row, records, here)?.name;

test('the conversation says which session asks, also an earlier one; the stored name is taken only when no saved session holds it', () => {
  const row = file({ side: UBUNTU, terminal: 'work', caller: CONVERSATION });

  // Renamed from "work" to "design", and "work" is another agent now.
  const renamed = [saved('design', { claudeSessionId: CONVERSATION }), saved('work', { claudeSessionId: OTHER })];
  assert.equal(nameFor(row, renamed), 'design');
  assert.equal(nameFor(row, [saved('design', { claudeSessionId: OTHER, earlier: [CONVERSATION] })]), 'design');
  assert.equal(nameFor(file({ side: UBUNTU, caller: CONVERSATION.toUpperCase() }), renamed), 'design', 'an older file says only the conversation');

  assert.equal(nameFor(row, []), 'work');
  assert.equal(nameFor(row, [saved('one', { claudeSessionId: CONVERSATION }), saved('two', { claudeSessionId: CONVERSATION })]), 'work', 'two sessions of one conversation: neither is taken by guess');
  assert.equal(nameFor(file({ side: UBUNTU }), [saved('one')]), undefined, 'a session without a conversation is not that of a file without one');
  assert.equal(nameFor(file({ side: UBUNTU, terminal: 'a\nb' }), []), undefined);
});

test('only the saved sessions of the file\'s own side count', () => {
  const held = { claudeSessionId: CONVERSATION };
  const asks = (side: GateRow['side'], record: SavedRecord, here = WINDOWS): string | undefined => nameFor(file({ caller: CONVERSATION, ...(side === undefined ? {} : { side }) }), [record], here);

  assert.equal(asks(UBUNTU, saved('s', held)), 's');
  assert.equal(asks(undefined, saved('s', held), WSL), 's', 'the window of the distro itself');
  assert.equal(asks(SERVER, rose('s', held)), 's');

  assert.equal(asks({ key: 'wsl:Debian', label: 'WSL: Debian' }, saved('s', held)), undefined);
  assert.equal(asks(UBUNTU, saved('s', { ...held, hostEntryId: 'wsl:0c0c0c0c:Ubuntu' })), undefined, 'the same distro name on another PC');
  assert.equal(asks(SERVER, saved('s', held)), undefined);
  assert.equal(asks({ key: 'server:me@lily.example:22', label: 'lily' }, rose('s', held)), undefined);
  assert.equal(asks(undefined, saved('s', held)), undefined, 'Windows itself runs no tmux');
});

/** What one press of "Go to" did. */
async function pressed(session: GateSession, titles: readonly string[], clipboard = true): Promise<string[]> {
  const did: string[] = [];
  await goToGateSession('abc123.design-1', session, {
    copier: textCopier({
      writeText: (text) => { did.push(`copied ${text}`); return clipboard ? Promise.resolve() : Promise.reject(new Error('held')); },
      say: (message) => { did.push(`bar: ${message}`); return { dispose: () => undefined }; },
    }),
    terminals: () => titles.map((name, at) => ({ name, show: () => { did.push(`show ${at}`); } })),
    attach: (record) => { did.push(`attach ${record.hostEntryId}/${record.sessionName}`); },
    say: (sentence) => { did.push(`say: ${sentence}`); },
  });

  return did;
}

test('"Go to" copies the number, then shows the one terminal of that side, attaches the saved session, or says why it does neither', async () => {
  const session = gateSession(file({ side: UBUNTU, terminal: 'work' }), [saved('work')], WINDOWS)!;
  const title = 'coai local: WSL: Ubuntu [work]';
  const wrongSides = ['coai local: WSL: Debian [work]', 'Creds SSH: plants / rose [work]', 'work', 'coai local: WSL: Ubuntu [work2]'];

  assert.deepEqual(await pressed(session, [...wrongSides, title]), ['copied abc123.design-1', 'bar: Copied abc123.design-1. Paste it into “work”.', 'show 4']);
  assert.deepEqual((await pressed(session, wrongSides)).slice(2), [`attach wsl:${MACHINE}:Ubuntu/work`]);
  assert.deepEqual((await pressed(session, [title, title])).slice(1), ['bar: Copied abc123.design-1.', 'say: 2 terminals of “work” are open in this window, so coai does not choose one. Copied abc123.design-1.'],
    'two fitting terminals: none is shown, and nothing is attached beside them');

  const unsaved = gateSession(file({ side: SERVER, terminal: 'work' }), [], WINDOWS)!;
  assert.deepEqual((await pressed(unsaved, ['Creds SSH: rose [work]', 'Creds SSH: plants / rose [work]'])).slice(2), ['show 1']);
  assert.deepEqual((await pressed(unsaved, [])).slice(2), ['say: “work” is not open in this window and is not in Saved Sessions. Copied abc123.design-1.']);
});

test('a clipboard that refuses is said, and does not stop the way', async () => {
  const session = gateSession(file({ side: UBUNTU, terminal: 'work' }), [], WINDOWS)!;
  const failed = 'The number could not be copied. It is abc123.design-1.';

  assert.deepEqual((await pressed(session, ['coai local: WSL: Ubuntu [work]'], false)).slice(1), [`bar: ${failed}`, 'show 0']);
  assert.deepEqual((await pressed(session, [], false)).slice(2), [`say: “work” is not open in this window and is not in Saved Sessions. ${failed}`]);
});

test('the attach command finds the row of a named session also when the view was never shown', async () => {
  let read = false;
  const controller = { rowKeyOf: (host: string, name: string) => (read ? `record:${host}/${name}` : undefined), items: () => { read = true; return Promise.resolve([]); } };

  assert.deepEqual(await rowAsked(controller, { hostEntryId: 'h', sessionName: 's' }), { id: 'record:h/s' });
  const row = { id: 'session:1', hostEntryId: undefined };
  assert.equal(await rowAsked(controller, row), row, 'a row of the view stays what it is');
});

test('the files stand under the terminal that asks: newest first, the side only for two of one name, the unknown ones last', () => {
  const at = (fileId: string, hour: number, over: Partial<GateRow>): GateRow => file({ fileId, title: fileId, created: `2026-12-30T${hour}:00:00Z`, ...over });
  const files = [at('a', 11, { terminal: 'main' }), at('b', 15, {}), at('c', 14, { terminal: 'work' }), at('d', 13, { terminal: 'main' })];
  const other = { side: UBUNTU, rows: [at('e', 12, { side: UBUNTU, terminal: 'main' })] };
  const drawn = (rows: GateRow[]): string[] => new DomDocument(gatesBody({ kind: 'rows', rows }, 'design', [other], (row) => row.terminal))
    .querySelectorAll('.gate-terminal, .subject').map((one) => one.textContent.replace(/\s+/g, ' ').trim());

  assert.deepEqual(drawn(files), ['>_work', 'c', '>_main· here', 'd', 'a', '>_main· WSL: Ubuntu', 'e', '?Terminal not known', 'b']);
  assert.deepEqual(drawn([at('c', 14, { terminal: 'work' })]), ['>_work', 'c', '>_main', 'e']);

  const plain = gatesBody({ kind: 'rows', rows: files }, 'design');
  assert.ok(!plain.includes('gate-terminal') && !plain.includes('Waiting for you'), 'with no terminal known there is no heading at all');
});

test('the listing of an older server says neither, and what is no text is not taken', () => {
  const rows = (over: object): readonly GateRow[] => {
    const read = readGates(0, JSON.stringify({ files: [{ ...file(), ...over }] }));
    return read.kind === 'rows' ? read.rows : [];
  };
  assert.deepEqual(rows({ terminal: 'work', caller: CONVERSATION }).map((one) => [one.terminal, one.caller]), [['work', CONVERSATION]]);
  assert.deepEqual(rows({ terminal: 7, caller: null }).map((one) => ['terminal' in one, 'caller' in one]), [[false, false]]);
});
