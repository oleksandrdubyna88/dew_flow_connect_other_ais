import * as assert from 'node:assert/strict';
import * as vscode from 'vscode';

import { byCodeUnit } from '../../codeUnitOrder';
import type { CoaiExports } from '../../extension';
import type { RemoteRun } from '../../remoteSsh';
import type { WslPort } from '../../remoteWslRound';
import type { WslRun } from '../../remoteWslRun';
import { GOOD } from '../accountsFrames';
import { until, activated } from './hostHelpers';
import { closedAll } from './hostStoreHelpers';

/**
 * E2S4-H1 of the accounts plan (E2.S4): the round under the permission, in a real editor, through the real keeper. With no permission four terminals
 * — two of one host, one of another and one of `wsl` — and a timer tick and two presses call NOTHING, remember nothing, arm no timer, and the command of
 * the list calls nothing. After an *Allow* through the keeper a round starts at once, with the call replaced: one call for each of the two hosts and none
 * for `wsl`. The profile is put back as it was found.
 *
 * <p>The scenario never waits for a timer: in test mode there is none, and `armed()` says what the planner answered. It cannot run on a machine without
 * `libnss3`; CI's real-editor job runs it and nothing here fakes its result.</p>
 */

const TAB_LABEL = 'AI accounts and usage';
const HOST_A = 'hA';
const HOST_B = 'hB';

interface Doors { readonly accounts: NonNullable<CoaiExports['terminalAccounts']>; readonly sessions: NonNullable<CoaiExports['remoteSessions']> }

async function doorsOf(): Promise<Doors> {
  const extension = vscode.extensions.getExtension<CoaiExports>('remsoftdev.connect-other-ais');
  assert.ok(extension !== undefined, 'the extension under test is not installed in this host');
  const exported = await activated(extension);
  assert.ok(exported.terminalAccounts !== undefined, 'the extension did not hand out its accounts test door in test mode, so nothing below is about the bound round');
  assert.ok(exported.remoteSessions !== undefined, 'the extension did not hand out its road test door in test mode');

  return { accounts: exported.terminalAccounts, sessions: exported.remoteSessions };
}

/**
 * What the scenario found, put back EXACTLY, with nothing of it left running for the scenario after. In this order:
 * the tab is closed (a live webview redraws on every change and reads the store); the terminals are closed and the window has seen it; the round that an *Allow*
 * started is let END (a round still calling, or still landing its news, writes and reads after the next scenario began); then the calls are put back, and the
 * road's `restore` puts the profile back and reads it until it has stood so for a quiet time (the editor can take a `globalState` write away with the late news
 * of an older one, `storeSettle.ts`). The restore sends the change signal a commit sends, so the window's known hosts and its generation follow the restored
 * store. Without it the next scenario's round writes its own automatic "yes", the window sees a known host gone, reads it as a Forget and bumps the generation:
 * the round's result is dropped, its memory stays empty, and a list has no group to draw. Last, the window reads the store as it is now.
 */
async function putBack(
  accounts: Doors['accounts'],
  sessions: Doors['sessions'],
  before: Awaited<ReturnType<Doors['sessions']['stored']>>,
  terminals: readonly vscode.Terminal[],
): Promise<void> {
  await closeTheTab();
  await closedAll(terminals);
  await until(() => !accounts.running(), 'the round of the scenario did not end').catch(() => undefined);
  accounts.replaceCall(undefined);
  accounts.replaceWsl(undefined);
  await sessions.restore(before);
  await seesTheStore(accounts);
  await until(() => !accounts.running(), 'a round was still running after the profile was put back').catch(() => undefined);
}

/** A tab this scenario opened does not stay open for the scenarios after it (a live webview slows every later one down). */
async function closeTheTab(): Promise<void> {
  for (const tab of vscode.window.tabGroups.all.flatMap((group) => group.tabs).filter((one) => one.label === TAB_LABEL)) {
    await vscode.window.tabGroups.close(tab);
  }
}

/**
 * The window's round reads the permission when something asks it to, and it starts a round at once only on an EDGE: not-given, then given. A raw
 * `restore` sends the change signal, but the window reads the store only after its own awaits; a scenario that gives the permission at once after a restore
 * can find the grant before the window saw the withdrawal, and then there is no edge and no round. A round asked for here with no permission answers nothing and
 * makes the window read the store as it is.
 */
async function seesTheStore(accounts: Doors['accounts']): Promise<void> {
  await accounts.runRoundNow('refresh');
}

