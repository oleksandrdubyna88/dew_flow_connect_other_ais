import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import test from 'node:test';
import { accountsHtml } from '../remoteAccountsPage';
import { tableModel } from '../remoteAccountsTable';
import type { TableInput, TableModel } from '../remoteAccountsTable';
import { runAccountsPage, tagCounts } from './accountsPageHarness';
import type { AccountsPage } from './accountsPageHarness';
import {
  NOW, agyOf, bigInput, claude, codexOf, inputOf, memoryOf, min, reading, seen,
} from './accountsTableFixtures';

/**
 * The accounts tab, RUN (E2.S3, E2S3-T1 … T8 and T14 … T19): its html is parsed, its script runs over the tree with a clock the test moves, and the
 * test asserts on what the page drew and posted. Every email, organization and host is made up.
 */

const NONCE = 'n0nce-test';
const HTML = accountsHtml(NONCE);
const BIG: TableModel = tableModel(bigInput());

const page = (model: TableModel | undefined = BIG, state?: unknown): AccountsPage => {
  const run = runAccountsPage(HTML, { now: NOW, ...(state === undefined ? {} : { state }) });
  assert.equal(run.failure(), '', 'the page stopped on an error');
  if (model !== undefined) {
    run.message({ type: 'model', model });
    assert.equal(run.failure(), '', 'the page stopped on an error when it was given the model');
  }

  return run;
};

const GROUPS = ['server', 'account', 'user'] as const;

function choose(run: AccountsPage, id: string, value: string): void {
  const select = run.document.getElementById(id);
  assert.ok(select !== null, `no #${id}`);
  select.value = value;
  run.document.dispatch('change', select);
}

const HOSTILE = '<img src="x" onerror="alert(1)"><b>bold</b>$(account)';

/** The same structure with the text of a VM made of `bad`. */
function textedInput(bad: string): TableInput {
  const read = reading({
    claude: claude({ email: `${bad}@example.test`, org: bad, plan: bad, version: '1.2.3', usage: { state: 'read', unmatched: 0, windows: [{ name: '5h', usedPercent: 10, resetsAtMs: NOW + min(5) }, { name: { model: bad }, usedPercent: 1, resetsAtMs: null }] } }),
    codex: codexOf(),
    agy: agyOf(),
  });

  return inputOf({
    hosts: ['a', 'b', 'c'],
    memory: memoryOf(['a', seen(read, 3)], ['b', { failure: { sentence: `${bad}${'x'.repeat(10_000)}`, atMs: NOW - min(1) }, ...seen(read, 20) }], ['c', seen(reading({ claude: claude({ email: `${bad}@example.test`, usage: { state: 'skipped' } }) }), 2)]),
  });
}

// ───────────────── T1, T18 ─────────────────

test('E2S3-T1: a hostile model is drawn as TEXT — no element the model did not order, no handler, every value the text of a node', () => {
  for (const groupBy of GROUPS) {
    const hostile = page(tableModel(textedInput(HOSTILE)));
    const plain = page(tableModel(textedInput('plain')));
    choose(hostile, 'group', groupBy);
    choose(plain, 'group', groupBy);

    assert.deepEqual(tagCounts(hostile.document.root), tagCounts(plain.document.root), `${groupBy}: the element count by tag is not what the model ordered`);
    assert.equal(hostile.document.root.descendants().filter((one) => one.tag === 'img').length, 0);
    for (const one of hostile.document.root.descendants()) {
      assert.ok(![...one.attributes.keys()].some((name) => name.startsWith('on')), `${one.tag} has a handler attribute`);
    }
    assert.ok(hostile.text().includes('<img src="x" onerror="alert(1)"><b>bold</b>$ (account)'), `${groupBy}: the text of a VM is not on the page as text`);
    assert.ok(hostile.text().includes('$ (account)'), `${groupBy}: $( is not broken`);
  }
});

// ───────────────── T2 ─────────────────

// ───────────────── T4, T19 ─────────────────

// ───────────────── T7 ─────────────────

// ───────────────── T14 … T17 ─────────────────

// ───────────────── the owner's look: columns, tool colours, the mod's colours, the 24-hour rule ─────────────────
