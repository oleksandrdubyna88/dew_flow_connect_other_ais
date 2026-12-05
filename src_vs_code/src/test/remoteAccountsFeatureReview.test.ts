import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import test from 'node:test';
import { AGY_BLOCKS_MAX, agyBlocksInMemory } from '../remoteAccountsAgyBlocks';
import type { AccountsRead, AgyUsage } from '../remoteAccountsReply';
import { firstOperandOf } from '../remoteAccountsRound';
import type { HostMemory } from '../remoteAccountsRound';
import { ACCOUNTS_SKIP_AGY } from '../remoteAccountsScript';
import { tableModel } from '../remoteAccountsTable';
import type { Block } from '../remoteAccountsTable';
import { EVERY_ROUND, USAGE_READ, callsOf, claudeFound, foundOf, roundOf, world } from './roundFakes';
import type { Options } from './roundFakes';

/**
 * The review of the accounts feature of 2026-12-01 (findings 2 to 5 of the round and its store): a full store of agy blocks does not make the round ask a place again and again;
 * a quota failure of a reply that is dropped is still kept; the follow-up usage call keeps the first read's time for Codex and agy; an unreadable Claude in the follow-up is a
 * failure of the usage call and not a new account. Findings 0, 1, 6 and 7 are in `remoteAccountsUid0.test.ts`, `remoteHostsWiring.test.ts`, `remoteAccountsRuns*.test.ts`
 * and `remoteAccountsReply.test.ts`.
 */

type Reading = Extract<AccountsRead, { kind: 'read' }>;

const X = 'x@example.test';
const MODEL_CALL: AgyUsage = { state: 'failed', why: 'model-call' };
const withAgy = (usage: AgyUsage): Reading => ({ ...claudeFound(X), agy: { state: 'found', version: '1.5.18', signInFile: true, email: '', usage } });
const withCodex = (read: Reading): Reading => ({ ...read, codex: { state: 'found', version: null, signInFile: true, email: 'cox@example.test', plan: 'prolite', usage: { state: 'failed', why: 'none' } } });

const view = (memory: ReadonlyMap<string, HostMemory>): Block => tableModel({
  hosts: ['b'], memory, standings: [], stopped: false, permission: { given: '2026-11-19T12:00:00Z' }, damaged: undefined, round: { kind: 'idle' }, windows: false,
}).blocks[0] as Block;
const spanOf = (block: Block, tool: 'agy' | 'codex' | 'claude-code'): string | null => block.rows.find((row) => row.tool === tool)?.span ?? null;

/** A store with `AGY_BLOCKS_MAX` places that are blocked, none of them `b`. */
const fullStore = (): ReturnType<typeof agyBlocksInMemory> =>
  agyBlocksInMemory(Object.fromEntries(Array.from({ length: AGY_BLOCKS_MAX }, (_, n) => [`h${n}`, { version: '1', why: 'error' }])));

/** A host whose agy behaves as the script does: with the skip operand `skipped`, without it the quota is what the test says. */
function agyHost(options: Partial<Options> & { readonly quota?: AgyUsage } = {}) {
  const { quota, ...rest } = options;
  const w = world({
    hosts: ['b'],
    ...rest,
    reply: (_host, mode) => {
      if (mode === 'claude-usage') {
        return claudeFound(X);
      }
      const skip = w.calls.filter((call) => call.mode === 'no-claude-usage').at(-1)?.digest === ACCOUNTS_SKIP_AGY;

      return withAgy(skip ? { state: 'skipped' } : (quota ?? MODEL_CALL));
    },
  });

  return w;
}

const firstOperands = (w: ReturnType<typeof world>): readonly (string | undefined)[] => w.calls.filter((call) => call.mode === 'no-claude-usage').map((call) => call.digest);

// ───────────────── finding 2: a full store of blocks ─────────────────

test('FR2: the store says when it is full, and firstOperandOf skips the quota for a place with no block while it is', () => {
  const store = fullStore();
  assert.equal(store.full(), true);
  store.clear('h0');
  assert.equal(store.full(), false, 'a free slot did not end it');
  assert.equal(agyBlocksInMemory().full(), false);
  assert.equal(firstOperandOf(undefined, true), ACCOUNTS_SKIP_AGY);
  assert.equal(firstOperandOf({ version: '1', why: 'error' }, false), ACCOUNTS_SKIP_AGY);
  assert.equal(firstOperandOf(undefined, false), undefined);
  assert.equal(firstOperandOf(undefined), undefined);
});

