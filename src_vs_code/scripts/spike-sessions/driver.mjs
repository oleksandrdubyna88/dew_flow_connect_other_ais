// The spike driver of epoch 4 E2 story s1 (task t1): it speaks to the installed creds MCP from an extension host, measures the facts S1..S4 of
// SPEC section A and writes them into a results draft. It is outside the product bundle (scripts/** is not in the VSIX) and holds no credential and
// no command text of its own beyond the FIXED lines of README.md (COMMANDS below). Every call that creds refuses is recorded with its error and hint
// as creds wrote them; no other answer body is written down (only counts, names of the entries it chose, durations, and the sha256 values).
//
// The editor and the owner are seams (`vscode`, `ui`) so the unit tests run the whole flow against a fake creds MCP with no editor and no person.
import { createHash } from 'node:crypto';
import { existsSync, readdirSync, statSync } from 'node:fs';
import { homedir, platform, arch } from 'node:os';
import { join } from 'node:path';
import { deflateSync } from 'node:zlib';
import { McpStdio, ENV_NAMES, TEXT_MAX, isAbsolutePath, versionOf } from './mcpStdio.mjs';

/**
 * The only command lines the driver ever sends. `%B64%` is filled with the base64 of the PNG. The host file is made by `mktemp` (a new name in every run, mode 0600 under `umask 077`) and
 * removed whether or not an earlier step failed (security verify E2S-18).
 */
export const COMMANDS = {
  terminalEntry: 'tmux new-session -A -s coai-spike',
  dialogProbe: 'echo coai-spike-dialog',
  pngWrite: "umask 077; f=$(mktemp) && printf %s '%B64%' | base64 -d > \"$f\" && sha256sum \"$f\"; rm -f \"$f\"",
};

/**
 * The three cases of S2, with the words the owner reads. Run 6 showed that creds opens the SSH entry as a LOCAL PowerShell terminal that types `ssh ...` into it, and that the terminal does not
 * close when ssh ends: it returns to the PowerShell prompt. So the end of the ssh command (S2b: the shell execution events) is what is measured, and the person closes the terminal at the end.
 */
export const CASES = [
  { id: 'tmux-ended', title: 'Case 1 of 3: the tmux session ends', how: 'In the new terminal, type  exec tmux new-session -A -s coai-spike  and press Enter, then type  tmux kill-session  and press Enter; when the PowerShell prompt is back, click the trash icon.' },
  { id: 'ssh-cut', title: 'Case 2 of 3: the ssh connection is cut', how: 'In the new terminal, type  kill -9 $PPID  and press Enter; when the PowerShell prompt is back, click the trash icon.' },
  { id: 'person-closes', title: 'Case 3 of 3: you close the terminal', how: 'Click the trash icon of the new terminal (Kill Terminal).' },
];

/** What `--auto-cases` types into the terminal: ONLY these lines, with the wait (ms) before each. Case 3 types nothing. */
export const AUTO_LINES = {
  'tmux-ended': [{ line: 'exec tmux new-session -A -s coai-spike', afterMs: 0 }, { line: 'tmux kill-session', afterMs: 3_000 }],
  'ssh-cut': [{ line: 'kill -9 $PPID', afterMs: 0 }],
  'person-closes': [],
};
export const AUTO_NOTE = 'done by the driver (--auto-cases)';

/** `vscode.TerminalExitReason` as words. */
const REASONS = ['Unknown', 'Shutdown', 'Process', 'User', 'Extension'];
const reasonName = (reason) => (reason === undefined ? 'undefined' : `${REASONS[reason] ?? 'other'} (${reason})`);

/** What the draft says of the end-of-stdin measure. */
const EOF_WORDS = { yes: 'yes', no: 'no (the driver had to end it)', 'not measured': 'not measured (the child had ended before its stdin was closed)' };

const sleep = (ms) => new Promise((resolve) => { setTimeout(resolve, ms); });
const isObject = (value) => typeof value === 'object' && value !== null && !Array.isArray(value);