export async function theAccountsRoundRunsOnlyUnderThePermission(): Promise<void> {
  const { accounts, sessions } = await doorsOf();
  const before = await sessions.found();
  const calls: string[] = [];
  accounts.replaceCall(async (host, mode): Promise<RemoteRun> => {
    calls.push(`${host} ${mode}`);

    return { kind: 'answered', code: 0, stdout: '' };
  });
  const names = [`Creds: ${HOST_A} / s1`, `Creds: ${HOST_A} / s2`, `Creds: ${HOST_B} / s1`, 'Creds: wsl / s1'];
  const terminals = names.map((name) => vscode.window.createTerminal({ name }));
  try {
    await until(() => names.every((name) => vscode.window.terminals.some((one) => one.name === name)), 'the four terminals did not open');
    if (typeof (await sessions.permission()) === 'object') {
      await sessions.withdraw();
    }

    for (const trigger of ['timer', 'refresh', 'open'] as const) {
      assert.equal(await accounts.runRoundNow(trigger), undefined, `a ${trigger} round ran with no permission`);
    }
    assert.ok((await vscode.commands.getCommands(true)).includes('coai.terminalAccounts'), 'coai.terminalAccounts is not a registered command');
    assert.deepEqual(calls, [], 'a host was called with no permission');
    assert.deepEqual([...accounts.memoryHosts()], [], 'the round remembered a host with no permission');
    assert.equal(await accounts.armed(), false, 'with an eligible terminal open the timer would be armed with no permission');

    assert.equal((await sessions.allow()).kind, 'given', 'the permission was not given through the keeper');
    await until(() => calls.length >= 2, 'the Allow did not start a round');
    await until(() => accounts.memoryHosts().length === 2, 'the round did not remember its two hosts');

    assert.deepEqual([...calls].sort(byCodeUnit), [`${HOST_A} no-claude-usage`, `${HOST_B} no-claude-usage`], 'the first round did not call each host once, and none else (wsl is never called)');
  } finally {
    await putBack(accounts, sessions, before, terminals);
  }
}

/**
 * E2S3-H1 of the accounts plan (E2.S3): the icon opens ONE tab and a second press shows the same one; with the call replaced through the test door
 * and the permission given through the keeper, two terminals of two hosts are one call each, and the model the tab holds has both blocks. The permission
 * is given BEFORE the press so the icon asks no question here (a modal has nobody to answer it); the first-press question is `askPermissionFirst`'s own test.
 * The profile is put back as it was found. CI's real-editor job runs it.
 */
export async function theIconOpensOneTabAndItsModelHoldsBothHosts(): Promise<void> {
  const { accounts, sessions } = await doorsOf();
  const before = await sessions.found();
  const calls: string[] = [];
  accounts.replaceCall(async (host, mode): Promise<RemoteRun> => {
    calls.push(`${host} ${mode}`);

    return { kind: 'answered', code: 0, stdout: '' };
  });
  const names = [`Creds: ${HOST_A} / s1`, `Creds: ${HOST_B} / s1`];
  const terminals = names.map((name) => vscode.window.createTerminal({ name }));
  try {
    await seesTheStore(accounts);
    await until(() => names.every((name) => vscode.window.terminals.some((one) => one.name === name)), 'the two terminals did not open');
    assert.equal(accounts.tabOpen(), false, 'a tab was open before the icon was pressed');
    assert.equal((await sessions.allow()).kind, 'given', 'the permission was not given through the keeper');
    await until(() => calls.length >= 2, 'the Allow did not start a round');
    await until(() => accounts.memoryHosts().length === 2, 'the round did not remember its two hosts');

    await vscode.commands.executeCommand('coai.terminalAccounts');
    await until(() => accounts.tabOpen(), 'the icon did not open the tab');
    await vscode.commands.executeCommand('coai.terminalAccounts');
    await until(() => (accounts.lastModel()?.blocks.length ?? 0) === 2, 'the tab does not hold both hosts');

    assert.deepEqual(accounts.lastModel()?.blocks.map((block) => block.host), [HOST_A, HOST_B], 'the blocks of the model are not the two hosts, in code-unit order');
    assert.deepEqual([...calls].sort(byCodeUnit), [`${HOST_A} no-claude-usage`, `${HOST_B} no-claude-usage`], 'each host was not called exactly once');
    assert.equal(vscode.window.tabGroups.all.flatMap((group) => group.tabs).filter((tab) => tab.label === TAB_LABEL).length, 1, 'a second press opened a second tab');
  } finally {
    await putBack(accounts, sessions, before, terminals);
  }
}

/** What a fake `wsl.exe` prints for a list: UTF-16LE, as the launcher decodes it. */
const listText = (...names: readonly string[]): WslRun => ({ kind: 'answered', code: 0, stdout: Buffer.from(`${names.join('\r\n')}\r\n`, 'utf16le').toString('utf8') });

