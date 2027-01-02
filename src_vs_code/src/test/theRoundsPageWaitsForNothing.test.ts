import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { mkdirSync, readdirSync, rmSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { afterEach, test } from 'node:test';
import type { ShownStore } from '../roundStores';
import { bundledLogModule, runningDomPage } from './roundsLogPageHarness';
import { askedSoFar, DATA, NEVER, type Page, panel, type Rig, turn, until, words } from './panelRig';

/** The Review rounds page is there at once and fills in (issue #1291): it used to be made after each session file, the ledger and two processes had answered. */

let rig: Rig | undefined;
const SESSIONS = join(DATA, 'sessions');
afterEach(() => { rig?.provider.dispose(); rmSync(SESSIONS, { recursive: true, force: true }); });

const ROUND = { stage: 'CodeReview', number: 1, subject: 'The beds by the wall', status: 'done', verdict: 'proceed', startedUtc: '2026-12-30T10:00:00.12Z', completedUtc: '2026-12-30T10:05:00Z' };
const session = (id: string, round: object = {}): string => JSON.stringify({
  state: { sessionId: id, repoPath: '/work/garden', branch: id, stage: 'CodeReview', awaitingResolve: false },
  rounds: [{ ...ROUND, gatingCount: 0, reviewers: 'all 0 reviewers answered', reviewerStates: [], ...round }],
});

/** The answer of `--log … --given-folder`: the instants as the database keeps them, with every digit. */
const logged = (...ids: readonly string[]): string => JSON.stringify({
  store: { id: 'a1', dataDir: DATA, client: 'none', newestRound: '2026-12-30T10:00:00.1200000Z' },
  rounds: ids.map((id) => ({
    sessionId: id, repoPath: '/work/garden', branch: id, stage: 'CodeReview', number: 1, startedUtc: '2026-12-30T10:00:00.1200000Z', accepted: 1, rejected: 0, foundCount: 1,
    row: { subject: 'The beds by the wall', status: 'done', verdict: 'proceed', gating: 0, completedUtc: '2026-12-30T10:05:00.0000000Z', tokensIn: 0, tokensOut: 0, reviewers: [] },
  })),
  blindSpots: [], defended: [], consultations: [], totals: { rounds: ids.length, findings: 1, accepted: 1, rejected: 0, gating: 0, tokensIn: 0, tokensOut: 0, costUsd: 0 },
});
const LOG = logged('one');

interface Rows { readonly filling: string; readonly rows: readonly { readonly key: string; readonly branch: string }[] }
const pushes = (page: Page): readonly Rows[] => page.posted.filter((one) => one['type'] === 'rows') as unknown as readonly Rows[];
const last = (page: Page): Rows => pushes(page).at(-1) ?? { filling: 'no push yet', rows: [] };
const totals = (page: Page): unknown => (page.posted.filter((one) => one['type'] === 'totals').at(-1)?.['totals'] as { rounds?: number } | undefined)?.rounds;
const tab = (page: Page, type: string): string => words(String(page.posted.filter((one) => one['type'] === type).at(-1)?.['html']));

function folderWith(files: Readonly<Record<string, string>>): void {
  mkdirSync(SESSIONS, { recursive: true });
  Object.entries(files).forEach(([name, text]) => { writeFileSync(join(SESSIONS, name), text); });
  assert.equal(readdirSync(SESSIONS).length, Object.keys(files).length);
}

test('CRITICAL: with every read hanging the page is there, and each tab says that it is being read', async () => {
  rig = panel(() => NEVER);
  const { page } = rig.openRounds();
  await until('the first rows push', () => pushes(page).length > 0);

  assert.equal(runningDomPage(bundledLogModule(), [], page.documents[0]).element('empty').textContent, 'Reading the log…');
  assert.deepEqual(last(page), { ...last(page), filling: 'reading', rows: [] });
  for (const type of ['usage', 'spots', 'consultations', 'qconsults']) {
    assert.match(tab(page, type), /Reading the log…/, type);
  }

  rig.provider.dispose();
  rig = panel((what) => (what.startsWith('file:') ? undefined : NEVER));
  const fresh = rig.openRounds().page;
  await until('the word that there is nothing', () => last(fresh).filling === '');
  assert.deepEqual(last(fresh).rows, []);
});

test('CRITICAL: the rounds of the database stand in while the files hang, and the round of a file takes its place under the same key', async () => {
  folderWith({ 'a.json': session('one'), 'b.json': session('two', { status: 'running', completedUtc: '' }) });
  const answers: ((text: string) => void)[] = [];
  const [a, b] = [0, 1].map(() => new Promise<string>((resolve) => { answers.push(resolve); })) as [Promise<string>, Promise<string>];
  rig = panel((what) => (/--log .*--given-folder/.test(what) ? logged('one', 'without-a-file') : what.endsWith('a.json') ? a : what.endsWith('b.json') ? b : /^(run|net):/.test(what) ? NEVER : undefined));
  const { page } = rig.openRounds();

  await until('the rounds of the database', () => last(page).rows.length === 2);
  assert.equal(last(page).filling, 'reading');
  const standIn = last(page).rows.find((row) => row.branch === 'one')!.key;
  const first = JSON.parse(session('one')) as { rounds: object[] };
  answers[0]!(JSON.stringify({ ...first, rounds: [...first.rounds, { ...first.rounds[0], number: 2, startedUtc: '2026-12-30T11:00:00Z' }] }));
  await until('the first file', () => last(page).rows.length > 2);
  assert.equal(last(page).filling, 'reading');
  assert.equal(last(page).rows.length, 3, 'a round is never there twice');
  assert.ok(last(page).rows.some((row) => row.key === standIn), 'what was open or ticked on the row would be lost');
  answers[1]!(session('two', { status: 'running', completedUtc: '' }));
  await until('both files', () => last(page).filling === '');
  assert.deepEqual(last(page).rows.map((row) => row.branch).sort(), ['one', 'one', 'two'], 'what has no file stands in no longer than the files are read');
});

test('CRITICAL: what is read of the window’s own folder changes nothing on a page that shows another database by now', async () => {
  let late: (text: string) => void = () => undefined;
  const own = new Promise<string>((resolve) => { late = resolve; });
  folderWith({ 'a.json': session('one') });
  rig = panel((what) => (what.includes('--log') ? own : /^(run|net):/.test(what) ? NEVER : undefined));
  const { page, rounds } = rig.openRounds();
  const { provider } = rig;
  const shown = provider.roundStores.shown();
  const other: ShownStore = { ...shown, token: 'wsl#b2', version: shown.version + 1, read: { log: { ...JSON.parse(LOG) as object, questions: [], totals: { rounds: 7 }, paged: true, read: true, spotsSince: '' } as never, sessions: [JSON.parse(session('theirs')) as never] } };
  Object.assign(provider.roundStores, { shown: () => other });
  rounds.storesLanded();
  await until('their round', () => last(page).rows.some((row) => row.branch === 'theirs'));

  await until('the own log was asked for', () => askedSoFar().some((what) => what.includes('--log')));
  late(LOG);
  for (let turns = 0; turns < 20; turns += 1) {
    await turn();
  }
  rounds.draw();
  await turn();
  assert.deepEqual(last(page).rows.map((row) => row.branch), ['theirs']);
  assert.equal(last(page).filling, '', 'the own files are nothing that this page waits for');
  assert.equal(totals(page), 7);
});

test('CRITICAL: a log that was asked for before a round ended does not take the place of the one that has it', async () => {
  const answers: ((text: string) => void)[] = [];
  rig = panel((what) => (what.includes('--log') ? new Promise<string>((resolve) => { answers.push(resolve); }) : /^(run|net):/.test(what) ? NEVER : undefined));
  const { page, rounds } = rig.openRounds();
  const { provider } = rig;
  const shown = provider.roundStores.shown();
  for (const newest of ['2026-12-30T10:00:00Z', '2026-12-30T12:00:00Z']) {
    Object.assign(provider.roundStores, { shown: () => ({ ...shown, store: { ...shown.store, newest } }) });
    rounds.storesLanded();
    await until('the question for the log', () => answers.length > 0);
  }
  await until('the second question', () => answers.length === 2);
  answers[1]!(logged('one', 'two'));
  await until('the newer log', () => totals(page) === 2);
  answers[0]!(LOG);
  for (let turns = 0; turns < 20; turns += 1) {
    await turn();
  }
  rounds.draw();
  await turn();
  assert.equal(totals(page), 2);
});

test('CRITICAL: a server too old to give the rows is asked for the plain log, and one that failed is not started a second time', async () => {
  const asked = (): readonly boolean[] => askedSoFar().filter((what) => what.includes('--log')).map((what) => what.includes('--given-folder'));
  rig = panel((what) => (what.includes('--given-folder') ? 'exit:64' : what.includes('--log') ? LOG : /^(run|net):/.test(what) ? NEVER : undefined));
  const { page } = rig.openRounds();
  await until('the plain log', () => totals(page) === 1);
  assert.deepEqual(asked(), [true, false]);

  rig.provider.dispose();
  rig = panel((what) => (what.includes('--given-folder') ? 'exit:1' : what.includes('--log') ? LOG : /^(run|net):/.test(what) ? NEVER : undefined));
  const failed = rig.openRounds().page;
  await until('the first push', () => tab(failed, 'spots').includes('Reading the log…'));
  await until('the answer', () => !tab(failed, 'spots').includes('Reading the log…'));
  assert.deepEqual(asked(), [true]);
});
