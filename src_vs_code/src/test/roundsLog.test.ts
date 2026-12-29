import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  roundsLogHtml,
  rowsFrom,
  askedByHtml,
  reviewedFromHtml,
  writtenWithHtml,
} from '../roundsLog';
import { escapeHtml } from '../escapeHtml';
import { writtenWith } from '../authorsLine';
import { calledBy, reviewedFrom, RoundRecord, SessionFile } from '../rounds';

/**
 * The rounds log: every round of every session, as rows a table can sort, filter and search.
 *
 * <p>Asked for on 2026-09-05 over a screenshot of `rounds.md`: fifty-three lines of markdown
 * tables, one per session, each row an unwrapped line running off the right edge, no way to sort
 * by time across sessions, no way to find "every round on branch X". A log is a table.</p>
 *
 * <p>The predicates are plain functions that reference nothing outside themselves, because the
 * PAGE runs them: their source is embedded into the webview script verbatim, so the function under
 * test here is the function the table sorts with. One implementation, not a TypeScript one and a
 * hand-copied JavaScript one that drift.</p>
 */

function round(over: Partial<RoundRecord> = {}): RoundRecord {
  return {
    stage: 'CodeReview',
    number: 1,
    verdict: 'proceed',
    gatingCount: 2,
    reviewers: '3 of 3 reviewers answered',
    status: 'done',
    startedUtc: '2026-09-05T07:41:00.000Z',
    completedUtc: '2026-09-05T07:43:10.000Z',
    subject: 'SCOPE — what it was supposed to achieve',
    tokensIn: 547000,
    tokensOut: 13000,
    costUsd: null,
    reviewerStates: [
      { provider: 'codex', role: 'Architecture', status: 'done', findings: 0, note: '', seconds: 46 },
      { provider: 'gemini', role: 'Architecture', status: 'done', findings: 0, note: '', seconds: 7 },
      { provider: 'local', role: 'Architecture', status: 'done', findings: 2, note: '', seconds: 28 },
    ],
    ...over,
  } as RoundRecord;
}

function session(rounds: readonly RoundRecord[], repoPath = 'D:/rsd/dew_flow_connect_other_ais', branch = 'feat/shared-gate-rule'): SessionFile {
  return {
    state: { sessionId: 'ba0c73a1', repoPath, branch, stage: 'CodeReview', awaitingResolve: false },
    rounds: [...rounds],
  } as unknown as SessionFile;
}

const NOW = Date.parse('2026-09-05T08:00:00.000Z');

// ---------- sorting: the function the PAGE runs ----------

test('nothing from a session reaches the page unescaped', () => {
  const rows = rowsFrom([session([round({ subject: '<img src=x onerror=alert(1)>' })])], NOW);
  const html = roundsLogHtml(rows, 'n');

  assert.ok(!html.includes('<img src=x'), 'the subject is data, in the JSON and in the markup');
});

// ---------- whether anybody has decided yet ----------

// ---------- which AI asked for a round, and which model it declared (issue #174) ----------

test('a declared model cannot put markup on the page', () => {
  // It is a freeform string an external AI sends over the wire, and it is rendered.
  const nasty = '<img src=x onerror=alert(1)>';

  assert.equal(
    askedByHtml(calledBy({ vendor: 'claude', client: nasty, model: 'm' }), escapeHtml),
    '<div class="reviewer asked">asked by &lt;img src=x onerror=alert(1)&gt; · m</div>');
  assert.ok(
    !roundsLogHtml(rowsFrom([session([round({ caller: { vendor: 'claude', client: nasty, model: 'm' } })])], NOW), 'n')
      .includes('<img src=x'),
    'and the row carrying it into the page is escaped there too');
});

// ---------- what a plan round reviewed (E2.S3 of todo/PLAN_the_plan_gate_reads_the_committed_plan_E2.md, contract C3) ----------

const PLAN_SOURCE = {
  origin: 'commit', commit: 'a'.repeat(40), path: 'todo/PLAN_x.md', blob: 'b'.repeat(40), bytes: 98304, textId: '0123456789abcdef',
};

test('a hostile path cannot put markup on the page', () => {
  // The path is caller-chosen text, and it is rendered.
  const nasty = '<img src=x onerror=alert(1)>';
  const line = reviewedFrom({ ...PLAN_SOURCE, path: nasty });

  assert.equal(
    reviewedFromHtml(line, escapeHtml),
    '<div class="reviewer source">reviewed from &lt;img src=x onerror=alert(1)&gt; @ aaaaaaa · blob bbbbbbb · 98 304 bytes</div>');
  assert.ok(
    !roundsLogHtml(rowsFrom([session([round({ stage: 'PlanReview', planSource: { ...PLAN_SOURCE, path: nasty } })])], NOW), 'n')
      .includes('<img src=x'),
    'and the row carrying it into the page is escaped there too');
});

// That the page EMBEDS the builder and DRAWS the line is asserted where the page runs — `bundledPage.test.ts`, "opening a plan
// round shows what it reviewed" — over the bundled, minified page, not by matching its source text here.

// ---------- who wrote what a round reviewed (E5.S6 of research/PLAN_a_round_records_who_wrote_the_code_and_how_much_E5.md) ----------

const AUTHORS_ROW = {
  window: 'round', stage: 'CodeReview', number: 1, who: 'main', agent: { id: 'main' }, agentType: '', requested: 'opus',
  model: 'claude-opus-5-5', effort: 'high', association: 'same-session', launches: 1, turns: 1,
  tokens: { input: 1, output: 1, cacheCreation: 0, cacheRead: 0 }, writeCalls: 1,
};
const AUTHORS = { state: 'observed', reasons: [], rows: [AUTHORS_ROW], uncoveredWrites: 0 };

test('a hostile model id cannot put markup on the page', () => {
  const nasty = '<img src=x onerror=alert(1)>';
  const line = writtenWith({ ...AUTHORS, rows: [{ ...AUTHORS_ROW, model: nasty }] }, undefined);

  assert.equal(
    writtenWithHtml(line, escapeHtml),
    '<div class="reviewer authors">written with &lt;img src=x onerror=alert(1)&gt; (main) · main only</div>');
  assert.ok(
    !roundsLogHtml(rowsFrom([session([round({ authors: { ...AUTHORS, rows: [{ ...AUTHORS_ROW, model: nasty }] } })])], NOW), 'n')
      .includes('<img src=x'),
    'and the row carrying it into the page is escaped there too');
});
