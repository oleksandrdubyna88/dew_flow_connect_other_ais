import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { resolve } from 'node:path';
import { test } from 'node:test';

import { type CheckRecord, parseCheckDocument } from '../consultantHealth';
import { NOTHING_CHOSEN, useStorageSettings } from '../dataDir';
import { forgetFindingsBoard, publishFindings } from '../findingsBoard';
import { familyOf } from '../pathFamily';
import {
  CHECK_DEADLINE_SLACK_MS,
  CHECK_INITIAL_CAP_MS,
  checkArgs,
  type CheckRunPorts,
  runConsultantCheck,
  tightenedCap,
} from '../consultantCheckRun';

/**
 * One Check press, as a process — `coai-mcp --check-consultant --caller <kind>` through ports (E5.3).
 *
 * <p>The exit codes are the contract `.agents/PROJECT.md` fixes: 0 and one JSON document for every classified outcome,
 * 64 for a binary that has never heard of the mode, 65 for a request it refused. The kill cap is the plan round's rule:
 * the process STARTS under a static, generous cap — a previous check's state file carries an expired deadline and a
 * first run has none, so nothing read at launch can be trusted — and the cap is TIGHTENED to the check's own
 * `deadlineUtc` plus slack only from a state file whose `startedUtc` is newer than the spawn. Never extended.</p>
 */

const SPAWN = Date.parse('2026-10-03T10:00:00.000Z');

function record(over: Record<string, unknown> = {}): CheckRecord {
  const parsed = parseCheckDocument(JSON.stringify({ callerKind: 'claude', state: 'checking', ...over }));
  assert.ok(parsed !== undefined, 'the fixture record does not parse');

  return parsed;
}

/** Ports whose process answers `answer` when `finish()` is called, and whose clock and poll the test drives. */
function ports(answer: { code: number; output: string }, state: () => Promise<CheckRecord | undefined> = () => Promise.resolve(undefined)) {
  let now = SPAWN;
  let ticks: (() => void)[] = [];
  let finish: () => void = () => undefined;
  const asked: { args: readonly string[]; capMs: number; stop: () => boolean }[] = [];
  let stopped = 0;
  const port: CheckRunPorts = {
    run: (args, capMs, stop) => {
      asked.push({ args, capMs, stop });
      return new Promise((resolve) => { finish = () => resolve(answer); });
    },
    readState: state,
    nowMs: () => now,
    every: (_ms, tick) => {
      ticks = [...ticks, tick];
      return () => { stopped += 1; ticks = []; };
    },
  };

  return {
    port,
    asked,
    finish: () => finish(),
    at: (ms: number) => { now = ms; },
    tick: async () => { for (const one of ticks) { one(); } await new Promise((resolve) => setImmediate(resolve)); },
    stopped: () => stopped,
  };
}

test('the check is run as the one-shot mode, for that caller kind, under the static cap', async () => {
  const kit = ports({ code: 0, output: JSON.stringify(record({ state: 'answered' })) });
  const done = runConsultantCheck('gemini', kit.port);
  kit.finish();
  await done;

  assert.deepEqual(kit.asked[0]?.args, ['--check-consultant', '--caller', 'gemini']);
  assert.equal(kit.asked[0]?.capMs, CHECK_INITIAL_CAP_MS);
});

test('exit 0 with one document is reported — every classified outcome, unavailable included', async () => {
  const kit = ports({ code: 0, output: JSON.stringify(record({ state: 'unavailable', reason: 'not configured' })) });
  const done = runConsultantCheck('claude', kit.port);
  kit.finish();
  const result = await done;

  assert.equal(result.kind, 'reported');
  assert.equal(result.kind === 'reported' ? result.record.state : '', 'unavailable');
});

test('exit 64 is a server too old for the mode', async () => {
  const kit = ports({ code: 64, output: '' });
  const done = runConsultantCheck('claude', kit.port);
  kit.finish();

  assert.deepEqual(await done, { kind: 'too-old' });
});

