import '../../scripts/inRunFolder.cjs';
import * as child_process from 'node:child_process';
import * as fs from 'node:fs';
import * as path from 'node:path';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  assetNameFor,
  binaryNameFor,
  copyCompanions,
  requiredCompanionMissing,
  overlayKey,
  sideKey,
  compareVersions,
  entryPathIn,
  ridFor,
  updateAvailable,
  SingleFlight,
} from '../coaiInstall';
import { VSCODE_COMMAND_FOR } from '../panelView';
import { mcpServerBlock } from '../mcpBlock';

test('ridFor matches the release matrix', () => {
  assert.equal(ridFor('win32', 'x64'), 'win-x64');
  assert.equal(ridFor('win32', 'arm64'), 'win-arm64');
  assert.equal(ridFor('linux', 'x64'), 'linux-x64');
  assert.equal(ridFor('linux', 'arm64'), 'linux-arm64');
  // macOS used to be refused here, correctly, because the matrix did not build it. It does now.
  assert.equal(ridFor('darwin', 'arm64'), 'osx-arm64');
  assert.equal(ridFor('linux', 'ia32'), undefined, 'a guessed RID downloads a binary that cannot run');
});

test('asset and entry names match what the release workflow packages', () => {
  assert.equal(assetNameFor('win-x64', '0.1.0'), 'coai-mcp-0.1.0-win-x64.zip');
  assert.equal(assetNameFor('linux-arm64', '0.1.0'), 'coai-mcp-0.1.0-linux-arm64.tar.gz');
  assert.equal(entryPathIn('win-x64', '0.1.0'), 'coai-mcp-0.1.0-win-x64/coai-mcp.exe');
  assert.equal(entryPathIn('linux-x64', '0.1.0'), 'coai-mcp-0.1.0-linux-x64/coai-mcp');
  assert.equal(binaryNameFor('win-arm64'), 'coai-mcp.exe');
  assert.equal(binaryNameFor('linux-x64'), 'coai-mcp');
});

test('updates are offered only when the published tag is actually newer', () => {
  assert.equal(updateAvailable(undefined, 'mcp-v0.1.0'), true, 'nothing installed = install');
  assert.equal(updateAvailable('0.1.0', 'mcp-v0.2.0'), true);
  assert.equal(updateAvailable('0.2.0', 'mcp-v0.2.0'), false);
  assert.equal(updateAvailable('0.3.0', 'mcp-v0.2.0'), false, 'never offer a downgrade');
  assert.equal(updateAvailable('0.1.0', 'extension-v9.9.9'), false, 'the wrong tag line is not an update');
  assert.equal(compareVersions('0.10.0', '0.9.0') > 0, true, 'numeric, not lexicographic');
});

test('settings travel in the env block when there are any', () => {
  const block = mcpServerBlock('/bin/coai-mcp', { COAI_MAX_ROUNDS: '5' });
  const parsed = JSON.parse(block) as { mcpServers: { coai: { env: Record<string, string> } } };
  assert.equal(parsed.mcpServers.coai.env['COAI_MAX_ROUNDS'], '5');
});

// Read with CR stripped. These files are checked out with native line endings on Windows, and a
// job header is matched as `\n  name:\n` — which is a line every one of these tests would have
// declared missing on the machine most of them are written on.

test('the wrapper refuses everything that is not one of its three verbs', () => {
  // RUN, not read. The `case` block is the whole security boundary of a key that reaches a root
  // account, and a regex asserted against its source proves the text is there, not that it decides
  // anything. Every input below returns before the wrapper touches the network, the checkout or the
  // release script, so this is safe to run anywhere `sh` exists.
  const script = path.join(__dirname, '..', '..', '..', 'deploy', 'coai-deploy-cmd.sh');
  const refused = [
    'rm -rf /',
    'deploy; rm -rf /',
    'deploy ../../etc',
    'deploy $(id)',
    'deploy 0.5.5 extra',
    `deploy ${'a'.repeat(41)}`,
    'deploy',
    '',
    'bash',
    // `nopull` is a flag on the deploy forms and on nothing else. Stripping it before the dispatch
    // would have turned a command this contract does not have into a successful health report.
    'health nopull',
  ];

  for (const command of refused) {
    const run = child_process.spawnSync('sh', [script], {
      env: { ...process.env, SSH_ORIGINAL_COMMAND: command },
      encoding: 'utf8',
    });

    if (run.error !== undefined) {
      return; // no POSIX sh on this machine; the CI runner has one and this is where it matters
    }
    assert.equal(run.status, 90, `'${command}' must be refused, not run`);
    assert.match(run.stderr, /^refused: /, `'${command}' must say why it was refused`);
  }
});

