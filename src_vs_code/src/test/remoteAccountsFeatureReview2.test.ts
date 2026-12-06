import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import test from 'node:test';
import { agyBlockApplied, agyBlocksInMemory, agyFailureOf } from '../remoteAccountsAgyBlocks';
import { readAccounts } from '../remoteAccountsReply';
import type { AccountsRead } from '../remoteAccountsReply';
import type { HostMemory } from '../remoteAccountsRound';
import { ACCOUNTS_SKIP_AGY } from '../remoteAccountsScript';
import { tableModel } from '../remoteAccountsTable';
import { GOOD_LINES, NOW as PARSER_NOW, frame, ok, readOf } from './accountsFrames';
import { inputOf, memoryOf, seen } from './accountsTableFixtures';
import { EVERY_ROUND, USAGE_READ, claudeFound, roundOf, world } from './roundFakes';

/**
 * The review of the accounts feature, round 2 (2026-12-02), findings 0, 1 and 3: a vendor reply that is turned into `unreadable credential-shape` keeps the warning of its
 * folder (0); an agy reply with a validated quota failure whose email the credential net trips still records the per-version block, in both paths that record one (1);
 * after a follow-up usage call the place keeps the first call's duration with the first call's time (3). Finding 4 (the split of three long test files) has no test of its own.
 */

type Reading = Extract<AccountsRead, { kind: 'read' }>;

const WARN = '/home/a/.local/bin';
const SHAPED_MAIL = `${'a'.repeat(45)}@example.test`;
const X = 'x@example.test';

/** The account line of each vendor in the good reply: the one a test swaps for an address that the credential net trips. */
const ACCOUNT_LINE = { claude: ':email someone@example.com', codex: ':account cox@example.test', agy: ':account agy@example.test' } as const;
const KEY = { claude: ':email', codex: ':account', agy: ':account' } as const;

/** The first mode's good reply with one vendor's address replaced by one the net trips, and (when given) the warning after that vendor's `found` line. */
function shapedReply(vendor: keyof typeof ACCOUNT_LINE, warn?: string): string {
  assert.ok(GOOD_LINES.includes(ACCOUNT_LINE[vendor]), `the good reply has no line ${ACCOUNT_LINE[vendor]}`);

  return frame(...GOOD_LINES.flatMap((line) => {
    if (line === ACCOUNT_LINE[vendor]) {
      return [`${KEY[vendor]} ${SHAPED_MAIL}`];
    }

    return line === `COAI-VENDOR ${vendor} found` && warn !== undefined ? [line, `:unsafe-path ${warn}`] : [line];
  }));
}

const parse = (stdout: string): Reading => readOf(readAccounts(ok(stdout), 'no-claude-usage', PARSER_NOW));

// ───────────────── finding 0: the warning of a folder survives `unreadable credential-shape` ─────────────────

test('RR2-0: a vendor reply turned into unreadable credential-shape keeps the sanitised :unsafe-path; a path in the shape of a credential keeps it as null; none keeps no field', () => {
  for (const vendor of ['claude', 'codex', 'agy'] as const) {
    assert.equal(parse(shapedReply(vendor))[vendor].state, 'unreadable', `${vendor}: the fixture is not rejected by the net`);
    const warned = parse(shapedReply(vendor, WARN))[vendor];
    assert.ok(warned.state === 'unreadable' && warned.why === 'credential-shape' && warned.unsafePath === WARN, `${vendor}: ${JSON.stringify(warned)}`);
    const dash = parse(shapedReply(vendor, '-'))[vendor];
    assert.ok(dash.state === 'unreadable' && dash.unsafePath === null, `${vendor}: a dash`);
    const pathShaped = parse(shapedReply(vendor, `/${'M4RK'.repeat(10)}`))[vendor];
    assert.ok(pathShaped.state === 'unreadable' && pathShaped.unsafePath === null, `${vendor}: a path in the shape of a credential is not shown`);
    const none = parse(shapedReply(vendor))[vendor];
    assert.ok(none.state === 'unreadable' && !('unsafePath' in none), `${vendor}: a warning where there is none`);
    assert.ok(!JSON.stringify(warned).includes(SHAPED_MAIL), `${vendor}: a value that looked like a credential was kept`);
  }
});

