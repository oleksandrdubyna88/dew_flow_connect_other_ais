import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { randomUUID } from 'node:crypto';
import * as fs from 'node:fs';
import * as path from 'node:path';
import { projectDirNames, promptsFrom } from '../claudeSessions';
import { MOST_PER_PROMPT, MOST_PROMPTS, NOTHING_OF_YOURS } from '../sessionPrompts';
import { RemoteRead, UNREADABLE_SAID } from '../remoteFrame';
import { RemoteAnswer, RoadSeams, answerFrom, nextStep, onePerTerminal, promptsSaid, reachOf, readsKey, remoteRoad } from '../remoteRead';
import type { HostStanding } from '../remoteHosts';
import { HOSTS_SAID } from '../remoteHostsSaid';
import type { RefusalChange, RefusalsFile } from '../remoteRefusals';
import {
  H, S, NAME, ID, ID2, ID3, KB, KB_FOLDER, NOW, answered, refusedRun, frame, data, asks, said, ai, reg, idFrame, cutFrame, fallbackFrame, titlesFrame, candidate,
  Script, world, World, sequence, refusal, FALLBACK_FOLDERS,
} from './remoteRoadFakes';

/**
 * The one road from a terminal to its remote Claude session (E2.S3, contract C4), the second half: the reach of a live terminal, the meaning of a cut, the context key, the prompts of the
 * tail, the five things the host road says, the double press, the re-check before each spawn, the folders of a picked file and the format characters. The fakes are `remoteRoadFakes.ts`.
 */
test('S3-T9: the reach takes the host from a LIVE terminal', () => {
  const key = {};
  const other = {};
  const another = {};
  const live = (...rows: readonly [object, string, boolean?][]) => rows.map(([one, name, exited]) => ({ key: one, name, exited: exited ?? false }));

  const restored = reachOf(live([other, NAME], [another, 'bash']), undefined, NAME);
  assert.deepEqual(restored, { kind: 'terminal', key: other, name: NAME });

  const closed = reachOf(live([another, 'bash']), undefined, NAME);
  assert.equal(closed.kind, 'refused', 'a closed terminal\'s VM was read');
  assert.equal(refusal(closed), `The terminal “${NAME}” is not open — open it to read its Claude session.`);

  const exited = reachOf(live([other, NAME, true]), undefined, NAME);
  assert.equal(exited.kind, 'refused', 'a closed terminal\'s VM was read');

  const several = reachOf(live([other, NAME], [another, NAME]), undefined, NAME);
  assert.equal(refusal(several), `2 terminals are called “${NAME}” — open the one you mean and press again.`);

  const renamed = reachOf(live([key, 'Creds: h2 / s2'], [other, NAME]), key, NAME);
  assert.deepEqual(renamed, { kind: 'terminal', key, name: 'Creds: h2 / s2' }, 'the recorded name was used instead of the live one');

  const keyedGone = reachOf(live([key, 'bash', true], [other, NAME]), key, NAME);
  assert.deepEqual(keyedGone, { kind: 'terminal', key: other, name: NAME }, 'an exited keyed terminal was kept');
});

function foundOf(lines: readonly string[], cut: boolean): Extract<RemoteRead, { kind: 'found' }> {
  return { kind: 'found', via: 'registry', sessionId: ID, cwd: KB, name: 'kb', folder: KB_FOLDER, lines, cut };
}

