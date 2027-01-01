/**
 * The pure parts of the cold-start measurement (v2 extension.md § 2 "Measurement"; epic E2, story S2): what a sample is,
 * how M1/M2/M3 are read off its marks, how three samples become a verdict, and the shape of the JSON and the table row.
 * Nothing here starts an editor or touches a file, so `src/test/measureLib.test.mjs` can run every rule of it.
 *
 * <p><b>The three numbers.</b></p>
 * <ul>
 *   <li><b>M1</b> — the entry's own time in `activate`, in ms: `activateReturn.at - activateStart.at`, both marks made by the shell
 *       (`shell/measure.ts`; `activateStart` is the FIRST statement of `activate`). Limit 100 ms. Nothing is loaded lazily inside `activate`.
 *       (Until 2026-11-22 M1 ran from the `eval` mark; that included the host's delay before it calls `activate` — 926 ms on Windows CI for an
 *       entry of 3 KB — which is not the entry's time. That delay is now {@link hostDelay}.)</li>
 *   <li><b>hostDelay</b> — `activateStart.at - eval.at`: the time between the host evaluating the entry's module and calling `activate`.
 *       Recorded, never a limit: it is the editor's, not ours.</li>
 *   <li><b>M2</b> — the driver's clock, started just before it runs `workbench.view.extension.coai`, to the moment the REAL sidebar menu is shown
 *       and usable: the webview's `menuReady` message reaching the host, `menuReady.at - t0`, using the FIRST `menuReady` made at or after `t0`.
 *       A page says it only when it shows every section header and none of them is inert or hidden (`src/sidebarMenu.ts`); a skeleton, or an
 *       inert copy of an old page, never says it. Limit 2000 ms on Linux (and on any platform not named in {@link LIMITS}), 3000 ms on Windows (owner decision, 2026-11-23); the platform is the one in the sample's own record (`host.platform`, the extension host's `process.platform`),
 *       so a Remote-WSL host, which runs on Linux, has 2000 ms. The MAXIMUM of the samples counts. <b>Definition changed 2026-11-23</b> (owner
 *       rule): M2 used to end at `ready`, the page's first acknowledgement. `ready` and `firstPaint` are still recorded, as marks and as
 *       {@link deriveSample}'s `ready` / `firstPaint` (ms after the clock), and judged by nothing.</li>
 *   <li><b>M3</b> — the same clock to the first state handed to the webview (`firstData`). Recorded, never a limit.</li>
 * </ul>
 *
 * <p><b>What makes a sample not count.</b> The measure is a COLD start. Since issue #1221 the editor activates the extension after the start of every window
 * (`onStartupFinished`), so it IS active when the clock starts, and three rules keep the measure what it was: the clock starts only after the step of the window's
 * start has run (`startStep`); a sample is refused when a lazy module was loaded or the sidebar was asked for before the clock ({@link warmMarks}); and what the
 * extension's own start took before the clock is ADDED to M2 ({@link startCost}), so M2 still pays for all it paid for when the click activated the extension. The one
 * module that may be loaded before the clock is `start` (issue #1260): that step loads it in every window with a workspace. Its load is a part of the start, so M2 pays for it too.
 * A sample with no `menuReady` made after the clock started is refused too — a missing menu is a failure, never a zero. `recordOnly` (the v1 baseline) turns the
 * limits off and lets the extension have been active, because v1 activates itself at start-up (`onStartupFinished`); v1 has no menu mark, so
 * a record-only sample without `menuReady` ends M2 at its `ready` (the sample says which, `m2End`).</p>
 *
 * <p><b>The steps.</b> Every mark of a sample is a row of the per-step table ({@link stepsTable}): its time since the clock, and the time since the
 * step before it. The old activation and the sidebar's first render name their phases (`src/measureMarks.ts`), so the table shows where M2 goes.</p>
 *
 * <p>Marks are wall-clock milliseconds since 1970 (`performance.timeOrigin + performance.now()`), taken in the extension host;
 * the driver reads its own clock the same way in the same host, so the subtraction is exact to a fraction of a millisecond.</p>
 */

export const SCHEMA = 1;

