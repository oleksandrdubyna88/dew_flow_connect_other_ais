import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { FEATURES } from '../binaryFeatures';
import { type CheckRecord, type ConsultantsReport, type HealthFile, parseCheckDocument, parseConsultantsAnswer } from '../consultantHealth';
import { healthKey } from '../consultantHealthKey';
import { type SideFiles, readSide, seenOf, withBeatsSeen } from '../consultantHealthRead';
import {
  type ConsultantHealthState,
  type ProbeShown,
  type ThisSideHealth,
  type WhichConsultant,
  reportedAbout,
  reportedSnippet,
  rowHealth,
} from '../consultantHealthState';

/**
 * One health block per consultant (E2.S4 of todo/PLAN_cons_asks_several_consultants.md): the block of a caller's first consultant is
 * today's block, under the kind's own key; the block of a further one is about ITS row of the survey (the `consultant` member), ITS
 * check file (`also-<kind>-<name>.check.json`), and a Check press that names it. Each assertion says what it would see if the behaviour
 * were deleted.
 */

const NOW = Date.parse('2026-10-03T10:01:00.0000000Z');
const MANY: readonly string[] = [FEATURES.consultantRow, FEATURES.consultantsMany];
const FURTHER_KEY = healthKey('claude', 1, 'agy-2');

function check(over: Record<string, unknown> = {}): CheckRecord {
  const parsed = parseCheckDocument(JSON.stringify({
    callerKind: 'claude', state: 'answered', startedUtc: '2026-10-03T09:00:00.0000000Z',
    deadlineUtc: '2026-10-03T09:07:00.0000000Z', heartbeatUtc: '2026-10-03T09:00:00.0000000Z',
    finishedUtc: '2026-10-03T09:01:00.0000000Z', heartbeatStaleAfterSeconds: 60, side: 'windows', vendor: 'codex',
    runtime: 'codex', model: 'gpt-x', answered: true, markerRead: true, canary: 'denied-by-cli-unattributed', seconds: 42, ...over,
  }));
  assert.ok(parsed !== undefined, 'the fixture check does not parse');

  return parsed;
}

/** The survey's first row of the caller, and — with `consultant` set — a further one for the same caller. */
function row(over: Record<string, unknown> = {}): Record<string, unknown> {
  return {
    callerKind: 'claude', consultant: 'codex-2', available: true, vendor: 'codex', runtime: 'codex', model: 'gpt-x',
    cli: { probed: true, found: true, version: '0.1.0', authSource: 'own auth', note: '' },
    limitation: { standing: 'confined', text: 'read-only sandbox', evidence: 'source', source: 'documented upstream' },
    agy: null, failureCurrent: false,
    ...over,
  };
}

const FIRST = row();
const FURTHER = row({ consultant: 'agy-2', vendor: 'antigravity', runtime: 'antigravity', model: 'gemini-x', cli: { probed: true, found: true, version: '1.2.15', authSource: 'agy auth', note: '' } });

function answered(rows: readonly Record<string, unknown>[], side = 'windows'): ProbeShown {
  const answer = parseConsultantsAnswer(0, JSON.stringify({ utc: '2026-10-03T10:00:00.0000000Z', side, consultants: rows }));
  assert.ok(answer.kind === 'answered', 'the fixture report does not parse');

  return answer;
}

function files(checks: Readonly<Record<string, CheckRecord>>, report?: ConsultantsReport): SideFiles {
  return {
    report: report === undefined ? undefined : { kind: 'found', value: report },
    checks: Object.fromEntries(Object.entries(checks).map(([key, one]): [string, HealthFile<CheckRecord>] => [key, { kind: 'found', value: one }])),
  };
}

function thisSide(over: Partial<ThisSideHealth> = {}): ThisSideHealth {
  return { label: 'Windows', probe: answered([FIRST, FURTHER]), files: files({}), checking: [], runs: {}, ...over };
}

function state(over: Partial<ThisSideHealth> = {}): ConsultantHealthState {
  return { thisSide: thisSide(over), otherSides: [], nowMs: NOW };
}

const FIRST_AT: WhichConsultant = { name: 'codex-2', position: 0, several: true, features: MANY };
const FURTHER_AT: WhichConsultant = { name: 'agy-2', position: 1, several: true, features: MANY };
const FIRST_ID = { vendor: 'codex', model: 'gpt-x' };
const FURTHER_ID = { vendor: 'antigravity', model: 'gemini-x' };

test('a further consultant\'s block is about ITS row of the survey — its CLI, not the first consultant\'s', () => {
  const block = rowHealth('claude', FURTHER_ID, state(), FURTHER_AT).thisSide;

  // Would see "codex CLI 0.1.0" (the first row, found by the caller kind alone) if the row were looked up by the kind only.
  assert.match(block.cli, /antigravity CLI 1\.2\.15/u);
  assert.equal(rowHealth('claude', FIRST_ID, state(), FIRST_AT).thisSide.cli.startsWith('codex CLI 0.1.0'), true, 'the first consultant keeps the first row');
});