test('S3-T10: a cut is decided once, by the purpose', () => {
  const truncated = `No question was found in the last 4 MiB of the session on “${H}” that were read; an older one may be beyond the cut.`;
  const cutNo = answerFrom(foundOf([said('x'), ai('t')], true), 'question', H);
  assert.deepEqual(cutNo, { kind: 'refused', refusal: truncated }, 'a cut tail was reported as nothing asked');

  const cutYes = answerFrom(foundOf([said('x'), asks('q1')], true), 'question', H);
  assert.deepEqual(cutYes, { kind: 'lines', lines: [said('x'), asks('q1')], note: '' });

  const wholeNo = answerFrom(foundOf([said('x')], false), 'question', H);
  assert.deepEqual(wholeNo, { kind: 'lines', lines: [said('x')], note: '' }, 'a whole tail with no question was refused as cut');

  const strange = JSON.stringify({ type: 'assistant', message: { content: [{ type: 'tool_use', id: 'a', name: 'AskUserQuestion', input: { prompts: [] } }] } });
  assert.equal(answerFrom(foundOf([strange], true), 'question', H).kind, 'lines', 'a question this build could not read was called "cut"');

  const note = 'Only the last 4 MiB of this session were read, so its first prompts are not shown.';
  assert.deepEqual(answerFrom(foundOf([said('x')], true), 'prompts', H), { kind: 'lines', lines: [said('x')], note });
  assert.deepEqual(answerFrom(foundOf([said('x')], false), 'prompts', H), { kind: 'lines', lines: [said('x')], note: '' });
});

test('S3-T10b: the cut is read in remoteRead.ts only — no module that takes the road\'s answer reads it', () => {
  const dir = path.join(__dirname, '..', '..', 'src');
  const files = fs.readdirSync(dir).filter((name) => name.endsWith('.ts'));
  const talksToTheRoad = (text: string): boolean => /from '\.\/(remoteFrame|remoteRead|remoteSessionHost)'/u.test(text);
  // `waitingSaid.ts` is named, not found: the words of the doors must never read the cut, whatever they import (S4, the S3 review).
  const named = ['waitingSaid.ts'];
  const readers = files.filter((name) => named.includes(name) || talksToTheRoad(fs.readFileSync(path.join(dir, name), 'utf8')));
  for (const wanted of ['remoteRead.ts', 'remoteSessionHost.ts', ...named]) {
    assert.ok(readers.includes(wanted), `the scan did not find ${wanted}, so it proves nothing`);
  }
  assert.ok(/\.cut\b/u.test(fs.readFileSync(path.join(dir, 'remoteRead.ts'), 'utf8')), 'remoteRead.ts does not read the cut, so the one place is not the one place');
  const stray = readers.filter((name) => name !== 'remoteRead.ts')
    .filter((name) => /\bcut\b/u.test(fs.readFileSync(path.join(dir, name), 'utf8')));
  assert.deepEqual(stray, [], 'a cut tail was reported as nothing asked: a module other than remoteRead.ts reads `cut`');
});

test('S4-T9: the context key follows the name and the answer', () => {
  const none: readonly HostStanding[] = [];
  const no: readonly HostStanding[] = [{ host: H, answer: 'no', how: 'person', askedUtc: NOW }];
  const yes: readonly HostStanding[] = [{ host: H, answer: 'yes', how: 'person', askedUtc: NOW }];

  assert.equal(readsKey(NAME, none), true, 'a Creds terminal with no answer yet hides the items');
  assert.equal(readsKey(NAME, yes), true, 'a host that said yes hides the items');
  assert.equal(readsKey(NAME, no), false, 'a host that said no still shows the items');
  assert.equal(readsKey('Creds: before x', none), true, 'a bad creds name hides the items that explain it');
  assert.equal(readsKey('Creds: h / s.x', no), true, 'a bad creds name was judged by an answer of some host');
  for (const other of ['bash', 'pwsh', 'Creds run: x', 'Creds VPN: x', 'creds: h / s', '']) {
    assert.equal(readsKey(other, yes), false, `the terminal “${other}” shows the items`);
  }
  assert.equal(readsKey(`Creds: other-host / ${S}`, no), true, 'the answer of one host was applied to another');
});