test('FR2: a place with no block is NOT asked for the quota while the store is full, and the row says why; a free slot asks it again', async () => {
  const store = fullStore();
  const w = agyHost({ agy: store });
  const first = await roundOf(w, new Map(), 0);
  const second = await roundOf(w, first.memory, 1);
  assert.deepEqual(firstOperands(w), [ACCOUNTS_SKIP_AGY, ACCOUNTS_SKIP_AGY], 'a place that cannot be remembered was asked again');
  assert.equal(store.get('b'), undefined);
  assert.equal(second.memory.get('b')?.agyStoreFull, true);
  const said = spanOf(view(second.memory), 'agy') ?? '';
  assert.ok(said.includes(`${AGY_BLOCKS_MAX} hosts`) && said.includes('until one of them is free'), said);
  assert.ok(!said.includes('asked the model'), 'the row blames the model for a skip the store made');
  // a slot is free: the place is asked, fails, and is remembered
  store.clear('h0');
  const third = await roundOf(w, second.memory, 2);
  assert.deepEqual(firstOperands(w), [ACCOUNTS_SKIP_AGY, ACCOUNTS_SKIP_AGY, undefined]);
  assert.deepEqual(store.get('b'), { version: '1.5.18', why: 'model-call' });
  assert.equal(third.memory.get('b')?.agyStoreFull, undefined, 'the flag stayed after the place was asked');
  const fourth = await roundOf(w, third.memory, 3);
  assert.deepEqual(firstOperands(w).at(-1), ACCOUNTS_SKIP_AGY, 'the place that now has a block is skipped by its block');
  assert.equal(fourth.memory.get('b')?.agyStoreFull, undefined, 'a place with its own block does not say the store is full');
  assert.ok((spanOf(view(fourth.memory), 'agy') ?? '').includes('asked the model'));
});

test('FR2: a store with room asks as before', async () => {
  const w = agyHost({ quota: { state: 'read', windows: [{ group: 'gemini', window: '5h', leftPercent: 90, resetsAtMs: null }] } });
  await roundOf(w, new Map(), 0);
  assert.deepEqual(firstOperands(w), [undefined]);
});

// ───────────────── finding 3: a failure of a reply that is dropped is kept ─────────────────

/** A call for `b` that the test holds open, and the way to let it go. */
function held(): { readonly hold: () => Promise<void>; readonly release: () => void; readonly opened: Promise<void> } {
  let release: () => void = () => undefined;
  let opened: () => void = () => undefined;
  const gate = new Promise<void>((resolve) => { release = resolve; });
  const started = new Promise<void>((resolve) => { opened = resolve; });

  return { hold: () => { opened(); return gate; }, release, opened: started };
}

test('FR3: a quota failure of a reply that was dropped (a Stop, a refusal, a closed terminal) is kept, and nothing else of the reply is', async () => {
  const variants: readonly (readonly [string, Partial<Options>, (control: { generation: number; stopped: boolean; terminals: readonly unknown[] }) => void])[] = [
    ['a Stop of this window', {}, (control) => { control.generation += 1; }],
    ['a Stop saved by another window', {}, (control) => { control.stopped = true; }],
    ['a closed terminal', {}, (control) => { control.terminals = []; }],
    ['a refusal during the call', { door: (_host, asked) => (asked >= 1 ? 'no' : 'yes') }, () => undefined],
  ];
  for (const [name, over, change] of variants) {
    const gate = held();
    const store = agyBlocksInMemory();
    const w = world({
      hosts: ['b'], agy: store, ...over, hold: () => gate.hold(),
      reply: (_host, mode) => (mode === 'claude-usage' ? claudeFound(X) : withAgy(MODEL_CALL)),
    });
    const running = roundOf(w, new Map(), 0);
    await gate.opened;
    change(w.control as { generation: number; stopped: boolean; terminals: readonly unknown[] });
    gate.release();
    const result = await running;

    assert.deepEqual(store.get('b'), { version: '1.5.18', why: 'model-call' }, `${name}: the model turn was not remembered`);
    assert.equal(result.memory.get('b')?.reading, undefined, `${name}: the reading was published`);
    assert.equal(w.landed.count, 0, `${name}: the list was redrawn for a result that was dropped`);
  }
});

