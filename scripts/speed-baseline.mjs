#!/usr/bin/env node
// The speed baseline of epoch 4 (E5 s3, "measure first"): ONE table for the epics of an epoch, made with no model call.
//
//   node scripts/speed-baseline.mjs [--epoch epoch-4] [--feature v2] [--out artifacts/RESULTS_v2_speed_baseline.md] [--bin <coai-mcp>] [--gh gh] [--repo owner/name]
//
// What it reads: `coai-mcp --plan-tree <feature> --json` (the items of the epoch, their events, the gate time, the role jobs and the sizes that are known), the pull requests and the CI runs of
// the epoch from the `gh` command (queued, started, ended), `coai-mcp --prompts-json` and `--commands-json` (the bytes of every prompt and command, when the binary has them) and
// the instruction files a session start loads (`CLAUDE.md` and the files it imports with `@`, read from this checkout). Each source can be a recorded file instead (`--plan-tree-json`, `--prs-json`, `--runs-json`, `--prompts-json-file`,
// `--commands-json-file`, `--instructions-json`): that is how the test runs it. It starts nothing but those programs, as an argument list with a timeout, and writes ONLY its output file (`--out -`
// prints the table and writes nothing). Every program goes through the shared launcher of the scripts (`lib/launch-tree.mjs`), whose timeout ends the program's WHOLE process tree.
//
// A value that could not be measured is a dash with its reason, never a zero. The table is one point in time: the lead runs this again on main after the last merge of the epoch (the section
// "After the merge" at the end of the file).
import { mkdirSync, readFileSync, realpathSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { resolved } from '../.github/scripts/lib/resolved.mjs';
import { runTree } from './lib/launch-tree.mjs';
import { compareOrdinal } from './lib/ordinal.mjs';

const HERE = dirname(fileURLToPath(import.meta.url));
const REPO = resolve(HERE, '..');
const DEFAULT_BIN = join('src_mcp', 'src', 'bin', 'Debug', 'net10.0', process.platform === 'win32' ? 'coai-mcp.exe' : 'coai-mcp');
const DEFAULT_OUT = join('artifacts', 'RESULTS_v2_speed_baseline.md');
/** The default branch prefix of an epoch: `feat/<feature>-ep<n>-` for `epoch-<n>` (`feat/v2-ep4-` for the defaults). */
const prefixOf = (feature, epoch) => {
  const number = /^epoch-(\d+)$/u.exec(epoch)?.[1];
  return number === undefined ? undefined : `feat/${feature}-ep${number}-`;
};
/** The most items one `gh` list is asked for; an answer that reaches it may have left older ones out, so it is refused rather than counted as complete. */
const GH_LIMIT = 1000;
/** A branch prefix is plain text of letters, digits and `/._-`, starts with a letter or digit, and is at most 100 characters: never a pattern. */
const PREFIX_SHAPE = /^[A-Za-z0-9][A-Za-z0-9/._-]{0,99}$/u;
/** What follows the prefix: the epic key (`e5`), then a dash, a slash or the end of the branch name. A fixed pattern, never built from input. */
const KEY_AFTER_PREFIX = /^(e\d+)(?:[-/]|$)/u;
const TIMEOUT_MS = 120_000;
const MAX_BUFFER = 64 * 1024 * 1024;
const FLAGS = new Set([
  '--epoch', '--feature', '--out', '--bin', '--gh', '--repo', '--branch-prefix', '--plan-tree-json', '--prs-json', '--runs-json', '--prompts-json-file', '--commands-json-file', '--instructions-json',
  '--now', '--commit',
]);

/** The options of a command line, or `{ error }` naming what was wrong. Every flag takes one value. */
export function parseArgs(argv) {
  const options = { epoch: 'epoch-4', feature: 'v2', out: DEFAULT_OUT, bin: DEFAULT_BIN, gh: 'gh', repo: '', branchPrefix: undefined };
  for (let at = 0; at < argv.length; at += 2) {
    const flag = argv[at];
    const value = argv[at + 1];
    if (!FLAGS.has(flag)) return { error: `unknown argument '${flag}'` };
    if (value === undefined) return { error: `${flag} needs a value` };
    options[flag.slice(2).replace(/-([a-z])/gu, (_, letter) => letter.toUpperCase())] = value;
  }
  options.branchPrefix ??= prefixOf(options.feature, options.epoch);
  if (options.branchPrefix === undefined) return { error: `--epoch ${JSON.stringify(options.epoch)} is not epoch-<n>, so no branch prefix follows from it: give --branch-prefix` };
  if (!PREFIX_SHAPE.test(options.branchPrefix)) {
    return { error: `--branch-prefix must be plain text: letters, digits and / . _ -, starting with a letter or digit, at most 100 characters (got ${JSON.stringify(options.branchPrefix)})` };
  }
  return { options };
}

/** The length of the union of intervals `[start, end]` in milliseconds, in seconds; an interval with a missing or reversed end adds nothing. */
export function unionSeconds(intervals) {
  const sorted = intervals.filter(([start, end]) => Number.isFinite(start) && Number.isFinite(end) && end > start).sort((a, b) => a[0] - b[0]);
  let total = 0;
  let current = null;
  for (const [start, end] of sorted) {
    if (current === null || start > current[1]) {
      if (current !== null) total += current[1] - current[0];
      current = [start, end];
    } else {
      current[1] = Math.max(current[1], end);
    }
  }
  return (total + (current === null ? 0 : current[1] - current[0])) / 1000;
}

/** `2 h 05 min`, `12 min`, `40 s`. */
export function formatDuration(seconds) {
  const minutes = Math.round(seconds / 60);
  if (seconds < 60) return `${Math.round(seconds)} s`;
  return minutes < 60 ? `${minutes} min` : `${Math.floor(minutes / 60)} h ${String(minutes % 60).padStart(2, '0')} min`;
}

const instant = (text) => (typeof text === 'string' && text.length > 0 ? Date.parse(text) : Number.NaN);

/** A cell: a value, or a dash with the number of its reason in the list of what was not measured. */
function makeNotes() {
  const reasons = [];
  return {
    reasons,
    dash(reason) {
      let at = reasons.indexOf(reason);
      if (at < 0) at = reasons.push(reason) - 1;
      return `— [${at + 1}]`;
    },
  };
}

const cell = (text) => String(text).replace(/[|\r\n]+/gu, ' ').trim().slice(0, 120);

// ---------- the sources ----------

/**
 * One program run as an argument list through the shared launcher (`lib/launch-tree.mjs`), never rejecting: `{ status, stdout, stderr }`. Status null means it did not start, ran past
 * `timeoutMs` (its whole process tree is ended then, a helper it started included) or printed more than the buffer holds; `stderr` then says which.
 */
export async function runProgram(file, args, cwd, { timeoutMs = TIMEOUT_MS } = {}) {
  const done = await runTree(file, args, { cwd, timeoutMs, maxBuffer: MAX_BUFFER });
  const failed = done.timedOut ? `ran longer than ${timeoutMs} ms and was ended with its process tree` : done.error;
  return failed ? { status: null, stdout: done.stdout, stderr: `${failed}${done.stderr ? ` — ${done.stderr}` : ''}` } : { status: done.status, stdout: done.stdout, stderr: done.stderr };
}

const firstLine = (text) => String(text).split(/\r?\n/u).find((line) => line.trim().length > 0)?.trim().slice(0, 160) ?? '';

/** A JSON answer of a program: `{ value }`, or `{ reason }` — exit 64 is "this binary does not have the mode". */
function jsonOf(ran, what) {
  if (ran.status === 64) return { reason: `${what}: exit 64, so the binary does not have this mode (build the branch that adds it)` };
  if (ran.status !== 0) return { reason: `${what}: ${ran.status === null ? 'did not run' : `exit ${ran.status}`}${firstLine(ran.stderr) ? ` — ${firstLine(ran.stderr)}` : ''}` };
  try {
    return { value: JSON.parse(ran.stdout) };
  } catch {
    return { reason: `${what}: the answer is not JSON` };
  }
}

function recorded(read, file, what) {
  try {
    return { value: JSON.parse(read(file)) };
  } catch (caught) {
    return { reason: `${what}: the recorded file ${file} could not be read as JSON (${firstLine(caught.message)})` };
  }
}

/** The CI runs of one branch: recorded, or asked of gh. A branch name from the answer of gh is data: it never starts an option of gh. */
async function runsOfBranch(branch, options, io, ask) {
  if (options.runsJson !== undefined) {
    const all = recorded(io.read, options.runsJson, 'gh run list');
    return all.value === undefined ? all : { value: all.value[branch] ?? [] };
  }
  if (branch.startsWith('-')) return { reason: `gh run list: the branch name '${cell(branch)}' starts with a dash and is not asked for` };
  return whole(await ask(io.resolve(options.gh), ghArgsOf(options, ['run', 'list', '--branch', branch, '--limit', String(GH_LIMIT), '--json', 'databaseId,createdAt,startedAt,updatedAt,status,conclusion,event']), 'gh run list'), 'gh run list');
}

const ghArgsOf = (options, args) => [...args, ...(options.repo ? ['-R', options.repo] : [])];

/** A list `gh` answered, or a reason when it holds as many items as were asked for: the older ones may be missing, and a number built on it would look complete. */
function whole(read, what) {
  if (!Array.isArray(read.value) || read.value.length < GH_LIMIT) return read;
  return { reason: `${what}: the answer reached its limit of ${GH_LIMIT} items, so older ones may be missing` };
}

/**
 * Every source, read once and one program at a time. The CI runs are read for the head branches of the pull requests of the epics in the tree (the only ones a row asks for), so
 * `measure` gets them as a lookup and stays a function of what was read.
 */
async function sources(options, io) {
  const bin = resolve(io.root, options.bin);
  const gh = io.resolve(options.gh);
  const ask = async (file, args, what) => jsonOf(await io.run(file, args, io.root), what);
  const given = (name) => options[name] !== undefined;
  const tree = given('planTreeJson') ? recorded(io.read, options.planTreeJson, '--plan-tree') : await ask(bin, ['--plan-tree', options.feature, '--json'], '--plan-tree');
  const prs = given('prsJson')
    ? recorded(io.read, options.prsJson, 'gh pr list')
    : whole(await ask(gh, ghArgsOf(options, ['pr', 'list', '--state', 'all', '--limit', String(GH_LIMIT), '--json', 'number,headRefName,createdAt,mergedAt,state']), 'gh pr list'), 'gh pr list');
  const epics = tree.value === undefined ? [] : epicsOf(tree.value, options.epoch);
  const branches = [...new Set(epics.flatMap((epic) => pullRequestsOf(epic, Array.isArray(prs.value) ? prs.value : [], options.branchPrefix)).map((pr) => pr.headRefName))];
  const runs = new Map();
  for (const branch of branches) runs.set(branch, await runsOfBranch(branch, options, io, ask));
  return {
    tree,
    prs,
    runsOf: (branch) => runs.get(branch) ?? { reason: `gh run list: the branch '${cell(branch)}' was not read` },
    prompts: given('promptsJsonFile') ? recorded(io.read, options.promptsJsonFile, '--prompts-json') : await ask(bin, ['--prompts-json'], '--prompts-json'),
    commands: given('commandsJsonFile') ? recorded(io.read, options.commandsJsonFile, '--commands-json') : await ask(bin, ['--commands-json'], '--commands-json'),
    instructions: given('instructionsJson') ? recorded(io.read, options.instructionsJson, 'the instruction files') : instructionFiles(io),
  };
}

/** The files a session start loads: `CLAUDE.md` and every file it imports with an `@path` line, followed once each, with the bytes of each. */
export function instructionFiles(io) {
  const seen = new Set();
  const found = [];
  const queue = ['CLAUDE.md'];
  try {
    while (queue.length > 0) {
      const path = queue.shift();
      if (seen.has(path)) continue;
      seen.add(path);
      const text = io.read(resolve(io.root, path));
      found.push({ path, bytes: Buffer.byteLength(text, 'utf8') });
      queue.push(...[...text.matchAll(/^@(\S+)\s*$/gmu)].map((match) => match[1]));
    }
    return { value: { instructions: found } };
  } catch (caught) {
    return { reason: `the instruction files: ${firstLine(caught.message)}` };
  }
}

// ---------- the numbers ----------

/** The epics of the epoch: tree items of level `epic` whose parent is the epoch folder. */
export function epicsOf(tree, epoch) {
  const parent = `${tree.featureDir}/${epoch}`;
  return (tree.items ?? []).filter((item) => item.level === 'epic' && item.parent === parent);
}

/** The pull requests of one epic: a head branch that starts with `prefix` and goes on with the epic's key (`e5`) and a dash, a slash or its end. */
export function pullRequestsOf(epic, prs, prefix) {
  const key = /^(e\d+)-/u.exec(epic.folder)?.[1];
  const keyOf = (branch) => (branch.startsWith(prefix) ? KEY_AFTER_PREFIX.exec(branch.slice(prefix.length))?.[1] : undefined);
  return key === undefined ? [] : prs.filter((pr) => keyOf(pr.headRefName ?? '') === key);
}

/** CI of one epic's runs up to the merge: the union of queue time, of run time and of both, and the intervals of both (`spans`). Runs that have not completed are left out and counted. */
export function ciOf(runs, mergedAt) {
  const counted = runs.filter((run) => run.status === 'completed' && (Number.isNaN(mergedAt) || instant(run.createdAt) <= mergedAt));
  // An interval is cut at the merge when the merge is known: CI after it is not time to the merge.
  const end = (at) => (Number.isNaN(mergedAt) ? at : Math.min(at, mergedAt));
  const span = (from, to) => counted.map((run) => [instant(run[from]), end(instant(run[to]))]);
  return {
    runs: counted.length,
    skipped: runs.length - counted.length,
    queued: unionSeconds(span('createdAt', 'startedAt')),
    running: unionSeconds(span('startedAt', 'updatedAt')),
    all: unionSeconds(span('createdAt', 'updatedAt')),
    spans: span('createdAt', 'updatedAt'),
  };
}

function epicRow(epic, input, note) {
  const roll = epic.rollup ?? {};
  const mine = pullRequestsOf(epic, input.prs.value ?? [], input.prefix);
  const merged = mine.filter((pr) => Number.isFinite(instant(pr.mergedAt)));
  const mergedAt = merged.length > 0 ? Math.max(...merged.map((pr) => instant(pr.mergedAt))) : Number.NaN;
  const first = instant(roll.firstUtc);
  const row = { name: epic.folder, title: epic.title, tasks: tasksCell(epic, note) };
  row.first = Number.isFinite(first) ? roll.firstUtc : note.dash('no gate round, consultation, question or role job names this epic as its workItem');
  row.merged = Number.isFinite(mergedAt) ? new Date(mergedAt).toISOString() : note.dash(notMergedReason(epic, mine, input));
  const total = Number.isFinite(first) && Number.isFinite(mergedAt) ? (mergedAt - first) / 1000 : Number.NaN;
  row.total = totalCell(total, note);
  const gates = roll.rounds > 0 ? roll.gateSeconds : Number.NaN;
  row.gates = gatesCell(gates, roll, note);
  const ci = ciFor(mine, input, mergedAt, note, row);
  row.rest = restOf({ first, mergedAt, total, gates, gateSpans: gateSpansOf(roll), wallPartial: roll.wallPartial === true, ci }, note);
  row.rounds = roll.rounds ?? 0;
  row.jobs = `${roll.roleJobs?.count ?? 0} (${roll.roleJobs?.succeeded ?? 0} succeeded)`;
  row.tokens = tokensOf(roll, note);
  return row;
}

function noCiReason(mine, faults) {
  if (mine.length === 0) return 'there is no pull request, so there is no CI run to read';
  return faults.length > 0 ? faults[0] : 'no completed CI run was found for the branch of the pull request';
}

function tasksCell(epic, note) {
  return epic.counts ? `${epic.counts.done} of ${epic.counts.total}` : note.dash('the tree has no task counts for this epic');
}

/** Why an epic has no merge time: the pull requests could not be read, none has the epic's branch, or none of them is merged. */
function notMergedReason(epic, mine, input) {
  if (input.prs.value === undefined) return input.prs.reason;
  if (mine.length === 0) return `no pull request has a head branch ${input.prefix}<key> for ${epic.folder}`;
  const numbers = mine.map((pr) => pr.number).join(', #');
  return `the pull request of ${epic.folder} (#${numbers}) is not merged yet`;
}

function totalCell(total, note) {
  if (total > 0) return formatDuration(total);
  return note.dash(Number.isNaN(total) ? 'needs both the first event and the merge' : 'the first event is later than the merge');
}

function gatesCell(gates, roll, note) {
  if (!Number.isFinite(gates)) return note.dash('no gate round names this epic as its workItem');
  const atLeast = roll.wallPartial ? '≥ ' : '';
  return `${atLeast}${formatDuration(gates)}`;
}

function ciFor(mine, input, mergedAt, note, row) {
  const runs = [];
  const faults = [];
  for (const pr of mine) {
    const got = input.runsOf(pr.headRefName);
    if (got.value === undefined) faults.push(got.reason);
    else runs.push(...got.value);
  }
  const ci = ciOf(runs, mergedAt);
  if (mine.length === 0 || faults.length > 0 || ci.runs === 0) {
    row.queued = row.running = note.dash(noCiReason(mine, faults));
    return null;
  }
  row.queued = formatDuration(ci.queued);
  row.running = formatDuration(ci.running);
  return ci;
}

/** The gate rounds' intervals the server gives (`gateSpans`, already a union) in milliseconds; undefined for an answer without them (a coai-mcp older than the key). */
function gateSpansOf(roll) {
  return Array.isArray(roll.gateSpans) ? roll.gateSpans.map((span) => [instant(span?.from), instant(span?.to)]) : undefined;
}

/**
 * The time from the first event to the merge that is neither inside a gate nor inside CI. The gate time and the CI time can overlap (a CI run while a gate round runs), so the rest is the
 * time to the merge less the UNION of the gate spans and the CI spans, each cut to the first event and the merge: an overlap counts once, never twice.
 */
function restOf({ first, mergedAt, total, gates, gateSpans, wallPartial, ci }, note) {
  if (Number.isNaN(total) || total <= 0 || Number.isNaN(gates) || ci === null) return note.dash('needs the time to the merge, the gate time and the CI time');
  if (wallPartial) return note.dash('an event of this epic has not ended, so a gate round still running may hold time the gate spans do not have yet; the rest would not be exact');
  if (gateSpans === undefined) return note.dash('the tree answer has no gateSpans (a coai-mcp older than that key), so the overlap of the gate time and the CI time cannot be counted once');
  const inside = [...gateSpans, ...ci.spans].map(([start, end]) => [Math.max(start, first), Math.min(end, mergedAt)]);
  return formatDuration(total - unionSeconds(inside));
}

function tokensOf(roll, note) {
  const size = (one) => (one?.known ? `${one.partial ? '≥ ' : ''}${one.tokens}` : note.dash('no round of this epic recorded a size: the writer leaves it zero when a reviewer reports none'));
  return `${size(roll.sizeIn)} in / ${size(roll.sizeOut)} out`;
}

/** The rows of a prompt or command answer: an array, or an object with one array in `rows`, `prompts`, `commands` or `items`. */
function rowsOf(value) {
  if (Array.isArray(value)) return value;
  for (const key of ['rows', 'prompts', 'commands', 'items']) if (Array.isArray(value?.[key])) return value[key];
  return null;
}

/** The size of one row: `bytes` and `text` of a command, `effectiveBytes` and `effective` of a prompt (the text a session gets); null when it has none. */
function rowBytes(row) {
  const counted = row.bytes ?? row.effectiveBytes;
  if (Number.isFinite(counted)) return counted;
  const text = row.text ?? row.effective;
  return typeof text === 'string' ? Buffer.byteLength(text) : null;
}

function sizedRows(source, name, note) {
  const rows = source.value === undefined ? null : rowsOf(source.value);
  if (rows === null) return { text: note.dash(source.value === undefined ? source.reason : `${name}: the answer holds no list of rows`), bytes: null };
  const bytes = rows.map(rowBytes);
  const known = bytes.filter((one) => one !== null);
  const longest = rows.map((row, at) => ({ id: row.id ?? `#${at}`, size: bytes[at] })).filter((one) => one.size !== null).sort((a, b) => b.size - a.size || compareOrdinal(String(a.id), String(b.id))).slice(0, 3);
  const unknown = rows.length - known.length;
  const total = known.reduce((sum, one) => sum + one, 0);
  return { text: `${rows.length} rows, ${total} bytes${unknown > 0 ? ` (${unknown} with no size)` : ''}; longest: ${longest.map((one) => `${cell(one.id)} ${one.size}`).join(', ') || '—'}`, bytes: total };
}

function instructionShare(source, note) {
  if (source.value === undefined) return { instructions: note.dash(source.reason) };
  const list = source.value.instructions ?? [];
  const bytes = list.reduce((total, one) => total + (Number.isFinite(one.bytes) ? one.bytes : 0), 0);
  return { instructions: `${list.length} files, ${bytes} bytes` };
}

// ---------- the table ----------

/** The Markdown of the whole result for the model of `measure`. */
export function render(model) {
  const lines = [
    `# Speed baseline — ${model.epoch} of ${model.feature}`,
    '',
    `> Made by \`node scripts/speed-baseline.mjs\` on ${model.date}, commit ${model.commit}. No model call. One point in time: the epics merged when it ran.`,
    '',
    '## The epics',
    '',
    '| Epic | Tasks done | First event (UTC) | Merged (UTC) | First event to merge | Inside gates | CI queued | CI running | The rest | Rounds | Role jobs | Tokens (gate rounds) |',
    '|---|---|---|---|---|---|---|---|---|---|---|---|',
    ...model.rows.map((row) => `| ${cell(row.name)} | ${row.tasks} | ${row.first} | ${row.merged} | ${row.total} | ${row.gates} | ${row.queued} | ${row.running} | ${row.rest} | ${row.rounds} | ${row.jobs} | ${row.tokens} |`),
    '',
    '"Inside gates" is the union of the gate rounds named for the epic and for everything below it. "The rest" is the time from the first event to the merge less the gate time and the CI time (queued and running). A `≥` says that some event below has no end or no recorded size.',
    '',
    '## The fixed share of a task',
    '',
    '| What | Size |',
    '|---|---|',
    `| Prompts sent to other models | ${model.fixed.prompts} |`,
    `| Commands given to the main AI | ${model.fixed.commands} |`,
    `| Instruction files a session start loads | ${model.fixed.instructions} |`,
    '',
    '## What was not measured',
    '',
    ...model.reasons.map((reason, at) => `${at + 1}. ${cell(reason)}`),
    `${model.reasons.length + 1}. The queue of the build lock: no log of it exists.`,
    `${model.reasons.length + 2}. The tokens of the main AI's own sessions: only the gate rounds record tokens.`,
    '',
    '## After the merge',
    '',
    'The script runs inside the E5 branch, so this table cannot hold E5 itself or an epic that merges later. The lead of the epoch runs it again on main after the last merge of the epoch and posts the table, with the rows of E5 and of every epic that merged after the first run and the command, on the GitHub issue of the measurement.',
    '',
  ];
  return lines.join('\n');
}

/** The model of the result for the sources `input` (`tree`, `prs`, `runsOf`, `prompts`, `commands`, `instructions`), without reading or writing anything. */
export function measure(options, input, meta) {
  const note = makeNotes();
  const tree = input.tree.value;
  const epics = tree === undefined ? [] : epicsOf(tree, options.epoch);
  const rows = epics.map((epic) => epicRow(epic, { prs: input.prs, prefix: options.branchPrefix, runsOf: input.runsOf }, note));
  if (tree === undefined) rows.push({ name: '—', title: '', tasks: note.dash(input.tree.reason), first: '—', merged: '—', total: '—', gates: '—', queued: '—', running: '—', rest: '—', rounds: '—', jobs: '—', tokens: '—' });
  else if (epics.length === 0) note.dash(`the tree holds no epic under ${tree.featureDir}/${options.epoch}`);
  const share = instructionShare(input.instructions, note);
  const fixed = { prompts: sizedRows(input.prompts, '--prompts-json', note).text, commands: sizedRows(input.commands, '--commands-json', note).text, ...share };
  return { epoch: options.epoch, feature: options.feature, date: meta.date, commit: meta.commit, rows, fixed, reasons: note.reasons };
}

// ---------- the command ----------

/** The command: answers a promise of its exit code. `io` is the seam of its test (`root`, `read`, `write`, `run`, `now`, `commit`, `log`, `error`). */
export async function main(argv, io) {
  const parsed = parseArgs(argv);
  if (parsed.error) {
    io.error(`speed-baseline: ${parsed.error}`);
    return 65;
  }
  const { options } = parsed;
  const model = measure(options, await sources(options, io), { date: options.now ?? io.now(), commit: options.commit ?? await io.commit() });
  const text = render(model);
  if (options.out === '-') {
    io.log(text);
    return 0;
  }
  io.write(resolve(io.root, options.out), text);
  io.log(`speed-baseline: wrote ${options.out} (${model.rows.length} epic rows, ${model.reasons.length + 2} things not measured)`);
  return 0;
}

/** A program by its real path, found once on PATH (the decision is visible, as in `.github/scripts`); a name that is not found is left as it is and fails at the spawn with its own sentence. */
const resolve_ = (name) => {
  try {
    return resolved(name);
  } catch {
    return name;
  }
};

function realIo() {
  const commit = async () => {
    const ran = await runProgram(resolve_('git'), ['rev-parse', '--short=8', 'HEAD'], REPO);
    return ran.status === 0 ? ran.stdout.trim() : 'unknown';
  };
  return { root: REPO, read: (file) => readFileSync(file, 'utf8'), write: (file, text) => { mkdirSync(dirname(file), { recursive: true }); writeFileSync(file, text); }, run: runProgram, resolve: resolve_, now: () => new Date().toISOString().slice(0, 10), commit, log: console.log, error: console.error };
}

const isMain = () => {
  try {
    return process.argv[1] !== undefined && realpathSync(process.argv[1]) === realpathSync(fileURLToPath(import.meta.url));
  } catch {
    return false;
  }
};

if (isMain()) {
  process.exitCode = await main(process.argv.slice(2), realIo());
}