/** A deterministic PNG of about `bytes` bytes (a noise image: it does not compress), built here so no file of the driver is a binary. Under 100 KiB. */
export function makePng(bytes) {
  const side = Math.max(8, Math.floor(Math.sqrt(bytes / 3)));
  const raw = Buffer.alloc((side * 3 + 1) * side);
  let seed = 0x2545f491;
  for (let y = 0; y < side; y += 1) {
    const row = y * (side * 3 + 1);
    raw[row] = 0;
    for (let x = 0; x < side * 3; x += 1) {
      seed = (Math.imul(seed, 1103515245) + 12345) >>> 0;
      raw[row + 1 + x] = seed >>> 24;
    }
  }
  const crcTable = Array.from({ length: 256 }, (_, n) => { let c = n; for (let k = 0; k < 8; k += 1) { c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1; } return c >>> 0; });
  const crc = (buffer) => { let c = 0xffffffff; for (const byte of buffer) { c = crcTable[(c ^ byte) & 0xff] ^ (c >>> 8); } return (c ^ 0xffffffff) >>> 0; };
  const chunk = (type, data) => {
    const head = Buffer.alloc(8);
    head.writeUInt32BE(data.length, 0);
    head.write(type, 4, 'latin1');
    const tail = Buffer.alloc(4);
    tail.writeUInt32BE(crc(Buffer.concat([head.subarray(4), data])), 0);

    return Buffer.concat([head, data, tail]);
  };
  const ihdr = Buffer.alloc(13);
  ihdr.writeUInt32BE(side, 0);
  ihdr.writeUInt32BE(side, 4);
  ihdr.set([8, 2, 0, 0, 0], 8);

  return Buffer.concat([Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]), chunk('IHDR', ihdr), chunk('IDAT', deflateSync(raw)), chunk('IEND', Buffer.alloc(0))]);
}

export const sha256 = (buffer) => createHash('sha256').update(buffer).digest('hex');

/** The folder name of the creds extension in a VS Code storage folder. Only this folder is searched for the binary (security verify E2S-20). */
export const CREDS_EXTENSION_FOLDER = 'remsoftdev.creds-for-devs';

export { isAbsolutePath };

/**
 * The creds MCP binaries that an install put in the storage folder of the creds extension. Newest first. `others` lists the binaries that other extensions have in their own
 * storage folder: they are named in the draft and NEVER started. Nothing is read from any of them.
 */
export function findRoads(env = process.env, home = homedir(), system = platform()) {
  const names = system === 'win32' ? ['creds-mcp.exe'] : ['creds-mcp'];
  const appData = isAbsolutePath(env.APPDATA, system) ? env.APPDATA : join(home, 'AppData', 'Roaming');
  const bases = system === 'win32'
    ? [join(appData, 'Code', 'User', 'globalStorage'), join(appData, 'Code - Insiders', 'User', 'globalStorage')]
    : [join(home, '.config', 'Code', 'User', 'globalStorage'), join(home, '.vscode-server', 'data', 'User', 'globalStorage'), join(home, 'Library', 'Application Support', 'Code', 'User', 'globalStorage')];
  const found = [];
  const others = [];
  for (const base of bases) {
    let owners = [];
    try { owners = readdirSync(base); } catch { /* no such folder */ }
    for (const owner of owners) {
      for (const name of names) {
        const path = join(base, owner, 'bin', name);
        if (!existsSync(path)) { continue; }
        if (owner.toLowerCase() === CREDS_EXTENSION_FOLDER) { found.push({ path, mtimeMs: statSync(path).mtimeMs }); } else { others.push(path); }
      }
    }
  }

  return { roads: found.sort((x, y) => y.mtimeMs - x.mtimeMs).map((one) => one.path), others };
}

const entriesOf = (body) => (Array.isArray(body) ? body : (isObject(body) && Array.isArray(body.entries) ? body.entries : []));
const foldersOf = (body) => (Array.isArray(body) ? body : (isObject(body) && Array.isArray(body.folders) ? body.folders : []));
const text = (value) => (typeof value === 'string' ? value : '');