test('S4-T5b: what Asked shows for a terminal is the person\'s words of the tail, earliest first, with the same rules as the local file', async () => {
  const lines = [said('first'), ai('t'), asks('q1'), said('second'), '{broken half line', said('third')];
  assert.deepEqual(promptsSaid({ kind: 'lines', lines, note: '' }), { asked: ['first', 'second', 'third'], refusal: '' });

  const NOTE = 'Only the last 4 MiB of this session were read, so its first prompts are not shown.';
  assert.deepEqual(promptsSaid({ kind: 'lines', lines, note: NOTE }), { asked: ['first', 'second', 'third'], refusal: NOTE }, 'the cut note was not carried beside the prompts');
  assert.deepEqual(promptsSaid({ kind: 'lines', lines: [ai('t')], note: '' }), { asked: [], refusal: NOTHING_OF_YOURS }, 'a tail without a prompt was not the local sentence');
  assert.deepEqual(promptsSaid({ kind: 'lines', lines: [ai('t')], note: NOTE }), { asked: [], refusal: NOTE }, 'a part of a session without a prompt claimed nothing was ever written');
  assert.deepEqual(promptsSaid({ kind: 'refused', refusal: 'ssh said no' }), { asked: [], refusal: 'ssh said no' }, 'the road\'s refusal was changed');

  const long = said('x'.repeat(MOST_PER_PROMPT + 10));
  const cut = promptsSaid({ kind: 'lines', lines: [long], note: '' }).asked[0] ?? '';
  assert.ok(cut.length < MOST_PER_PROMPT + 100 && cut.includes('(cut here'), 'a long prompt was not cut as the local reader cuts it');
  const many = Array.from({ length: MOST_PROMPTS + 5 }, (_, index) => said(`p${index}`));
  const kept = promptsSaid({ kind: 'lines', lines: many, note: '' }).asked;
  assert.equal(kept.length, MOST_PROMPTS, 'more prompts than the local reader shows were handed over');
  assert.equal(kept[0], 'p0', 'the earliest prompts are not the ones kept');
});

/** The run folder this test run owns (`inRunFolder.cjs` has checked it is set): the one place a test file may be written. */
function runFolder(): string {
  const folder = process.env['COAI_TEST_RUN_FOLDER'];
  assert.ok(folder !== undefined && folder.length > 0, 'the run folder is not set');

  return folder;
}

test('S4-T5b: the same lines give the same prompts from a REAL file and from the road', async () => {
  const lines = [said('alpha'), ai('t'), said('b'.repeat(MOST_PER_PROMPT + 5)), asks('q1'), said('gamma')];
  const file = path.join(runFolder(), `prompts-${randomUUID()}.jsonl`);
  fs.writeFileSync(file, `${lines.join('\n')}\n`);
  try {
    const local = await promptsFrom(file);
    const road = promptsSaid({ kind: 'lines', lines, note: '' }).asked;

    assert.equal(local.kind, 'said', 'the file was not read as a session with prompts, so the comparison below proves nothing');
    assert.equal(road.length, 3, 'the fixture does not hold the three prompts this test is about');
    assert.deepEqual(road, local.kind === 'said' ? local.said : [], 'the road and the file read one session into different prompts');
  } finally {
    fs.rmSync(file, { force: true });
  }
});

test('S4-T5b: the local file reader and the road\'s lines make a prompt by ONE function, not two copies', () => {
  // No file here on purpose: a real file would need a temp folder, and the rule that makes the prompts the same is that both readers
  // call promptIn. A scan, with its companion that it still finds the local reader and the one over lines.
  const text = fs.readFileSync(path.join(__dirname, '..', '..', 'src', 'claudeSessions.ts'), 'utf8');
  const local = /async function promptsOf\([\s\S]*?\n\}\n/u.exec(text)?.[0] ?? '';
  const lines = /export function promptsIn\([\s\S]*?\n\}\n/u.exec(fs.readFileSync(path.join(__dirname, '..', '..', 'src', 'sessionPrompts.ts'), 'utf8'))?.[0] ?? '';

  assert.ok(local.includes('eachLine(') && lines.includes('for ('), 'the scan no longer finds the two readers, so it proves nothing');
  assert.ok(local.includes('promptIn('), 'the file reader makes a prompt by its own code: the road and the file can disagree');
  assert.ok(lines.includes('promptIn') && !lines.includes('humanSaid('), 'the lines reader makes a prompt by its own code: the road and the file can disagree');
  assert.ok(!local.includes('MOST_PER_PROMPT'), 'the file reader cuts a prompt itself, beside the shared function');
});