/**
 * The exhaustiveness check proves a `case` exists, not that it invokes the right thing — a typo in
 * the command id compiles, passes every guard, and reproduces the original silence exactly. The
 * manifest is the only place that can settle it.
 */
test('every command the panel delegates to is one the manifest actually registers', () => {
  const registered = new Set(
    (JSON.parse(fs.readFileSync(path.join(__dirname, '..', '..', 'package.json'), 'utf8')) as {
      contributes: { commands: { command: string }[] };
    }).contributes.commands.map((c) => c.command),
  );

  for (const [panelCommand, id] of Object.entries(VSCODE_COMMAND_FOR)) {
    assert.ok(registered.has(id), `${panelCommand} delegates to "${id}", which nothing registers`);
  }
});

test('a second Update while one is running joins it instead of racing it', async () => {
  const flight = new SingleFlight<number>();
  let started = 0;
  const work = async (): Promise<number> => {
    started += 1;
    await new Promise((r) => setTimeout(r, 20));
    return started;
  };

  const [a, b] = await Promise.all([flight.run(work), flight.run(work)]);
  assert.equal(started, 1, 'two installs racing on one destination is a corrupt binary');
  assert.equal(a, b, 'the second caller wanted the same thing, so it gets the same answer');
  assert.equal(flight.isRunning, false, 'and the gate reopens once it is done');
});

test('a companion that cannot be copied does not stop the ones after it, and is named', () => {
  // The policy, and the only part of this that no manual check performs: the binary is already in
  // place by the time companions are copied, so a failure here degrades a feature rather than
  // stopping the server from starting. The gate was right that swallowing it silently costs the
  // caller its best sentence - the reason is usually "another process holds this file open".
  const tried: string[] = [];
  const copy = (name: string) => {
    tried.push(name);

    return name === 'libe_sqlite3.so' ? Promise.reject(new Error('EBUSY: resource busy')) : Promise.resolve();
  };

  return copyCompanions(
    [['coai-mcp', true], ['libe_sqlite3.so', true], ['README.md', true]] as const,
    'linux-x64', copy, noPause)
    .then(({ placed, failed }) => {
      assert.deepEqual(tried, ['libe_sqlite3.so', 'libe_sqlite3.so', 'README.md'], 'one retry, then on');
      assert.deepEqual(placed, ['README.md'], 'only what landed is reported as placed');
      assert.deepEqual(failed, [{ name: 'libe_sqlite3.so', why: 'EBUSY: resource busy' }]);
    });
});

/** The retry's pause, taken out of the test's way. */
const noPause = () => Promise.resolve();

test('a SQLite library that did not land fails the install', () => {
  // Best-effort is correct for a companion in general, and wrong for THIS companion on an upgrade:
  // the running server holds the old e_sqlite3 open on Windows, the copy fails, and the new binary
  // is left beside the old library - the original incident again, and just as silent.
  assert.equal(requiredCompanionMissing([], 'win-x64'), 'e_sqlite3.dll');
  assert.equal(requiredCompanionMissing(['e_sqlite3.dll'], 'win-x64'), '', 'it landed');
});

test('two WSL distros with the same storage path are two different sides', () => {
  // The reason this identity is not just the storage path, argued in the install record's own
  // review: every distro mounts /home/<user>/.vscode-server/… at the same place, so one company's
  // settings would land on another's.
  const one = { remoteName: 'wsl', distro: 'Ubuntu-24.04', storagePath: '/home/x/.vscode-server/data/User/globalStorage/coai' };
  const two = { ...one, distro: 'Ubuntu-Work' };

  assert.notEqual(sideKey(one), sideKey(two));
  assert.notEqual(overlayKey(one), overlayKey(two));
});

test('the block the panel copies is a path and nothing else, whatever the settings say', () => {
  // Reported on 2026-09-06 as "we fixed the settings applying immediately several times" — and that
  // was true, and true only for the keys nobody had pasted. The block used to carry every setting
  // that differed from the defaults, sixteen keys at full stretch, and a variable in the client's
  // config beats the settings file KEY BY KEY and on purpose. So each pasted key was frozen at its
  // pasted value: change it in the panel, the panel saves it and shows the new number, and the
  // server keeps using the old one without a word.
  //
  // The env block predates the settings file. Nobody trimmed it when the file landed.
  const parsed = JSON.parse(mcpServerBlock('/home/ada/.local/coai-mcp')) as {
    mcpServers: { coai: Record<string, unknown> };
  };

  assert.deepEqual(Object.keys(parsed.mcpServers.coai), ['command'],
    'anything else in here freezes that setting for this client, silently');
});