/** At most {@link TEXT_MAX} characters: what the draft keeps of any text that another program wrote. */
export const limit = (value) => { const one = String(value ?? ''); return one.length > TEXT_MAX ? `${one.slice(0, TEXT_MAX)}…` : one; };

/** A text with the home folder written as `~` wherever it stands (a path, or an error text that holds one), so the draft holds no OS user name (security verify E2S-22). */
export function tilde(path, home = homedir()) {
  const one = String(path);
  const user = process.env.USERNAME ?? process.env.USER;
  const cut = home.length > 1 ? one.split(home).join('~') : one;

  return user === undefined || user.length < 3 ? cut : cut.replaceAll(user, '<user>');
}

/** Only a terminal that creds named is the one the run opened: `Creds: ...` or, for an SSH entry, `Creds SSH: ...` (owner run 5, 2026-12-04: "Creds SSH: ssh connections / ai1-dev2"). Another terminal of the window is not recorded (security verify E2S-22). */
export const isCredsTerminal = (terminal) => typeof terminal?.name === 'string' && /^Creds( SSH)?: /u.test(terminal.name);

/** The terminal entry and host entries the run uses, found by name in the two answers. Never a guess: a missing one is `undefined`. */
export function pick(entriesBody, foldersBody, config) {
  const entries = entriesOf(entriesBody).filter((one) => isObject(one) && text(one.id) !== '');
  const folder = foldersOf(foldersBody).find((one) => isObject(one) && one.name === config.folder);
  const inFolder = (entry) => folder !== undefined && (entry.folder === folder.id || entry.folder === folder.name);
  const named = (name) => entries.find((one) => one.name === name);

  return {
    entryCount: entries.length,
    folderFound: folder !== undefined,
    host: named(config.host),
    dialogHost: named(config.dialogHost),
    terminal: (config.terminal === undefined ? entries.find((one) => one.kind === 'terminal' && inFolder(one)) : named(config.terminal)),
  };
}

/**
 * The whole run. `ctx` = { vscode, ui, config, results, save, spawn }:
 *   vscode  { version, env, window: { terminals, onDidOpenTerminal, onDidCloseTerminal } }
 *   ui      { tell(text), choose(question, options) -> chosen string or undefined }
 *   config  { road?, folder, host, dialogHost, terminal?, openWaitMs, closeWaitMs, waitTest, waitTestMs, pngSizes, onlyS2, autoCases }
 *   results the object that `save` writes after every step
 *   spawn   the seam of McpStdio (a test gives its own)
 */
export async function runSpike(ctx) {
  const { vscode, results, save } = ctx;
  const run = { ctx, ...makeTools(ctx), mcp: undefined, chosen: undefined };
  results.host = hostFacts(vscode);
  try {
    await run.step('S1', (fact) => stepS1(run, fact));
    if (run.mcp === undefined) { return; }
    await run.step('S4-plain', (fact) => stepS4Plain(run, fact));
    if (run.chosen === undefined) { return; }
    if (run.chosen.terminal === undefined && run.chosen.folderFound) { await run.step('S4-create', (fact) => stepS4Create(run, fact)); }
    await run.step('S2', (fact) => stepS2(run, fact));
    await run.step('S3', (fact) => stepS3(run, fact));
    await run.step('S4-wait', (fact) => stepS4Wait(run, fact));
  } finally {
    await stopAll(run);
    results.finishedAt = new Date().toISOString();
    await save();
  }
}

/** The three tools every step shares: `step` (records "started", runs the action, records the end or the driver error), `record` and `dialogAsk`. */
function makeTools(ctx) {
  const { ui, results, save } = ctx;
  const facts = results.facts;
  const step = async (id, action) => {
    facts[id] = { status: 'started' };
    await save();
    try {
      await action(facts[id]);
      if (facts[id].status === 'started') { facts[id].status = 'done'; }
    } catch (reason) {
      facts[id].status = 'not run';
      facts[id].reason = limit(tilde(`driver error: ${reason instanceof Error ? reason.message : String(reason)}`));
    }
    await save();
  };
  const record = (call, extra = {}) => ({ outcome: call.outcome.kind, ms: call.ms, ...(call.outcome.kind === 'refused' ? { error: limit(call.outcome.error), hint: limit(call.outcome.hint) } : {}), ...(call.outcome.kind === 'failed' ? { sentence: limit(call.outcome.sentence) } : {}), ...extra });
  const dialogAsk = async (tool, call) => {
    const answer = await ui.choose(`Did a creds dialog ask you for "${tool}"? (it took ${call.ms} ms)`, ['Yes, a dialog appeared', 'No dialog']);

    return answer === undefined ? 'not answered' : answer.startsWith('Yes') ? 'yes' : 'no';
  };

  return { step, record, dialogAsk };
}