/**
 * The limits of the design. M2 (command to the real menu, `menuReady`) is at most `m2MaxMs[platform]` in every sample: 3000 ms on Windows (`win32`), 2000 ms on
 * Linux and on every platform not named here (`default`) — owner decision 2026-11-23. M1 (own time of the entry) is at most 100 ms on every platform.
 * Read the M2 limit through {@link m2LimitFor}, never by indexing, so an unnamed platform (or a name like `constructor`) gets `default`.
 */
export const LIMITS = Object.freeze({ m2MaxMs: Object.freeze({ win32: 3000, default: 2000 }), m1MaxMs: 100 });

/** The M2 limit in ms for the platform a sample was measured on (`process.platform` of its extension host); `default` for a platform not named, or not stated. */
export function m2LimitFor(platform, table = LIMITS.m2MaxMs) {
  return typeof platform === 'string' && platform !== 'default' && Object.hasOwn(table, platform) ? table[platform] : table.default;
}

/** How many cold launches make one measurement. */
export const SAMPLES = 3;

/**
 * How many launches one sample may take in all (owner decision 2026-12-07): a launch whose M1 is over {@link LIMITS}.m1MaxMs is a stall of the host, not of the
 * entry, and is launched again with a fresh profile; the first launch within the limit is the sample, and a sample whose every launch is over fails.
 */
export const LAUNCHES_PER_SAMPLE = 3;

const round = (value) => (value === null ? null : Math.round(value * 10) / 10);
const first = (marks, name, notBefore = Number.NEGATIVE_INFINITY) => marks.find((one) => one.name === name && one.at >= notBefore);

/**
 * E2 s4 t1 d2: the saved-sessions module is loaded on the first read of its view or its first command, never to draw the menu. A `moduleEval:sessions` mark after the driver clock and before `menuReady` says it was
 * loaded in the way of the start; the sentence names the mark.
 */
function sessionsLoadedBefore(marks, menu, t0) {
  const loaded = first(marks, 'moduleEval:sessions', t0);

  return loaded !== undefined && menu !== undefined && loaded.at < menu.at
    ? 'the saved-sessions module was loaded before menuReady (moduleEval:sessions), so the creds view is in the way of the start (E2 s4 t1 d2)'
    : undefined;
}

/** The marks that say something of the extension was loaded or shown already: a lazy module's load, or the sidebar asked for. `eval` is the entry itself, and `start` is the module of the window's own start ({@link startModuleCost}). */
const WARM = /^(?:moduleRequire|moduleEval|viewResolve)(?!:start$)(?::|$)/;

/** The names of the marks before the clock that a cold start may not have. */
const warmMarks = (marks, t0) => [...new Set(marks.filter((one) => one.at < t0 && WARM.test(one.name)).map((one) => one.name))];

/** Why the sample is no cold start, or `undefined`: the step of the window's start has not run (what it loads would come later, unseen), or something was loaded before the clock. */
function notCold(marks, t0) {
  const step = first(marks, 'startStep');
  if (step === undefined || !(step.at <= t0)) {
    return 'the step of the window\'s start (startStep) had not run when the clock started, so the sample does not say what it loads';
  }
  const warm = warmMarks(marks, t0);

  return warm.length === 0 ? undefined : `something was loaded before the clock started, so this is not a cold start: ${warm.join(', ')}`;
}

/** What the start of the extension (evaluating the entry, the host's delay, `activate`) took BEFORE the clock, in ms: M2 pays for it, as it did when the click started the extension. */
const startCost = (evaluated, returned, t0) => (evaluated === undefined || returned === undefined ? 0 : Math.max(0, Math.min(returned.at, t0) - evaluated.at));

/** What the load of the `start` module took before the clock, in ms, from its first mark to its last one; a load that had not ended by then counts up to the clock. */
function startModuleCost(marks, t0) {
  const asked = first(marks, 'moduleRequire:start');

  return asked === undefined ? 0 : Math.max(0, Math.min(first(marks, 'moduleLoaded:start', asked.at)?.at ?? t0, t0) - asked.at);
}

/**
 * One sample's numbers and problems, from the raw record a driver wrote:
 * `{ schema, sample, t0, startedActive, marks: [{ name, at }], host: { remoteName, platform, ... } }`.
 */