test('exit 65 is a refusal, with the server\'s words when stdout has any and the exit code when it has none', async () => {
  const said = ports({ code: 65, output: JSON.stringify({ error: '--check-consultant needs --caller' }) });
  const one = runConsultantCheck('claude', said.port);
  said.finish();
  assert.deepEqual(await one, { kind: 'refused', said: '--check-consultant needs --caller' });

  const silent = ports({ code: 65, output: '' });
  const two = runConsultantCheck('claude', silent.port);
  silent.finish();
  const result = await two;
  assert.equal(result.kind, 'refused');
  assert.match(result.kind === 'refused' ? result.said : '', /65/u);
});

test('anything else is a crash that names what happened — a kill at the cap, an exit code, a body that is not a result', async () => {
  const cases: readonly { readonly answer: { code: number; output: string }; readonly pattern: RegExp }[] = [
    { answer: { code: -1, output: '' }, pattern: /stopped/u },
    { answer: { code: 74, output: '' }, pattern: /74/u },
    { answer: { code: 0, output: 'not json' }, pattern: /result/u },
  ];
  for (const { answer, pattern } of cases) {
    const kit = ports(answer);
    const done = runConsultantCheck('claude', kit.port);
    kit.finish();
    const result = await done;
    assert.equal(result.kind, 'crashed', `exit ${answer.code} was not a crash`);
    assert.match(result.kind === 'crashed' ? result.why : '', pattern);
  }
});

test('before any fresher state file the cap is the static one — the stop never fires early', async () => {
  const kit = ports({ code: 0, output: '{}' });
  const done = runConsultantCheck('claude', kit.port);
  kit.at(SPAWN + CHECK_INITIAL_CAP_MS - 1);

  assert.equal(kit.asked[0]?.stop(), false, 'a cap derived from nothing killed a check that was still inside its static allowance');
  kit.finish();
  await done;
});

test('a state file from BEFORE the spawn never tightens the cap — its deadline is a previous check\'s', async () => {
  const old = record({ startedUtc: '2026-10-03T09:00:00.0000000Z', deadlineUtc: '2026-10-03T09:07:00.0000000Z' });
  const kit = ports({ code: 0, output: '{}' }, () => Promise.resolve(old));
  const done = runConsultantCheck('claude', kit.port);
  await kit.tick();
  kit.at(SPAWN + 60_000);

  assert.equal(kit.asked[0]?.stop(), false, 'a previous check\'s expired deadline killed this one at once');
  kit.finish();
  await done;
});

test('a state file the check wrote after the spawn tightens the cap to its deadline plus slack', async () => {
  const mine = record({ startedUtc: '2026-10-03T10:00:01.0000000Z', deadlineUtc: '2026-10-03T10:07:00.0000000Z' });
  const kit = ports({ code: 0, output: '{}' }, () => Promise.resolve(mine));
  const done = runConsultantCheck('claude', kit.port);
  await kit.tick();
  const deadline = Date.parse('2026-10-03T10:07:00.000Z');

  kit.at(deadline + CHECK_DEADLINE_SLACK_MS - 1);
  assert.equal(kit.asked[0]?.stop(), false);
  kit.at(deadline + CHECK_DEADLINE_SLACK_MS + 1);
  assert.equal(kit.asked[0]?.stop(), true, 'a check past its own promised end was left running');
  kit.finish();
  await done;
});

test('the cap is tightened only — a fresher file promising a later end never extends the static allowance', () => {
  const capAt = SPAWN + CHECK_INITIAL_CAP_MS;
  const late = record({ startedUtc: '2026-10-03T10:00:01.0000000Z', deadlineUtc: '2026-10-04T10:00:00.0000000Z' });

  assert.equal(tightenedCap(capAt, SPAWN, late), capAt);
  assert.equal(tightenedCap(capAt, SPAWN, undefined), capAt);
  assert.equal(tightenedCap(capAt, SPAWN, record({ startedUtc: '2026-10-03T10:00:01.0000000Z', deadlineUtc: 'soon' })), capAt,
    'a deadline nobody can parse tightened the cap to NaN');
});

