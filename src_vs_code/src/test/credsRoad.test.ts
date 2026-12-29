import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { chmodSync, copyFileSync, mkdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';
import { CredsMcpClient } from '../credsMcpClient';
import { realClock } from '../credsMcpSession';
import { CREDS_EXTENSION_FOLDER, factsWithRoad, findCredsRoad, isFileOnDisk, WINDOWS_BINARY_VARIABLE, type RoadPorts } from '../credsRoad';
import { SPIKE_FACTS } from '../credsSpikeFacts';
import { shQuoted } from '../remoteScript';
import { ownedTemp } from './ownedTemp';

/**
 * The road to the creds MCP (v2 epoch 4 E2, follow-up a of the spike: RESULTS_s1_spike.md rows 1 and 2): where the extension host looks for the installed program on a
 * Windows host and on a Remote-WSL (Linux) host, and what the person is told when it is not there. The decision is pure (ports for the platform, the environment, the
 * files); one test starts the REAL program through the real client and the shared launcher.
 */

const WINDOWS_STORAGE = 'C:\\Users\\someone\\AppData\\Roaming\\Code\\User\\globalStorage\\coai.connect-other-ais';
const WINDOWS_BINARY = `C:\\Users\\someone\\AppData\\Roaming\\Code\\User\\globalStorage\\${CREDS_EXTENSION_FOLDER}\\bin\\creds-mcp.exe`;

/** Ports with the given files "on disk". Every port is a value: nothing here touches the real machine. */
function ports(overrides: Partial<RoadPorts> & { readonly files?: readonly string[] } = {}): RoadPorts {
  const { files = [], ...rest } = overrides;

  return { platform: 'linux', env: {}, home: '/home/someone', storageFolder: undefined, isFile: (path) => files.includes(path), ...rest };
}

test('Windows host: the road is the creds extension\'s own storage folder, next to the coai one of the SAME editor (stable, insiders, portable)', () => {
  const answer = findCredsRoad(ports({ platform: 'win32', storageFolder: WINDOWS_STORAGE, files: [WINDOWS_BINARY] }));

  assert.deepEqual(answer, { found: true, road: { target: WINDOWS_BINARY, args: [] }, envNames: [] });
  const insiders = 'D:\\Insiders\\data\\user-data\\User\\globalStorage\\coai.connect-other-ais';
  const other = findCredsRoad(ports({ platform: 'win32', storageFolder: insiders, files: ['D:\\Insiders\\data\\user-data\\User\\globalStorage\\remsoftdev.creds-for-devs\\bin\\creds-mcp.exe'] }));
  assert.equal(other.found && other.road.target, 'D:\\Insiders\\data\\user-data\\User\\globalStorage\\remsoftdev.creds-for-devs\\bin\\creds-mcp.exe');
});

test('Windows host without the program, or without a storage folder: not found, and the sentence names the install of creds and its menu item', () => {
  for (const one of [ports({ platform: 'win32', storageFolder: WINDOWS_STORAGE }), ports({ platform: 'win32', storageFolder: undefined, files: [WINDOWS_BINARY] }), ports({ platform: 'win32', storageFolder: 'relative\\folder', files: [WINDOWS_BINARY] })]) {
    const answer = findCredsRoad(one);

    assert.equal(answer.found, false);
    assert.match(answer.found ? '' : answer.sentence, /Install the MCP Server/u);
    assert.match(answer.found ? '' : answer.sentence, /CredsForDevs/u);
  }
});

test('Remote-WSL host: the Linux half is ~/.local/bin/creds-mcp, and it needs the Windows binary named in CREDS_MCP_WINDOWS_BINARY (measured on 2026-12-05: initialize fails without it)', () => {
  const linux = '/home/someone/.local/bin/creds-mcp';
  const windows = '/mnt/c/Users/someone/AppData/Roaming/Code/User/globalStorage/remsoftdev.creds-for-devs/bin/creds-mcp.exe';

  const answer = findCredsRoad(ports({ env: { WSL_DISTRO_NAME: 'Ubuntu', [WINDOWS_BINARY_VARIABLE]: windows }, files: [linux, windows] }));

  assert.deepEqual(answer, { found: true, road: { target: linux, args: [] }, envNames: [WINDOWS_BINARY_VARIABLE] });
});

test('a WSL distribution that the editor reached over ssh (no WSL_DISTRO_NAME): the variable that names the Windows half is passed on; a Linux host without it needs nothing', () => {
  const linux = '/home/someone/.local/bin/creds-mcp';
  const windows = '/mnt/c/tools/creds-mcp.exe';

  assert.deepEqual(findCredsRoad(ports({ env: { [WINDOWS_BINARY_VARIABLE]: windows }, files: [linux, windows] })), { found: true, road: { target: linux, args: [] }, envNames: [WINDOWS_BINARY_VARIABLE] });
  assert.deepEqual(findCredsRoad(ports({ env: { [WINDOWS_BINARY_VARIABLE]: '/mnt/c/gone.exe' }, files: [linux] })), { found: true, road: { target: linux, args: [] }, envNames: [] }, 'a name of no file is not passed on, and a host that is not WSL is still found');
});

test('Remote-WSL host without the variable: found only when creds-mcp.exe is on the PATH; else the sentence names the variable, where to set it and where the Windows half is', () => {
  const linux = '/home/someone/.local/bin/creds-mcp';
  const viaPath = findCredsRoad(ports({ env: { WSL_DISTRO_NAME: 'Ubuntu', PATH: '/usr/bin:/mnt/c/tools' }, files: [linux, '/mnt/c/tools/creds-mcp.exe'] }));
  assert.equal(viaPath.found, true, 'a Windows half on the PATH is a road');

  for (const env of [{ WSL_DISTRO_NAME: 'Ubuntu', PATH: '/usr/bin' }, { WSL_DISTRO_NAME: 'Ubuntu', [WINDOWS_BINARY_VARIABLE]: 'relative/creds-mcp.exe' }, { WSL_DISTRO_NAME: 'Ubuntu', [WINDOWS_BINARY_VARIABLE]: '/mnt/c/gone/creds-mcp.exe' }]) {
    const answer = findCredsRoad(ports({ env, files: [linux] }));

    assert.equal(answer.found, false);
    assert.match(answer.found ? '' : answer.sentence, new RegExp(WINDOWS_BINARY_VARIABLE, 'u'));
    assert.match(answer.found ? '' : answer.sentence, /server-env-setup/u);
    assert.match(answer.found ? '' : answer.sentence, /Install the MCP Server/u);
  }
});

test('a Linux host that is not WSL needs no Windows half; the Linux program is looked for in ~/.local/bin, then in /usr/local/bin; a home that is not absolute is never used', () => {
  assert.equal(findCredsRoad(ports({ files: ['/home/someone/.local/bin/creds-mcp'] })).found, true);
  const system = findCredsRoad(ports({ files: ['/usr/local/bin/creds-mcp'] }));
  assert.equal(system.found && system.road.target, '/usr/local/bin/creds-mcp');
  assert.deepEqual(findCredsRoad(ports({ home: 'relative/home', files: ['relative/home/.local/bin/creds-mcp'] })).found, false);
  assert.equal(findCredsRoad(ports()).found, false);
});

test('the facts of an answer: a road fills the road and adds only the variable name to the environment of the child; a miss keeps no road and carries the cure', () => {
  const found = factsWithRoad(SPIKE_FACTS, { found: true, road: { target: '/x/creds-mcp', args: [] }, envNames: [WINDOWS_BINARY_VARIABLE] });
  assert.deepEqual(found.road, { target: '/x/creds-mcp', args: [] });
  assert.deepEqual(found.envNames, [...SPIKE_FACTS.envNames, WINDOWS_BINARY_VARIABLE]);
  assert.equal(SPIKE_FACTS.road, undefined, 'the shared facts are not changed');

  const missing = factsWithRoad(SPIKE_FACTS, { found: false, sentence: 'Install it.' });
  assert.equal(missing.road, undefined);
  assert.equal(missing.roadSentence, 'Install it.');
});

test('a missing road reaches the person: the client\'s sentence has the cure of the road, not only the general one', async (t) => {
  const client = new CredsMcpClient({ facts: factsWithRoad(SPIKE_FACTS, findCredsRoad(ports({ platform: 'win32', storageFolder: WINDOWS_STORAGE }))) });
  t.after(() => { client.dispose(); });

  const outcome = await client.call('creds_list').result;

  assert.equal(outcome.kind, 'failed');
  assert.equal(outcome.kind === 'failed' && outcome.why, 'absent');
  assert.match(outcome.kind === 'failed' ? outcome.sentence : '', /^The creds MCP was not found\. .*Install the MCP Server/u);
});

/** A program of the name creds installs, on a real disk, that is the fake creds MCP; started by the REAL client through the shared launcher. Not on Windows (a shebang script). */
function installedFake(fake = join(process.cwd(), 'src', 'test', 'fakeCredsMcp.mjs')): { readonly home: string; readonly target: string } {
  const home = ownedTemp('coai-creds-road');
  const bin = join(home, '.local', 'bin');
  mkdirSync(bin, { recursive: true });
  const target = join(bin, 'creds-mcp');
  writeFileSync(target, `#!/bin/sh\nexec ${shQuoted(process.execPath)} ${shQuoted(fake)} "$@"\n`);
  chmodSync(target, 0o755);

  return { home, target };
}

test('the road found on a real disk starts the real program through the real client: initialize, tools/list and a call are answered', { skip: process.platform === 'win32' }, async (t) => {
  const { home, target } = installedFake();
  const answer = findCredsRoad({ platform: process.platform, env: {}, home, storageFolder: undefined, isFile: isFileOnDisk });
  assert.deepEqual(answer, { found: true, road: { target, args: [] }, envNames: [] });
  const client = new CredsMcpClient({ clock: realClock, facts: factsWithRoad(SPIKE_FACTS, answer) });
  t.after(() => { client.dispose(); });

  const outcome = await client.call('creds_folders').result;

  assert.deepEqual(outcome, { kind: 'ok', body: [] });
});

test('the program written for the road quotes its paths as literals: a folder with a dollar sign, a quote or a space in its name is the folder', { skip: process.platform === 'win32' }, async (t) => {
  const odd = join(ownedTemp('coai-creds-road-odd'), "it's $HOME and `pwd` here");
  mkdirSync(odd, { recursive: true });
  const fake = join(odd, 'fakeCredsMcp.mjs');
  copyFileSync(join(process.cwd(), 'src', 'test', 'fakeCredsMcp.mjs'), fake);
  const { home } = installedFake(fake);
  const answer = findCredsRoad({ platform: process.platform, env: {}, home, storageFolder: undefined, isFile: isFileOnDisk });
  const client = new CredsMcpClient({ clock: realClock, facts: factsWithRoad(SPIKE_FACTS, answer) });
  t.after(() => { client.dispose(); });

  const outcome = await client.call('creds_folders').result;

  assert.deepEqual(outcome, { kind: 'ok', body: [] }, 'the shell did not expand the path');
});
