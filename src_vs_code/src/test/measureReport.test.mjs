import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import * as fs from 'node:fs';
import * as path from 'node:path';
import { test } from 'node:test';
import { owned } from '../../scripts/owned.mjs';
import { report } from '../../scripts/coldstart-report.mjs';
import { writeResult } from '../../scripts/coldstart-output.mjs';
import { summarize, TABLE_HEADER } from '../../scripts/coldstart-lib.mjs';

/**
 * `coldstart-report.mjs` (the verdict of samples a driver other than `run-host.mjs` wrote — the Remote-WSL script's) and `coldstart-output.mjs` (the JSON
 * file and the table row both launchers write): same rule, same row, and a clear exit code for each way to be wrong.
 */

const quiet = () => {};
const T0 = 7_000_000;
const sample = (n, remoteName = 'wsl', m2 = 900, platform = 'linux') => ({
  schema: 1, sample: n, t0: T0, startedActive: false,
  marks: [{ name: 'eval', at: T0 - 100 }, { name: 'activateStart', at: T0 - 100 }, { name: 'activateReturn', at: T0 - 90 }, { name: 'firstData', at: T0 + 500 }, { name: 'ready', at: T0 + m2 - 10 }, { name: 'menuReady', at: T0 + m2 }],
  host: { remoteName, platform, vscodeVersion: '1.99.0', appName: 'Code' },
});

function files(t, records) {
  const dir = owned.ownedDir(t, 'mr');

  return records.map((record, at) => {
    const file = path.join(dir, `sample-${at + 1}.json`);
    fs.writeFileSync(file, JSON.stringify(record));

    return file;
  });
}

test('R1 three good records pass: the exit code is 0, the JSON is written, and the row is appended with the place named', async (t) => {
  const inputs = files(t, [sample(1), sample(2), sample(3)]);
  const out = path.join(owned.ownedDir(t, 'mr-out'), 'result.json');
  const results = path.join(owned.ownedDir(t, 'mr-res'), 'RESULTS.md');
  fs.writeFileSync(results, '| h |\n');
  const lines = [];
  const code = await report(['--json', out, '--row', '--label', 'remote-wsl', '--commit', 'abc12345', ...inputs], { log: (line) => lines.push(line), error: quiet, output: { resultsFile: results, now: () => new Date('2026-11-22T00:00:00Z') } });

  assert.equal(code, 0);
  assert.equal(JSON.parse(fs.readFileSync(out, 'utf8')).location, 'wsl');
  assert.equal(fs.readFileSync(results, 'utf8'), '| h |\n| 2026-11-22 | abc12345 | remote-wsl | wsl | linux | 10 | 900 / 900 / 900 | 500 / 500 / 500 | pass |\n');
  assert.ok(lines.some((line) => line.includes('passed')));
});

test('R1b the limit follows the platform of the RECORDS, not of the machine that runs the report: Remote-WSL records (linux) 2000 ms, Windows records 3000 ms', async (t) => {
  const errors = [];
  const wsl = await report(files(t, [sample(1), sample(2, 'wsl', 2000.1), sample(3)]), { log: quiet, error: (line) => errors.push(line) });
  assert.equal(wsl, 1, 'a Remote-WSL host runs on Linux: its limit is 2000 ms even though the report is read on Windows');
  assert.match(errors.join('\n'), /M2 max 2000\.1 ms is over the 2000 ms limit \(linux\)/);
  assert.equal(await report(files(t, [sample(1), sample(2, 'wsl', 2000), sample(3)]), { log: quiet, error: quiet }), 0);

  const windowsErrors = [];
  assert.equal(await report(files(t, [sample(1, null, 900, 'win32'), sample(2, null, 3000, 'win32'), sample(3, null, 900, 'win32')]), { log: quiet, error: quiet }), 0);
  assert.equal(await report(files(t, [sample(1, null, 900, 'win32'), sample(2, null, 3000.1, 'win32'), sample(3, null, 900, 'win32')]), { log: quiet, error: (line) => windowsErrors.push(line) }), 1);
  assert.match(windowsErrors.join('\n'), /M2 max 3000\.1 ms is over the 3000 ms limit \(win32\)/);
});

