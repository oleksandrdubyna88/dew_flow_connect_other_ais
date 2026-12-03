// The spike driver of epoch 4 E2 story s1 (task t1): it speaks to the installed creds MCP from an extension host, measures the facts S1..S4 of
// SPEC section A and writes them into a results draft. It is outside the product bundle (scripts/** is not in the VSIX) and holds no credential and
// no command text of its own beyond the FIXED lines of README.md (COMMANDS below). Every call that creds refuses is recorded with its error and hint
// as creds wrote them; no other answer body is written down (only counts, names of the entries it chose, durations, and the sha256 values).
//
// The editor and the owner are seams (`vscode`, `ui`) so the unit tests run the whole flow against a fake creds MCP with no editor and no person.
import { createHash } from 'node:crypto';
import { execFile } from 'node:child_process';
import { existsSync, readdirSync, statSync } from 'node:fs';
import { homedir, platform, arch } from 'node:os';
import { join } from 'node:path';
import { deflateSync } from 'node:zlib';
import { McpStdio, ENV_NAMES } from './mcpStdio.mjs';

/** The only command lines the driver ever sends. `%FILE%` and `%B64%` are filled with a fixed temp name and the base64 of the PNG. */
export const COMMANDS = {
  terminalEntry: 'tmux new-session -A -s coai-spike',
  dialogProbe: 'echo coai-spike-dialog',
  pngWrite: "printf %s '%B64%' | base64 -d > %FILE% && sha256sum %FILE% && rm -f %FILE%",
};

/** The three cases of S2, with the words the owner reads. */
export const CASES = [
  { id: 'tmux-ended', title: 'Case 1 of 3: the tmux session ends', how: 'In the new terminal, type:  tmux kill-session  and press Enter. Then wait: the terminal should close.' },
  { id: 'ssh-cut', title: 'Case 2 of 3: the ssh connection is cut', how: 'In the new terminal press Enter, then type  ~.  (tilde, dot). If the terminal stays open, end the ssh program in Task Manager (ssh.exe) or switch the network off for 10 seconds. The terminal should close.' },
  { id: 'person-closes', title: 'Case 3 of 3: you close the terminal', how: 'Click the trash icon of the new terminal (Kill Terminal).' },
];

/** `vscode.TerminalExitReason` as words. */
const REASONS = ['Unknown', 'Shutdown', 'Process', 'User', 'Extension'];
const reasonName = (reason) => (reason === undefined ? 'undefined' : `${REASONS[reason] ?? 'other'} (${reason})`);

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

/** The creds MCP binaries that an install put in a VS Code storage folder. Newest first. Nothing is read from them. */
export function findRoads(env = process.env, home = homedir()) {
  const names = platform() === 'win32' ? ['creds-mcp.exe'] : ['creds-mcp'];
  const bases = platform() === 'win32'
    ? [join(env.APPDATA ?? join(home, 'AppData', 'Roaming'), 'Code', 'User', 'globalStorage'), join(env.APPDATA ?? '', 'Code - Insiders', 'User', 'globalStorage')]
    : [join(home, '.config', 'Code', 'User', 'globalStorage'), join(home, '.vscode-server', 'data', 'User', 'globalStorage'), join(home, 'Library', 'Application Support', 'Code', 'User', 'globalStorage')];
  const found = [];
  for (const base of bases) {
    let owners = [];
    try { owners = readdirSync(base); } catch { /* no such folder */ }
    for (const owner of owners) {
      for (const name of names) {
        const path = join(base, owner, 'bin', name);
        if (existsSync(path)) { found.push({ path, mtimeMs: statSync(path).mtimeMs }); }
      }
    }
  }

  return found.sort((a, b) => b.mtimeMs - a.mtimeMs).map((one) => one.path);
}

/** The first line of `<road> --version`, or why there is none. */
function versionOf(road, timeoutMs = 10_000) {
  return new Promise((resolve) => {
    execFile(road, ['--version'], { timeout: timeoutMs, windowsHide: true, shell: false, env: {} }, (error, stdout) => {
      resolve(error === null ? String(stdout).split(/\r?\n/u)[0].slice(0, 200) : `no answer (${error.code ?? error.killed ? 'timeout' : 'error'})`);
    });
  });
}

const entriesOf = (body) => (Array.isArray(body) ? body : (isObject(body) && Array.isArray(body.entries) ? body.entries : []));
const foldersOf = (body) => (Array.isArray(body) ? body : (isObject(body) && Array.isArray(body.folders) ? body.folders : []));
const text = (value) => (typeof value === 'string' ? value : '');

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
 *   config  { road?, folder, host, dialogHost, terminal?, openWaitMs, closeWaitMs, waitTest, waitTestMs, pngSizes }
 *   results the object that `save` writes after every step
 *   spawn   the seam of McpStdio (a test gives its own)
 */
