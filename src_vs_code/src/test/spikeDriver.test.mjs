import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { execFile } from 'node:child_process';
import { chmodSync, copyFileSync, existsSync, mkdirSync, readFileSync, readdirSync, unlinkSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { join } from 'node:path';
import { test } from 'node:test';
import { setTimeout as sleep } from 'node:timers/promises';
import { owned } from '../../scripts/owned.mjs';
import { AUTO_LINES, AUTO_NOTE, CASES, COMMANDS, CREDS_EXTENSION_FOLDER, findRoads, hashAtStart, isAbsolutePath, isCredsTerminal, limit, makePng, pick, runSpike, sha256, tilde } from '../../scripts/spike-sessions/driver.mjs';
import { ENV_NAMES, LINE_MAX, McpStdio, ODD_ERROR, TEXT_MAX, groupExists, outcomeOf, versionOf } from '../../scripts/spike-sessions/mcpStdio.mjs';
import { autoRunAllowed, cell, render, signals } from '../../scripts/spike-sessions/results.mjs';
import { LABEL, configFor, editorCommand, parseArgs } from '../../scripts/spike-sessions/start.mjs';

/**
 * The spike driver of epoch 4 E2 story s1 (task t1), run against the FAKE creds MCP (`fakeCredsMcp.mjs`): a real child over real pipes, a fake
 * editor and a fake person. Nothing here starts the real creds MCP, opens a window, or reads a real home or data folder.
 */

const FAKE = join(process.cwd(), 'src', 'test', 'fakeCredsMcp.mjs');
const b64 = (value) => Buffer.from(JSON.stringify(value), 'utf8').toString('base64');
const SIX = ['creds_list', 'creds_folders', 'creds_create', 'creds_run', 'creds_open_terminal', 'creds_exec'];
const SLEEP = (ms) => new Promise((resolve) => { setTimeout(resolve, ms); });

const FOLDERS = [{ id: 'f1', name: 'coai sessions' }];
const HOSTS = [
  { id: 'h1', name: 'ai1-dev2', kind: 'ssh', folder: 'f0' },
  { id: 'h2', name: 'ai2-dev2', kind: 'ssh', folder: 'f0' },
];
const TERMINAL = { id: 't1', name: 'coai-spike', kind: 'terminal', folder: 'f1', command: COMMANDS.terminalEntry, dependsOn: ['ai1-dev2'] };

/** A fake editor: terminals open and close when the fake person (the test) says so; shell integration and shell execution events come when the test says so. */
function fakeVscode() {
  const sets = { open: new Set(), close: new Set(), integration: new Set(), start: new Set(), end: new Set() };
  const subscribe = (set) => (handler) => { set.add(handler); return { dispose: () => set.delete(handler) }; };
  const editor = {
    version: '1.99.0-fake',
    env: { remoteName: undefined, uiKind: 1, appHost: 'desktop' },
    window: {
      terminals: [], onDidOpenTerminal: subscribe(sets.open), onDidCloseTerminal: subscribe(sets.close),
      onDidChangeTerminalShellIntegration: subscribe(sets.integration), onDidStartTerminalShellExecution: subscribe(sets.start), onDidEndTerminalShellExecution: subscribe(sets.end),
    },
    onSent: undefined,
    open: (name) => {
      const terminal = { name, exitStatus: undefined, shellIntegration: undefined, sent: [], disposed: 0 };
      terminal.sendText = (text, newline) => { terminal.sent.push({ text, newline }); editor.onSent?.(terminal, text); };
      terminal.dispose = () => { terminal.disposed += 1; editor.close(terminal, { code: undefined, reason: 4 }); };
      for (const handler of sets.open) { handler(terminal); }
      return terminal;
    },
    close: (terminal, exitStatus) => { terminal.exitStatus = exitStatus; for (const handler of sets.close) { handler(terminal); } },
    integrate: (terminal) => { terminal.shellIntegration = {}; for (const handler of sets.integration) { handler({ terminal, shellIntegration: terminal.shellIntegration }); } },
    shellStart: (terminal, line, read) => { for (const handler of sets.start) { handler({ terminal, execution: { commandLine: { value: line }, ...(read === undefined ? {} : { read }) } }); } },
    shellEnd: (terminal, line, exitCode) => { for (const handler of sets.end) { handler({ terminal, execution: { commandLine: { value: line } }, exitCode }); } },
  };

  return editor;
}

/** The command line that creds types into its terminal: it holds the path of a key file, so it must never reach the draft. */
const SSH_LINE = 'ssh -i C:\\Users\\X\\SECRET-KEY-PATH\\id user@host';

/** The fake person: opens a terminal for each creds_open_terminal / creds_run call that the fake MCP recorded, and closes it as the case says; the shell events (S2b) come as `sshEnds` says. */
function person(t, vscode, recordFile, closing, { sshEnds, integrate }) {
  const seen = { creds_open_terminal: 0, creds_run: 0 };
  const open = [];
  const timer = setInterval(() => {
    if (!existsSync(recordFile)) { return; }
    const lines = readFileSync(recordFile, 'utf8').split('\n').filter((one) => one.includes('"tools/call"')).map((one) => JSON.parse(one));
    for (const tool of Object.keys(seen)) {
      const count = lines.filter((one) => one.tool === tool).length;
      while (seen[tool] < count) {
        seen[tool] += 1;
        const terminal = vscode.open('Creds: ai1-dev2 / coai-spike');
        open.push(terminal);
        if (integrate) { setTimeout(() => { vscode.integrate(terminal); }, 20); }
      }
    }
  }, 15);
  t.after(() => clearInterval(timer));

  return {
    open,
    tell: (text) => {
      const hit = CASES.findIndex((one) => text.startsWith(one.title));
      const last = open.at(-1);
      const exit = hit >= 0 ? closing[hit] : (text.startsWith('Extra case') ? { code: undefined, reason: 3 } : undefined);
      if (exit === undefined || last === undefined) { return; }
      const sshEnd = hit >= 0 ? sshEnds[hit] : null;
      if (sshEnd !== null && sshEnd !== undefined) {
        vscode.shellStart(last, SSH_LINE);
        vscode.shellEnd(last, SSH_LINE, sshEnd === 'none' ? undefined : sshEnd);
      }
      setTimeout(() => vscode.close(last, exit), 30);
    },
  };
}

function rig(t, fakeArgs, { closing = [{ code: 0, reason: 2 }, { code: 255, reason: 2 }, { code: undefined, reason: 3 }], sshEnds = [0, 255, null], integrate = true, choose, config = {} } = {}) {
  const dir = owned.ownedDir(t, 'spike');
  const record = join(dir, 'record.jsonl');
  const vscode = fakeVscode();
  const results = { label: 'test', startedAt: 'now', host: {}, facts: {} };
  const saved = [];
  const simulated = person(t, vscode, record, closing, { sshEnds, integrate });
  const told = [];
  const ui = {
    tell: (text) => { told.push(text); simulated.tell(text); config.onTell?.(text); },
    choose: async (question, options) => (choose?.(question, options)) ?? (question.startsWith('How did you cut') ? options[0] : (question.startsWith('Long test') ? 'Skip' : 'No dialog')),
  };
  const spawns = [];
  const spawn = (options) => { const mcp = new McpStdio({ ...options, target: process.execPath, args: [FAKE, `--record=${record}`, '--life=120000', ...fakeArgs] }); spawns.push(mcp); return mcp; };
  // Whatever a test leaves running ends with the test (security verify E2S-24 d); the fake has a life limit as well.
  t.after(() => Promise.all(spawns.map((one) => one.stop())));
  const full = { road: process.execPath, folder: 'coai sessions', host: 'ai1-dev2', dialogHost: 'ai2-dev2', workParent: join(dir, 'work'), openWaitMs: 3_000, closeWaitMs: 3_000, waitTest: false, waitTestMs: 400, pngSizes: [2_000, 48_000], probeAfterMs: 150, probeDeadlineMs: 300, ...config };

  return { dir, record, vscode, results, saved, ui, told, spawn, config: full, spawns, run: () => runSpike({ vscode, ui, config: full, results, save: async () => { saved.push(JSON.stringify(results)); }, spawn }) };
}

const lists = (entries) => [`--list=${b64(entries)}`, `--folders=${b64(FOLDERS)}`, '--exec-sha'];

test('the whole run against the fake: S1 tools, the three close events, the PNG hash pair and the dialogs are recorded', async (t) => {
  const r = rig(t, lists([...HOSTS, TERMINAL]));
  await r.run();
  const facts = r.results.facts;
  assert.equal(facts.S1.status, 'done');
  assert.deepEqual(facts.S1.tools, ['creds_list', 'creds_folders', 'creds_create', 'creds_run', 'creds_open_terminal', 'creds_exec']);
  assert.match(facts.S1.initialize, /^ok in/u);
  assert.equal(facts['S4-plain'].terminalEntry, 'coai-spike');
  assert.equal(facts['S4-plain'].creds_list.dialog, 'no');
  assert.equal(facts['S4-create'], undefined, 'a terminal entry exists in the folder, so nothing is created');
  const cases = facts.S2.cases;
  assert.deepEqual(cases.map((one) => one.case), ['tmux-ended', 'ssh-cut', 'person-closes']);
  assert.deepEqual(cases.map((one) => one.closeEvent.code), [0, 255, 'undefined']);
  assert.deepEqual(cases.map((one) => one.closeEvent.reason), ['Process (2)', 'Process (2)', 'User (3)']);
  assert.equal(cases[1].terminalName, 'Creds: ai1-dev2 / coai-spike');
  assert.equal(cases[1].how, 'kill -9 $PPID on the server');
  assert.equal(facts.S2.credsRun.opened, 'yes');
  assert.equal(facts.S3.files.length, 2);
  for (const file of facts.S3.files) {
    assert.ok(file.bytes < 100 * 1024);
    assert.equal(file.equal, true);
    assert.equal(file.localSha256, file.remoteSha256);
  }
  assert.ok(r.saved.length >= 6, 'the draft is saved after every step');
  assert.ok(r.results.finishedAt);
  const s = signals(facts);
  assert.match(s.dropped, /code 255/u);
  assert.equal(s.droppedDiffers, true);
  const draft = render(r.results);
  assert.match(draft, /## The product may rely on/u);
  assert.match(draft, /Rule R1 \(no automatic reconnect\): does not apply/u);
  assert.match(draft, /Rule R2 \(no PNG road\): does not apply/u);
});

test('a cut that closes with code 0 or no code is "no signal": rule R1 applies in the draft', async (t) => {
  const r = rig(t, lists([...HOSTS, TERMINAL]), { closing: [{ code: 0, reason: 2 }, { code: undefined, reason: 2 }, { code: undefined, reason: 3 }], sshEnds: [0, 0, null] });
  await r.run();
  assert.match(signals(r.results.facts).dropped, /^none/u);
  assert.match(render(r.results), /Rule R1 \(no automatic reconnect\): APPLIES/u);
});

test('the child gets only the allowed names of the environment and its tree ends when the run ends', async (t) => {
  process.env.COAI_SPIKE_SECRET_PROBE = 'must-not-reach-the-child';
  t.after(() => { delete process.env.COAI_SPIKE_SECRET_PROBE; });
  const r = rig(t, lists([...HOSTS, TERMINAL]), { config: { pngSizes: [] } });
  await r.run();
  const lines = readFileSync(r.record, 'utf8').split('\n').filter((one) => one !== '').map((one) => JSON.parse(one));
  const start = lines.find((one) => one.method === 'start');
  assert.ok(start.env.every((name) => ENV_NAMES.includes(name)), `a name outside the list: ${start.env.filter((name) => !ENV_NAMES.includes(name))}`);
  assert.ok(!start.env.includes('COAI_SPIKE_SECRET_PROBE'));
  assert.notEqual(start.cwd, process.cwd(), 'the child works in its own private folder');
  let gone = false;
  for (let waited = 0; waited < 4_000 && !gone; waited += 100) {
    try { process.kill(start.pid, 0); await SLEEP(100); } catch { gone = true; }
  }
  assert.ok(gone, 'the creds MCP child ended with the run');
  assert.ok(!existsSync(start.cwd), 'its private working folder is removed');
  assert.ok(start.cwd.startsWith(join(r.dir, 'work')), 'the working folder is inside the run folder, not in the system temp folder');
  const calls = lines.filter((one) => one.method === 'tools/call');
  for (const line of calls) {
    assert.ok(Array.isArray(line.argumentNames));
  }
  // creds-mcp 0.11.1: exec {entry, command}, terminal {entry}, run {entry}. The id of an entry goes as `entry`; the fake fails a call that sends `id`.
  const byEntry = calls.filter((one) => ['creds_exec', 'creds_open_terminal', 'creds_run'].includes(one.tool));
  assert.ok(byEntry.length >= 3, 'the run called the three tools');
  assert.ok(byEntry.every((one) => one.argumentNames.includes('entry') && !one.argumentNames.includes('id')), 'the entry id is sent as `entry`');
});

test('a refusal of creds is recorded with its error and hint as creds wrote them, and the step is "not run" with the reason', async (t) => {
  const r = rig(t, [...lists([...HOSTS]), '--refuse=creds_create']);
  await r.run();
  const create = r.results.facts['S4-create'];
  assert.equal(create.outcome, 'refused');
  assert.equal(create.error, 'No CredsForDevs window answered.');
  assert.equal(create.hint, 'Open the folder in VS Code with the CredsForDevs extension installed and unlock the vault.');
  // Run 3: the close cases use the SSH host entry, so a refused create does not stop S2; only the creds_run probe has no terminal entry to use.
  assert.equal(r.results.facts.S2.status, 'done');
  assert.equal(r.results.facts.S2.cases.length, 3);
  assert.match(r.results.facts.S2.credsRun.terminal, /no terminal entry/u);
  assert.match(render(r.results), /No CredsForDevs window answered\. \/ Open the folder/u);
});

test('no creds MCP binary: S1 is "not run" and the run ends without a throw', async (t) => {
  const r = rig(t, lists([]), { config: { road: undefined } });
  const saved = process.env.APPDATA;
  const home = process.env.HOME;
  process.env.APPDATA = owned.ownedDir(t, 'emptyappdata');
  process.env.HOME = owned.ownedDir(t, 'emptyhome');
  t.after(() => { if (saved === undefined) { delete process.env.APPDATA; } else { process.env.APPDATA = saved; } process.env.HOME = home; });
  await r.run();
  assert.equal(r.results.facts.S1.status, 'not run');
  assert.match(r.results.facts.S1.reason, /--creds-mcp/u);
  assert.equal(r.results.facts.S2, undefined);
});

test('the dialog test: a second call answered while the first waits is recorded as yes; a serialising creds as no', async (t) => {
  for (const [serialize, expected] of [[false, 'yes'], [true, /^no/u]]) {
    const hold = join(owned.ownedDir(t, 'hold'), 'answer');
    const r = rig(t, [...lists([...HOSTS, TERMINAL]), `--hold=${hold}`, '--hold-command=coai-spike-dialog', ...(serialize ? ['--serialize'] : [])], {
      config: { pngSizes: [], onTell: (text) => { if (text.startsWith('Now answer')) { writeFileSync(hold, 'x'); } } },
    });
    await r.run();
    const wait = r.results.facts['S4-wait'];
    assert.equal(wait.status, 'done');
    if (expected instanceof RegExp) { assert.match(wait.answersSecondCall, expected); } else { assert.equal(wait.answersSecondCall, expected); }
    assert.equal(wait.first.outcome, 'ok', 'the first call ends when the person answers');
    assert.equal(wait.credsGivesUpAfter, 'not measured (skipped)');
  }
});

test('the long test: a dialog nobody answers ends at the driver deadline and says so', async (t) => {
  const hold = join(owned.ownedDir(t, 'hold'), 'answer');
  const r = rig(t, [...lists([...HOSTS, TERMINAL]), `--hold=${hold}`, '--hold-command=coai-spike-dialog'], {
    choose: (question) => (question.startsWith('Long test') ? 'Run the long test' : undefined),
    config: { pngSizes: [], waitTest: true, onTell: (text) => { if (text.startsWith('Now answer')) { writeFileSync(hold, 'x'); } if (text.startsWith('A dialog will appear. Do NOT click it. Do something')) { unlinkSync(hold); } } },
  });
  await r.run();
  assert.match(r.results.facts['S4-wait'].credsGivesUpAfter, /still waiting after \d+ ms/u);
});

test('no dialog (creds answers from its policy): the second-call question is "not measurable" with the cure', async (t) => {
  const r = rig(t, lists([...HOSTS, TERMINAL]), { config: { pngSizes: [] } });
  await r.run();
  assert.match(r.results.facts['S4-wait'].firstCallEndedBeforeProbe, /could not be measured/u);
});

test('the PNG is under 100 KiB, valid, and deterministic; the hash is sha256 of its bytes', () => {
  const png = makePng(48_000);
  assert.ok(png.length < 100 * 1024 && png.length > 40_000);
  assert.deepEqual([...png.subarray(0, 8)], [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]);
  assert.equal(sha256(png), sha256(makePng(48_000)));
  assert.ok(makePng(2_000).length < 3_000);
});

test('pick: finds the host entries by name and the terminal entry of the sessions folder only', () => {
  const picked = pick([...HOSTS, TERMINAL, { id: 'x', name: 'other', kind: 'terminal', folder: 'f9' }], FOLDERS, { folder: 'coai sessions', host: 'ai1-dev2', dialogHost: 'ai2-dev2' });
  assert.equal(picked.host.id, 'h1');
  assert.equal(picked.dialogHost.id, 'h2');
  assert.equal(picked.terminal.id, 't1');
  assert.equal(pick({ entries: [TERMINAL] }, { folders: [] }, { folder: 'coai sessions', host: 'a', dialogHost: 'b' }).terminal, undefined);
});

test('start.mjs: arguments, config, and the editor command are plain data; a typo is refused', () => {
  assert.deepEqual(parseArgs(['--host', 'h', '--no-wait-test']), { host: 'h', noWaitTest: true });
  assert.throws(() => parseArgs(['--hots', 'x']), /Unknown or incomplete/u);
  assert.throws(() => parseArgs(['--host']), /Unknown or incomplete/u);
  const config = configFor({ label: 'wsl' }, '/run', 's');
  assert.equal(config.folder, 'coai sessions');
  assert.equal(config.host, 'ai1-dev2');
  assert.equal(config.dialogHost, 'ai2-dev2');
  assert.equal(config.outBase, join('/run', 'results-wsl'));
  assert.deepEqual(editorCommand({}, ['a'], {}, () => false, 'linux'), { target: 'code', args: ['a'] });
  assert.equal(editorCommand({ code: '/opt/code' }, ['a']).target, '/opt/code');
});

test('the driver is outside the product: no bundle reads it and the VSIX excludes scripts/**', () => {
  const entries = readFileSync(join(process.cwd(), 'scripts', 'bundle-entries.json'), 'utf8');
  assert.ok(!entries.includes('spike-sessions'));
  const ignore = readFileSync(join(process.cwd(), '.vscodeignore'), 'utf8').split(/\r?\n/u);
  assert.ok(ignore.includes('scripts/**'));
  const driver = readFileSync(join(process.cwd(), 'scripts', 'spike-sessions', 'driver.mjs'), 'utf8');
  const tokens = new Set(driver.match(/creds_[a-z_]+/gu));
  assert.deepEqual([...tokens].filter((name) => !SIX.includes(name)), [], 'every tool name in the driver is one of the six (no folder tool, no secret tool)');
});

test('a call that sends `id` instead of `entry` fails at once, as creds-mcp 0.11.1 did on Windows (the fake refuses it)', async (t) => {
  const dir = owned.ownedDir(t, 'wrongarg');
  const mcp = new McpStdio({ target: process.execPath, args: [FAKE, `--record=${join(dir, 'r.jsonl')}`, '--exec-sha'], workParent: join(dir, 'work') });
  t.after(() => mcp.stop());
  await mcp.initialize();
  const wrong = await mcp.call('creds_exec', { id: 'h1', command: 'echo x' }, { consent: true });
  assert.equal(wrong.outcome.kind, 'refused');
  assert.match(wrong.outcome.error, /An error occurred invoking 'creds_exec'/u);
  const right = await mcp.call('creds_exec', { entry: 'h1', command: 'echo x' }, { consent: true });
  assert.equal(right.outcome.kind, 'ok');
});

// ---- Security verify of s1 t1 and s3 t1 (E2S-16 to E2S-25, N-7, N-9) ----

const SPIKE = join(process.cwd(), 'scripts', 'spike-sessions');
const HOSTILE = "x'; id #";
const aliveNow = (pid) => { try { process.kill(pid, 0); return true; } catch { return false; } };
async function goneWithin(pid, ms = 4_000) {
  for (let waited = 0; waited < ms; waited += 100) {
    if (!aliveNow(pid)) { return true; }
    await SLEEP(100);
  }

  return !aliveNow(pid);
}
const recordLines = (file) => readFileSync(file, 'utf8').split('\n').filter((one) => one !== '').map((one) => JSON.parse(one));
async function waitForLine(file, method, ms = 6_000) {
  for (let waited = 0; waited < ms; waited += 50) {
    if (existsSync(file) && recordLines(file).some((one) => one.method === method)) { return true; }
    await SLEEP(50);
  }

  return false;
}

test('E2S-16: the editor is never started through cmd.exe; a hostile run folder stays one argument; a relative --code is refused', () => {
  const exists = (known) => (path) => known.includes(path);
  const hostile = 'C:\\Temp\\a&calc %USERNAME%\\run';
  const usual = 'C:\\L\\Programs\\Microsoft VS Code\\Code.exe';
  assert.deepEqual(editorCommand({}, [hostile], { LOCALAPPDATA: 'C:\\L' }, exists([usual]), 'win32'), { target: usual, args: [hostile] });
  const shim = 'D:\\Tools\\VSC\\bin\\code.cmd';
  const fromPath = editorCommand({}, ['a'], { PATH: 'C:\\x;D:\\Tools\\VSC\\bin' }, exists([shim, 'D:\\Tools\\VSC\\Code.exe']), 'win32');
  assert.equal(fromPath.target, 'D:\\Tools\\VSC\\Code.exe');
  assert.doesNotMatch(`${usual} ${fromPath.target}`, /cmd/iu);
  assert.throws(() => editorCommand({}, ['a'], { PATH: 'D:\\Tools\\VSC\\bin' }, exists([shim]), 'win32'), /--code/u, 'a code.cmd without a Code.exe next to it is not started');
  assert.throws(() => editorCommand({}, ['a'], { ComSpec: 'C:\\W\\cmd.exe' }, () => false, 'win32'), /--code/u, 'nothing found: stop and ask for --code, never cmd.exe');
  assert.throws(() => editorCommand({ code: 'code' }, ['a']), /absolute/u);
  assert.throws(() => parseArgs(['--code', 'code.cmd']), /absolute/u);
});

test('E2S-18: the PNG line uses mktemp and removes its file whatever happens; the hash is read at the start of stdout', async (t) => {
  assert.equal(COMMANDS.pngWrite, "umask 077; f=$(mktemp) && printf %s '%B64%' | base64 -d > \"$f\" && sha256sum \"$f\"; rm -f \"$f\"");
  assert.ok(!COMMANDS.pngWrite.includes('/tmp/'), 'no fixed host file name');
  const hash = 'a'.repeat(64);
  assert.equal(hashAtStart({ stdout: `${hash}  /tmp/tmp.X\n` }), hash);
  assert.equal(hashAtStart({ stdout: `note ${hash}\n` }), undefined, 'a 64-hex text that is not at the start is not the hash');
  assert.equal(hashAtStart({ stdout: `${hash}x` }), undefined);
  assert.equal(hashAtStart({ other: hash }), undefined, 'a hash in another member is not read');
  assert.equal(hashAtStart({ stdout: 'x', stderr: hash }), undefined);
  if (process.platform === 'win32') { return; }
  const png = makePng(2_000);
  const dir = owned.ownedDir(t, 'mktemp');
  const env = { PATH: process.env.PATH, TMPDIR: dir };
  const good = await runShell(COMMANDS.pngWrite.replaceAll('%B64%', png.toString('base64')), env);
  assert.equal(hashAtStart({ stdout: good }), sha256(png), 'the host hash equals the local one');
  assert.deepEqual(readdirSync(dir), [], 'the file is removed after a good run');
  await runShell(COMMANDS.pngWrite.replaceAll('%B64%', '!!!not base64!!!'), env);
  assert.deepEqual(readdirSync(dir), [], 'the file is removed although a step of the && chain failed');
});

function runShell(command, env) {
  return new Promise((resolve) => {
    execFile('/bin/sh', ['-c', command], { env, timeout: 10_000 }, (_error, stdout) => { resolve(String(stdout)); });
  });
}

test('E2S-24 b and c: hostile entry and folder names never reach a command line; only the three fixed lines are sent, and only the six tools', async (t) => {
  const line = (text) => sha256(Buffer.from(text, 'utf8'));
  const fixed = new Set([line(COMMANDS.terminalEntry), line(COMMANDS.dialogProbe), ...[2_000, 48_000].map((size) => line(COMMANDS.pngWrite.replaceAll('%B64%', makePng(size).toString('base64'))))]);
  const folders = [{ id: HOSTILE, name: HOSTILE }];
  const hosts = [{ id: HOSTILE, name: 'ai1-dev2', kind: 'ssh', folder: 'f0' }, { id: `${HOSTILE}2`, name: 'ai2-dev2', kind: 'ssh', folder: 'f0' }];
  const withTerminal = rig(t, [`--list=${b64([...hosts, { id: `${HOSTILE}3`, name: 'coai-spike', kind: 'terminal', folder: HOSTILE }])}`, `--folders=${b64(folders)}`, '--exec-sha'], { config: { folder: HOSTILE } });
  await withTerminal.run();
  const creating = rig(t, [`--list=${b64(hosts)}`, `--folders=${b64(folders)}`, '--exec-sha'], { config: { folder: HOSTILE, pngSizes: [] } });
  await creating.run();
  const seen = [];
  for (const one of [withTerminal, creating]) {
    const calls = recordLines(one.record).filter((entry) => entry.method === 'tools/call');
    assert.ok(calls.every((entry) => SIX.includes(entry.tool)), 'only the six tools');
    seen.push(...calls);
  }
  const commands = seen.filter((entry) => entry.commandSha256 !== undefined);
  assert.ok(commands.length >= 5, 'the runs sent commands: exec x3, create, ...');
  assert.deepEqual(commands.filter((entry) => !fixed.has(entry.commandSha256)), [], 'every command is one of the fixed lines');
  assert.ok(commands.some((entry) => entry.tool === 'creds_create'), 'the create call carried the fixed terminal line');
  assert.ok(seen.some((entry) => entry.tool === 'creds_open_terminal'), 'the hostile entry id went to a call as an argument');
  assert.deepEqual([...new Set(seen.map((entry) => entry.tool))].filter((name) => !SIX.includes(name)), []);
});

test('E2S-19: closing the window (deactivate) ends the creds MCP child; a results file stops the automatic run', async (t) => {
  assert.equal(autoRunAllowed('/x/results-a', () => false), true);
  assert.equal(autoRunAllowed('/x/results-a', (path) => path === '/x/results-a.json'), false);
  if (process.platform === 'win32') { t.skip('the program of the run is a shell script'); return; }
  const dir = owned.ownedDir(t, 'ext');
  const ext = join(dir, 'run', 'ext');
  mkdirSync(ext, { recursive: true });
  for (const name of ['driver.mjs', 'mcpStdio.mjs', 'results.mjs']) { copyFileSync(join(SPIKE, name), join(ext, name)); }
  copyFileSync(join(SPIKE, 'ext', 'extension.cjs'), join(ext, 'extension.cjs'));
  const record = join(dir, 'record.jsonl');
  const program = join(dir, 'creds-mcp');
  writeFileSync(program, `#!/bin/sh\nexec "${process.execPath}" "${FAKE}" --record="${record}" --life=120000 --list=${b64([...HOSTS, TERMINAL])} --folders=${b64(FOLDERS)} --exec-sha\n`);
  chmodSync(program, 0o755);
  const config = { label: 'test', road: program, folder: 'coai sessions', host: 'ai1-dev2', dialogHost: 'ai2-dev2', outBase: join(dir, 'run', 'results-test'), workParent: join(dir, 'work'), openWaitMs: 100, closeWaitMs: 100, waitTest: false, waitTestMs: 100, pngSizes: [] };
  writeFileSync(join(ext, 'config.json'), JSON.stringify(config));
  const handlers = new Map();
  const never = () => new Promise(() => undefined);
  const fakeEditor = {
    version: 'fake', env: { remoteName: undefined, uiKind: 1, appHost: 'desktop' },
    commands: { registerCommand: (id, handler) => { handlers.set(id, handler); return { dispose: () => undefined }; } },
    window: {
      terminals: [], onDidOpenTerminal: () => ({ dispose: () => undefined }), onDidCloseTerminal: () => ({ dispose: () => undefined }),
      createOutputChannel: () => ({ appendLine: () => undefined, show: () => undefined }),
      showInformationMessage: never, showWarningMessage: never, showErrorMessage: never, showQuickPick: never,
    },
  };
  const loader = createRequire(import.meta.url);
  const Module = loader('node:module');
  const realLoad = Module._load;
  Module._load = function load(request, ...rest) { return request === 'vscode' ? fakeEditor : realLoad.call(this, request, ...rest); };
  t.after(() => { Module._load = realLoad; });
  const extension = loader(join(ext, 'extension.cjs'));
  extension.activate({ subscriptions: [] });
  void handlers.get('coaiSpike.run')();
  assert.ok(await waitForLine(record, 'tools/list'), 'the run started the creds MCP');
  const start = recordLines(record).filter((one) => one.method === 'start').at(-1);
  assert.ok(aliveNow(start.pid), 'the child of the run (not the short --version one) is alive');
  await extension.deactivate();
  assert.ok(await goneWithin(start.pid), 'deactivate ended the creds MCP child');
});

test('E2S-20: only the folder of the creds extension is searched for the binary; others are named, never started; a relative base or path is refused', (t) => {
  const home = owned.ownedDir(t, 'home');
  const make = (base, owner, name) => { const dir = join(home, ...base, 'globalStorage', owner, 'bin'); mkdirSync(dir, { recursive: true }); writeFileSync(join(dir, name), 'x'); return join(dir, name); };
  const base = ['.config', 'Code', 'User'];
  make(base, 'someone.else', 'creds-mcp');
  assert.deepEqual(findRoads({}, home, 'linux').roads, [], 'a binary of another extension is not a road');
  assert.equal(findRoads({}, home, 'linux').others.length, 1);
  const own = make(base, CREDS_EXTENSION_FOLDER, 'creds-mcp');
  const found = findRoads({}, home, 'linux');
  assert.deepEqual(found.roads, [own]);
  assert.equal(found.others.length, 1);
  const windows = make(['AppData', 'Roaming', 'Code', 'User'], CREDS_EXTENSION_FOLDER, 'creds-mcp.exe');
  assert.deepEqual(findRoads({ APPDATA: 'relative\\base' }, home, 'win32').roads, [windows], 'a relative APPDATA is not a base');
  assert.equal(isAbsolutePath('relative/x', 'linux'), false);
  assert.equal(isAbsolutePath('C:\\x', 'win32'), true);
  assert.equal(isAbsolutePath('/x', 'linux'), true);
  assert.equal(isAbsolutePath('', 'linux'), false);
  assert.throws(() => parseArgs(['--creds-mcp', 'creds-mcp']), /absolute/u);
});

test('E2S-20: a --creds-mcp that is not an absolute path is "not run" and nothing is started', async (t) => {
  const r = rig(t, lists([...HOSTS, TERMINAL]), { config: { road: 'creds-mcp' } });
  await r.run();
  assert.equal(r.results.facts.S1.status, 'not run');
  assert.match(r.results.facts.S1.reason, /absolute/u);
  assert.equal(r.spawns.length, 0);
});

test('E2S-21 and E2S-24 a: the whole tree ends on stop, also a grandchild and a child that ignores SIGTERM; nothing is left behind', async (t) => {
  const dir = owned.ownedDir(t, 'tree');
  const record = join(dir, 'record.jsonl');
  const mcp = new McpStdio({ target: process.execPath, args: [FAKE, `--record=${record}`, '--life=60000', '--grandchild', '--ignore-term'], killGraceMs: 300, workParent: join(dir, 'work') });
  t.after(() => mcp.stop());
  assert.ok(await waitForLine(record, 'grandchild-ready'), 'the grandchild has its SIGTERM handler in place');
  const lines = recordLines(record);
  const child = lines.find((one) => one.method === 'start').pid;
  const grandchild = lines.find((one) => one.method === 'grandchild').pid;
  assert.ok(aliveNow(child) && aliveNow(grandchild));
  await mcp.stop();
  assert.ok(await goneWithin(child), 'the child that ignores SIGTERM ended by the late SIGKILL');
  assert.ok(await goneWithin(grandchild), 'the grandchild ended with the group');
  assert.equal(groupExists(child), false);
});

test('E2S-21: the pid guard of the late SIGKILL: a group id of 1 or less, or none at all, is never a group of ours', () => {
  for (const pid of [1, 0, -1, -7, Number.NaN, undefined, 1.5]) {
    assert.equal(groupExists(pid), false, `pid ${pid}`);
  }
  assert.equal(groupExists(2 ** 22 + 12_345), false, 'a group that does not exist');
});

test('E2S-21: an answer line past 1 MiB ends the child and the call ends as closed', async (t) => {
  assert.equal(LINE_MAX, 1024 * 1024);
  const dir = owned.ownedDir(t, 'overflow');
  const record = join(dir, 'record.jsonl');
  const mcp = new McpStdio({ target: process.execPath, args: [FAKE, `--record=${record}`, '--life=60000', '--overflow=creds_list'], killGraceMs: 300, workParent: join(dir, 'work') });
  t.after(() => mcp.stop());
  await mcp.initialize();
  const call = await mcp.call('creds_list', {});
  assert.equal(call.outcome.kind, 'failed');
  assert.equal(call.outcome.why, 'closed');
  const pid = recordLines(record).find((one) => one.method === 'start').pid;
  assert.ok(await goneWithin(pid), 'the child ended');
});

test('E2S-21 and N-9: --version has a private folder, the allow-listed environment, a real exit code, and its tree ends on a timeout', async (t) => {
  if (process.platform === 'win32') { t.skip('shell scripts'); return; }
  const dir = owned.ownedDir(t, 'version');
  const script = (name, body) => { const path = join(dir, name); writeFileSync(path, `#!/bin/sh\n${body}\n`); chmodSync(path, 0o755); return path; };
  const work = join(dir, 'work');
  const env = { PATH: process.env.PATH, SystemRoot: 'C:\\Win', SECRET_X: 'must-not-pass' };
  const seen = await versionOf(script('env.sh', 'echo "v1 [${SystemRoot}] [${SECRET_X}] $(pwd)"'), { workParent: work, env });
  assert.match(seen, /\[C:\\Win\] \[\] /u, 'the allow-listed SystemRoot is kept (an empty environment can stop the binary on Windows); a name outside the list is not');
  assert.ok(seen.includes(work), 'it runs in a private folder under the given one');
  assert.equal(await versionOf(script('three.sh', 'echo oops; exit 3'), { workParent: work, env }), 'no answer (exit code 3)', 'a non-zero exit is not a "timeout"');
  const slow = script('slow.sh', 'sleep 30 &\necho $! > "$0.pid"\nwait');
  assert.equal(await versionOf(slow, { workParent: work, env, timeoutMs: 400 }), 'no answer (timeout)');
  const pid = Number(readFileSync(`${slow}.pid`, 'utf8'));
  assert.ok(await goneWithin(pid), 'the child of the program ended too, not only the program');
  assert.equal(await versionOf(join(dir, 'missing'), { workParent: work, env }), 'no answer (ENOENT)');
});

test('E2S-22: what another program wrote is cut, a non-text error is a fixed word, paths show ~, and the draft escapes markup', () => {
  const text = (body, isError = false) => ({ isError, content: [{ type: 'text', text: JSON.stringify(body) }] });
  const refused = outcomeOf(text({ error: 'e'.repeat(5_000), hint: 'h'.repeat(5_000) }));
  assert.ok(refused.error.length <= TEXT_MAX + 1 && refused.hint.length <= TEXT_MAX + 1);
  assert.equal(outcomeOf(text({ error: { secret: 'abc' } })).error, ODD_ERROR);
  assert.equal(outcomeOf(text({ not: 'an error' }, true)).error, ODD_ERROR, 'the body of an isError answer is not copied');
  assert.equal(outcomeOf({ isError: true, content: [{ type: 'text', text: 'x'.repeat(5_000) }] }).error.length, TEXT_MAX + 1);
  assert.equal(limit('y'.repeat(999)).length, TEXT_MAX + 1);
  assert.equal(tilde('/home/zed/x/y', '/home/zed'), '~/x/y');
  assert.equal(tilde('C:\\Users\\zed\\a', 'C:\\Users\\zed'), '~\\a');
  const named = process.env.USERNAME;
  process.env.USERNAME = 'zedname';
  try { assert.equal(tilde('/mnt/c/Users/zedname/x', '/home/other'), '/mnt/c/Users/<user>/x'); } finally { if (named === undefined) { delete process.env.USERNAME; } else { process.env.USERNAME = named; } }
  assert.equal(cell('a|b<c>[d]`e`\\f\r\ng'), 'a\\|b\\<c\\>\\[d\\]\\`e\\`\\\\f g');
  const facts = { S2: { cases: [{ case: 'tmux-ended', tool: 'creds_open_terminal', terminalName: '<img src=x onerror=1>[l](u)', closeEvent: { code: 0, reason: 'Process (2)' }, afterMs: 5 }] } };
  const draft = render({ label: 'x', startedAt: 'now', host: {}, facts });
  assert.ok(!/(?<!\\)</u.test(draft), 'no raw tag in the draft: every < has a backslash before it');
  assert.ok(!/(?<!\\)\[l/u.test(draft), 'no raw link in the draft');
});

test('E2S-22: a terminal that creds did not name ("Creds: ...") is not recorded', async (t) => {
  const r = rig(t, lists([...HOSTS, TERMINAL]));
  const real = r.vscode.open;
  r.vscode.open = (name) => { const terminal = real(name); real('A private terminal with a secret name'); return terminal; };
  await r.run();
  for (const one of r.results.facts.S2.cases) { assert.match(one.terminalName, /^Creds: /u); }
  assert.ok(!JSON.stringify(r.results).includes('private terminal'));
});

test('E2S-23: the label is a short safe word, the work folder is inside the run folder, and the entry coai-spike is named for deletion', (t) => {
  assert.throws(() => parseArgs(['--label', '../../x']), /--label/u);
  assert.throws(() => parseArgs(['--label', 'A']), /--label/u);
  assert.throws(() => parseArgs(['--label', 'a'.repeat(21)]), /--label/u);
  assert.deepEqual(parseArgs(['--label', 'wsl-2']), { label: 'wsl-2' });
  assert.ok(LABEL.test('windows'));
  assert.equal(configFor({}, '/run', 's').workParent, join('/run', 'work'));
  const runbook = readFileSync(join(SPIKE, 'RUNBOOK.md'), 'utf8');
  assert.match(runbook, /Delete the entry `coai-spike` after the run/u);
  assert.match(runbook, /`error` and `hint` text \(each cut at 300 characters\)/u, 'the RUNBOOK says what the draft really holds (E2S-22)');
  assert.ok(!/no secret and no answer body\./u.test(runbook), 'the old, wrong sentence is gone');
  const readme = readFileSync(join(SPIKE, 'README.md'), 'utf8');
  assert.match(readme, /Exception \(security verify N-7\)/u);
  assert.ok(owned.ownedDir(t, 'x') !== undefined);
});

test('run 3: the close cases open on the SSH host entry, creds_run probes the terminal entry and its refusal is recorded; --only-s2 skips the PNG and the wait; the long test is off by default', async (t) => {
  const r = rig(t, [...lists([...HOSTS, TERMINAL]), '--refuse=creds_run'], { config: { onlyS2: true } });
  await r.run();
  const calls = recordLines(r.record).filter((one) => one.method === 'tools/call');
  const opens = calls.filter((one) => one.tool === 'creds_open_terminal');
  assert.equal(opens.length, 3);
  assert.ok(opens.every((one) => one.entry === 'h1'), 'creds_open_terminal gets the id of the SSH host entry, never the terminal entry');
  assert.deepEqual(calls.filter((one) => one.tool === 'creds_run').map((one) => one.entry), ['t1'], 'creds_run probes the terminal entry');
  assert.equal(r.results.facts.S2.credsRun.call.outcome, 'refused', 'the refusal is recorded');
  assert.match(r.results.facts.S2.credsRun.call.error, /No CredsForDevs window answered/u);
  assert.ok(!calls.some((one) => one.tool === 'creds_exec'), '--only-s2 sends no PNG and no dialog probe');
  for (const id of ['S3', 'S4-wait']) {
    assert.equal(r.results.facts[id].status, 'not run');
    assert.match(r.results.facts[id].reason, /--only-s2/u);
  }
  assert.match(CASES[0].how, /exec tmux new-session -A -s coai-spike.*tmux kill-session/u);
  assert.equal(configFor({}, '/run', 's').waitTest, false, 'the long test is off by default');
  assert.equal(configFor({ longTest: true }, '/run', 's').waitTest, true);
  assert.equal(configFor({ longTest: true, skipLong: true }, '/run', 's').waitTest, false, '--skip-long wins');
  assert.equal(configFor(parseArgs(['--only-s2']), '/run', 's').onlyS2, true);
  assert.match(readFileSync(join(SPIKE, 'RUNBOOK.md'), 'utf8'), /node start\.mjs --only-s2/u);
});

test('re-check item 4: the absolute-path test is the one of the running system: C:\\x is refused on Linux, /x on Windows', () => {
  if (process.platform === 'win32') {
    assert.equal(isAbsolutePath('relative'), false);
    assert.equal(isAbsolutePath('C:\\x'), true);

    return;
  }
  assert.equal(isAbsolutePath('C:\\x'), false);
  assert.equal(isAbsolutePath('\\\\server\\share\\x'), false);
  assert.equal(isAbsolutePath('/x'), true);
  assert.throws(() => parseArgs(['--code', 'C:\\x\\Code.exe']), /absolute/u);
  assert.throws(() => parseArgs(['--creds-mcp', 'C:\\x\\creds-mcp.exe']), /absolute/u);
  assert.throws(() => editorCommand({ code: 'C:\\x\\Code.exe' }, ['a']), /absolute/u);
});

test('E2S-26: endOfStdin says "not measured" when the child had ended, was stopped or had overflowed before; "no" for a child that ignores the end of stdin; "yes" for one that ends', async (t) => {
  const make = (name, ...flags) => {
    const dir = owned.ownedDir(t, name);
    const mcp = new McpStdio({ target: process.execPath, args: [FAKE, `--record=${join(dir, 'r.jsonl')}`, '--life=60000', ...flags], killGraceMs: 200, workParent: join(dir, 'work') });
    t.after(() => mcp.stop());

    return mcp;
  };
  const ignoring = make('ignore', '--ignore-eof');
  await ignoring.initialize();
  assert.equal(await ignoring.endOfStdin(300), 'no', 'a child that ignores the end of stdin');
  const ending = make('ending');
  await ending.initialize();
  assert.equal(await ending.endOfStdin(3_000), 'yes');
  const died = make('died', '--die-on=creds_list');
  await died.initialize();
  await died.call('creds_list', {});
  assert.equal(await died.endOfStdin(300), 'not measured', 'the child had ended first');
  const stopped = make('stopped');
  await stopped.initialize();
  await stopped.stop();
  assert.equal(await stopped.endOfStdin(300), 'not measured', 'the child was stopped first');
  const overflow = make('overflow', '--overflow=creds_list');
  await overflow.initialize();
  await overflow.call('creds_list', {});
  assert.equal(await overflow.endOfStdin(300), 'not measured', 'the child overflowed first');
});

test('E2S-26: the draft says "not measured" for the end-of-stdin row of a run whose child died, and "yes" when it ended by itself', async (t) => {
  const died = rig(t, [...lists([...HOSTS, TERMINAL]), '--die-on=creds_exec'], { config: { pngSizes: [2_000] } });
  await died.run();
  assert.match(died.results.facts.S1.exitsAtEndOfStdin, /^not measured/u);
  const fine = rig(t, lists([...HOSTS, TERMINAL]), { config: { pngSizes: [] } });
  await fine.run();
  assert.equal(fine.results.facts.S1.exitsAtEndOfStdin, 'yes');
});

test('E2S-27: versionOf waits for the end of the output (close), not the end of the program (exit)', async (t) => {
  if (process.platform === 'win32') { t.skip('shell scripts'); return; }
  const dir = owned.ownedDir(t, 'late');
  const path = join(dir, 'late.sh');
  writeFileSync(path, '#!/bin/sh\n( sleep 0.3; echo v-late ) &\nexit 0\n');
  chmodSync(path, 0o755);
  assert.equal(await versionOf(path, { workParent: join(dir, 'work'), env: { PATH: process.env.PATH } }), 'v-late', 'the output that arrives after the program has exited is kept');
});

test('re-check item 3: a "not run" reason is escaped in the draft, and a driver error text shows ~ for the home folder', async (t) => {
  const draft = render({ label: 'x', startedAt: 'now', host: {}, facts: { S2: { status: 'not run', reason: '<img src=x>[l](u)`c`' }, S3: { status: 'not run', reason: '<b>x</b>' } } });
  assert.ok(!/(?<!\\)</u.test(draft), 'no raw tag in the draft');
  assert.ok(!/(?<!\\)\[l/u.test(draft));
  const home = process.env.HOME ?? '';
  const r = rig(t, lists([...HOSTS, TERMINAL]), { choose: () => { throw new Error(`failed at ${home}/secret-dir`); } });
  await r.run();
  const reason = r.results.facts['S4-plain'].reason;
  assert.ok(reason.includes('~/secret-dir'), reason);
  assert.ok(!reason.includes(home) || home === '', 'the home folder path is not in the reason');
});

test('owner run 5: a creds SSH terminal ("Creds SSH: ...") is the run terminal; a look-alike name is not', () => {
  assert.equal(isCredsTerminal({ name: 'Creds SSH: ssh connections / ai1-dev2' }), true);
  assert.equal(isCredsTerminal({ name: 'Creds: ai1-dev2 / coai-spike' }), true);
  for (const name of ['My Creds SSH: x', 'CredsSSH: x', 'Creds SSH x', 'creds: x', '']) { assert.equal(isCredsTerminal({ name }), false, name); }
  assert.equal(isCredsTerminal({}), false);
});

test('S2b: the end of the ssh command (exit code, "starts with ssh") and the shell integration time are recorded; the command text never reaches the draft; the draft rows come from S2b', async (t) => {
  const r = rig(t, lists([...HOSTS, TERMINAL]), { config: { pngSizes: [] } });
  const other = r.vscode.open;
  r.vscode.open = (name) => { const terminal = other(name); setTimeout(() => { r.vscode.shellEnd(terminal, 'echo SECRET-ECHO-TEXT', 5); }, 5); return terminal; };
  await r.run();
  const cases = r.results.facts.S2.cases;
  assert.deepEqual(cases.map((one) => one.shell.ends.filter((end) => end.isSsh).map((end) => end.exitCode)), [[0], [255], []], 'the exit code of the ssh command per case; the person case has none');
  assert.ok(cases.every((one) => one.shell.ends.every((end) => Object.keys(end).sort().join() === 'afterMs,exitCode,isSsh')), 'an ended execution holds only isSsh, exitCode and afterMs');
  assert.ok(cases[0].shell.ends.some((end) => end.isSsh === false && end.exitCode === 5), 'a command that does not start with "ssh " is recorded as such');
  assert.match(cases[0].shell.integration, /^yes, after \d+ ms$/u);
  const text = JSON.stringify(r.results) + render(r.results);
  assert.ok(!text.includes('SECRET-KEY-PATH') && !text.includes('SECRET-ECHO-TEXT') && !text.includes('user@host'), 'no command line text anywhere in the results or the draft');
  const s = signals(r.results.facts);
  assert.match(s.dropped, /^exit code 255 of the ssh command/u);
  assert.match(s.cleanEnd, /^exit code 0 of the ssh command/u);
  assert.equal(s.droppedDiffers, true);
  const draft = render(r.results);
  assert.match(draft, /ssh command ended: exit code \| shell integration/u);
  assert.match(draft, /\| ssh-cut \| creds_open_terminal \|[^\n]*\| 255 \| yes, after/u);
  assert.match(draft, /Rule R1 \(no automatic reconnect\): does not apply/u);
});

test('S2b: with no shell integration the draft says so, and an ssh end with no exit code or code 0 for the cut is "no signal" (rule R1 applies)', async (t) => {
  const none = rig(t, lists([...HOSTS, TERMINAL]), { integrate: false, sshEnds: ['none', 0, null], config: { pngSizes: [] } });
  await none.run();
  const cases = none.results.facts.S2.cases;
  assert.match(cases[0].shell.integration, /^no /u);
  assert.deepEqual(cases[0].shell.ends.map((end) => end.exitCode), [undefined], 'an exit code that is not a number is undefined');
  assert.match(signals(none.results.facts).dropped, /^none: the cut connection ended the ssh command with exit code 0/u);
  assert.match(render(none.results), /Rule R1 \(no automatic reconnect\): APPLIES/u);
  assert.match(render(none.results), /\| undefined \| no /u);
});

test('--auto-cases: the driver types only the fixed lines, waits for the end of the ssh command, disposes the terminal, and answers no question', async (t) => {
  const r = rig(t, lists([...HOSTS, TERMINAL]), {
    sshEnds: [null, null, null], integrate: true,
    choose: (question) => { if (question.startsWith('How did you cut')) { throw new Error('the cut question must not be asked'); } return undefined; },
    config: { pngSizes: [], autoCases: true, autoGapMs: 20, autoEndWaitMs: 3_000, autoStartWaitMs: 1_000, autoReadyWaitMs: 200 },
  });
  r.vscode.onSent = (terminal, text) => {
    if (text === 'tmux kill-session') { r.vscode.shellStart(terminal, SSH_LINE); r.vscode.shellEnd(terminal, SSH_LINE, 0); }
    if (text === 'kill -9 $PPID') { r.vscode.shellStart(terminal, SSH_LINE); r.vscode.shellEnd(terminal, SSH_LINE, 255); }
  };
  await r.run();
  for (const one of r.told) { assert.ok(!CASES.some((c) => one.startsWith(c.title)), 'no instruction is shown to the person in --auto-cases'); }
  const cases = r.results.facts.S2.cases;
  assert.deepEqual(cases.map((one) => one.doneBy), [AUTO_NOTE, AUTO_NOTE, AUTO_NOTE]);
  assert.equal(cases[1].how, 'kill -9 $PPID by the driver');
  assert.deepEqual(cases.map((one) => one.closeEvent.reason), ['Extension (4)', 'Extension (4)', 'Extension (4)'], 'the close reason is recorded as it came (not User)');
  assert.deepEqual(cases.map((one) => one.shell.ends.filter((end) => end.isSsh).map((end) => end.exitCode)), [[0], [255], []]);
  assert.match(render(r.results), /ssh-cut \(done by the driver \(--auto-cases\)\)/u);
});

test('--auto-cases: the sent lines are exactly AUTO_LINES and the terminal is disposed once per case', async (t) => {
  const sentBy = [];
  const r = rig(t, lists([...HOSTS, TERMINAL]), { sshEnds: [null, null, null], config: { pngSizes: [], autoCases: true, autoGapMs: 10, autoEndWaitMs: 300, autoStartWaitMs: 500, autoReadyWaitMs: 200 } });
  const open = r.vscode.open;
  r.vscode.open = (name) => { const terminal = open(name); sentBy.push(terminal); return terminal; };
  await r.run();
  const creds = sentBy.filter((terminal) => terminal.name.startsWith('Creds: '));
  assert.ok(creds.length >= 3);
  assert.deepEqual(creds.slice(0, 3).map((terminal) => terminal.sent.map((one) => one.text)), [AUTO_LINES['tmux-ended'].map((one) => one.line), AUTO_LINES['ssh-cut'].map((one) => one.line), []]);
  assert.deepEqual(AUTO_LINES['tmux-ended'].map((one) => one.line), ['exec tmux new-session -A -s coai-spike', 'tmux kill-session']);
  assert.deepEqual(AUTO_LINES['ssh-cut'].map((one) => one.line), ['kill -9 $PPID']);
  assert.ok(creds.slice(0, 3).every((terminal) => terminal.disposed === 1), 'disposed once');
  assert.ok(creds.slice(0, 3).every((terminal) => terminal.sent.every((one) => one.newline === true)));
  assert.deepEqual(configFor(parseArgs(['--auto-cases']), '/run', 's').autoCases, true);
  assert.equal(configFor({}, '/run', 's').autoCases, false);
});

test('run 7: --auto-cases types only after the remote prompt came in the ssh output, and the draft says when it came', async (t) => {
  const r = rig(t, lists([...HOSTS, TERMINAL]), { sshEnds: [null, null, null], integrate: true, config: { pngSizes: [], autoCases: true, autoGapMs: 10, autoEndWaitMs: 300, autoStartWaitMs: 500, autoReadyWaitMs: 3_000 } });
  const promptAt = new Map();
  const firstSent = new Map();
  const open = r.vscode.open;
  r.vscode.open = (name) => {
    const terminal = open(name);
    if (terminal.name.startsWith('Creds: ')) {
      setTimeout(() => r.vscode.shellStart(terminal, SSH_LINE, async function* read() {
        yield 'Welcome to the host\r\n';
        await sleep(150);
        promptAt.set(terminal, Date.now());
        yield '\u001b[01;32mdev2@host\u001b[00m:\u001b[01;34m~\u001b[00m$ ';
        await sleep(5_000);
      }), 20);
    }
    return terminal;
  };
  r.vscode.onSent = (terminal) => { if (!firstSent.has(terminal)) { firstSent.set(terminal, Date.now()); } };
  await r.run();
  assert.ok(firstSent.size >= 2, 'lines were sent');
  for (const [terminal, at] of firstSent) { assert.ok(promptAt.has(terminal) && at >= promptAt.get(terminal), 'no line before the remote prompt'); }
  const cases = r.results.facts.S2.cases;
  assert.match(cases[0].shell.remotePrompt, /^seen \d+ ms after the ssh start$/u);
  assert.ok(!JSON.stringify(r.results).includes('Welcome to the host'), 'the ssh output is never recorded');
  assert.match(render(r.results), /remote prompt seen/u);
});

test('run 9: --creds-windows-binary reaches the config, and CREDS_MCP_WINDOWS_BINARY passes the env allow-list', () => {
  const path = '/mnt/c/Users/x/AppData/Roaming/Code/User/globalStorage/remsoftdev.creds-for-devs/bin/creds-mcp.exe';
  assert.equal(configFor(parseArgs(['--creds-windows-binary', path]), '/run', 's').windowsBinary, path);
  assert.equal(configFor({}, '/run', 's').windowsBinary, undefined);
  assert.ok(ENV_NAMES.includes('CREDS_MCP_WINDOWS_BINARY'));
});