test('S3-T11: the host road says five different things', async () => {
  const road = async (script: Script): Promise<string> => refusal(await remoteRoad(world({ script }).seams, NAME, 'question'));
  const absent = await road(() => answered(frame('COAI-NO-SESSION')));
  const unreadable = await road(() => answered('Welcome\nno frame here\n'));
  const ambiguous = await road(() => answered(frame('COAI-PANE 0.0 %1 1000', 'COAI-PANE 0.1 %2 1001')));
  const truncated = await road(() => answered(cutFrame([said('x')])));
  const ssh = await road(() => refusedRun(`ssh could not read from “${H}”: Permission denied (publickey).`));

  assert.notEqual(unreadable, absent, 'an unreadable session was reported as no session');
  const all = [absent, unreadable, ambiguous, truncated, ssh];
  assert.equal(new Set(all).size, 5, 'two different failures gave one sentence');
  assert.ok(all.every((one) => one.includes(H)), `a sentence does not name the host: ${all.join(' | ')}`);
  assert.match(truncated, /last 4 MiB/u, 'the cut sentence is not the truncated one');

  // The unreadable sentence carries the clause of ITS fault, and a missing session file is not a missing tmux session.
  assert.ok((await road(() => ({ kind: 'answered', code: 3, stdout: '' }))).includes(UNREADABLE_SAID.exit), 'the clause of an exit code is not in the sentence');
  assert.ok((await road(() => answered(frame('COAI-BAD tool')))).includes(UNREADABLE_SAID.tool), 'the clause of a missing tool is not in the sentence');
  const noFile = await road(() => answered(frame('COAI-PANE 0.0 %1 1000', 'COAI-CLAUDE 0.0 2000 5', 'COAI-REGISTRY 2000 ok', ...data(reg({ procStart: undefined })), `COAI-TRANSCRIPT ${ID} 0`)));
  assert.notEqual(noFile, absent, 'a missing session file was reported as no tmux session');
  assert.ok(noFile.includes(H) && noFile.includes(S));
});

test('S3-T12: a double press starts one child and one question', async () => {
  const latch = onePerTerminal<object>();
  const one = world({ list: [], holdDoor: true });
  const terminal = {};
  const road = (key: object): Promise<RemoteAnswer> => latch(key, () => remoteRoad(one.seams, NAME, 'question'));

  const first = road(terminal);
  const second = road(terminal);
  // The door is asked of the keeper's queue, so it is reached a few steps later. The wait is bounded, and it stops
  // when the first read settled without reaching it: a regression then fails here and does not hang the worker.
  let settled = false;
  void first.then(() => { settled = true; }, () => { settled = true; });
  const deadline = Date.now() + 5000;
  while (one.w.releases.length === 0) {
    assert.ok(!settled, 'the first read ended before the door was reached');
    assert.ok(Date.now() < deadline, 'the door was not reached within 5 s');
    await new Promise<void>((resolve) => { setImmediate(resolve); });
  }
  one.w.releases.forEach((release) => { release(); });
  const [a, b] = await Promise.all([first, second]);

  assert.equal(one.w.asks.length, 0, 'a double press asked');
  assert.equal(one.w.runs.length, 1, 'a double press spawned two ssh');
  assert.equal(a.kind, 'lines');
  assert.equal(refusal(b), 'The Claude session of this terminal is still being read — the second press was ignored.');

  const again = await road(terminal);
  assert.equal(again.kind, 'lines', 'the latch stayed shut after the first read ended');

  const both = world({});
  const mine = onePerTerminal<object>();
  const answers = await Promise.all([{}, {}].map((key) => mine(key, () => remoteRoad(both.seams, NAME, 'question'))));
  assert.deepEqual(answers.map((one2) => one2.kind), ['lines', 'lines']);
  assert.equal(both.w.runs.length, 2, 'two terminals at once did not each read');

  const failing = onePerTerminal<object>();
  const key = {};
  await assert.rejects(() => failing(key, async () => { throw new Error('seam failed'); }), /seam failed/u);
  assert.equal((await failing(key, async () => ({ kind: 'lines', lines: [], note: '' }))).kind, 'lines', 'a failed read left the latch shut');
});