test('an early exit ends the run at once, and the state poll stops with it', async () => {
  const kit = ports({ code: 64, output: '' });
  const done = runConsultantCheck('claude', kit.port);
  kit.finish();
  await done;

  assert.equal(kit.stopped(), 1, 'the poll of the state file outlived the process it was watching');
});

test('a state read that throws is a tick that tightens nothing — never the reason the run fails', async () => {
  const kit = ports({ code: 0, output: JSON.stringify(record({ state: 'answered' })) }, () => Promise.reject(new Error('EBUSY')));
  const done = runConsultantCheck('claude', kit.port);
  await kit.tick();
  kit.finish();

  assert.equal((await done).kind, 'reported');
});

test('a check under a missing NAMED data root spawns nothing and says why — the server would make the folder (names and a missing root, 3.3)', async () => {
  // research/PLAN_names_and_a_missing_root.md story 3.3: the Consultant tab's Check and the Models tab's ✓ Check launched
  // `--check-consultant` / `--check-model` with no guard, and the server's lock made `<root>/consultations/health` —
  // the named root with it. The survey (`consultantsProbe.asked`) was already held; the checks are held the same way.
  const root = resolve('/srv/coai-missing-for-a-check');
  forgetFindingsBoard();
  useStorageSettings({ directory: root, side: '' }, NOTHING_CHOSEN);
  publishFindings([{ key: 'coai.dataDirectory', place: 'setup/mcp', value: root, family: familyOf(process.platform), state: 'missing', owner: '' }]);
  try {
    let spawned = 0;
    const port = {
      run: () => { spawned += 1; return Promise.resolve({ code: 0, output: JSON.stringify(record({ state: 'answered' })) }); },
      readState: () => Promise.resolve(undefined),
      nowMs: () => SPAWN,
      every: () => () => undefined,
    };

    const caller = await runConsultantCheck('claude', port);
    const model = await runConsultantCheck('model-codex-2', port, '{"row":{"id":"codex-2"}}');

    assert.equal(spawned, 0, 'a check was spawned under a data root that is not there — the server\'s lock makes it');
    for (const result of [caller, model]) {
      assert.equal(result.kind, 'crashed');
      assert.match(result.kind === 'crashed' ? result.why : '', /was not found on this machine .*The check was not started — nothing was sent\./u);
    }
  } finally {
    useStorageSettings(NOTHING_CHOSEN, NOTHING_CHOSEN);
    forgetFindingsBoard();
  }
});

test('a check whose data root the board has not heard is missing is spawned as before', async () => {
  forgetFindingsBoard();
  let spawned = 0;
  const port: CheckRunPorts = {
    run: () => { spawned += 1; return Promise.resolve({ code: 64, output: '' }); },
    readState: () => Promise.resolve(undefined),
    nowMs: () => SPAWN,
    every: () => () => undefined,
  };

  assert.deepEqual(await runConsultantCheck('claude', port), { kind: 'too-old' });
  assert.equal(spawned, 1);
});

test('a further consultant is checked by name: --consultant follows --caller, and the first consultant\'s arguments are unchanged (E2.S4)', async () => {
  const kit = ports({ code: 0, output: JSON.stringify(record({ state: 'answered' })) });
  const done = runConsultantCheck('claude', kit.port, '', 'agy-2');
  kit.finish();
  await done;

  // Would see the first consultant's argv (and so a paid turn of the wrong model) if the name were left out.
  assert.deepEqual(kit.asked[0]?.args, ['--check-consultant', '--caller', 'claude', '--consultant', 'agy-2']);
  assert.deepEqual(checkArgs('claude'), ['--check-consultant', '--caller', 'claude']);
  assert.deepEqual(checkArgs('claude', ''), ['--check-consultant', '--caller', 'claude'], 'an empty name is the first consultant');
});