/** A PC of two distros, one of them stopped: the running one has root and two users; every account call answers a good reply. */
const FAKE_WSL: WslPort = {
  list: (running) => Promise.resolve(running ? listText('Ubuntu') : listText('Ubuntu', 'Debian')),
  users: () => Promise.resolve({ kind: 'answered', code: 0, stdout: 'COAI-USERS 1\nCOAI-USER root 0\nCOAI-USER alice 1000\nCOAI-USER bob 1001\nCOAI-USERS-END\n' }),
  accounts: () => Promise.resolve({ kind: 'answered', code: 0, stdout: GOOD }),
};

/**
 * E3S3-H1 of the accounts plan (E3.S3): one `Creds: wsl / s1` terminal, the WSL port replaced through the test door (so no `wsl.exe` starts), two distros of
 * which one is stopped, root and two users: the tab's model holds the `wsl` block with the line of the stopped distro and the three places, each by its key.
 * The permission is given through the keeper first. The profile is put back as it was found. CI's real-editor job runs it.
 */
export async function theWslPlacesAreInTheTabsModel(): Promise<void> {
  const { accounts, sessions } = await doorsOf();
  const before = await sessions.found();
  accounts.replaceCall(async (): Promise<RemoteRun> => ({ kind: 'answered', code: 0, stdout: '' }));
  accounts.replaceWsl(FAKE_WSL);
  const name = 'Creds: wsl / s1';
  const terminal = vscode.window.createTerminal({ name });
  try {
    await seesTheStore(accounts);
    await until(() => vscode.window.terminals.some((one) => one.name === name), 'the terminal did not open');
    assert.equal((await sessions.allow()).kind, 'given', 'the permission was not given through the keeper');
    await until(() => accounts.memoryHosts().filter((key) => key.startsWith('wsl:')).length === 3, 'the round did not remember the three places');
    await vscode.commands.executeCommand('coai.terminalAccounts');
    // The line of the stopped distro is set after the users of the running one are read, so the model is complete when the round has ended, not when the third place landed.
    await until(() => (accounts.lastModel()?.blocks.length ?? 0) === 4 && accounts.lastModel()?.toolbar.round.kind === 'ended', 'the tab does not hold the wsl block and the three places of a round that ended');

    const model = accounts.lastModel();
    assert.deepEqual(model?.blocks.map((block) => block.host), ['wsl', 'wsl:Ubuntu/alice', 'wsl:Ubuntu/bob', 'wsl:Ubuntu/root']);
    assert.deepEqual(model?.blocks.map((block) => block.shown), ['wsl', 'Ubuntu · alice', 'Ubuntu · bob', 'Ubuntu · root']);
    assert.deepEqual(model?.blocks[0]?.wsl?.distros.map((one) => `${one.name}: ${one.said}`), ['Ubuntu: 3 users', 'Debian: not running, so not read']);
  } finally {
    await putBack(accounts, sessions, before, [terminal]);
  }
}

const pauseFor = (ms: number): Promise<void> => new Promise((resolve) => { setTimeout(resolve, ms); });

/**
 * THE TIMING THAT MAKES THESE SCENARIOS PROVE THE FILE EVENT. Turning the watch on nudges the one look (`remoteHostsLook.ts`): a look 1 s later and one more
 * 5 s after that. If another window wrote inside those 6 s, the look of the start could show the change with no file event ever arriving, and a broken
 * watcher would pass. So a scenario turns the watch on, waits until BOTH looks of the start have run (`START_LOOKS_MS`, then the door's counter of looks is
 * asked for them), and only then lets the other window write. Nothing is pending after that: the focus hook is off in test mode, no own write is under way,
 * and a burst ends after its second look. So the one thing that can make the tab change within `LOOK_WITHIN_MS` is the report of the file event, followed by
 * its look 1 s later; no other look can come in that time. The counter is read again after the change: a look that was counted after the write is the one the
 * event made.
 */
const START_LOOKS_MS = 7_500;

/** After the write: the look 1 s after the event, the editor's own delay of a file event, and a read of the folder. Well under the 6 s of a start. */
const LOOK_WITHIN_MS = 3_000;

/** Turns the real watch on and waits until the two looks of the start have run. Returns how many looks the window had made by then. */
async function watchedAndQuiet(sessions: Doors['sessions']): Promise<number> {
  const first = sessions.looks();
  sessions.watchFolder(true);
  await pauseFor(START_LOOKS_MS);
  const made = sessions.looks();
  assert.ok(made - first >= 2, `the start of the watch made ${made - first} look(s), not the two of a burst; the scenario would prove nothing`);

  return made;
}