test('S3-T13: the terminal is re-checked just before EACH spawn', async () => {
  for (const [what, live] of [['a renamed host', 'Creds: h2 / s'], ['a renamed session', `Creds: ${H} / s2`], ['a closed terminal', undefined], ['a name that is not a creds name', 'bash']] as const) {
    const one = world({ list: [], live: () => live });
    const answer = await remoteRoad(one.seams, NAME, 'question');
    assert.equal(one.w.runs.length, 0, `ssh was called for a terminal whose name changed (${what})`);
    assert.equal(refusal(answer), 'The terminal’s name changed, or it was closed, so nothing was read. Press again.', what);
  }

  const between = world({ script: sequence(answered(fallbackFrame(KB, FALLBACK_FOLDERS))), live: (reads) => (reads < 1 ? NAME : 'Creds: h2 / s') });
  const stopped = await remoteRoad(between.seams, NAME, 'question');
  assert.equal(between.w.runs.length, 1, 'ssh was called for a terminal whose name changed');
  assert.equal(refusal(stopped), 'The terminal’s name changed, or it was closed, so nothing was read. Press again.');

  const same = world({ script: sequence(
    answered(fallbackFrame(KB, FALLBACK_FOLDERS)),
    answered(titlesFrame([{ id: ID, folder: KB_FOLDER, title: S }])),
    answered(idFrame(ID, KB_FOLDER)),
  ) });
  assert.equal((await remoteRoad(same.seams, NAME, 'prompts')).kind, 'lines');
  assert.equal(same.w.runs.length, 3);
  assert.equal(same.w.reads, 3, 'the seam was not asked once before each spawn');
});

test('S3-T14: a file found by a picked id is in a folder of that session, or it is refused', async () => {
  const folderSentence = `The session file chosen for this terminal is not in a folder of that session on “${H}”, so it was not read.`;

  // After a title pick of a session in F1: F2 refused with the id KEPT, F1 read.
  const titles = (folder: string): World => world({ script: sequence(
    answered(fallbackFrame(KB, FALLBACK_FOLDERS)),
    answered(titlesFrame([{ id: ID, folder: KB_FOLDER, title: S }])),
    answered(idFrame(ID, folder)),
  ) });
  const wrong = titles('-home-git-a');
  const refusedFolder = await remoteRoad(wrong.seams, NAME, 'prompts');
  assert.equal(refusal(refusedFolder), folderSentence, 'a file in a folder nobody asked for was read as this session');
  assert.deepEqual(wrong.w.kept, [{ id: ID, folders: [KB_FOLDER], host: H, session: S }], 'the folder refusal dropped or lost the id');
  assert.equal((await remoteRoad(titles(KB_FOLDER).seams, NAME, 'prompts')).kind, 'lines');

  // After a pick from an ambiguity list with cwd /home/git/kb: the folders are projectDirNames of that cwd.
  const kb = '/home/git/kb';
  const ambiguous = (folder: string): World => world({ script: sequence(
    answered(frame(...candidate('0', 2000, ID, kb, 'KB'), ...candidate('1', 2001, ID2, '/home/git/b', 'B'))),
    answered(idFrame(ID, folder)),
  ), choose: () => ID });
  const bad = ambiguous('-home-git-elsewhere');
  assert.equal(refusal(await remoteRoad(bad.seams, NAME, 'prompts')), folderSentence, 'a file in a folder nobody asked for was read as this session');
  assert.deepEqual(bad.w.kept, [{ id: ID, folders: projectDirNames(kb), host: H, session: S }]);
  for (const folder of projectDirNames(kb)) {
    assert.equal((await remoteRoad(ambiguous(folder).seams, NAME, 'prompts')).kind, 'lines', `the spelling ${folder} of the folder was refused`);
  }

  // The pure step: a `found` by id with nothing picked is not a session of this terminal either.
  const step = nextStep({ ...foundOf([], false), via: 'id', folder: '-home-git-a' }, undefined, { host: H, session: S });
  assert.equal(step.kind, 'refused', 'a found by id with no pick was read');
});

