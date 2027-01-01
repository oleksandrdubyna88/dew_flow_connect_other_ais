import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { RoundStore } from '../roundStores';
import { dataPlacesHtml, newestText, storesHtml } from '../roundStoresHtml';
import { bundledLogModule, LOG, NOW, runningDomPage, SESSION, type DomPage } from './roundsLogPageHarness';

const AT = new Date(2026, 11, 31, 12, 0);
const own: RoundStore = { key: 'own', label: 'Windows', folder: 'D:\\data', newest: new Date(2026, 11, 11, 10).toISOString(), state: 'ready', own: true, here: true, claude: false };
const wsl: RoundStore = { key: 'wsl:Ubuntu', label: 'WSL: Ubuntu', folder: '/home/ann/coai-data', newest: '2026-12-31T10:00:00Z', state: 'ready', claude: true };
const stopped: RoundStore = { key: 'seen:WSL: Debian', label: 'WSL: Debian', folder: '', newest: '', state: 'stopped' };
const html = (shown: RoundStore): string => storesHtml({ stores: [own, wsl, stopped], shown, offer: undefined, problem: undefined }, AT);

const module_ = bundledLogModule();
const OLD = { ...SESSION, state: { ...SESSION.state, sessionId: 's-old', branch: 'elsewhere' }, rounds: [{ ...SESSION.rounds[0], subject: 'an old round', startedUtc: '2026-11-02T10:00:00Z', completedUtc: '2026-11-02T10:01:00Z' }] };
/** As a server lists it: the count, and the findings only when a row is opened. */
const LISTED = { ...LOG, rounds: LOG.rounds.map((one) => ({ ...one, findings: [] })) };
const rowsOf = (...sessions: unknown[]): unknown[] => module_.rowsFrom(sessions, NOW, undefined, [], LISTED);

/** A press, as the document hears it: on the element, and up. */
function press(page: DomPage, selector: string): void {
  const target = page.document.querySelectorAll(selector)[0];
  assert.ok(target !== undefined, `the page draws no ${selector}`);
  target.click();
}

const shows = (page: DomPage): string => page.element('rows').innerHTML;
const to = (page: DomPage, token: string, shown: RoundStore, ...sessions: unknown[]): void => { page.message({ type: 'rows', rows: rowsOf(...sessions), store: token, stores: html(shown) }); };

test('the databases stand above the rows, the shown one is marked, and a press asks for another one', () => {
  const page = runningDomPage(module_);
  to(page, 'own', own, SESSION);

  const cards = page.document.querySelectorAll('button[data-store]');
  assert.deepEqual(cards.map((one) => [one.getAttribute('data-store'), one.getAttribute('aria-pressed'), one.disabled]), [['own', 'true', false], ['wsl:Ubuntu', 'false', false], ['seen:WSL: Debian', 'false', true]]);
  assert.match(page.element('stores').innerHTML, /Claude Code does not use this folder\. Its last round was on 11 Dec 2026\./);
  assert.doesNotMatch(page.element('stores').innerHTML, /read only/);

  press(page, '[data-store="wsl:Ubuntu"]');
  assert.deepEqual(page.sent.filter((one) => one['command'] === 'store').map((one) => one['id']), ['wsl:Ubuntu']);
});

test('the rows of another database take nothing over from the one before, and old rounds are shown, not an empty table', () => {
  const page = runningDomPage(module_);
  to(page, 'own', own, SESSION);
  press(page, '[data-pick]');
  assert.match(page.element('exportpicked').textContent, /Export 1 selected/);

  to(page, 'wsl:Ubuntu#a1', wsl, OLD);

  assert.match(shows(page), /an old round/);
  assert.equal(page.element('from').value, '');
  assert.equal(page.element('exportpicked').disabled, true);
  assert.match(page.element('stores').innerHTML, /read only/);
  press(page, '[data-export]');
  const asked = page.sent.find((one) => one['command'] === 'export');
  assert.equal(asked?.['store'], 'wsl:Ubuntu#a1');
});

