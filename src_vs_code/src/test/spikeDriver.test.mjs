import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { existsSync, readFileSync, unlinkSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';
import { owned } from '../../scripts/owned.mjs';
import { CASES, COMMANDS, makePng, pick, runSpike, sha256 } from '../../scripts/spike-sessions/driver.mjs';
import { ENV_NAMES, McpStdio } from '../../scripts/spike-sessions/mcpStdio.mjs';
import { render, signals } from '../../scripts/spike-sessions/results.mjs';
import { configFor, editorCommand, parseArgs } from '../../scripts/spike-sessions/start.mjs';

/**
 * The spike driver of epoch 4 E2 story s1 (task t1), run against the FAKE creds MCP (`fakeCredsMcp.mjs`): a real child over real pipes, a fake
 * editor and a fake person. Nothing here starts the real creds MCP, opens a window, or reads a real home or data folder.
 */

const FAKE = join(process.cwd(), 'src', 'test', 'fakeCredsMcp.mjs');
const b64 = (value) => Buffer.from(JSON.stringify(value), 'utf8').toString('base64');
const SLEEP = (ms) => new Promise((resolve) => { setTimeout(resolve, ms); });

const FOLDERS = [{ id: 'f1', name: 'coai sessions' }];
const HOSTS = [
  { id: 'h1', name: 'ai1-dev2', kind: 'ssh', folder: 'f0' },
  { id: 'h2', name: 'ai2-dev2', kind: 'ssh', folder: 'f0' },
];
const TERMINAL = { id: 't1', name: 'coai-spike', kind: 'terminal', folder: 'f1', command: COMMANDS.terminalEntry, dependsOn: ['ai1-dev2'] };

/** A fake editor: terminals open and close when the fake person (the test) says so. */
function fakeVscode() {
  const opens = new Set();
  const closes = new Set();
  const subscribe = (set) => (handler) => { set.add(handler); return { dispose: () => set.delete(handler) }; };

  return {
    version: '1.99.0-fake',
    env: { remoteName: undefined, uiKind: 1, appHost: 'desktop' },
    window: { terminals: [], onDidOpenTerminal: subscribe(opens), onDidCloseTerminal: subscribe(closes) },
    open: (name) => { const terminal = { name, exitStatus: undefined }; for (const handler of opens) { handler(terminal); } return terminal; },
    close: (terminal, exitStatus) => { terminal.exitStatus = exitStatus; for (const handler of closes) { handler(terminal); } },
  };
}

/** The fake person: opens a terminal for each creds_open_terminal / creds_run call that the fake MCP recorded, and closes it as the case says. */
function person(t, vscode, recordFile, closing) {
  const seen = { creds_open_terminal: 0, creds_run: 0 };
  const open = [];
  const timer = setInterval(() => {
    if (!existsSync(recordFile)) { return; }
    const lines = readFileSync(recordFile, 'utf8').split('\n').filter((one) => one.includes('"tools/call"')).map((one) => JSON.parse(one));
    for (const tool of Object.keys(seen)) {
      const count = lines.filter((one) => one.tool === tool).length;
      while (seen[tool] < count) { seen[tool] += 1; open.push(vscode.open('Creds: ai1-dev2 / coai-spike')); }
    }
  }, 15);
  t.after(() => clearInterval(timer));

  return { tell: (text) => { const hit = CASES.findIndex((one) => text.startsWith(one.title)); const last = open.at(-1); const exit = hit >= 0 ? closing[hit] : (text.startsWith('Extra case') ? { code: undefined, reason: 3 } : undefined); if (exit !== undefined && last !== undefined) { setTimeout(() => vscode.close(last, exit), 30); } }, open };
}

function rig(t, fakeArgs, { closing = [{ code: 0, reason: 2 }, { code: 255, reason: 2 }, { code: undefined, reason: 3 }], choose, config = {} } = {}) {
  const dir = owned.ownedDir(t, 'spike');
  const record = join(dir, 'record.jsonl');
  const vscode = fakeVscode();
  const results = { label: 'test', startedAt: 'now', host: {}, facts: {} };
  const saved = [];
  const simulated = person(t, vscode, record, closing);
  const told = [];
  const ui = {
    tell: (text) => { told.push(text); simulated.tell(text); config.onTell?.(text); },
    choose: async (question, options) => (choose?.(question, options)) ?? (question.startsWith('How did you cut') ? options[0] : (question.startsWith('Long test') ? 'Skip' : 'No dialog')),
  };
  const spawns = [];
  const spawn = (options) => { const mcp = new McpStdio({ ...options, target: process.execPath, args: [FAKE, `--record=${record}`, ...fakeArgs] }); spawns.push(mcp); return mcp; };
  const full = { road: process.execPath, folder: 'coai sessions', host: 'ai1-dev2', dialogHost: 'ai2-dev2', openWaitMs: 3_000, closeWaitMs: 3_000, waitTest: false, waitTestMs: 400, pngSizes: [2_000, 48_000], probeAfterMs: 150, probeDeadlineMs: 300, ...config };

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
  assert.equal(cases[1].how, '~. in the terminal');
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
  const r = rig(t, lists([...HOSTS, TERMINAL]), { closing: [{ code: 0, reason: 2 }, { code: undefined, reason: 2 }, { code: undefined, reason: 3 }] });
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
  assert.equal(r.results.facts.S2.status, 'not run');
  assert.match(r.results.facts.S2.reason, /no terminal entry/u);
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
  assert.deepEqual(editorCommand({}, ['a'], { ComSpec: 'C:\\W\\cmd.exe' }, () => false, 'win32'), { target: 'C:\\W\\cmd.exe', args: ['/d', '/c', 'code', 'a'] });
  assert.equal(editorCommand({ code: 'X' }, ['a']).target, 'X');
});

test('the driver is outside the product: no bundle reads it and the VSIX excludes scripts/**', () => {
  const entries = readFileSync(join(process.cwd(), 'scripts', 'bundle-entries.json'), 'utf8');
  assert.ok(!entries.includes('spike-sessions'));
  const ignore = readFileSync(join(process.cwd(), '.vscodeignore'), 'utf8').split(/\r?\n/u);
  assert.ok(ignore.includes('scripts/**'));
  const driver = readFileSync(join(process.cwd(), 'scripts', 'spike-sessions', 'driver.mjs'), 'utf8');
  assert.ok(!/creds_vpn|creds_rotate|creds_delete|creds_export_env|creds_query/u.test(driver), 'the driver calls only the six tools that coai calls, plus none that changes secrets');
});

test('a call that sends `id` instead of `entry` fails at once, as creds-mcp 0.11.1 did on Windows (the fake refuses it)', async (t) => {
  const dir = owned.ownedDir(t, 'wrongarg');
  const mcp = new McpStdio({ target: process.execPath, args: [FAKE, `--record=${join(dir, 'r.jsonl')}`, '--exec-sha'] });
  t.after(() => mcp.stop());
  await mcp.initialize();
  const wrong = await mcp.call('creds_exec', { id: 'h1', command: 'echo x' }, { consent: true });
  assert.equal(wrong.outcome.kind, 'refused');
  assert.match(wrong.outcome.error, /An error occurred invoking 'creds_exec'/u);
  const right = await mcp.call('creds_exec', { entry: 'h1', command: 'echo x' }, { consent: true });
  assert.equal(right.outcome.kind, 'ok');
});