test('S3-T15: more than three calls are never made in one press', async () => {
  const endless = world({ script: (operands, calls) => (calls > 8 ? refusedRun('a runaway road') : operands.length === 1
    ? answered(fallbackFrame(KB, FALLBACK_FOLDERS))
    : operands[1] === 'titles'
      ? answered(titlesFrame([{ id: ID, folder: KB_FOLDER, title: S }]))
      : answered(frame(...candidate('0', 2000, ID2, '/home/git/a', 'A'), ...candidate('1', 2001, ID3, '/home/git/b', 'B')))), choose: (rows) => rows[0]?.sessionId });
  const answer = await remoteRoad(endless.seams, NAME, 'prompts');
  assert.equal(endless.w.runs.length, 3, 'a fourth call was made');
  assert.equal(answer.kind, 'refused');
  assert.match(refusal(answer), /could not be settled in three reads/u);
  assert.equal(endless.w.picks.length, 0, 'a pick was asked for that could not be followed');
});

// Format characters from the VM, named by number: a repo test refuses one written into a source file.
const RLO = String.fromCodePoint(0x202e);
const ZWSP = String.fromCodePoint(0x200b);
const hasFormat = (text: string): boolean => /[\p{Cc}\p{Cf}]/u.test(text);

test('S3-T17: a working folder from the VM holds no format character in the refusal that names it', () => {
  const paneCwd = `/home/git/${RLO}kb${ZWSP}`;
  const step = nextStep({ kind: 'fallback', paneCwd, folders: [], skipped: 0, more: false }, undefined, { host: H, session: S });
  assert.equal(step.kind, 'refused');
  const sentence = step.kind === 'refused' ? step.refusal : '';
  assert.ok(!sentence.includes(RLO), 'the refusal carries U+202E (right-to-left override)');
  assert.ok(!sentence.includes(ZWSP), 'the refusal carries U+200B (zero-width space)');
  assert.ok(sentence.includes('/home/git/kb'), `the folder is not named in the refusal: ${sentence}`);
});

test('S3-T18: a pick row shows no format character, and the id and the folders the pick is read by stay as they are', () => {
  const dirty = `${RLO}kb${ZWSP}`;
  const candidates = nextStep(
    { kind: 'ambiguous', why: 'panes', candidates: [{ pane: '0.0', pid: 2000, sessionId: ID, name: dirty, cwd: `/home/git/${dirty}` }], unnamed: 0 }, undefined, { host: H, session: S },
  );
  assert.equal(candidates.kind, 'pick');
  const [row] = candidates.kind === 'pick' ? candidates.rows : [];
  assert.ok(row !== undefined);
  assert.deepEqual([row.label, row.description], ['kb', '/home/git/kb'], 'a candidate row shows a format character');
  assert.ok(!hasFormat(row.detail), 'the detail of a candidate row shows a format character');
  assert.equal(row.sessionId, ID, 'the id of a candidate row was changed');
  assert.deepEqual(row.folders, projectDirNames(`/home/git/${dirty}`), 'the folders of a candidate row were changed');

  const names = { latest: dirty, former: [] };
  const sessions = [ID, ID2].map((sessionId) => ({ sessionId, folder: `-home-git-${dirty}`, mtime: 100, names, skipped: false }));
  const titled = nextStep({ kind: 'titles', sessions, scan: { why: 'all', tooLong: 0, more: false } }, undefined, { host: H, session: dirty });
  assert.equal(titled.kind, 'pick');
  const rows = titled.kind === 'pick' ? titled.rows : [];
  assert.equal(rows.length, 2);
  for (const one of rows) {
    assert.deepEqual([one.label, one.description], ['kb', '-home-git-kb'], 'a titled row shows a format character');
    assert.ok(!hasFormat(one.detail), 'the detail of a titled row shows a format character');
  }
  assert.deepEqual(rows.map((one) => one.sessionId).sort(), [ID, ID2].sort(), 'the id of a titled row was changed');
  assert.deepEqual(rows.map((one) => one.folders), [[`-home-git-${dirty}`], [`-home-git-${dirty}`]], 'the folders of a titled row were changed');
});