test('FR3: only a failure that blocks is kept from a dropped reply — figures, a skip, no agy and no-jq keep nothing', async () => {
  const kept: readonly (readonly [string, AgyUsage | undefined])[] = [
    ['figures', { state: 'read', windows: [{ group: 'gemini', window: '5h', leftPercent: 90, resetsAtMs: null }] }],
    ['a skip', { state: 'skipped' }],
    ['no-jq', { state: 'failed', why: 'no-jq' }],
    ['no agy', undefined],
  ];
  for (const [name, usage] of kept) {
    const gate = held();
    const store = agyBlocksInMemory();
    const w = world({
      hosts: ['b'], agy: store, hold: () => gate.hold(),
      reply: (_host, mode) => (mode === 'claude-usage' ? claudeFound(X) : usage === undefined ? claudeFound(X) : withAgy(usage)),
    });
    const running = roundOf(w, new Map(), 0);
    await gate.opened;
    w.control.generation += 1;
    gate.release();
    await running;
    assert.equal(store.get('b'), undefined, name);
  }
});

// ───────────────── finding 4: the time of the follow-up call ─────────────────

test('FR4: the usage call stamps Claude\'s part only — the heading, Codex and agy keep the first read\'s time', async () => {
  const w = world({
    hosts: ['b'],
    hold: (_host, mode, self) => { if (mode === 'claude-usage') { self.control.now += 7_000; } return undefined; },
    reply: (_host, mode) => (mode === 'claude-usage' ? claudeFound(X, { usage: USAGE_READ, version: '2.1.9' }) : withCodex(withAgy({ state: 'skipped' }))),
  });
  const first = w.control.now;
  const result = await roundOf(w, new Map(), 0, 'timer', EVERY_ROUND);
  assert.deepEqual(callsOf(w), ['b N', 'b U']);
  const held = result.memory.get('b')?.reading;
  assert.equal(held?.atMs, first, 'the first read\'s time was replaced by the follow-up\'s');
  assert.equal(held?.claudeAtMs, first + 7_000, 'the usage call\'s time is Claude\'s');
  const block = view(result.memory);
  const readAt = (tool: 'agy' | 'codex' | 'claude-code'): number | undefined => block.rows.find((row) => row.tool === tool)?.readAt;
  assert.equal(readAt('codex'), first);
  assert.equal(readAt('agy'), first);
  assert.equal(readAt('claude-code'), first + 7_000);
  assert.equal(block.head.at, first, 'the heading is the first read');
});

test('FR4: a usage call that failed leaves every time as the first read\'s, and the next round starts clean', async () => {
  const w = world({ hosts: ['b'], reply: (_host, mode) => (mode === 'claude-usage' ? 'down' : withCodex(withAgy({ state: 'skipped' }))) });
  const result = await roundOf(w, new Map(), 0, 'timer', EVERY_ROUND);
  assert.equal(result.memory.get('b')?.reading?.claudeAtMs, undefined);
  const okay = world({ hosts: ['b'], reply: (_host, mode) => (mode === 'claude-usage' ? claudeFound(X, { usage: USAGE_READ }) : claudeFound(X)) });
  const next = await roundOf(okay, result.memory, 1, 'timer', { kind: 'off' });
  assert.equal(next.memory.get('b')?.reading?.claudeAtMs, undefined, 'a new first reply kept the time of an old follow-up');
});

// ───────────────── finding 5: an unreadable Claude in the follow-up ─────────────────