/** The facts of the machine and the editor that the run happened on. */
function hostFacts(vscode) {
  return {
    platform: platform(), arch: arch(), node: process.version, vscode: vscode.version, remoteName: vscode.env.remoteName ?? 'none (local window)',
    uiKind: vscode.env.uiKind, appHost: vscode.env.appHost, envNamesGiven: ENV_NAMES,
  };
}

/** The end of the run: say whether the creds MCP ends by itself at the end of its stdin (a fact of S1), then end its tree and wait for it. */
async function stopAll(run) {
  if (run.mcp === undefined) { return; }
  const s1 = run.ctx.results.facts.S1;
  if (s1 !== undefined) { s1.exitsAtEndOfStdin = EOF_WORDS[await run.mcp.endOfStdin()]; }
  await run.mcp.stop();
}

/** The host entry that an S2 or S3 step works on, or undefined when none was listed. */
const hostOf = (run) => run.chosen.host ?? run.chosen.dialogHost;
const NO_HOST = (config) => `no host entry named ${config.host} or ${config.dialogHost} was listed to agents`;

/** S1: the road, the version, the tools. */
async function stepS1(run, fact) {
  const { config, spawn = (options) => new McpStdio(options) } = run.ctx;
  const found = config.road === undefined ? findRoads() : { roads: [config.road], others: [] };
  const candidates = found.roads;
  fact.candidates = candidates.map((one) => tilde(one));
  fact.others = found.others.map((one) => tilde(one));
  if (candidates.length === 0 || !isAbsolutePath(candidates[0])) {
    fact.status = 'not run';
    fact.reason = candidates.length === 0 ? 'no creds-mcp binary of the creds extension found; give its full path with --creds-mcp' : 'the path of --creds-mcp is not an absolute path';

    return;
  }
  fact.road = tilde(candidates[0]);
  fact.version = limit(await versionOf(candidates[0], { workParent: config.workParent }));
  const env = typeof config.windowsBinary === 'string' && isAbsolutePath(config.windowsBinary) ? { ...process.env, CREDS_MCP_WINDOWS_BINARY: config.windowsBinary } : undefined;
  run.mcp = spawn({ target: candidates[0], args: [], workParent: config.workParent, ...(env === undefined ? {} : { env }) });
  const started = Date.now();
  const init = await run.mcp.initialize();
  fact.initialize = init.kind === 'result' ? `ok in ${Date.now() - started} ms` : `failed: ${init.kind}`;
  const tools = await run.mcp.toolNames();
  fact.tools = tools.kind === 'ok' ? tools.names : `failed: ${tools.kind}`;
  if (init.kind !== 'result' || tools.kind !== 'ok') { fact.status = 'not run'; fact.reason = 'the creds MCP did not answer initialize or tools/list'; await run.mcp.stop(); run.mcp = undefined; }
}

/** S4 (part 1): the two plain calls: do they open a dialog? */
async function stepS4Plain(run, fact) {
  const { mcp, record, dialogAsk, ctx } = run;
  const folders = await mcp.call('creds_folders', {});
  fact.creds_folders = record(folders, { dialog: await dialogAsk('creds_folders', folders) });
  const list = await mcp.call('creds_list', {});
  fact.creds_list = record(list, { dialog: await dialogAsk('creds_list', list) });
  run.chosen = pick(list.outcome.kind === 'ok' ? list.outcome.body : [], folders.outcome.kind === 'ok' ? folders.outcome.body : [], ctx.config);
  const { chosen } = run;
  fact.entries = chosen.entryCount;
  fact.sessionsFolderFound = chosen.folderFound;
  fact.hostEntry = chosen.host === undefined ? 'not found' : `${text(chosen.host.name)} (${text(chosen.host.kind)})`;
  fact.dialogHostEntry = chosen.dialogHost === undefined ? 'not found' : `${text(chosen.dialogHost.name)} (${text(chosen.dialogHost.kind)})`;
  fact.terminalEntry = chosen.terminal === undefined ? 'none in the folder' : text(chosen.terminal.name);
}