export function deriveSample(raw, { recordOnly = false } = {}) {
  const problems = [];
  const marks = Array.isArray(raw?.marks) ? raw.marks : [];
  // A driver that could not finish says why in `error` (the Remote-WSL driver does); that sentence is the first problem, not a guess.
  if (typeof raw?.error === 'string') {
    problems.push(`the driver failed: ${raw.error}`);
  }
  if (raw?.schema !== SCHEMA) {
    problems.push(`the record has schema ${String(raw?.schema)}, not ${SCHEMA}`);
  }
  if (!Number.isFinite(raw?.t0)) {
    problems.push('the record has no driver clock (t0)');
  }
  const t0 = Number.isFinite(raw?.t0) ? raw.t0 : Number.NaN;
  const warm = recordOnly ? undefined : notCold(marks, t0);
  if (warm !== undefined) {
    problems.push(warm);
  }

  const started = first(marks, 'activateStart');
  const returned = started === undefined ? undefined : first(marks, 'activateReturn', started.at);
  const m1 = started !== undefined && returned !== undefined ? returned.at - started.at : null;
  if (m1 === null && !recordOnly) {
    problems.push('the marks have no activateStart -> activateReturn pair, so M1 cannot be read');
  }
  // The host's delay before it called `activate`: recorded beside M1, never judged.
  const evaluated = first(marks, 'eval');
  const hostDelay = evaluated !== undefined && started !== undefined ? started.at - evaluated.at : null;

  // M2 ends when the real menu works. The v1 baseline (record-only) has no such mark: it ends at its `ready`, and the sample says so.
  const menu = first(marks, 'menuReady', t0);
  const ready = first(marks, 'ready', t0);
  const end = menu ?? (recordOnly ? ready : undefined);
  const before = recordOnly ? 0 : startCost(evaluated, returned, t0) + startModuleCost(marks, t0);
  const m2 = end === undefined ? null : end.at - t0 + before;
  if (end === undefined) {
    problems.push(marks.some((one) => one.name === 'menuReady')
      ? 'the only menuReady is older than the driver clock: no fresh sign that the menu works'
      : 'no menuReady from the sidebar: the real menu was never shown and usable (a skeleton or an inert page does not count)');
  }
  const sessionsProblem = sessionsLoadedBefore(marks, menu, t0);
  if (sessionsProblem !== undefined) {
    problems.push(sessionsProblem);
  }
  const paint = first(marks, 'firstPaint', t0);
  const data = first(marks, 'firstData', t0);
  const m3 = data === undefined ? null : data.at - t0;

  return {
    sample: raw?.sample ?? null,
    startedActive: raw?.startedActive ?? null,
    cold: recordOnly ? null : warm === undefined,
    startCost: round(before),
    location: raw?.host?.remoteName ?? 'local',
    platform: raw?.host?.platform ?? null,
    vscodeVersion: raw?.host?.vscodeVersion ?? null,
    m1: round(m1),
    hostDelay: round(hostDelay),
    m2: round(m2),
    m2End: end?.name ?? null,
    m3: round(m3),
    ready: round(ready === undefined ? null : ready.at - t0),
    firstPaint: round(paint === undefined ? null : paint.at - t0),
    steps: stepsOf(marks, t0),
    problems,
  };
}

/**
 * One sample's steps: each mark name once (its first one at or after the clock, else its first), oldest first, with `since` (ms after the clock,
 * negative before it) and `delta` (ms after the step before it; `null` for the first).
 */
export function stepsOf(marks, t0) {
  const byName = new Map();
  for (const one of marks) {
    const kept = byName.get(one.name);
    const fresh = Number.isFinite(t0) && one.at >= t0;
    if (kept === undefined || (fresh && !kept.fresh)) {
      byName.set(one.name, { name: one.name, at: one.at, fresh });
    }
  }
  const ordered = [...byName.values()].sort((a, b) => a.at - b.at);
  const base = Number.isFinite(t0) ? t0 : (ordered[0]?.at ?? 0);

  return ordered.map((one, at) => ({ name: one.name, since: round(one.at - base), delta: at === 0 ? null : round(one.at - ordered[at - 1].at) }));
}

/**
 * The per-step table of a measurement: one row per mark name, in the order of the middle sample's times, each with min / median / max of `since`
 * and of `delta` over the samples that have it. A row's `delta` here is the time since the row ABOVE it, taken sample by sample, so the column adds up.
 */