test('a round that is in both databases is not ticked, open or read in the second one', () => {
  const page = runningDomPage(module_);
  to(page, 'claude#9', { ...own, key: 'claude' }, SESSION);
  press(page, '[data-pick]');
  press(page, 'tr[data-key]');
  const asked = page.sent.find((one) => one['command'] === 'findings');
  assert.equal(asked?.['store'], 'claude#9');
  page.message({ type: 'found', id: asked?.['id'], state: 'loaded', findings: [{ severity: 'Major', title: 'of the first database', file: '', why: '', providers: '', role: '' }] });
  assert.match(shows(page), /of the first database/);

  to(page, 'wsl:Ubuntu#a1', wsl, SESSION);

  assert.doesNotMatch(shows(page), /of the first database/);
  assert.equal(page.element('exportpicked').disabled, true);
  press(page, 'tr[data-key]');
  assert.doesNotMatch(shows(page), /of the first database/);
  assert.equal(page.sent.filter((one) => one['command'] === 'findings').at(-1)?.['store'], 'wsl:Ubuntu#a1');
});

test('a late answer of a database that was left does not get into the row of the one that is shown', () => {
  const page = runningDomPage(module_);
  to(page, 'wsl:Ubuntu#a1', wsl, SESSION);
  press(page, 'tr[data-key]');
  const { id } = page.sent.find((one) => one['command'] === 'findings')!;
  const late = { type: 'found', id, state: 'loaded', findings: [{ severity: 'Major', title: 'a late answer', file: '', why: '', providers: '', role: '' }] };

  page.message({ ...late, store: 'claude#9' });
  assert.doesNotMatch(shows(page), /a late answer/);
  page.message({ ...late, store: 'wsl:Ubuntu#a1' });
  assert.match(shows(page), /a late answer/);
});

test('the cards change without the rows, and only those of the database that is shown', () => {
  const page = runningDomPage(module_);
  to(page, 'own#1', own, SESSION);
  press(page, '[data-pick]');

  page.message({ type: 'cards', store: 'own#1', stores: html(own).replace('WSL: Ubuntu', 'WSL: Another') });
  assert.match(page.element('stores').innerHTML, /WSL: Another/);
  assert.match(page.element('exportpicked').textContent, /Export 1 selected/);

  page.message({ type: 'cards', store: 'own#2', stores: 'late' });
  assert.match(page.element('stores').innerHTML, /WSL: Another/);
});

test('the host hears once that the person reads the table', () => {
  const page = runningDomPage(module_);
  to(page, 'own', own, SESSION);
  const touched = (): number => page.sent.filter((one) => one['command'] === 'touched').length;
  assert.equal(touched(), 0);

  press(page, 'tr[data-key]');
  press(page, 'tr[data-key]');

  assert.equal(touched(), 1);
});

test('a press that writes is off while the rows are of another database, and on again with this window', () => {
  const page = runningDomPage(module_);
  const close = '<button type="button" data-command="closeConsultation" data-id="c1" title="Close it">Close</button>';
  to(page, 'wsl:Ubuntu#a1', wsl, OLD);
  page.message({ type: 'consultations', html: close });
  const button = (): { disabled: boolean; title: string | null } => {
    const one = page.document.querySelectorAll('[data-command="closeConsultation"]')[0]!;

    return { disabled: one.disabled, title: one.getAttribute('title') };
  };
  assert.equal(button().disabled, true);
  assert.match(String(button().title), /Only the database of this window/);

  to(page, 'own#1', own, SESSION);
  assert.equal(page.document.querySelectorAll('[data-command="closeConsultation"]').length, 0, 'one of the other database cannot be closed here');
  page.message({ type: 'consultations', html: close });
  assert.deepEqual(button(), { disabled: false, title: 'Close it' });
  press(page, '[data-command="closeConsultation"]');
  assert.equal(page.sent.find((one) => one['command'] === 'closeConsultation')?.['store'], 'own#1', 'the host writes only into the database that the page showed');
});