test('RR2-0: the row of an unreadable credential-shaped vendor says the warning of its folder — with the path, or the generic words when the path is not shown', () => {
  const rowsOf = (path: string | null | undefined) => tableModel(inputOf({
    hosts: ['a'],
    memory: memoryOf(['a', seen({
      kind: 'read',
      claude: { state: 'unreadable', why: 'credential-shape', ...(path === undefined ? {} : { unsafePath: path }) },
      codex: { state: 'unreadable', why: 'credential-shape', ...(path === undefined ? {} : { unsafePath: path }) },
      agy: { state: 'unreadable', why: 'credential-shape', ...(path === undefined ? {} : { unsafePath: path }) },
      jqMissing: undefined,
    }, 1)]),
  })).blocks[0]?.rows ?? [];
  assert.equal(rowsOf(undefined).length, 3, 'a row for each vendor');
  assert.deepEqual(rowsOf(undefined).map((row) => row.warning), [null, null, null]);
  assert.deepEqual(rowsOf(WARN).map((row) => row.warning), Array(3).fill(`runs as root although ${WARN} is writable by another user`));
  assert.deepEqual(rowsOf(null).map((row) => row.warning), Array(3).fill('runs as root although a folder of its path is writable by another user'));
});

// ───────────────── finding 1: a quota failure whose email tripped the net still blocks ─────────────────

const AGY_FOUND = GOOD_LINES.indexOf('COAI-VENDOR agy found');

/** The first mode's reply with an agy part that has these usage lines, an address that trips the credential net, and (when given) a version line. */
const agyReply = (usage: readonly string[], version: string | null = '1.5.12'): string =>
  frame(...GOOD_LINES.slice(0, AGY_FOUND), 'COAI-VENDOR agy found', ...(version === null ? [] : [`:version ${version}`]), ':sign-in-file present', `:account ${SHAPED_MAIL}`, ...usage);

const readAs = (stdout: string): AccountsRead => readAccounts(ok(stdout), 'no-claude-usage', PARSER_NOW);

test('RR2-1: an agy reply with a validated quota failure and an email the net trips carries the failure and the strictly parsed version, and no value of the reply', () => {
  const cases: readonly (readonly [string, string, string])[] = [
    ['a model turn', 'COAI-USAGE agy failed model-call', 'model-call'],
    ['a timeout', 'COAI-USAGE agy failed timeout', 'timeout'],
    ['an error', 'COAI-USAGE agy failed error', 'error'],
    ['no quota row a version knows', 'COAI-USAGE agy read', 'format'],
  ];
  for (const [name, line, why] of cases) {
    const agy = parse(agyReply([line])).agy;
    assert.ok(agy.state === 'unreadable', name);
    assert.deepEqual(agy.quotaFailure, { version: '1.5.12', usage: { state: 'failed', why } }, name);
    assert.ok(!JSON.stringify(agy).includes(SHAPED_MAIL), `${name}: the email was kept`);
  }
  const noVersion = parse(agyReply(['COAI-USAGE agy failed model-call'], null)).agy;
  assert.ok(noVersion.state === 'unreadable' && noVersion.quotaFailure?.version === null, 'a version that was not named is null, never guessed');
});

test('RR2-1: an unreadable agy side carries a failure only when the reply HAD one — figures and a skip carry none, a usage value that trips the net is not judged, no-jq blocks nothing', () => {
  const figures = parse(agyReply(['COAI-USAGE agy read', ...GOOD_LINES.slice(GOOD_LINES.indexOf('COAI-USAGE agy read') + 1)])).agy;
  assert.ok(figures.state === 'unreadable' && figures.quotaFailure === undefined, 'figures');
  const skipped = parse(agyReply(['COAI-USAGE agy skipped'])).agy;
  assert.ok(skipped.state === 'unreadable' && skipped.quotaFailure === undefined, 'a skip');
  const shapedQuota = parse(agyReply(['COAI-USAGE agy read', `:quota gemini weekly ${'9'.repeat(45)} 1795506120`])).agy;
  assert.ok(shapedQuota.state === 'unreadable' && shapedQuota.quotaFailure === undefined, 'a usage value that looks like a credential is not judged');
  const noJqRead = readAs(frame('COAI-JQ missing apt-get', 'COAI-VENDOR claude absent', 'COAI-VENDOR codex absent', 'COAI-VENDOR agy found', ':version 1.5.12', ':sign-in-file present', `:account ${SHAPED_MAIL}`, 'COAI-USAGE agy failed no-jq'));
  const noJq = readOf(noJqRead).agy;
  assert.ok(noJq.state === 'unreadable', `the no-jq frame is read, and its agy side is unreadable: ${JSON.stringify(noJq)}`);
  assert.deepEqual(noJq.quotaFailure, { version: '1.5.12', usage: { state: 'failed', why: 'no-jq' } }, 'the agy side carries the no-jq failure');
  assert.equal(agyFailureOf(undefined, noJqRead), undefined, 'no-jq blocks nothing');
});