test('each block reads its own check file: the first the kind\'s, a further one the also-key\'s — neither shows the other\'s verdict', () => {
  const checks = {
    claude: check({ vendor: 'codex', model: 'gpt-x', seconds: 11 }),
    [FURTHER_KEY]: check({ callerKind: FURTHER_KEY, vendor: 'antigravity', model: 'gemini-x', seconds: 99 }),
  };
  const files_ = files(checks);
  const first = rowHealth('claude', FIRST_ID, state({ files: files_, probe: answered([row({ check: undefined }), row({ consultant: 'agy-2', vendor: 'antigravity', model: 'gemini-x' })]) }), FIRST_AT).thisSide;
  const further = rowHealth('claude', FURTHER_ID, state({ files: files_, probe: answered([row(), row({ consultant: 'agy-2', vendor: 'antigravity', model: 'gemini-x' })]) }), FURTHER_AT).thisSide;

  // Would see "answered in 99 s" under the first (or 11 under the further) if both blocks read `checks[kind]`.
  assert.match(first.check.lines.join(' '), /answered in 11 s/u);
  assert.match(further.check.lines.join(' '), /answered in 99 s/u);
});

test('a Check button names its consultant by the key the server files its health under, and the first by the kind, as before', () => {
  assert.equal(rowHealth('claude', FIRST_ID, state(), FIRST_AT).thisSide.checkButton?.id, 'claude');
  // Would see id 'claude' for both if the id were the kind: a press on the second would check the first consultant, and pay for it.
  assert.equal(rowHealth('claude', FURTHER_ID, state(), FURTHER_AT).thisSide.checkButton?.id, FURTHER_KEY);
});

test('a window\'s own check in flight marks ONLY that consultant\'s block busy', () => {
  const running = state({ checking: [FURTHER_KEY] });

  const further = rowHealth('claude', FURTHER_ID, running, FURTHER_AT).thisSide;
  const first = rowHealth('claude', FIRST_ID, running, FIRST_AT).thisSide;
  // Would see both buttons disabled "Checking…" if the flag were matched by caller kind.
  assert.equal(further.checkButton?.disabled, true);
  assert.equal(further.checkButton?.label, 'Checking…');
  assert.equal(first.checkButton?.disabled, false);
  assert.equal(first.check.busy, false);
});

test('a press that could not report is said under the consultant it was for, and not under another', () => {
  const crashed = { result: { kind: 'crashed', why: 'it was stopped' } as const, landedUtc: '2026-10-03T10:00:30.0000000Z' };
  const further = rowHealth('claude', FURTHER_ID, state({ runs: { [FURTHER_KEY]: crashed } }), FURTHER_AT).thisSide;
  const first = rowHealth('claude', FIRST_ID, state({ runs: { [FURTHER_KEY]: crashed } }), FIRST_AT).thisSide;

  assert.match(further.check.lines.join(' '), /it was stopped/u);
  assert.doesNotMatch(first.check.lines.join(' '), /it was stopped/u);
});

test('against an older coai-mcp the further Check is shown DISABLED with the reason, and a first consultant\'s is unchanged', () => {
  const older = state({ probe: answered([FIRST]) });
  const further = rowHealth('claude', FURTHER_ID, older, { ...FURTHER_AT, features: [FEATURES.consultantRow] }).thisSide;

  assert.equal(further.checkButton?.disabled, true);
  assert.match(further.checkButton?.reason ?? '', /asks only the first model/u);
  // The same sentence is drawn as a notice, so it is read without hovering.
  assert.ok(further.notices.some((one) => /asks only the first model/u.test(one)), further.notices.join(' | '));
  const first = rowHealth('claude', FIRST_ID, older, { ...FIRST_AT, features: [FEATURES.consultantRow] }).thisSide;
  assert.equal(first.checkButton?.disabled, false);
  assert.equal(first.checkButton?.reason, undefined);
});

test('the older-binary reason is not claimed before the binary has answered, nor where there is no binary at all', () => {
  const settling = rowHealth('claude', FURTHER_ID, state({ probe: answered([FIRST]) }), { ...FURTHER_AT, features: undefined }).thisSide;
  assert.equal(settling.checkButton, undefined, 'a cold start is not an older binary');
  assert.doesNotMatch(settling.notices.join(' '), /asks only the first model/u);

  const none = rowHealth('claude', FURTHER_ID, state({ probe: { kind: 'not-installed' } }), { ...FURTHER_AT, features: [] }).thisSide;
  assert.equal(none.checkButton, undefined);
  assert.match(none.notices.join(' '), /not installed/u, 'the one reason that holds is said');
});

test('a binary that lists the feature but has no row for the consultant yet says so, and offers no Check', () => {
  const block = rowHealth('claude', FURTHER_ID, state({ probe: answered([FIRST]) }), FURTHER_AT).thisSide;

  assert.equal(block.checkButton, undefined);
  assert.match(block.notices.join(' '), /did not report this consultant/u);
});