/** S4 (part 2): creds_create, when the folder has no terminal entry. */
async function stepS4Create(run, fact) {
  const { mcp, record, dialogAsk, chosen, ctx } = run;
  const call = await mcp.call('creds_create', { name: 'coai-spike', kind: 'terminal', folder: ctx.config.folder, fields: { command: COMMANDS.terminalEntry } }, { consent: true });
  Object.assign(fact, record(call, { dialog: await dialogAsk('creds_create', call), command: COMMANDS.terminalEntry }));
  if (call.outcome.kind === 'ok') {
    const again = await mcp.call('creds_list', {});
    const list = again.outcome.kind === 'ok' ? again.outcome.body : [];
    chosen.terminal = entriesOf(list).find((one) => isObject(one) && one.name === 'coai-spike');
    fact.found = chosen.terminal === undefined ? 'created, but not listed to agents' : 'listed';
  }
}

/** S2: three close events through creds_open_terminal on the SSH HOST entry itself (run 3: a "terminal" entry cannot be opened with it); plus the creds_run naming probe on the terminal entry, where the refusal is recorded as it is. */
async function stepS2(run, fact) {
  const { ctx, mcp, record, dialogAsk, chosen } = run;
  const host = hostOf(run);
  if (host === undefined) {
    fact.status = 'not run';
    fact.reason = NO_HOST(ctx.config);

    return;
  }
  fact.hostEntry = text(host.name);
  fact.cases = [];
  for (const one of CASES) {
    fact.cases.push(await closeCase(ctx, mcp, host.id, 'creds_open_terminal', one, dialogAsk, record));
  }
  if (chosen.terminal === undefined) {
    fact.credsRun = { case: 'run-naming', tool: 'creds_run', terminal: 'none: no terminal entry in the folder' };

    return;
  }
  fact.credsRun = await closeCase(ctx, mcp, chosen.terminal.id, 'creds_run', { id: 'run-naming', title: 'Extra case: creds_run', how: 'Look at the new terminal (if any), then close it with the trash icon. Say nothing else.' }, dialogAsk, record);
}

/** S3: the PNG round trip through creds_exec on the host entry. */
async function stepS3(run, fact) {
  const { ctx, mcp, record, dialogAsk } = run;
  if (ctx.config.onlyS2 === true) {
    fact.status = 'not run';
    fact.reason = 'skipped by --only-s2';

    return;
  }
  const target = hostOf(run);
  if (target === undefined) {
    fact.status = 'not run';
    fact.reason = NO_HOST(ctx.config);

    return;
  }
  fact.entry = text(target.name);
  fact.files = [];
  for (const size of ctx.config.pngSizes) {
    fact.files.push(await sendPng(mcp, target.id, size, dialogAsk, record));
  }
}

/** S4 (part 3): a second call while the first waits for the person. */
async function stepS4Wait(run, fact) {
  const { ctx, mcp, dialogAsk, chosen } = run;
  if (ctx.config.onlyS2 === true) {
    fact.status = 'not run';
    fact.reason = 'skipped by --only-s2';

    return;
  }
  const target = chosen.dialogHost ?? chosen.host;
  if (target === undefined) {
    fact.status = 'not run';
    fact.reason = 'no host entry to ask a dialog on';

    return;
  }
  await waitProbe(ctx, mcp, target.id, fact, dialogAsk);
}

/** Whether a command line is an `ssh ` command. The text itself is NEVER kept: it holds the path of the key file. */
const isSshLine = (execution) => String(execution?.commandLine?.value ?? '').startsWith('ssh ');