test('FR5: a follow-up whose Claude is unreadable is a failure of the usage call — the first reading stays and the usage cell says why', async () => {
  for (const why of ['auth', 'timeout', 'no-jq', 'credential-shape'] as const) {
    const first = withCodex(withAgy({ state: 'skipped' }));
    const w = world({
      hosts: ['b'],
      reply: (_host, mode) => (mode === 'claude-usage' ? { kind: 'read', claude: { state: 'unreadable', why }, codex: { state: 'absent' }, agy: { state: 'absent' }, jqMissing: undefined } : first),
    });
    const result = await roundOf(w, new Map(), 0, 'timer', EVERY_ROUND);
    const memory = result.memory.get('b') as HostMemory;
    assert.deepEqual(memory.usageMiss, { why: 'claude-unreadable', word: why }, why);
    assert.deepEqual(memory.reading?.read, first, `${why}: the first reading was replaced`);
    assert.equal(foundOf(memory.reading?.read as Reading).email, X, `${why}: the account of the first read was lost`);
    assert.equal(memory.reading?.claudeAtMs, undefined);
    const said = spanOf(view(result.memory), 'claude-code') ?? '';
    assert.ok(said.startsWith('Usage not read: the usage call could not read the Claude Code account ('), said);
    assert.ok(said.endsWith('the account above is from the first read'), said);
  }
  // a Claude that is signed out in the follow-up is still a changed state: it is taken, as before
  const out = world({
    hosts: ['b'],
    reply: (_host, mode) => (mode === 'claude-usage' ? { kind: 'read', claude: { state: 'signed-out' }, codex: { state: 'absent' }, agy: { state: 'absent' }, jqMissing: undefined } : withAgy({ state: 'skipped' })),
  });
  const done = await roundOf(out, new Map(), 0, 'timer', EVERY_ROUND);
  assert.equal(done.memory.get('b')?.reading?.read.kind === 'read' && done.memory.get('b')?.reading?.read.claude.state, 'signed-out');
});

// ───────────────── findings 6 and 7 in the model ─────────────────

test('FR7: the Codex row carries its version under the tool when it is known, and keeps its empty line when it is not', () => {
  const codex = (version: string | null): Reading => ({ ...claudeFound(X), codex: { state: 'found', version, signInFile: true, email: 'cox@example.test', plan: 'prolite', usage: { state: 'failed', why: 'none' } } });
  const rowOf = (version: string | null): { readonly version: string | null } | undefined =>
    view(new Map<string, HostMemory>([['b', { reading: { read: codex(version), atMs: 1_000_000 } }]])).rows.find((row) => row.tool === 'codex');
  assert.equal(rowOf('0.171.0')?.version, '0.171.0');
  assert.equal(rowOf(null)?.version, null);
});

test('FR6: an email of 254 characters is shown whole, and two long addresses that differ only at the end are two accounts', () => {
  const domain = [...Array.from({ length: 6 }, () => 'd'.repeat(30)), 'test'].join('.');
  const one = `${'x'.repeat(31)}.${'y'.repeat(31)}@${domain}`;
  const other = `${one.slice(0, -1)}u`;
  assert.equal(one.length, 254);
  const rows = (email: string) => view(new Map<string, HostMemory>([['b', { reading: { read: claudeFound(email), atMs: 1_000_000 } }]])).rows;
  assert.equal(rows(one).find((row) => row.tool === 'claude-code')?.account.email, one, 'the address was cut');
  const key = (email: string): string | null | undefined => rows(email).find((row) => row.tool === 'claude-code')?.accountKey;
  assert.notEqual(key(one), key(other), 'two addresses that differ at the 254th character are one account');
});

test('the review of PR #1072, finding 2: a dropped reply is judged on the PARSED agy state — a read section with no quota row (failed format) is kept, a skip and a read are not', async () => {
  const kept: readonly (readonly [string, AgyUsage, { readonly version: string; readonly why: string } | undefined])[] = [
    ['no row a version knows', { state: 'failed', why: 'format' }, { version: '1.5.18', why: 'format' }],
    ['a timeout', { state: 'failed', why: 'timeout' }, { version: '1.5.18', why: 'timeout' }],
    ['a skip', { state: 'skipped' }, undefined],
  ];
  for (const [name, usage, expected] of kept) {
    const gate = held();
    const store = agyBlocksInMemory();
    const w = world({
      hosts: ['b'], agy: store, hold: () => gate.hold(),
      reply: (_host, mode) => (mode === 'claude-usage' ? claudeFound(X) : withAgy(usage)),
    });
    const running = roundOf(w, new Map(), 0);
    await gate.opened;
    w.control.generation += 1;
    gate.release();
    await running;
    assert.deepEqual(store.get('b'), expected, name);
  }
});