export async function runSpike(ctx) {
  const { vscode, ui, config, results, save } = ctx;
  const spawn = ctx.spawn ?? ((options) => new McpStdio(options));
  const facts = results.facts;
  const step = async (id, action) => {
    facts[id] = { status: 'started' };
    await save();
    try {
      await action(facts[id]);
      if (facts[id].status === 'started') { facts[id].status = 'done'; }
    } catch (reason) {
      facts[id].status = 'not run';
      facts[id].reason = `driver error: ${reason instanceof Error ? reason.message : String(reason)}`.slice(0, 300);
    }
    await save();
  };
  const record = (call, extra = {}) => ({ outcome: call.outcome.kind, ms: call.ms, ...(call.outcome.kind === 'refused' ? { error: call.outcome.error, hint: call.outcome.hint } : {}), ...(call.outcome.kind === 'failed' ? { sentence: call.outcome.sentence } : {}), ...extra });
  const dialogAsk = async (tool, call) => {
    const answer = await ui.choose(`Did a creds dialog ask you for "${tool}"? (it took ${call.ms} ms)`, ['Yes, a dialog appeared', 'No dialog']);

    return answer === undefined ? 'not answered' : answer.startsWith('Yes') ? 'yes' : 'no';
  };

  results.host = {
    platform: platform(), arch: arch(), node: process.version, vscode: vscode.version, remoteName: vscode.env.remoteName ?? 'none (local window)',
    uiKind: vscode.env.uiKind, appHost: vscode.env.appHost, envNamesGiven: ENV_NAMES,
  };

  let mcp;
  let chosen;
  const stopAll = () => { mcp?.stop(); };

  try {
    // S1: the road, the version, the tools.
    await step('S1', async (fact) => {
      const candidates = config.road === undefined ? findRoads() : [config.road];
      fact.candidates = candidates;
      if (candidates.length === 0) {
        fact.status = 'not run';
        fact.reason = 'no creds-mcp binary found; give its path with --creds-mcp';

        return;
      }
      fact.road = candidates[0];
      fact.version = await versionOf(candidates[0]);
      mcp = spawn({ target: candidates[0], args: [] });
      const started = Date.now();
      const init = await mcp.initialize();
      fact.initialize = init.kind === 'result' ? `ok in ${Date.now() - started} ms` : `failed: ${init.kind}`;
      const tools = await mcp.toolNames();
      fact.tools = tools.kind === 'ok' ? tools.names : `failed: ${tools.kind}`;
      if (init.kind !== 'result' || tools.kind !== 'ok') { fact.status = 'not run'; fact.reason = 'the creds MCP did not answer initialize or tools/list'; mcp.stop(); mcp = undefined; }
    });
    if (mcp === undefined) {
      return;
    }

    // S4 (part 1): the two plain calls: do they open a dialog?
    await step('S4-plain', async (fact) => {
      const folders = await mcp.call('creds_folders', {});
      fact.creds_folders = record(folders, { dialog: await dialogAsk('creds_folders', folders) });
      const list = await mcp.call('creds_list', {});
      fact.creds_list = record(list, { dialog: await dialogAsk('creds_list', list) });
      chosen = pick(list.outcome.kind === 'ok' ? list.outcome.body : [], folders.outcome.kind === 'ok' ? folders.outcome.body : [], config);
      fact.entries = chosen.entryCount;
      fact.sessionsFolderFound = chosen.folderFound;
      fact.hostEntry = chosen.host === undefined ? 'not found' : `${text(chosen.host.name)} (${text(chosen.host.kind)})`;
      fact.dialogHostEntry = chosen.dialogHost === undefined ? 'not found' : `${text(chosen.dialogHost.name)} (${text(chosen.dialogHost.kind)})`;
      fact.terminalEntry = chosen.terminal === undefined ? 'none in the folder' : text(chosen.terminal.name);
    });
    if (chosen === undefined) {
      return;
    }

    // S4 (part 2): creds_create, when the folder has no terminal entry.
    if (chosen.terminal === undefined && chosen.folderFound) {
      await step('S4-create', async (fact) => {
        const call = await mcp.call('creds_create', { name: 'coai-spike', kind: 'terminal', folder: config.folder, fields: { command: COMMANDS.terminalEntry } }, { consent: true });
        Object.assign(fact, record(call, { dialog: await dialogAsk('creds_create', call), command: COMMANDS.terminalEntry }));
        if (call.outcome.kind === 'ok') {
          const again = await mcp.call('creds_list', {});
          const list = again.outcome.kind === 'ok' ? again.outcome.body : [];
          chosen.terminal = entriesOf(list).find((one) => isObject(one) && one.name === 'coai-spike');
          fact.found = chosen.terminal === undefined ? 'created, but not listed to agents' : 'listed';
        }
      });
    }

    // S2: three close events through creds_open_terminal; plus the naming of a creds_run terminal.
    await step('S2', async (fact) => {
      if (chosen.terminal === undefined) {
        fact.status = 'not run';
        fact.reason = 'no terminal entry in the folder, and creds_create made none (see S4-create)';

        return;
      }
      fact.cases = [];
      for (const one of CASES) {
        fact.cases.push(await closeCase(ctx, mcp, chosen.terminal.id, 'creds_open_terminal', one, dialogAsk, record));
      }
      const named = await closeCase(ctx, mcp, chosen.terminal.id, 'creds_run', { id: 'run-naming', title: 'Extra case: creds_run', how: 'Look at the new terminal (if any), then close it with the trash icon. Say nothing else.' }, dialogAsk, record);
      fact.credsRun = named;
    });

    // S3: the PNG round trip through creds_exec on the host entry.
    await step('S3', async (fact) => {
      const target = chosen.host ?? chosen.dialogHost;
      if (target === undefined) {
        fact.status = 'not run';
        fact.reason = `no host entry named ${config.host} or ${config.dialogHost} was listed to agents`;

        return;
      }
      fact.entry = text(target.name);
      fact.files = [];
      for (const size of config.pngSizes) {
        fact.files.push(await sendPng(mcp, target.id, size, dialogAsk, record));
      }
    });

    // S4 (part 3): a second call while the first waits for the person.
    await step('S4-wait', async (fact) => {
      const target = chosen.dialogHost ?? chosen.host;
      if (target === undefined) {
        fact.status = 'not run';
        fact.reason = 'no host entry to ask a dialog on';

        return;
      }
      await waitProbe(ctx, mcp, target.id, fact, dialogAsk);
    });
  } finally {
    stopAll();
    results.finishedAt = new Date().toISOString();
    await save();
  }
}