test('RR2-1: the normal path (agyBlockApplied) and the dropped-reply path (agyFailureOf) both record the block from such a reply, at the version the reply named', () => {
  const read = readAs(agyReply(['COAI-USAGE agy failed model-call']));
  const store = agyBlocksInMemory();
  assert.deepEqual(agyBlockApplied(store, 'b', read), { version: '1.5.12', why: 'model-call' });
  assert.deepEqual(store.get('b'), { version: '1.5.12', why: 'model-call' });
  assert.deepEqual(agyFailureOf(undefined, read), { version: '1.5.12', why: 'model-call' });
  assert.deepEqual(agyFailureOf(undefined, readAs(agyReply(['COAI-USAGE agy failed timeout'], null))), { version: '', why: 'timeout' }, 'an unknown version is the empty one, as for a found agy');
});

/** A host whose first reply is what the real parser makes of an agy reply with a failed quota and an address the net trips. */
function shapedHost(store: ReturnType<typeof agyBlocksInMemory>, hold?: () => Promise<void>) {
  const shaped = parse(agyReply(['COAI-USAGE agy failed model-call']));

  return world({
    hosts: ['b'],
    agy: store,
    ...(hold === undefined ? {} : { hold }),
    reply: (_host, mode) => (mode === 'claude-usage' ? claudeFound(X) : { ...shaped, claude: claudeFound(X).claude }),
  });
}

test('RR2-1: a round whose reply has such an agy side blocks the place, and the next round does not ask the quota again', async () => {
  const store = agyBlocksInMemory();
  const w = shapedHost(store);
  const first = await roundOf(w, new Map(), 0);
  assert.deepEqual(store.get('b'), { version: '1.5.12', why: 'model-call' }, 'the model turn was not remembered');
  assert.deepEqual(first.memory.get('b')?.agyBlock, { version: '1.5.12', why: 'model-call' });
  await roundOf(w, first.memory, 1);
  assert.deepEqual(w.calls.filter((call) => call.mode === 'no-claude-usage').map((call) => call.digest), [undefined, ACCOUNTS_SKIP_AGY], 'the quota was asked again');
});

test('RR2-1: a dropped reply (a Stop during the call) of such an agy side still records the block', async () => {
  let release: () => void = () => undefined;
  let opened: () => void = () => undefined;
  const gate = new Promise<void>((resolve) => { release = resolve; });
  const started = new Promise<void>((resolve) => { opened = resolve; });
  const store = agyBlocksInMemory();
  const w = shapedHost(store, () => { opened(); return gate; });
  const running = roundOf(w, new Map(), 0);
  await started;
  w.control.generation += 1;
  release();
  const result = await running;
  assert.deepEqual(store.get('b'), { version: '1.5.12', why: 'model-call' });
  assert.equal(result.memory.get('b')?.reading, undefined, 'the reading was published');
});

// ───────────────── finding 3: the duration stays with the first call's time ─────────────────

test('RR2-3: after a Claude follow-up the place keeps the FIRST call\'s duration beside the first call\'s time, in the memory and in the block the list shows', async () => {
  const w = world({
    hosts: ['b'],
    hold: (_host, mode, self) => { self.control.now += mode === 'claude-usage' ? 7_000 : 300; return undefined; },
    reply: (_host, mode) => (mode === 'claude-usage' ? claudeFound(X, { usage: USAGE_READ, version: '2.1.9' }) : claudeFound(X)),
  });
  const first = w.control.now;
  const result = await roundOf(w, new Map(), 0, 'timer', EVERY_ROUND);
  const memory = result.memory.get('b') as HostMemory;
  assert.equal(memory.reading?.atMs, first + 300, 'the time of the first call');
  assert.equal(memory.reading?.claudeAtMs, first + 7_300, 'the follow-up was read after it');
  assert.equal(memory.tookMs, 300, 'the duration of the follow-up call was written over the first call\'s');
  assert.equal(tableModel(inputOf({ hosts: ['b'], memory: result.memory })).blocks[0]?.tookMs, 300);
});

test('RR2-3: a follow-up that failed leaves the first call\'s duration whole too', async () => {
  const w = world({
    hosts: ['b'],
    hold: (_host, mode, self) => { self.control.now += mode === 'claude-usage' ? 9_000 : 450; return undefined; },
    reply: (_host, mode) => (mode === 'claude-usage' ? 'down' : claudeFound(X)),
  });
  const result = await roundOf(w, new Map(), 0, 'timer', EVERY_ROUND);
  assert.equal(result.memory.get('b')?.tookMs, 450);
});