/**
 * F1-H1 of `todo/PLAN_accounts_tab_follow_ups_after_r12.md`: the tab of this window follows a withdrawal written by ANOTHER window, with the real watch of
 * the editor. The permission is given, a round ran, the tab is open and the watch is on (it is off in test mode until a scenario asks). Then another window
 * (a second keeper over the same folder, whose change signal goes to nobody here) withdraws: within 3 s the model of the tab says `none` and the timer
 * would no longer be armed. The watch is turned off before the profile is put back. Red without the watch: nothing in this window tells it of the write.
 * CI's real-editor job runs it; it cannot start on a machine without a display.
 */
export async function aWithdrawalOfAnotherWindowReachesTheOpenTab(): Promise<void> {
  const { accounts, sessions } = await doorsOf();
  const before = await sessions.found();
  accounts.replaceCall(async (): Promise<RemoteRun> => ({ kind: 'answered', code: 0, stdout: '' }));
  const name = `Creds: ${HOST_A} / s1`;
  const terminal = vscode.window.createTerminal({ name });
  try {
    await seesTheStore(accounts);
    await until(() => vscode.window.terminals.some((one) => one.name === name), 'the terminal did not open');
    assert.equal((await sessions.allow()).kind, 'given', 'the permission was not given through the keeper');
    await until(() => accounts.memoryHosts().length === 1, 'the round did not remember its host');
    await until(() => !accounts.running(), 'the round of the Allow did not end');
    await vscode.commands.executeCommand('coai.terminalAccounts');
    await until(() => accounts.lastModel()?.permission.kind === 'given', 'the tab does not show the permission');
    assert.equal(await accounts.armed(), true, 'with the permission and an eligible terminal the timer would be armed, so "not armed" below proves nothing');

    const quiet = await watchedAndQuiet(sessions);
    assert.equal(await sessions.anotherWindow().withdraw(), 'withdrawn', 'the other window did not withdraw');

    await until(() => accounts.lastModel()?.permission.kind === 'none', 'the tab did not follow the withdrawal of another window', LOOK_WITHIN_MS);
    assert.ok(sessions.looks() > quiet, 'the tab changed with no look after the write: the change did not come through the watch');
    assert.equal(await accounts.armed(), false, 'the round of this window was left armed after the permission was withdrawn in another window');
  } finally {
    sessions.watchFolder(false);
    await putBack(accounts, sessions, before, [terminal]);
  }
}

/**
 * F1-H2: the measurement of 3.6. The same as F1-H1, with the hosts folder REMOVED before the watch starts, and an *Allow* of another window as the change
 * (with the folder gone the grant is gone too, so there is no withdrawal to give). The window is blank first (`restore`), so no copy of its own can make the
 * folder again; the tab is open with no permission; the folder goes; the watch starts; another window gives the permission, which makes the folder again
 * through its one maker. If the tab says `given` within 3 s, a watch under the parent sees a folder that did not exist when it started. If it does not,
 * the rule of 3.6 applies: `bindRemoteSessions` makes the folder first through `remoteRefusalsDisk.ts`'s maker. CI's real-editor job answers it.
 */
export async function aWriteIntoAFolderMadeAfterTheWatchStartedReachesTheOpenTab(): Promise<void> {
  const { accounts, sessions } = await doorsOf();
  const before = await sessions.found();
  accounts.replaceCall(async (): Promise<RemoteRun> => ({ kind: 'answered', code: 0, stdout: '' }));
  // The first press of the icon asks the one question when there is no permission; nobody can answer a modal here.
  sessions.replaceQuestion(async () => false);
  const name = `Creds: ${HOST_A} / s1`;
  const terminal = vscode.window.createTerminal({ name });
  try {
    await sessions.restore({ list: undefined, row: undefined, file: undefined, withdrawn: [] });
    await until(() => vscode.window.terminals.some((one) => one.name === name), 'the terminal did not open');
    await vscode.commands.executeCommand('coai.terminalAccounts');
    await until(() => accounts.lastModel()?.permission.kind === 'none', 'the tab does not show "no permission"');
    await pauseFor(1_000);

    await sessions.removeFolder();
    const quiet = await watchedAndQuiet(sessions);
    assert.equal((await sessions.anotherWindow().allow()).kind, 'given', 'the other window did not give the permission');

    await until(() => accounts.lastModel()?.permission.kind === 'given', 'the tab did not follow a write into a folder that did not exist when the watch started', LOOK_WITHIN_MS);
    assert.ok(sessions.looks() > quiet, 'the tab changed with no look after the write: the change did not come through the watch');
  } finally {
    sessions.watchFolder(false);
    sessions.replaceQuestion(undefined);
    // The folder is made again by the one maker, so the restore below finds it.
    await sessions.anotherWindow().allow().catch(() => undefined);
    await putBack(accounts, sessions, before, [terminal]);
  }
}