/** Waits until `done()` holds or `ms` has passed. */
async function waitFor(done, ms) {
  const until = Date.now() + ms;
  while (!done() && Date.now() < until) { await sleep(50); }

  return done();
}

/** A remote shell prompt at the end of the output: `$ ` or `# ` after the escape codes are taken out. */
const PROMPT_END = /[$#] ?$/u;
// eslint-disable-next-line no-control-regex
const ANSI = /\u001b\[[0-9;?]*[ -/]*[@-~]|\u001b\][^\u0007\u001b]*(?:\u0007|\u001b\\)/gu;

/** Watches the output of an ssh command for the first remote prompt. Only a 200-character tail is held in memory, and it is never recorded. */
function watchPrompt(shell, event) {
  const fact = { startAt: Date.now(), promptAt: undefined };
  shell.ssh.set(event.terminal, fact);
  const stream = event.execution?.read?.();
  if (stream === undefined) { return; }
  void (async () => {
    let tail = '';
    try {
      for await (const chunk of stream) {
        tail = (tail + String(chunk)).replace(ANSI, '').slice(-200);
        if (fact.promptAt === undefined && PROMPT_END.test(tail)) { fact.promptAt = Date.now(); }
      }
    } catch { /* the stream ends with the terminal; nothing to record */ }
  })();
}

/** The cases that the driver does itself with `--auto-cases`: only the fixed lines of AUTO_LINES, then (after the ssh command ended, at most `autoEndWaitMs`) the terminal is disposed. */
async function driveCase(config, terminal, one, shell) {
  await waitFor(() => shell.integrated.has(terminal) || terminal.shellIntegration !== undefined, config.autoStartWaitMs ?? 10_000);
  // Run 7: a line typed before the remote prompt is lost in the ssh login. So wait for the ssh command to start and for a remote prompt in its output (at most autoReadyWaitMs).
  if ((AUTO_LINES[one.id] ?? []).length > 0) { await waitFor(() => shell.ssh.get(terminal)?.promptAt !== undefined, config.autoReadyWaitMs ?? 25_000); }
  for (const step of AUTO_LINES[one.id] ?? []) {
    await sleep(step.afterMs === 0 ? 0 : (config.autoGapMs ?? step.afterMs));
    terminal.sendText(step.line, true);
  }
  if ((AUTO_LINES[one.id] ?? []).length > 0) {
    await waitFor(() => shell.ends.some((end) => end.terminal === terminal && end.isSsh), config.autoEndWaitMs ?? 30_000);
  }
  terminal.dispose();
}

/** One close case: make the call, find the terminal that opened, tell the person what to do (or do it with --auto-cases), record the close event and the shell execution events (S2b). */
async function closeCase(ctx, mcp, id, tool, one, dialogAsk, record) {
  const { ui, config } = ctx;
  const auto = config.autoCases === true && one.id in AUTO_LINES;
  const watch = watchTerminals(ctx.vscode);
  try {
    const call = await mcp.call(tool, { entry: id }, { consent: true });
    const result = { case: one.id, tool, call: record(call, { dialog: await dialogAsk(tool, call) }) };
    if (call.outcome.kind !== 'ok') {
      return { ...result, terminal: 'none: the call did not succeed' };
    }
    const terminal = await foundTerminal(watch.opened, config.openWaitMs);
    result.opened = terminal === undefined ? 'no terminal opened in this window' : 'yes';
    if (terminal === undefined) {
      return result;
    }
    result.terminalName = limit(terminal.name);
    if (auto) { result.doneBy = AUTO_NOTE; } else { ui.tell(`${one.title}\n${one.how}`); }
    const told = Date.now();
    if (auto) { await driveCase(config, terminal, one, watch.shell); }
    const event = await closeEvent(watch.closed, terminal, told + config.closeWaitMs + (auto ? (config.autoEndWaitMs ?? 30_000) + (config.autoStartWaitMs ?? 10_000) : 0));
    const shell = shellOf(watch.shell, terminal, told, watch.openedAt.get(terminal));
    if (event === undefined) {
      return { ...result, closeEvent: 'none within the wait', afterMs: Date.now() - told, shell };
    }
    // In the real editor the exit status is final when the event fires; the terminal object is read again after a short pause as a check.
    await sleep(50);
    const how = one.id !== 'ssh-cut' ? undefined : (auto ? 'kill -9 $PPID by the driver' : await ui.choose('How did you cut the connection?', ['kill -9 $PPID on the server', '~. in the terminal', 'ended ssh in Task Manager', 'network off', 'other']));

    return { ...result, closeEvent: { code: event.code ?? 'undefined', reason: reasonName(event.reason), exitStatusPresent: terminal.exitStatus !== undefined }, afterMs: event.at - told, how, shell };
  } finally {
    for (const sub of watch.subs) { sub?.dispose(); }
  }
}

/** The editor events of one close case: the creds terminals that opened, the close events, and the shell execution events (S2b). Only the yes/no "starts with ssh ", the exit code and the time are kept: never the command line text. */
function watchTerminals(vscode) {
  const opened = [];
  const openedAt = new Map();
  const closed = new Map();
  const shell = { integrated: new Map(), ends: [], starts: 0, ssh: new Map() };
  const on = (name, handler) => vscode.window[name]?.(handler);
  const subs = [
    on('onDidOpenTerminal', (terminal) => { if (isCredsTerminal(terminal)) { opened.push(terminal); openedAt.set(terminal, Date.now()); } }),
    on('onDidCloseTerminal', (terminal) => { closed.set(terminal, { code: terminal.exitStatus?.code, reason: terminal.exitStatus?.reason, at: Date.now() }); }),
    on('onDidChangeTerminalShellIntegration', (event) => { shell.integrated.set(event.terminal, Date.now()); }),
    on('onDidStartTerminalShellExecution', (event) => { if (event.terminal === opened.at(-1)) { shell.starts += 1; } if (isSshLine(event.execution)) { watchPrompt(shell, event); } }),
    on('onDidEndTerminalShellExecution', (event) => { shell.ends.push({ terminal: event.terminal, isSsh: isSshLine(event.execution), exitCode: typeof event.exitCode === 'number' ? event.exitCode : undefined, at: Date.now() }); }),
  ];

  return { opened, openedAt, closed, shell, subs };
}

/** The terminal that opened last, waited for at most `ms`; undefined when none came. */
async function foundTerminal(opened, ms) {
  const until = Date.now() + ms;
  while (opened.at(-1) === undefined && Date.now() < until) { await sleep(100); }

  return opened.at(-1);
}

/** The close event of `terminal`, waited for until `deadline`; undefined when none came. */
async function closeEvent(closed, terminal, deadline) {
  while (!closed.has(terminal) && Date.now() < deadline) { await sleep(100); }

  return closed.get(terminal);
}

/** The S2b facts of one terminal: whether shell integration came and when, and for each ended command ONLY whether it started with `ssh `, its exit code and the time after the instruction. */
function shellOf(shell, terminal, told, openedAt) {
  const at = shell.integrated.get(terminal);
  const integration = at !== undefined ? `yes, after ${at - (openedAt ?? at)} ms` : (terminal.shellIntegration !== undefined ? 'yes (seen when the terminal was found)' : 'no (it did not become available)');

  const ssh = shell.ssh.get(terminal);
  const remotePrompt = ssh === undefined ? 'no ssh command start seen' : (ssh.promptAt === undefined ? 'not seen' : `seen ${ssh.promptAt - ssh.startAt} ms after the ssh start`);

  return {
    integration, starts: shell.starts, remotePrompt,
    ends: shell.ends.filter((end) => end.terminal === terminal).map((end) => ({ isSsh: end.isSsh, exitCode: end.exitCode, afterMs: end.at - told })),
  };
}

/** The stdout text of a creds_exec answer: the `stdout` member, or the body when it is text. */
const stdoutOf = (body) => (typeof body === 'string' ? body : (isObject(body) && typeof body.stdout === 'string' ? body.stdout : ''));

/** The sha256 at the START of the stdout (what `sha256sum` prints first), never a 64-hex text found anywhere in the answer (security verify E2S-18). */
export const hashAtStart = (body) => /^[0-9a-f]{64}(?=\s)/u.exec(stdoutOf(body).trimStart())?.[0];

/** One PNG of about `size` bytes: the command is the fixed line with the base64 filled in; the sha256 is read at the start of the stdout. */
async function sendPng(mcp, id, size, dialogAsk, record) {
  const png = makePng(size);
  const local = sha256(png);
  const command = COMMANDS.pngWrite.replaceAll('%B64%', png.toString('base64'));
  const call = await mcp.call('creds_exec', { entry: id, command }, { consent: true });
  const remote = call.outcome.kind === 'ok' ? hashAtStart(call.outcome.body) : undefined;

  return {
    road: 'creds_exec with the fixed line COMMANDS.pngWrite (the data is visible in the host process list)', bytes: png.length, base64Chars: Math.ceil(png.length / 3) * 4, localSha256: local, remoteSha256: remote ?? 'none',
    equal: remote === local, call: record(call, { dialog: await dialogAsk('creds_exec', call) }),
  };
}

/** A call that waits for the person, and two plain calls made while it waits; then how long creds itself waits, when the person agrees to the long test. */
async function waitProbe(ctx, mcp, id, fact, dialogAsk) {
  const { ui, config } = ctx;
  ui.tell('Next: a creds dialog will appear. Do NOT click it for about 5 seconds.');
  const started = Date.now();
  let firstEnded;
  const first = mcp.call('creds_exec', { entry: id, command: COMMANDS.dialogProbe }, { consent: true }).then((call) => { firstEnded = Date.now() - started; return call; });
  await sleep(config.probeAfterMs ?? 3_000);
  if (firstEnded !== undefined) {
    const call = await first;
    fact.firstCallEndedBeforeProbe = `after ${firstEnded} ms: no dialog was open, so the second-call question could not be measured. Set the consent of "${config.dialogHost}" to "every time" and run again.`;
    fact.first = record1(call);
    return;
  }
  const folders = await mcp.call('creds_folders', {}, { deadlineMs: config.probeDeadlineMs ?? 8_000 });
  const list = await mcp.call('creds_list', {}, { deadlineMs: config.probeDeadlineMs ?? 8_000 });
  fact.secondCallsWhileWaiting = { creds_folders: record1(folders), creds_list: record1(list) };
  fact.answersSecondCall = folders.outcome.kind === 'ok' && list.outcome.kind === 'ok' ? 'yes' : (folders.outcome.kind === 'failed' || list.outcome.kind === 'failed' ? 'no (the calls hit their short deadline)' : 'refused');
  ui.tell('Now answer the dialog: click Allow (or Deny).');
  const call = await first;
  fact.first = record1(call);
  fact.firstWaitedMs = Date.now() - started;
  const wait = config.waitTest ? await ui.choose('Long test: how long does creds wait for you? It takes up to 6 minutes. You may skip it.', ['Run the long test', 'Skip']) : 'Skip';
  if (wait !== 'Run the long test') {
    fact.credsGivesUpAfter = 'not measured (skipped)';

    return;
  }
  ui.tell('A dialog will appear. Do NOT click it. Do something else for up to 6 minutes. The driver says when it ends.');
  const long = await mcp.call('creds_exec', { entry: id, command: COMMANDS.dialogProbe }, { consent: true, deadlineMs: config.waitTestMs });
  fact.credsGivesUpAfter = long.outcome.kind === 'failed' && long.outcome.why === 'timeout' ? `still waiting after ${long.ms} ms (the driver stopped first)` : `creds ended the call after ${long.ms} ms: ${long.outcome.kind}`;
  fact.longTest = record1(long);
  ui.tell('The long test is over. If a dialog is still open, close it.');
}

const record1 = (call) => ({ outcome: call.outcome.kind, ms: call.ms, ...(call.outcome.kind === 'refused' ? { error: limit(call.outcome.error), hint: limit(call.outcome.hint) } : {}), ...(call.outcome.kind === 'failed' ? { sentence: limit(call.outcome.sentence) } : {}) });