test('a tab of a database that was left does not come back with a late message', () => {
  const page = runningDomPage(module_);
  to(page, 'wsl:Ubuntu#a1', wsl, SESSION);
  for (const type of ['consultations', 'spots', 'qconsults']) {
    page.message({ type, html: `<p>mine ${type}</p>`, store: 'wsl:Ubuntu#a1' });
    page.message({ type, html: `<p>late ${type}</p>`, store: 'own#1' });
    assert.match(page.element(`${type}-body`).innerHTML, new RegExp(`mine ${type}`), type);
  }
});

test('the filters offer what the shown database has, and a chosen value stays only when it is there too', () => {
  const page = runningDomPage(module_);
  const box = (key: string): { value: string; options: (string | null)[] } => {
    const one = page.document.querySelectorAll(`[data-filter="${key}"]`)[0]!;

    return { value: one.value, options: one.querySelectorAll('option').map((option) => option.getAttribute('value')) };
  };
  const choose = (key: string, value: string): void => { const one = page.document.querySelectorAll(`[data-filter="${key}"]`)[0]!; one.value = value; page.document.dispatch('change', one); };
  to(page, 'own#1', own, SESSION);
  to(page, 'claude#1', wsl, SESSION);
  const { branch, repoPath } = SESSION.state;
  assert.deepEqual(box('branch').options, ['', branch]);
  choose('branch', branch);
  choose('repoPath', repoPath);

  to(page, 'wsl:Ubuntu#a1', wsl, OLD);

  assert.deepEqual(box('branch'), { value: '', options: ['', 'elsewhere'] });
  assert.equal(box('repoPath').value, repoPath);
  assert.match(shows(page), /an old round/);
});

test('the databases show only over what is read from them', () => {
  const page = runningDomPage(module_);
  to(page, 'own', own, SESSION);

  press(page, '[data-tab="usage"]');
  assert.equal(page.element('stores').hidden, true);
  press(page, '[data-tab="consultations"]');
  assert.equal(page.element('stores').hidden, false);
});

test('a newer round and a silence are said with their press, and every name is text', () => {
  const odd: RoundStore = { ...wsl, label: '<b>x</b>' };
  const said = storesHtml({ stores: [own, odd], shown: own, offer: odd, problem: { key: odd.key, label: odd.label, why: 'it did not answer in 8 seconds' } }, AT);

  assert.match(said, /&lt;b&gt;x&lt;\/b&gt; has a newer round/);
  assert.match(said, /did not answer \(it did not answer in 8 seconds\)\. The table still shows Windows\.[\s\S]*data-store="wsl:Ubuntu">Try again/);
  assert.doesNotMatch(said, /<b>x/);
  assert.equal(newestText('2025-02-03T10:05:00', AT), '3 Feb 2025 10:05');
});

test('Setup names every place, who writes there, and offers one folder only when there are two', () => {
  const window_: RoundStore = { ...own, label: 'This window', folder: 'D:\\old' };
  const claude: RoundStore = { key: 'claude', label: 'Windows', folder: 'D:\\data', newest: '2026-12-30T10:00:00Z', state: 'ready', here: true, claude: true };
  const two = dataPlacesHtml([window_, claude, wsl], 'Windows', undefined, AT);
  assert.match(two, /This VS Code window<\/td><td class="path">D:\\old<[\s\S]*data-command="useOneFolder"/);
  assert.match(two, /Claude on Windows<\/td><td class="path">D:\\data</);
  assert.match(two, /Claude in WSL: Ubuntu[\s\S]*✓ in use/);

  const one = dataPlacesHtml([{ ...own, claude: true }, { ...window_, key: 'kept:D:\\old', own: false as never, kept: true }], 'Windows', { done: true, lines: ['Done: 2 files'], already: ['a', 'b', 'c', 'd', 'e', 'f', 'pictures/<g>.png'] }, AT);
  assert.match(one, /Claude on Windows and this VS Code window[\s\S]*✓ one folder/);
  assert.match(one, /Nobody: the old folder[\s\S]*kept, read only/);
  assert.doesNotMatch(one, /useOneFolder/);
  assert.match(one, /Done: 2 files[\s\S]*not replaced \(7\)[\s\S]*pictures\/&lt;g&gt;\.png/, 'every file is named, not the first five');
});
