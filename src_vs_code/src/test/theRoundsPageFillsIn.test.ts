import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { rowsFrom } from '../roundsLog';
import { bundledLogModule, NOW, runningDomPage, SESSION, STARTED, type DomPage } from './roundsLogPageHarness';

/** The Review rounds page opens empty and its rows come in parts (issue #1291). The page's own script runs here. */

const module_ = bundledLogModule();
const named = (name: string, stage = 'CodeReview'): unknown => ({ ...SESSION, state: { ...SESSION.state, sessionId: name, repoPath: `/work/${name}`, branch: name }, rounds: [{ ...SESSION.rounds[0], stage, subject: `the round of ${name}` }] });
const opened = (): DomPage => runningDomPage(module_, [], module_.roundsLogHtml([], 'n0nce', '', '', undefined, { filling: 'reading' }));
const push = (page: DomPage, filling: string, ...rows: readonly unknown[]): void => { page.message({ type: 'rows', rows, filling }); };
const rounds = (...sessions: readonly unknown[]): readonly unknown[] => module_.rowsFrom([...sessions], NOW);
const box = (page: DomPage, key: string) => page.document.querySelectorAll(`[data-filter="${key}"]`)[0]!;
const offers = (page: DomPage, key: string): readonly (string | null)[] => box(page, key).querySelectorAll('option').map((one) => one.getAttribute('value'));
const line = (page: DomPage, id: string): string => (page.element(id).hidden ? '' : page.element(id).textContent);
const choose = (page: DomPage, key: string, value: string): void => { const one = box(page, key); one.value = value; page.document.dispatch('change', one); };

test('CRITICAL: the empty table says that it is being read, or that it could not be, and "No rounds yet" only when everything was read', () => {
  const page = opened();
  assert.equal(line(page, 'empty'), 'Reading the log…');
  push(page, 'reading', { ...module_.rowsFrom([SESSION], NOW)[0] as object, key: 'chat', kind: 'conversation' });
  assert.equal(line(page, 'empty'), 'Reading the log…', 'a conversation is no round');
  push(page, 'unread');
  assert.equal(line(page, 'empty'), 'The session files could not be read.');
  push(page, '');
  assert.match(line(page, 'empty'), /^No rounds yet/);

  push(page, 'reading', ...rounds(named('beds')));
  assert.match(page.element('count').textContent, /^1 round · reading…$/);
  push(page, '', ...rounds(named('beds')));
  assert.equal(page.element('count').textContent, '1 round');
});

test('CRITICAL: rows that come in parts fill the filters and take nothing from a person: a tick, a chosen filter, a typed word, a box in use', () => {
  const page = opened();
  push(page, 'reading', ...rounds(named('beds'), named('pond')));
  assert.deepEqual(offers(page, 'branch'), ['', 'beds', 'pond']);

  page.document.querySelectorAll('[data-pick]')[0]!.click();
  page.element('search').value = 'of pond';
  page.document.dispatch('input', page.element('search'));
  choose(page, 'branch', 'pond');
  const inUse = box(page, 'repoPath');
  inUse.focus();

  // A part without what was ticked and chosen: the rest is still on its way.
  push(page, 'reading', ...rounds(named('roof')));
  push(page, '', ...rounds(named('beds'), named('pond'), named('roof')));
  assert.match(page.element('exportpicked').textContent, /Export 1 selected/);
  assert.equal(box(page, 'branch').value, 'pond');
  assert.match(page.element('count').textContent, /^1 of 3 rounds match$/);
  choose(page, 'branch', '');
  assert.match(page.element('count').textContent, /^1 of 3 rounds match$/, 'the word still filters, and is not only left in its box');
  assert.equal(page.element('search').value, 'of pond');

  assert.deepEqual(offers(page, 'repoPath'), ['', '/work/beds', '/work/pond'], 'an open list does not change under the pointer');
  page.document.activeElement = null;
  page.document.dispatch('focusout', inUse);
  page.runTimers();
  assert.deepEqual(offers(page, 'repoPath'), ['', '/work/beds', '/work/pond', '/work/roof']);
});

test('CRITICAL: a chosen value that the rows of another database do not have filters nothing there, also while its box is in use', () => {
  const page = opened();
  push(page, '', ...rounds(named('beds'), named('pond')));
  choose(page, 'branch', 'pond');
  box(page, 'branch').focus();
  page.message({ type: 'rows', rows: rounds(named('roof')), filling: '', store: 'wsl:Garden#b2', stores: '' });
  page.document.dispatch('focusout', box(page, 'branch'));
  page.runTimers();
  assert.equal(box(page, 'branch').value, '');
  assert.deepEqual(offers(page, 'branch'), ['', 'roof']);
  assert.match(page.element('rows').innerHTML, /the round of roof/);
});

test('CRITICAL: the stage that the map of the gates leads to is called missing only when everything was read', () => {
  const page = opened();
  const { stage } = rounds(named('plan', 'PlanReview'))[0] as { stage: string };
  page.message({ type: 'goto', place: { tab: 'rounds', stage } });
  push(page, 'reading', ...rounds(named('beds')));
  assert.equal(line(page, 'place'), '');
  push(page, '', ...rounds(named('beds')));
  assert.ok(line(page, 'place').startsWith(`No ${stage} among the 1 newest rows`), line(page, 'place'));
  push(page, '', ...rounds(named('beds'), named('plan', 'PlanReview')));
  assert.equal(line(page, 'place'), '');
  assert.match(page.element('rows').innerHTML, /the round of plan/);
});

test('CRITICAL: a round costs the ledger lines of its stage from its start to its end, both instants in, in whatever order they stand', () => {
  const at = (seconds: number): string => new Date(STARTED.getTime() + seconds * 1000).toISOString();
  const spent = (seconds: number, tokensIn: number, stage = 'CodeReview'): never => ({ utc: at(seconds), provider: 'codex', model: 'm', role: 'r', stage, seconds: 1, tokensIn, tokensOut: 0, costUsd: null, outcome: 'ok' }) as never;
  const ledger = [spent(60, 4e6), spent(61, 100e6), spent(0, 1e6, 'codereview'), spent(-1, 100e6), spent(30, 2e6), spent(30, 100e6, 'PlanReview')];
  const one = (round: object): never => ({ ...SESSION, rounds: [{ ...SESSION.rounds[0], startedUtc: at(0), completedUtc: at(60), ...round }] }) as never;
  const cost = (round: object, now = 60): number | null | undefined => rowsFrom([one(round)], STARTED.getTime() + now * 1000, () => ({ inPerMillion: 1, outPerMillion: 1 }), ledger)[0]?.costInUsd;

  assert.equal(cost({}), 7);
  assert.equal(cost({ status: 'running', completedUtc: '' }, 30), 3, 'a round that runs has spent what was written so far');
  assert.equal(cost({ startedUtc: '' }), null);
});