/** One close case: make the call, find the terminal that opened, tell the person what to do, record the close event. */
async function closeCase(ctx, mcp, id, tool, one, dialogAsk, record) {
  const { vscode, ui, config } = ctx;
  const opened = [];
  const closed = new Map();
  const openSub = vscode.window.onDidOpenTerminal((terminal) => { opened.push(terminal); });
  const closeSub = vscode.window.onDidCloseTerminal((terminal) => { closed.set(terminal, { code: terminal.exitStatus?.code, reason: terminal.exitStatus?.reason, at: Date.now() }); });
  try {
    const call = await mcp.call(tool, { entry: id }, { consent: true });
    const result = { case: one.id, tool, call: record(call, { dialog: await dialogAsk(tool, call) }) };
    if (call.outcome.kind !== 'ok') {
      return { ...result, terminal: 'none: the call did not succeed' };
    }
    const known = () => opened.at(-1);
    const until = Date.now() + config.openWaitMs;
    while (known() === undefined && Date.now() < until) { await sleep(100); }
    const terminal = known();
    result.opened = terminal === undefined ? 'no terminal opened in this window' : 'yes';
    if (terminal === undefined) {
      return result;
    }
    result.terminalName = terminal.name;
    ui.tell(`${one.title}\n${one.how}`);
    const told = Date.now();
    const deadline = told + config.closeWaitMs;
    while (!closed.has(terminal) && Date.now() < deadline) { await sleep(100); }
    const event = closed.get(terminal);
    if (event === undefined) {
      return { ...result, closeEvent: 'none within the wait', afterMs: Date.now() - told };
    }
    // In the real editor the exit status is final when the event fires; the terminal object is read again after a short pause as a check.
    await sleep(50);

    return { ...result, closeEvent: { code: event.code ?? 'undefined', reason: reasonName(event.reason), exitStatusPresent: terminal.exitStatus !== undefined }, afterMs: event.at - told, how: one.id === 'ssh-cut' ? await ui.choose('How did you cut the connection?', ['~. in the terminal', 'ended ssh in Task Manager', 'network off', 'other']) : undefined };
  } finally {
    openSub.dispose();
    closeSub.dispose();
  }
}

/** One PNG of about `size` bytes: the command is the fixed line with the base64 filled in; the answer is searched for a sha256 value. */
async function sendPng(mcp, id, size, dialogAsk, record) {
  const png = makePng(size);
  const local = sha256(png);
  const file = `/tmp/coai-spike-${local.slice(0, 8)}.png`;
  const command = COMMANDS.pngWrite.replaceAll('%B64%', png.toString('base64')).replaceAll('%FILE%', file);
  const call = await mcp.call('creds_exec', { entry: id, command }, { consent: true });
  const found = call.outcome.kind === 'ok' ? /\b[0-9a-f]{64}\b/u.exec(JSON.stringify(call.outcome.body)) : null;
  const remote = found === null ? undefined : found[0];

  return {
    road: 'creds_exec with the fixed line COMMANDS.pngWrite', bytes: png.length, base64Chars: Math.ceil(png.length / 3) * 4, localSha256: local, remoteSha256: remote ?? 'none',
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

const record1 = (call) => ({ outcome: call.outcome.kind, ms: call.ms, ...(call.outcome.kind === 'refused' ? { error: call.outcome.error, hint: call.outcome.hint } : {}), ...(call.outcome.kind === 'failed' ? { sentence: call.outcome.sentence } : {}) });

