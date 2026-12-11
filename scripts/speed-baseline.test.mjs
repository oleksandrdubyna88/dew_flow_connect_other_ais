// node scripts/run-lib-tests.mjs scripts/speed-baseline.test.mjs — the speed baseline (E5 s3 t1): ONE table for the epics of an epoch, no model call. Every case runs the script on RECORDED
// inputs (the tree answer, the pull requests, the CI runs, the prompts, the commands, the rules) or through a fake that records which programs it would start; nothing here reaches GitHub,
// a model or the real data folder. One case runs the REAL `--plan-tree` binary over a temp repository (the live check of the two halves of the contract); it FAILS when the binary is not built.
import '../src_vs_code/scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { existsSync, mkdirSync, readdirSync, readFileSync, realpathSync, writeFileSync } from 'node:fs';
import { basename, dirname, join, resolve } from 'node:path';
import { after, before as beforeAll, test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { owned as wrap } from '../src_vs_code/scripts/owned.mjs';
import { ciOf, epicsOf, formatDuration, main, measure, parseArgs, pullRequestsOf, render, runProgram, unionSeconds } from './speed-baseline.mjs';

const HERE = dirname(fileURLToPath(import.meta.url));
const SCRIPT = join(HERE, 'speed-baseline.mjs');
const REPO = join(HERE, '..');
const EXE = process.platform === 'win32' ? 'coai-mcp.exe' : 'coai-mcp';
/** The server binary the LIVE case runs: `COAI_MCP_BIN` when set (CI names its Release build; a relative path is from the repository), else the Debug build, else the Release build. */
const BINARY = (process.env.COAI_MCP_BIN ? resolve(REPO, process.env.COAI_MCP_BIN) : '')
  || ['Debug', 'Release'].map((config) => join(REPO, 'src_mcp', 'src', 'bin', config, 'net10.0', EXE)).find((path) => existsSync(path))
  || join(REPO, 'src_mcp', 'src', 'bin', 'Debug', 'net10.0', EXE);
// The folder is made in a hook, never at module load (rule §2): an owned folder of the wrap, inside the run folder, removed with its claim by `scope.close()`.
let base;
const scope = wrap.cleanupScope();
beforeAll(() => { base = wrap.ownedDir(scope, 'speed-baseline', { parent: realpathSync.native(wrap.tempRoot()) }); });
after(() => scope.close());

const at = (hour, minute = 0) => `2026-12-02T${String(hour).padStart(2, '0')}:${String(minute).padStart(2, '0')}:00.000Z`;
const OPTIONS = { epoch: 'epoch-4', feature: 'v2', branchPrefix: 'feat/v2-ep4-' };

const numbers = (extra) => ({
  gates: 0, rounds: 0, cons: 0, consask: 0, roleJobs: { count: 0, succeeded: 0 }, firstUtc: '', lastUtc: '', wallSeconds: 0, gateSeconds: 0, wallPartial: false,
  sizeIn: { known: false, tokens: null, partial: false }, sizeOut: { known: false, tokens: null, partial: false }, partial: false, ...extra,
});
const epic = (folder, counts, rollup) => ({ path: `v2/epoch-4/${folder}`, parent: 'v2/epoch-4', level: 'epic', folder, title: `Title of ${folder}`, counts, rollup: numbers(rollup), report: numbers({}) });

/** The recorded tree: five epics with five different stories to tell. e1 merged and fully measured, e2 not merged, e3 with no event, e4 whose gate and CI overlap, e5 with no pull request. */
const TREE = {
  mode: 'plan-tree', featureDir: 'v2',
  items: [
    { path: 'v2/epoch-3/e9-other', parent: 'v2/epoch-3', level: 'epic', folder: 'e9-other', title: 'another epoch', rollup: numbers({}) },
    epic('e1-ask-hook', { done: 3, total: 3 }, {
      gates: 2, rounds: 4, firstUtc: at(10), lastUtc: at(13), wallSeconds: 4000, gateSeconds: 3600, gateSpans: [{ from: at(10), to: at(11) }], roleJobs: { count: 2, succeeded: 1 },
      sizeIn: { known: true, tokens: 1500, partial: true }, sizeOut: { known: true, tokens: 700, partial: false }, partial: true,
    }),
    epic('e2-sessions-creds', { done: 1, total: 4 }, { gates: 1, rounds: 1, firstUtc: at(9), lastUtc: at(12), wallSeconds: 600, gateSeconds: 600 }),
    epic('e3-claude-mod', { done: 0, total: 2 }, {}),
    epic('e4-local-pages', { done: 2, total: 2 }, { gates: 2, rounds: 2, firstUtc: at(10), lastUtc: at(12), wallSeconds: 5400, gateSeconds: 3600, gateSpans: [{ from: at(10), to: at(10, 50) }, { from: at(11), to: at(11, 10) }] }),
    epic('e5-features-page', { done: 0, total: 3 }, { gates: 1, rounds: 2, firstUtc: at(11), lastUtc: at(12), wallSeconds: 300, gateSeconds: 300 }),
  ],
};

const PRS = [
  { number: 11, headRefName: 'feat/v2-ep4-e1', createdAt: at(8), mergedAt: at(13, 30), state: 'MERGED' },
  { number: 12, headRefName: 'feat/v2-ep4-e2-sessions', createdAt: at(8), mergedAt: null, state: 'OPEN' },
  { number: 14, headRefName: 'feat/v2-ep4-e4', createdAt: at(8), mergedAt: at(11, 30), state: 'MERGED' },
  { number: 90, headRefName: 'feat/something-else', createdAt: at(8), mergedAt: at(9), state: 'MERGED' },
];

const run = (createdAt, startedAt, updatedAt, extra = {}) => ({ databaseId: 1, createdAt, startedAt, updatedAt, status: 'completed', conclusion: 'success', event: 'pull_request', ...extra });
const RUNS = {
  // queued 10 min each; the second run overlaps the first by 10 minutes; their union is 10:30-11:45 (queue 10:30-10:40 and 10:40-10:50, run 10:40-11:00 and 10:50-11:45)
  'feat/v2-ep4-e1': [run(at(10, 30), at(10, 40), at(11), { databaseId: 1 }), run(at(10, 40), at(10, 50), at(11, 45), { databaseId: 2 }), run(at(14), at(14, 5), at(14, 30), { databaseId: 3 }), run(at(10, 40), at(10, 41), at(10, 42), { databaseId: 4, status: 'in_progress' })],
  'feat/v2-ep4-e4': [run(at(10, 5), at(10, 10), at(11, 20))],
};

// The shape coai-mcp --prompts-json answers: `effectiveBytes` and `effective` (the text a session gets), never `bytes` and `text`, which are the commands'.
const PROMPTS = { prompts: [{ id: 'coder', effectiveBytes: 5000 }, { id: 'judge', effectiveBytes: 1200 }, { id: 'cons', effective: 'twelve bytes' }, { id: 'no-size' }] };
const COMMANDS = [{ id: 'server-instructions', bytes: 7000 }, { id: 'tool:review_code', bytes: 900 }];
const RULES = {
  rules: [{ id: 'common.coding-style', load: 'always', bytes: 1420 }, { id: 'common.security', load: 'always', bytes: 1463 }],
  instructions: [{ path: 'AGENTS.md', bytes: 540 }, { path: 'CLAUDE.md', bytes: 11 }, { path: 'README.md', bytes: 22349 }, { path: 'research/architecture.md', bytes: 188938 }],
};

const input = (overrides = {}) => ({
  tree: { value: TREE }, prs: { value: PRS }, runsOf: (branch) => ({ value: RUNS[branch] ?? [] }), prompts: { value: PROMPTS }, commands: { value: COMMANDS }, rules: { value: RULES }, ...overrides,
});
const measured = (overrides, meta = { date: '2026-12-02', commit: 'abc12345' }) => measure(OPTIONS, input(overrides), meta);
const rowOf = (model, name) => model.rows.find((row) => row.name.startsWith(name));

test('the options: defaults, every flag has a value, an unknown one is refused, a branch prefix outside its plain shape is refused', () => {
  const { options } = parseArgs([]);
  assert.equal(options.epoch, 'epoch-4');
  assert.equal(options.feature, 'v2');
  assert.equal(options.out, join('research', 'RESULTS_v2_speed_baseline.md'));
  assert.equal(parseArgs(['--plan-tree-json', 'a.json', '--commit', 'x']).options.planTreeJson, 'a.json');
  assert.match(parseArgs(['--nope', '1']).error, /unknown argument '--nope'/u);
  assert.match(parseArgs(['--epoch']).error, /--epoch needs a value/u);
  assert.equal(parseArgs([]).options.branchPrefix, 'feat/v2-ep4-');
  assert.match(parseArgs(['--branch-pattern', '(']).error, /unknown argument '--branch-pattern'/u, 'no free regular expression is taken from the command line');
  for (const bad of ['feat/(x', 'a.*', '', '-x', 'x'.repeat(101), 'feat/v2 ep4-']) {
    assert.match(parseArgs(['--branch-prefix', bad]).error ?? '', /--branch-prefix/u, `the prefix ${JSON.stringify(bad)} is refused`);
  }
  assert.equal(parseArgs(['--branch-prefix', 'feat/v3_ep1.']).options.branchPrefix, 'feat/v3_ep1.');
  assert.equal(parseArgs(['--epoch', 'epoch-3']).options.branchPrefix, 'feat/v2-ep3-', 'the default prefix follows --epoch, so epoch-3 never takes the PRs of epoch-4');
  assert.equal(parseArgs(['--epoch', 'epoch-3', '--feature', 'v3']).options.branchPrefix, 'feat/v3-ep3-');
  assert.equal(parseArgs(['--epoch', 'epoch-3', '--branch-prefix', 'feat/x-']).options.branchPrefix, 'feat/x-', 'a prefix that was given is kept');
  assert.match(parseArgs(['--epoch', 'later']).error ?? '', /is not epoch-<n>.*--branch-prefix/u);
});

test('a CI run that ends after the merge counts only up to the merge', () => {
  const run = { status: 'completed', createdAt: at(10), startedAt: at(10, 10), updatedAt: at(12) };
  const ci = ciOf([run], Date.parse(at(11)));
  assert.equal(ci.running, 50 * 60, 'started 10:10, cut at the 11:00 merge');
  assert.equal(ci.all, 60 * 60);
  assert.equal(ciOf([run], Number.NaN).running, 110 * 60, 'with no merge known, nothing is cut');
});

test('the union of intervals counts an overlap once and a missing end as nothing', () => {
  const m = 60_000;
  assert.equal(unionSeconds([[0, 10 * m], [5 * m, 15 * m], [30 * m, 31 * m]]), 15 * 60 + 60);
  assert.equal(unionSeconds([[0, 10 * m], [2 * m, 4 * m]]), 600);
  assert.equal(unionSeconds([[0, 10 * m], [10 * m, 20 * m]]), 1200, 'intervals that touch are one');
  assert.equal(unionSeconds([[0, Number.NaN], [5, 5], [9, 1]]), 0, 'no end, no length, a reversed end: nothing');
  assert.equal(unionSeconds([]), 0);
  assert.equal(formatDuration(30), '30 s');
  assert.equal(formatDuration(59 * 60), '59 min');
  assert.equal(formatDuration(3600 + 5 * 60), '1 h 05 min');
});

test('the epics of the epoch are the epic items under it, and a pull request belongs to the epic its branch names', () => {
  const epics = epicsOf(TREE, 'epoch-4');
  assert.deepEqual(epics.map((one) => one.folder), ['e1-ask-hook', 'e2-sessions-creds', 'e3-claude-mod', 'e4-local-pages', 'e5-features-page'], 'the epic of epoch-3 is not one');
  assert.deepEqual(pullRequestsOf(epics[0], PRS, OPTIONS.branchPrefix).map((pr) => pr.number), [11]);
  assert.deepEqual(pullRequestsOf(epics[1], PRS, OPTIONS.branchPrefix).map((pr) => pr.number), [12]);
  assert.deepEqual(pullRequestsOf(epics[4], PRS, OPTIONS.branchPrefix), [], 'no branch, no pull request');
  const more = [{ number: 1, headRefName: 'feat/v2-ep4-e12-x' }, { number: 2, headRefName: 'feat/v2-ep4-e1/x' }, { number: 3, headRefName: 'feat/v2-ep4-e1x' }, { number: 4, headRefName: 'xfeat/v2-ep4-e1' }];
  assert.deepEqual(pullRequestsOf(epics[0], more, OPTIONS.branchPrefix).map((pr) => pr.number), [2], 'the key ends at a dash, a slash or the end: e12 and e1x are not e1, and the prefix starts the branch');
});

test('CI of an epic is the union of the completed runs up to the merge: queued, running and both', () => {
  const ci = ciOf(RUNS['feat/v2-ep4-e1'], Date.parse(at(13, 30)));
  assert.equal(ci.runs, 2, 'the run after the merge and the run that has not completed are left out');
  assert.equal(ci.skipped, 2);
  assert.equal(ci.queued, 20 * 60, 'two queues of ten minutes that do not overlap');
  assert.equal(ci.running, 65 * 60, 'the running union is 10:40-11:00 and 10:50-11:45, which is 10:40-11:45: 65 minutes');
  assert.equal(ci.all, 75 * 60, 'queued and running together are 10:30-11:45');
});

test('a merged and measured epic gets every number, and a total that is only partial says so', () => {
  const row = rowOf(measured(), 'e1');

  assert.equal(row.tasks, '3 of 3');
  assert.equal(row.first, at(10));
  assert.equal(row.merged, '2026-12-02T13:30:00.000Z');
  assert.equal(row.total, '3 h 30 min');
  assert.equal(row.gates, '1 h 00 min');
  assert.equal(row.queued, '20 min');
  assert.equal(row.running, '1 h 05 min');
  assert.equal(row.rest, formatDuration(3.5 * 3600 - 105 * 60), 'the time to the merge less the UNION of the gate time (10:00-11:00) and the CI time (10:30-11:45): 10:00-11:45');
  assert.equal(row.rounds, 4);
  assert.equal(row.jobs, '2 (1 succeeded)');
  assert.equal(row.tokens, '≥ 1500 in / 700 out', 'a size that is partial is "at least"');
});

test('a value that could not be measured is a dash with its reason, never a zero', () => {
  const model = measured();
  const open = rowOf(model, 'e2');
  const nothing = rowOf(model, 'e3');
  const lonely = rowOf(model, 'e5');

  assert.match(open.merged, /^— \[\d+\]$/u);
  assert.match(open.total, /^— \[\d+\]$/u);
  assert.match(open.rest, /^— \[\d+\]$/u);
  assert.match(nothing.first, /^— \[\d+\]$/u);
  assert.match(nothing.gates, /^— \[\d+\]$/u);
  assert.match(nothing.tokens, /^— \[\d+\] in \/ — \[\d+\] out$/u);
  assert.match(lonely.queued, /^— \[\d+\]$/u);
  for (const row of [open, nothing, lonely]) {
    for (const value of [row.first, row.merged, row.total, row.gates, row.rest]) assert.doesNotMatch(value, /^0 |^0$/u, 'a dash, not a zero');
  }
  const reasons = model.reasons.join('\n');
  assert.match(reasons, /\(#12\) is not merged yet/u);
  assert.match(reasons, /no pull request has a head branch feat\/v2-ep4-<key> for e5-features-page/u);
  assert.match(reasons, /no gate round, consultation, question or role job names this epic as its workItem/u);
  assert.match(reasons, /no round of this epic recorded a size/u);
  const text = render(model);
  for (const [index] of model.reasons.entries()) assert.ok(text.includes(`\n${index + 1}. `), `reason ${index + 1} is listed`);
  assert.match(text, /The queue of the build lock: no log of it exists\./u, 'what the script cannot measure is always said');
});

test('when the gate time and the CI time overlap, the overlap counts once: the rest is the time to the merge outside the union of both', () => {
  const model = measured();
  const row = rowOf(model, 'e4');

  // gates 10:00-10:50 and 11:00-11:10 (60 min), CI 10:05-11:20 (75 min): their sum (135 min) is longer than the 90 min to the merge, and their union is 10:00-11:20 (80 min).
  assert.equal(row.total, '1 h 30 min');
  assert.equal(row.gates, '1 h 00 min');
  assert.equal(row.rest, '10 min', 'the overlap of the gates and CI was counted twice');
  assert.doesNotMatch(model.reasons.join('\n'), /overlap/u, 'an overlap is counted once, not a reason for a dash');
});

test('a tree answer with no gate spans (a coai-mcp older than gateSpans) gives no rest: a dash that says why, never a sum that counts an overlap twice', () => {
  const old = { ...TREE, items: TREE.items.map((item) => (item.folder === 'e1-ask-hook' ? { ...item, rollup: { ...item.rollup, gateSpans: undefined } } : item)) };
  const model = measured({ tree: { value: old } });
  const row = rowOf(model, 'e1');

  assert.equal(row.gates, '1 h 00 min', 'the gate time itself is still known');
  assert.match(row.rest, /^— \[\d+\]$/u);
  assert.match(model.reasons.join('\n'), /gateSpans/u);
});

test('an event of the epic that has not ended gives no rest: a gate round still running holds time the gate spans do not have yet', () => {
  const open = { ...TREE, items: TREE.items.map((item) => (item.folder === 'e1-ask-hook' ? { ...item, rollup: { ...item.rollup, wallPartial: true } } : item)) };
  const model = measured({ tree: { value: open } });
  const row = rowOf(model, 'e1');

  assert.equal(row.gates, '≥ 1 h 00 min', 'the gate time is at least what ended');
  assert.match(row.rest, /^— \[\d+\]$/u);
  assert.match(model.reasons.join('\n'), /has not ended/u);
});

test('a list gh answers that reaches its limit is refused, never counted as the whole history', async () => {
  const full = (make) => JSON.stringify(Array.from({ length: 1000 }, (_, n) => make(n)));
  const printed = [];
  const io = {
    root: REPO, read: () => { throw new Error('no recorded file'); }, resolve: (name) => name, write: () => {}, now: () => '2026-12-02', commit: () => 'abc12345',
    log: (text) => printed.push(text), error: (text) => assert.fail(text),
    run: (file, args) => {
      if (args[0] === '--plan-tree') return { status: 0, stdout: JSON.stringify(TREE), stderr: '' };
      if (args[0] === 'pr') return { status: 0, stdout: full((n) => ({ number: n, headRefName: n === 0 ? 'feat/v2-ep4-e1' : `other-${n}`, createdAt: at(8), mergedAt: at(13, 30), state: 'MERGED' })), stderr: '' };
      if (args[0] === 'run') return { status: 0, stdout: '[]', stderr: '' };
      return { status: 64, stdout: '', stderr: '' };
    },
  };

  assert.equal(await main(['--out', '-'], io), 0);

  const table = printed.join('\n');
  assert.match(table, /gh pr list: the answer reached its limit of 1000 items, so older ones may be missing/u);
  assert.doesNotMatch(table, /2026-12-02T13:30/u, 'no merge time is taken from a list that may be cut');
});

test('the fixed share: the bytes of the prompts, the commands and the rules a session start loads', () => {
  const { fixed } = measured();

  assert.match(fixed.prompts, /^4 rows, 6212 bytes \(1 with no size\); longest: coder 5000, judge 1200, cons 12$/u);
  assert.match(fixed.commands, /^2 rows, 7900 bytes; longest: server-instructions 7000, tool:review_code 900$/u);
  assert.equal(fixed.rules, '2 rules, 2883 bytes');
  assert.equal(fixed.instructions, '2 files, 551 bytes');
  assert.match(fixed.required, /^2 files, 211287 bytes \(named by PROJECT\.md, not loaded by the hook\)$/u);
});

test('a binary with no --prompts-json answers exit 64, and that is a dash with its reason in the fixed share', () => {
  const calls = [];
  const io = {
    root: REPO, read: () => '', run: (file, args) => { calls.push([file, args]); return { status: 64, stdout: '', stderr: 'unknown mode' }; }, resolve: (name) => name,
  };
  const { fixed, reasons } = measure(OPTIONS, input({ prompts: { reason: '--prompts-json: exit 64, so the binary does not have this mode (build the branch that adds it)' }, commands: { reason: 'x' } }), { date: 'd', commit: 'c' });

  assert.match(fixed.prompts, /^— \[\d+\]$/u);
  assert.ok(reasons.some((one) => /--prompts-json: exit 64/u.test(one)));
  assert.equal(calls.length, 0, 'measure itself starts nothing');
  assert.equal(io.run('x', []).status, 64);
});

test('a program that runs past its time is ended with its WHOLE tree: a grandchild it started is gone when runProgram answers', { skip: process.platform === 'win32' ? 'the tree kill is taskkill /T there; this case reads POSIX pids' : false }, async () => {
  const folder = join(base, 'tree');
  mkdirSync(folder);
  const pidFile = join(folder, 'grandchild.pid');
  const parent = join(folder, 'parent.cjs');
  // The parent starts a grandchild that would sleep for a minute, writes its pid, and then sleeps itself: only a kill of the whole tree ends both.
  writeFileSync(parent, [
    'const { spawn } = require("node:child_process");',
    'const { writeFileSync } = require("node:fs");',
    'const child = spawn(process.execPath, ["-e", "setTimeout(() => {}, 60000)"], { stdio: "ignore" });',
    'writeFileSync(process.argv[2], String(child.pid));',
    'setTimeout(() => {}, 20000);',
  ].join("\n"));
  const alive = (pid) => { try { process.kill(pid, 0); return true; } catch { return false; } };
  let grandchild = 0;
  try {
    const started = Date.now();
    const ran = await runProgram(process.execPath, [parent, pidFile], folder, { timeoutMs: 1_000 });
    grandchild = Number(readFileSync(pidFile, 'utf8'));
    assert.equal(ran.status, null, 'a program that timed out has no status');
    assert.ok(Date.now() - started < 15_000, 'runProgram waited for the program instead of ending it at its time');
    const deadline = Date.now() + 5_000;
    while (alive(grandchild) && Date.now() < deadline) await new Promise((done) => { setTimeout(done, 50); });
    assert.equal(alive(grandchild), false, 'the grandchild outlived the timeout: only the direct child was ended');
  } finally {
    if (grandchild > 0 && alive(grandchild)) process.kill(grandchild, 'SIGKILL');
  }
});

test('live, the script starts only the binary, gh and the rules tool, each as an argument list, and never a model', async () => {
  const calls = [];
  const out = [];
  const io = {
    root: REPO, read: () => { throw new Error('no recorded file is read in live mode'); }, resolve: (name) => `/resolved/${name}`, write: (file, text) => out.push([file, text]), now: () => '2026-12-02', commit: () => 'abc12345',
    log: () => {}, error: (text) => assert.fail(text),
    run: (file, args, cwd) => {
      calls.push({ file, args, cwd });
      if (args[0] === '--plan-tree') return { status: 0, stdout: JSON.stringify(TREE), stderr: '' };
      if (args[0] === 'pr') return { status: 0, stdout: JSON.stringify([...PRS, { number: 15, headRefName: '--upload-pack=evil', createdAt: at(8), mergedAt: null, state: 'OPEN' }]), stderr: '' };
      if (args[0] === 'run') return { status: 0, stdout: JSON.stringify(RUNS[args[args.indexOf('--branch') + 1]] ?? []), stderr: '' };
      if (args[0] === '--prompts-json' || args[0] === '--commands-json') return { status: 64, stdout: '', stderr: '' };
      return { status: 0, stdout: JSON.stringify(RULES), stderr: '' };
    },
  };

  assert.equal(await main(['--out', 'out.md', '--repo', 'owner/name'], io), 0);

  const programs = new Set(calls.map((call) => basename(call.file)));
  assert.deepEqual([...programs].sort(), [EXE, 'gh', basename(process.execPath)].sort());
  for (const call of calls) {
    assert.ok(Array.isArray(call.args) && call.args.every((one) => typeof one === 'string'), 'an argument list, never a shell line');
    assert.doesNotMatch(call.file, /claude|codex|agy/u, 'no model CLI');
  }
  const tree = calls.find((call) => call.args[0] === '--plan-tree');
  assert.deepEqual(tree.args, ['--plan-tree', 'v2', '--json']);
  assert.equal(tree.cwd, REPO);
  const gh = calls.filter((call) => call.args[0] === 'pr' || call.args[0] === 'run');
  assert.ok(gh.every((call) => call.args.includes('-R') && call.args.includes('owner/name')));
  assert.ok(!calls.some((call) => call.args.includes('--upload-pack=evil')), 'a branch name that starts with a dash is data, never an option of gh');
  assert.equal(out.length, 1, 'exactly one write');
  assert.equal(out[0][0], join(REPO, 'out.md'), 'only the file named by --out');
});

test('the command writes only its output file; --out - writes nothing', async () => {
  const writes = [];
  const printed = [];
  const files = {
    tree: join(base, 'tree.json'), prs: join(base, 'prs.json'), runs: join(base, 'runs.json'), prompts: join(base, 'prompts.json'), commands: join(base, 'commands.json'), rules: join(base, 'rules.json'),
  };
  writeFileSync(files.tree, JSON.stringify(TREE));
  writeFileSync(files.prs, JSON.stringify(PRS));
  writeFileSync(files.runs, JSON.stringify(RUNS));
  writeFileSync(files.prompts, JSON.stringify(PROMPTS));
  writeFileSync(files.commands, JSON.stringify(COMMANDS));
  writeFileSync(files.rules, JSON.stringify(RULES));
  const args = ['--plan-tree-json', files.tree, '--prs-json', files.prs, '--runs-json', files.runs, '--prompts-json-file', files.prompts, '--commands-json-file', files.commands, '--rules-json', files.rules, '--now', '2026-12-02', '--commit', 'abc12345'];
  const io = {
    root: base, read: (file) => readFileSync(file, 'utf8'), write: (file, text) => writes.push([file, text]), run: () => assert.fail('a recorded run starts nothing'), resolve: (name) => name,
    now: () => assert.fail('--now was given'), commit: () => assert.fail('--commit was given'), log: (text) => printed.push(text), error: (text) => assert.fail(text),
  };

  assert.equal(await main([...args, '--out', 'table.md'], io), 0);
  assert.equal(writes.length, 1);
  assert.equal(writes[0][0], join(base, 'table.md'));
  assert.match(writes[0][1], /^# Speed baseline — epoch-4 of v2/u);
  assert.match(writes[0][1], /commit abc12345/u);
  assert.match(writes[0][1], /## After the merge/u, 'the file ends with the step that runs the script again on main');

  writes.length = 0;
  assert.equal(await main([...args, '--out', '-'], io), 0);
  assert.equal(writes.length, 0, 'nothing is written for --out -');
  assert.match(printed.at(-1), /## What was not measured/u);
  assert.equal(await main(['--bogus', 'x'], { ...io, error: (text) => printed.push(text) }), 65, 'a bad request is 65');
});

test('as a program: recorded inputs, no PATH, one output file and nothing else', () => {
  const folder = join(base, 'program');
  mkdirSync(folder);
  const names = { tree: 'tree.json', prs: 'prs.json', runs: 'runs.json', prompts: 'prompts.json', commands: 'commands.json', rules: 'rules.json' };
  const content = { tree: TREE, prs: PRS, runs: RUNS, prompts: PROMPTS, commands: COMMANDS, rules: RULES };
  for (const [key, file] of Object.entries(names)) writeFileSync(join(folder, file), JSON.stringify(content[key]));
  const out = join(folder, 'result.md');
  const given = Object.fromEntries(Object.entries(names).map(([key, file]) => [key, join(folder, file)]));

  const done = spawnSync(process.execPath, [
    SCRIPT, '--plan-tree-json', given.tree, '--prs-json', given.prs, '--runs-json', given.runs, '--prompts-json-file', given.prompts, '--commands-json-file', given.commands, '--rules-json', given.rules,
    '--now', '2026-12-02', '--commit', 'abc12345', '--out', out,
  ], { encoding: 'utf8', env: { ...process.env, PATH: '' }, timeout: 60_000 });

  assert.equal(done.status, 0, done.stderr);
  assert.deepEqual(readdirSync(folder).sort(), [...Object.values(names), 'result.md'].sort(), 'only the output file is new');
  assert.equal(readFileSync(out, 'utf8'), render(measured()), 'the program and the library answer the same table');
});

test('LIVE: the real coai-mcp --plan-tree answer, over a temp repository, is what the script reads; a missing binary FAILS with the build command', () => {
  assert.ok(existsSync(BINARY), `the server binary is not built (${BINARY}): build it with 'dotnet build src_mcp/src -m:4' (or set COAI_MCP_BIN to a built coai-mcp), then run this test again`);
  const repo = join(base, 'live');
  const plan = join(repo, 'v2');
  const files = {
    'feature.yaml': 'id: v2\ntitle: "Live plan"\nepochs:\n  - epoch-4\n',
    'epoch-4/epoch.yaml': 'id: epoch-4\ntitle: Four\ndependsOn: []\nepics:\n  - e1-live\n',
    'epoch-4/e1-live/epic.yaml': 'id: e1-live\ntitle: Live epic\nmvp: true\ndependsOn: []\n',
    'epoch-4/e1-live/stories/s1-a/story.yaml': 'id: s1-a\ntitle: Story\ndependsOn: []\n',
    'epoch-4/e1-live/stories/s1-a/tasks/t1-a/task.yaml': 'id: t1-a\ntitle: Task\nkind: code\ncomplexity: 3\ndependsOn: []\nparallel: false\nfiles:\n  - src/x.txt\ndod:\n  - id: d1\n    item: it works\nstatus: done\n',
  };
  mkdirSync(join(repo, '.git'), { recursive: true });
  for (const [file, text] of Object.entries(files)) {
    mkdirSync(dirname(join(plan, file)), { recursive: true });
    writeFileSync(join(plan, file), text);
  }
  const asked = spawnSync(BINARY, ['--plan-tree', 'v2', '--json'], { cwd: repo, encoding: 'utf8', timeout: 60_000, env: { ...process.env, COAI_DATA_DIR: join(base, 'no-data-folder-here') } });
  assert.equal(asked.status, 0, asked.stderr);
  writeFileSync(join(repo, 'tree.json'), asked.stdout);
  writeFileSync(join(repo, 'prs.json'), '[]');
  const out = join(repo, 'out.md');

  const done = spawnSync(process.execPath, [
    SCRIPT, '--plan-tree-json', join(repo, 'tree.json'), '--prs-json', join(repo, 'prs.json'), '--runs-json', join(repo, 'runs.json'), '--prompts-json-file', join(repo, 'none.json'),
    '--commands-json-file', join(repo, 'none.json'), '--rules-json', join(repo, 'none.json'), '--now', '2026-12-02', '--commit', 'live', '--out', out,
  ], { encoding: 'utf8', timeout: 60_000, env: { ...process.env, PATH: '' } });

  assert.equal(done.status, 0, done.stderr);
  const table = readFileSync(out, 'utf8');
  // The task is declared done and no code gate covered it: it is in-progress and not gated (the owner's rule), so the epic counts 0 of 1 done.
  assert.match(table, /\| e1-live \| 0 of 1 \|/u, 'the epic and its task counts came from the real answer');
  assert.match(table, /no pull request has a head branch feat\/v2-ep4-<key>/u, 'a recorded answer of no pull request is a reason, not a crash');
});