export function aggregateSteps(samples) {
  const names = new Map();
  for (const sample of samples) {
    for (const step of sample.steps ?? []) {
      names.set(step.name, [...(names.get(step.name) ?? []), step.since]);
    }
  }
  const order = [...names.entries()].map(([name, sinces]) => ({ name, middle: stats(sinces).median })).sort((a, b) => a.middle - b.middle).map((one) => one.name);

  return order.map((name, at) => {
    const sinces = samples.map((sample) => (sample.steps ?? []).find((step) => step.name === name)?.since ?? null);
    const above = at === 0 ? undefined : order[at - 1];
    const deltas = samples.map((sample) => {
      const here = (sample.steps ?? []).find((step) => step.name === name)?.since;
      const before = above === undefined ? undefined : (sample.steps ?? []).find((step) => step.name === above)?.since;

      return here === undefined || before === undefined ? null : round(here - before);
    });

    return { name, samples: sinces.filter((one) => one !== null).length, since: stats(sinces), delta: above === undefined ? null : stats(deltas) };
  });
}

/** The one line of a log: the three numbers, and the host's delay beside M1. */
export function summaryLine(result) {
  return `cold start (${result.location}): M1 ${result.m1?.max ?? 'n/a'} ms max (activateStart to activateReturn), host delay ${JSON.stringify(result.hostDelay)}, M2 (to menuReady, with the extension's own start) ${JSON.stringify(result.m2)}, ready ${JSON.stringify(result.ready)}, M3 ${JSON.stringify(result.m3)}`;
}

const pad = (text, width) => String(text).padEnd(width);
const padLeft = (text, width) => String(text).padStart(width);

/** The lines of the per-step table, for a log: the step, its time since the clock (median, and min..max), and the time since the row above (median, max). */
export function stepsTable(result) {
  const rows = result.steps ?? [];
  if (rows.length === 0) {
    return ['per-step table: no marks'];
  }
  const width = Math.max(4, ...rows.map((row) => row.name.length));
  const lines = [`${pad('step', width)} | ${padLeft('since t0 median', 15)} | ${padLeft('min', 8)} | ${padLeft('max', 8)} | ${padLeft('step median', 11)} | ${padLeft('step max', 8)} | n`];
  for (const row of rows) {
    lines.push([
      pad(row.name, width),
      padLeft(cell(row.since?.median), 15),
      padLeft(cell(row.since?.min), 8),
      padLeft(cell(row.since?.max), 8),
      padLeft(cell(row.delta?.median), 11),
      padLeft(cell(row.delta?.max), 8),
      row.samples,
    ].join(' | '));
  }

  return lines;
}

/** min / median / max of the numbers that exist, or `null` when none does. */
export function stats(values) {
  const sorted = values.filter((one) => one !== null).sort((a, b) => a - b);
  if (sorted.length === 0) {
    return null;
  }
  const middle = sorted.length >> 1;
  const median = sorted.length % 2 === 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;

  return { min: round(sorted[0]), median: round(median), max: round(sorted.at(-1)) };
}

/**
 * Raw records to the verdict. `expected` is how many launches the measurement needs (a record missing for a failed launch
 * is a missing sample, which is a failure, not a smaller measurement). The M2 limit is the one of the platform the RECORDS name (`host.platform`),
 * not of the machine that reads them: a Remote-WSL record read on Windows is a Linux record. Records of two platforms are a problem, and the
 * default limit applies to them.
 */