test('a report written before the member reads its one row as the first consultant — a further block finds nothing in it', () => {
  const oldReport = answered([{ ...FIRST, consultant: undefined }]);
  const first = rowHealth('claude', FIRST_ID, state({ probe: oldReport }), FIRST_AT).thisSide;

  assert.match(first.cli, /codex CLI 0\.1\.0/u, 'the first row is found without the member');
  assert.equal(first.notices.length, 0);
});

test('a block says which consultant it is about when the caller asks several, and nothing when it asks one', () => {
  assert.equal(rowHealth('claude', FURTHER_ID, state(), FURTHER_AT).thisSide.who, 'agy-2');
  assert.equal(rowHealth('claude', FIRST_ID, state(), FIRST_AT).thisSide.who, 'codex-2');
  assert.equal(rowHealth('claude', FIRST_ID, state(), { ...FIRST_AT, several: false }).thisSide.who, '');
  assert.equal(rowHealth('claude', FIRST_ID, state()).thisSide.who, '', 'the old three-argument call is the first consultant alone');
});

test('another side\'s block for a further consultant reads that side\'s own row and file, read-only', () => {
  const other = {
    label: 'WSL: Ubuntu', dir: '//wsl/coai',
    files: files({ [FURTHER_KEY]: check({ callerKind: FURTHER_KEY, seconds: 7, vendor: 'antigravity', model: 'gemini-x' }) },
      (answered([row({ cli: { probed: true, found: false, version: '', authSource: '', note: 'no first' } }), FURTHER], 'wsl') as { report: ConsultantsReport }).report),
  };
  const block = rowHealth('claude', FURTHER_ID, { ...state(), otherSides: [other] }, FURTHER_AT).otherSides[0]!;

  assert.equal(block.readOnly, true);
  assert.match(block.cli, /antigravity CLI 1\.2\.15/u);
  assert.match(block.check.lines.join(' '), /answered in 7 s/u);
  assert.equal(block.checkButton, undefined);
});

test('the question a Check\'s confirmation asks — who it is for — is answered from the row of the consultant pressed', () => {
  const probe = answered([FIRST, FURTHER]);

  assert.deepEqual(reportedAbout(probe, 'claude'), FIRST_ID);
  // Would see the first consultant's vendor in the modal for the second's Check if the row were found by the kind alone.
  assert.deepEqual(reportedAbout(probe, 'claude', 'agy-2'), FURTHER_ID);
  assert.deepEqual(reportedAbout(probe, 'claude', 'nobody'), { vendor: '', model: '' });
});

test('an agy allow rule is copied from the row of the consultant whose Copy was pressed', () => {
  const agy = { settingsPath: '/home/u/.gemini/settings.json', snippet: 'command(git grep)', snippetWarning: 'a prefix rule is not read-only' };
  const probe = answered([FIRST, { ...FURTHER, agy }]);

  assert.equal(reportedSnippet(probe, 'claude'), undefined, 'the first consultant has no rule — its row is not the further one');
  assert.equal(reportedSnippet(probe, 'claude', 'agy-2')?.text, 'command(git grep)');
});

test('the file reader reads a further consultant\'s check by its key, beside the kinds, and leaves the first\'s alone', async () => {
  const seen: string[] = [];
  const read = (path: string) => {
    seen.push(path);
    return Promise.resolve(path.endsWith(`${FURTHER_KEY}.check.json`)
      ? { kind: 'bytes' as const, bytes: new TextEncoder().encode(JSON.stringify({ callerKind: FURTHER_KEY, state: 'answered', seconds: 5 })) }
      : { kind: 'absent' as const });
  };
  const side = await readSide('/data', ['claude', FURTHER_KEY], { read }, true);

  assert.deepEqual(Object.keys(side?.checks ?? {}), [FURTHER_KEY], 'the file that is there is read under its key; an absent first reads as nothing');
  assert.ok(seen.includes(`/data/consultations/health/${FURTHER_KEY}.answer.json`), 'its outcome files are read on this side too, so an answer re-asks the server');
});

test('the heartbeat of a further consultant\'s check that only the survey carries is sighted under ITS key', () => {
  const beat = '2026-10-03T09:59:00.0000000Z';
  const running = row({ consultant: 'agy-2', check: { callerKind: FURTHER_KEY, state: 'checking', startedUtc: beat, heartbeatUtc: beat, deadlineUtc: '2026-10-03T10:09:00.0000000Z' } });
  const report = (answered([FIRST, running]) as { report: ConsultantsReport }).report;
  const record = report.consultants[1]!.check!;
  const sighted = withBeatsSeen(files({}, report), undefined, 1_000);

  // Would see "now" (the instant asked) instead of 1000 if the sighting were registered under the kind: the clock would restart every poll.
  assert.equal(seenOf(sighted, FURTHER_KEY, record, 9_999), 1_000);
});