test('S3-T19: one session of the name in a scan that did not read everything is offered as a list of one, never read by itself', async () => {
  const names = { latest: S, former: [] };
  const one = [{ sessionId: ID, folder: KB_FOLDER, mtime: 100, names, skipped: false }];
  const where = { host: H, session: S };
  const whole = nextStep({ kind: 'titles', sessions: one, scan: { why: 'all', tooLong: 0, more: false } }, undefined, where);
  assert.equal(whole.kind, 'fallback-tail', 'one session of the name in a whole scan was not read by itself');

  const partials = [
    { why: 'count', more: false, skipped: false },
    { why: 'time', more: false, skipped: false },
    { why: 'all', more: true, skipped: false },
    { why: 'all', more: false, skipped: true },
  ] as const;
  for (const partial of partials) {
    const sessions = [...one, ...(partial.skipped ? [{ sessionId: ID2, folder: KB_FOLDER, mtime: 90, names: { latest: '', former: [] }, skipped: true }] : [])];
    const step = nextStep({ kind: 'titles', sessions, scan: { why: partial.why, tooLong: 0, more: partial.more } }, undefined, where);
    assert.equal(step.kind, 'pick', `one session of the name in a cut scan (${JSON.stringify(partial)}) was read without a choice`);
    assert.deepEqual(step.kind === 'pick' ? [step.rows.map((row) => row.sessionId), step.partial] : [], [[ID], true], 'the list of one does not say that not every session was read');
  }

  const road = world({ script: sequence(
    answered(fallbackFrame(KB, FALLBACK_FOLDERS)),
    answered(titlesFrame([{ id: ID, folder: KB_FOLDER, title: S }], 'count')),
  ), choose: () => undefined });
  await remoteRoad(road.seams, NAME, 'prompts');
  assert.deepEqual(road.w.partials, [true], 'the person was not shown a list that says not every session was read');
  assert.equal(road.w.runs.length, 2, 'the one session of a cut scan was read before the person chose it');
});

test('A1-T12: the road is given no list to write, and a refusals file is no change of the file', () => {
  // @ts-expect-error — a store that takes a list to write is not a RoadSeams store
  const withWrite: RoadSeams['store'] = { may: async () => 'yes', write: async () => undefined };
  // @ts-expect-error — the road has no "ask" seam of a host, and no store door that answers consent
  const withAsk: RoadSeams['store'] = { may: async () => 'yes', consent: async () => 'yes' };
  const file: RefusalsFile = { v: 1, gen: 1, by: 'x', refused: [] };
  // @ts-expect-error — the writer of the file takes a change, never a content
  const change: RefusalChange = file;
  assert.ok(withWrite !== undefined && change !== undefined && withAsk !== undefined);
});

test('S3-R9: a "no" that the file did not take is a "no" for the door, and a Read this host again that the file did not take says so', async () => {
  const turnedOff = `Reading the Claude session on “${H}” is turned off. Only the text you copied can be sent; turn it on in CoAI: hosts read over ssh.`;
  const no = world({ list: [] });
  await no.w.keeper.may('session', H);
  no.w.disk.lock = { token: 'hung' };
  await no.w.keeper.commit({ kind: 'person', host: 'g', answer: 'no' });
  // a refusal the file did not take is held: the side waits, which has its own sentence (T8), and nothing is read
  assert.equal(refusal(await remoteRoad(no.seams, NAME, 'question')), HOSTS_SAID.waiting);
  assert.equal(no.w.runs.length, 0);
  assert.equal(await no.w.keeper.may('session', 'g'), 'no', 'an unsaved "Not this host" was not a "no" for its own host');
  await no.w.keeper.commit({ kind: 'person', host: H, answer: 'no' });
  assert.equal(refusal(await remoteRoad(no.seams, NAME, 'question')), turnedOff, 'an unsaved "Not this host" for this very host said something else');
  assert.equal(HOSTS_SAID.notSaved(H).includes('could not be saved'), true);
});