test('R2 a slow sample, a missing sample, a bad flag and an unreadable file each fail with their own code', async (t) => {
  const errors = [];
  const slow = await report(files(t, [sample(1), sample(2, 'wsl', 2500), sample(3)]), { log: quiet, error: (line) => errors.push(line) });
  assert.equal(slow, 1);
  assert.match(errors.join('\n'), /M2 max 2500 ms is over the 2000 ms limit \(linux\)/);

  assert.equal(await report(files(t, [sample(1), sample(2)]), { log: quiet, error: (line) => errors.push(line) }), 1);
  assert.match(errors.join('\n'), /2 sample\(s\) came back, 3 were needed/);
  assert.equal(await report(['--nope'], { log: quiet, error: quiet }), 64);
  assert.equal(await report([path.join(owned.ownedDir(t, 'mr-none'), 'missing.json')], { log: quiet, error: quiet }), 66);
});

test('R3 writeResult writes nothing the options do not ask for', async (t) => {
  const dir = owned.ownedDir(t, 'mr-w');
  const results = path.join(dir, 'RESULTS.md');
  fs.writeFileSync(results, 'x\n');
  await writeResult(summarize([sample(1), sample(2), sample(3)]), { json: undefined, row: false }, { resultsFile: results });

  assert.equal(fs.readFileSync(results, 'utf8'), 'x\n');
  assert.deepEqual(fs.readdirSync(dir), ['RESULTS.md']);
});

test('R4 gitHead gives the short commit, and a git that hangs is stopped with its whole tree at the deadline', async (t) => {
  const { gitHead } = await import('../../scripts/coldstart-output.mjs');
  const here = path.dirname(new URL(import.meta.url).pathname);
  assert.match(await gitHead(here), /^[0-9a-f]{8}$|^unknown$/);

  if (process.platform === 'win32') {
    return; // The fake git below is a shell script; the Windows tree kill is `taskkill /T /F`, the same call every launcher in scripts/ makes.
  }
  const dir = owned.ownedDir(t, 'mr-git');
  const marker = path.join(dir, 'grandchild.pid');
  const fake = path.join(dir, 'git');
  // A git that never answers and has a child of its own: killing only the direct child would leave `sleep` running.
  fs.writeFileSync(fake, `#!/bin/sh\nsleep 60 &\necho $! > '${marker}'\nwait\n`, { mode: 0o755 });
  const started = Date.now();
  const head = await gitHead(dir, { executable: fake, timeoutMs: 400 });

  assert.equal(head, 'unknown');
  assert.ok(Date.now() - started < 5000, 'the call ended at its own deadline, not when the fake git did');
  const grandchild = Number(fs.readFileSync(marker, 'utf8').trim());
  await new Promise((resolve) => setTimeout(resolve, 200));
  let alive = true;
  try { process.kill(grandchild, 0); } catch { alive = false; }
  assert.equal(alive, false, 'the child of the hung git was killed with it');
});

test('R5 writeResult takes the commit from an asynchronous source', async (t) => {
  const results = path.join(owned.ownedDir(t, 'mr-async'), 'RESULTS.md');
  fs.writeFileSync(results, '| h |\n');
  await writeResult(summarize([sample(1), sample(2), sample(3)]), { json: undefined, row: true, label: 'x' }, { resultsFile: results, now: () => new Date('2026-11-22T00:00:00Z'), commit: () => Promise.resolve('feedbeef') });
  assert.match(fs.readFileSync(results, 'utf8'), /\| 2026-11-22 \| feedbeef \| x \|/);
});

test('R5b the first row of a results file that does not exist creates it, under the header the rows are written for', async (t) => {
  const results = path.join(owned.ownedDir(t, 'mr-new'), 'deeper', 'RESULTS.md');
  await writeResult(summarize([sample(1), sample(2), sample(3)]), { json: undefined, row: true, label: 'x' }, { resultsFile: results, now: () => new Date('2026-11-22T00:00:00Z'), commit: () => Promise.resolve('feedbeef') });
  const lines = fs.readFileSync(results, 'utf8').trimEnd().split('\n');
  assert.equal(lines.length, 3);
  assert.equal(lines[0], TABLE_HEADER);
  assert.match(lines[1], /^\|(---\|){9}$/);
  assert.match(lines[2], /\| 2026-11-22 \| feedbeef \| x \|/);
});