export function summarize(raws, { expected = SAMPLES, recordOnly = false, limits = LIMITS } = {}) {
  const samples = raws.map((raw) => deriveSample(raw, { recordOnly }));
  const problems = samples.flatMap((one, at) => one.problems.map((problem) => `sample ${one.sample ?? at + 1}: ${problem}`));
  if (samples.length !== expected) {
    problems.push(`${samples.length} sample(s) came back, ${expected} were needed`);
  }
  const m1 = stats(samples.map((one) => one.m1));
  const hostDelay = stats(samples.map((one) => one.hostDelay));
  const m2 = stats(samples.map((one) => one.m2));
  const m3 = stats(samples.map((one) => one.m3));
  const ready = stats(samples.map((one) => one.ready));
  const firstPaint = stats(samples.map((one) => one.firstPaint));
  const locations = [...new Set(samples.map((one) => one.location))];
  if (locations.length > 1) {
    problems.push(`the samples ran in different places: ${locations.join(', ')}`);
  }
  const platforms = [...new Set(samples.map((one) => one.platform))];
  const platform = platforms.length === 1 ? platforms[0] : null;
  if (platforms.length > 1) {
    problems.push(`the samples ran on different platforms: ${platforms.join(', ')}`);
  }
  const applied = { m2MaxMs: m2LimitFor(platform, limits.m2MaxMs), m1MaxMs: limits.m1MaxMs };
  if (!recordOnly) {
    if (m2 !== null && m2.max > applied.m2MaxMs) {
      problems.push(`M2 max ${m2.max} ms is over the ${applied.m2MaxMs} ms limit (${platform ?? 'platform not stated'})`);
    }
    if (m1 !== null && m1.max > applied.m1MaxMs) {
      problems.push(`M1 max ${m1.max} ms is over the ${applied.m1MaxMs} ms limit`);
    }
  }

  return {
    schema: SCHEMA,
    kind: 'coai-cold-start',
    recordOnly,
    // The limits that were applied: M2's is the one of this measurement's platform.
    limits: recordOnly ? null : applied,
    // The extension host's place: 'local', or the remote's name ('wsl', 'ssh-remote', ...).
    location: locations.length === 1 ? locations[0] : null,
    platform: samples[0]?.platform ?? null,
    vscodeVersion: samples[0]?.vscodeVersion ?? null,
    samples: samples.map(({ problems: _problems, ...rest }) => rest),
    m1,
    hostDelay,
    m2,
    m3,
    ready,
    firstPaint,
    steps: aggregateSteps(samples),
    pass: problems.length === 0,
    problems,
  };
}

const cell = (value) => (value === null || value === undefined ? 'n/a' : String(value));
const triple = (one) => (one === null ? 'n/a' : `${one.min} / ${one.median} / ${one.max}`);

/** The markdown row the "v2 start" measurement takes: date, commit, label, place, platform, M1 max, M2 and M3 min/median/max, verdict. M2 is to `menuReady` from 2026-11-23; the rows above that date ended at `ready`.*/
export function tableRow(result, { date, commit, label }) {
  const verdict = result.recordOnly ? 'recorded' : result.pass ? 'pass' : 'FAIL';
  const cells = [date, commit, label, cell(result.location), cell(result.platform), cell(result.m1?.max), triple(result.m2), triple(result.m3), verdict];

  return `| ${cells.map((one) => String(one).replaceAll('|', '/')).join(' | ')} |`;
}

/** The header the table in the "v2 start" measurement has, so a row written by a script and the table cannot drift apart unseen.*/
export const TABLE_HEADER = '| date | commit | label | host location | platform | M1 max ms | M2 min / median / max ms | M3 min / median / max ms | verdict |';

/** The flags of `run-host.mjs measure` and `coldstart-report.mjs`; an unknown flag throws, so a typo is not a silent default. */
export function parseMeasureArgs(argv) {
  const options = { samples: SAMPLES, json: undefined, row: false, label: undefined, commit: undefined, recordOnly: false, inputs: [] };
  const wants = (flag, at) => {
    const value = argv[at + 1];
    if (value === undefined || value.startsWith('--')) {
      throw new Error(`${flag} needs a value`);
    }

    return value;
  };
  for (let at = 0; at < argv.length; at += 1) {
    const flag = argv[at];
    if (flag === '--samples') {
      options.samples = Number(wants(flag, at++));
      if (!Number.isInteger(options.samples) || options.samples < 1) {
        throw new Error('--samples needs a whole number of at least 1');
      }
    } else if (flag === '--json') {
      options.json = wants(flag, at++);
    } else if (flag === '--label') {
      options.label = wants(flag, at++);
    } else if (flag === '--commit') {
      options.commit = wants(flag, at++);
    } else if (flag === '--row') {
      options.row = true;
    } else if (flag === '--record-only') {
      options.recordOnly = true;
    } else if (flag.startsWith('--')) {
      throw new Error(`unknown flag ${flag}`);
    } else {
      options.inputs.push(flag);
    }
  }

  return options;
}