test('R6 the Remote-WSL script never touches the person\'s extensions: no uninstall, an isolated remote folder, and the three guards are in it', () => {
  const script = fs.readFileSync(path.join(path.dirname(new URL(import.meta.url).pathname), '..', '..', 'scripts', 'measure-remote-wsl.ps1'), 'utf8');
  const code = script.split('\n').filter((line) => !/^\s*(#|\.|<#|#>)/.test(line)).join('\n');

  assert.ok(!/--uninstall-extension/.test(code), 'the script uninstalls an extension: the person\'s own copy would be the one removed');
  assert.ok(!/--uninstall-extension/.test(script.replace(/^[\s\S]*?#>/, '')), 'no uninstall anywhere below the help block');
  assert.match(code, /\$env:VSCODE_EXTENSIONS = \$remoteExtensions/);
  assert.match(code, /\$env:VSCODE_AGENT_FOLDER = \$remoteServerData/);
  assert.match(code, /'VSCODE_EXTENSIONS\/u'/);
  assert.match(code, /\$remoteExtensions = "\$distroRun\/extensions"/, 'the isolated folder is inside the run folder, which is removed at the end');
  assert.match(code, /pgrep -f|'pgrep'/, 'guard 1: a running server is detected');
  assert.match(code, /did not land in the isolated folder/, 'guard 2: the install is checked');
  assert.match(code, /\$ownerAfter -ne \$ownerBefore/, 'guard 3: the person\'s folder is compared');
  assert.match(script, /^\s*Guard 3 \(after\)|# Guard 3 \(after\)/m);
});

test('R7 the Remote-WSL script runs with no Node on Windows: a prebuilt driver VSIX, and the report step inside the distro, with the Windows-node path kept', () => {
  const script = fs.readFileSync(path.join(path.dirname(new URL(import.meta.url).pathname), '..', '..', 'scripts', 'measure-remote-wsl.ps1'), 'utf8');
  const code = script.split('\n').filter((line) => !/^\s*(#|\.|<#|#>)/.test(line)).join('\n');

  assert.match(code, /\[string\] \$DriverVsix = ''/, 'the optional parameter');
  assert.match(script, /\.PARAMETER DriverVsix/, 'the parameter is documented');
  assert.match(code, /\$packDriver = \[string\]::IsNullOrWhiteSpace\(\$DriverVsix\)/);
  // vsce is looked for and run only when no prebuilt driver is given
  assert.match(code, /if \(\$packDriver\) \{\s*\$Vsce = /);
  assert.match(code, /if \(\$packDriver\) \{\s*\$driverVsix = Join-Path \$OutDir 'coai-measure-driver\.vsix'[\s\S]*?Invoke-Native -File \$Vsce[\s\S]*?\} else \{\s*\$driverVsix = \$DriverVsix/);
  assert.ok(!/^(?:if \(-not \(Test-Path -LiteralPath \$Vsce\)\)|\$Vsce = )/m.test(code), 'vsce is not a precondition outside the -DriverVsix-less branch');
  // node is no longer required up front; its presence picks the path
  assert.ok(!/throw 'node is not on PATH/.test(code), 'node is not demanded on Windows any more');
  assert.match(code, /\$windowsNode = \[bool\]\(Get-Command node/);
  assert.match(code, /if \(\$windowsNode\) \{\s*& node \$reportScript/, 'the Windows-node path is kept');
  assert.match(code, /& wsl\.exe -d \$Distro --exec bash -l \$distroNodeRunner/, 'the report step runs inside the distro');
  assert.match(code, /'wslpath', '-u'/, 'files are passed by their distro paths');
  assert.match(code, /node is not on the Windows PATH and not in \$Distro either/, 'a distro with no node is a clear error');
  // the same arguments reach the report either way
  assert.ok((code.match(/'--samples'/g) ?? []).length >= 2 && (code.match(/@rowArgs/g) ?? []).length >= 2);
  assert.match(code, /'exec node "\$@"'/, 'every argument reaches node whole');
  assert.match(code, /-join "`n"/, 'the runner is written with LF line endings');
  // the isolation guards are still there, untouched by the change
  assert.match(code, /did not land in the isolated folder/);
  assert.match(code, /\$ownerAfter -ne \$ownerBefore/);
});
