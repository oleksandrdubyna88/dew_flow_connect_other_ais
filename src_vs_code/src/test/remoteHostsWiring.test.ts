import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import * as fs from 'node:fs';
import * as path from 'node:path';
import { test } from 'node:test';
import { HOSTS_SAID, notKeptSaid } from '../remoteHostsSaid';
import type { Committed, HostStanding } from '../remoteHosts';
import { buttonsOf, changeOfButton, dayOf } from '../remoteHosts';
import { bodyOf, sourceFiles, sourceOf } from './sourceReading';

/**
 * The host half is wired as written (E1.S1, A1-T2, A1-T5, A1-T14, A1-T18): source scans of the code that imports `vscode`, each with a
 * companion that finds the sanctioned site, so a scan that reads nothing is red. Where there is no program to run, a source
 * assertion is legitimate (a literal, a call site).
 */

const host = sourceOf('remoteSessionHost.ts');
const all = sourceFiles().map((file) => ({ file, text: sourceOf(file) }));
const countIn = (text: string, pattern: RegExp): number => [...text.matchAll(pattern)].length;
const filesWith = (pattern: RegExp): readonly string[] => all.filter((one) => pattern.test(one.text)).map((one) => one.file);

test('A1-T2: one function decides, and one writes', () => {
  assert.deepEqual(filesWith(/\bTERMINAL_HOSTS_KEY\b/u), ['extension.ts', 'remoteSessionHost.ts'].filter((file) => filesWith(/\bTERMINAL_HOSTS_KEY\b/u).includes(file)), 'the hosts key is named outside the host file');
  assert.ok(countIn(host, /TERMINAL_HOSTS_KEY/gu) >= 3, 'companion: the scan finds the key in the host file');
  assert.deepEqual(filesWith(/'coai\.terminalHosts'/u), ['remoteSessionHost.ts'], 'the literal key is in more than one file');
  assert.deepEqual([...filesWith(/\bconsentOf\(/u)].sort(), ['remoteHosts.ts', 'remoteKeeper.ts'], 'a second place decides whether a host may be read');
  assert.deepEqual(filesWith(/refused\.json/u), ['remoteSessionHost.ts'], 'the refusals file is named outside the host file');
  assert.equal(countIn(host, /'refused\.json'/gu), 1);
  assert.deepEqual(filesWith(/\.update\(\s*(?:TERMINAL_HOSTS_KEY|this\.seams\.key)\b/u), ['remoteSessionHost.ts'], 'a second writer of the list beside commit and the test door');
});

test('A1-T5: no list is exported to write, and the file has no content writer', () => {
  assert.deepEqual(filesWith(/export (?:function|const) (?:withAnswer|withoutHost|answersOf)\b/u), [], 'a function that takes a list to write is exported');
  assert.deepEqual(filesWith(/writeFileAtomically\(/u).filter((file) => file.startsWith('remoteRefusals')), ['remoteRefusalsDisk.ts'], 'the refusals path is written outside its one disk');
});

test('A1-T14: the words are the spec\'s, and the codes are literals of the host file', () => {
  assert.equal(HOSTS_SAID.title('h'), 'Read the host “h” over ssh, or not?');
  assert.equal(HOSTS_SAID.notSaved('h'), 'Your answer for “h” could not be saved, so the host is still not read and nothing was read. Answer again in a moment.');
  assert.equal(HOSTS_SAID.unkeptHost('h', 'busy', 'WSL: Ubuntu'), 'Your “Not this host” for “h” is not saved yet (another window is writing). No window of this side (WSL: Ubuntu) reads a host over ssh until it is. Each window tries again by itself.');
  assert.equal(HOSTS_SAID.unkeptStop('elsewhere', 'Linux'), 'The stop of the accounts round is not saved yet (another window of this side could not save it). No window of this side (Linux) reads a host over ssh until it is. Each window tries again by itself.');
  assert.equal(dayOf(new Date(2026, 10, 24, 12).toISOString()), '2026-11-24');
  assert.ok(host.indexOf('Read the Claude session on') < 0, 'the question still says “Read the Claude session on …”');
  for (const code of ['read-accounts-permission', 'accounts-permission-not-kept', 'change-remote-host-answer', 'no-remote-host-asked', 'remote-host-refusal-not-kept']) {
    assert.equal(countIn(host, new RegExp(`code: '${code}'`, 'gu')), 1, `the code ${code} is not a literal of the host file exactly once`);
  }
  assert.deepEqual(filesWith(/mend-remote-hosts|remote-hosts-damaged|remote-host-refusal-restored/u), [], 'a code that does not exist is named');
  for (const text of [HOSTS_SAID.cureMarked, HOSTS_SAID.cureUnmarked, HOSTS_SAID.cureTorn, HOSTS_SAID.unkeptHost('h', 'disk', 'Linux'), HOSTS_SAID.unkeptWithdrawal('disk'), HOSTS_SAID.cureWithdrawal, HOSTS_SAID.cureWithdrawalBusy]) {
    assert.ok(!/[\\/]/u.test(text.replace(/CoAI: hosts read over ssh|“Not this host”|“Save now”/gu, '')), `a path separator is in a notice text: ${text}`);
  }
});

test('E2S1-T9 (the scan): one reader of the grant and of the withdrawal files, one door, no caller of a retired door', () => {
  const callers = filesWith(/import[^;]*\binForce\b[^;]*from '\.\/remotePermission'/u);
  assert.ok(callers.length > 0, 'companion: the scan found no call of inForce, so it proves nothing');
  assert.ok(callers.every((file) => file.startsWith('remoteKeeper') || file.startsWith('remoteRefusals')), `inForce( is called outside the keeper and the refusals: ${callers.join(', ')}`);
  assert.deepEqual(filesWith(/\bfile\.grant\b|\['grant'\]/u), ['remotePermission.ts'], 'the key grant is read outside remotePermission.ts');
  assert.deepEqual(filesWith(/\{ grant: \{/u), ['remoteRefusals.ts'], 'the grant is written outside the refusals merger');
  assert.deepEqual(filesWith(/'withdrawn-'/u), ['remoteSessionHost.ts'], 'the prefix of a withdrawal file is spelled outside the host half, or not there');
  assert.equal(countIn(host, /WITHDRAWN_PREFIX = 'withdrawn-'/gu), 1);
  const retired = filesWith(/\b(?:keeper|sessions)\.(?:admit|consent)\(|\badmitHost\b|\baskHost\b|\baskQuestion\b|read-remote-session/u);
  assert.deepEqual(retired, [], `a retired door is still named: ${retired.join(', ')}`);
  const allowing = filesWith(/\b(?:keeper|sessions\.keeper)\.allow\(/u).filter((file) => file !== 'remoteKeeper.ts');
  assert.deepEqual(allowing, ['remoteSessionHost.ts'], 'keeper.allow( is called outside the binding of the asker and the test door');
  assert.equal(countIn(host, /keeper\.allow\(/gu), 2, 'companion: the binding of permissionAsker and testDoorOf are the two callers');
  assert.deepEqual(filesWith(/\bnotifyAndAsk\([^)]*read-accounts-permission|code: 'read-accounts-permission'/u), ['remoteSessionHost.ts']);
  // a tick and the keeper never ask: no seam of either holds a way to raise the question
  for (const file of ['remoteAccountsRound.ts', 'remoteAccountsDriver.ts', 'remoteKeeper.ts', 'remoteKeeperDoor.ts']) {
    assert.ok(!/\braise\b|askPermission|permissionAsker/u.test(sourceOf(file)), `${file} can reach the question`);
  }
  // the tab's host reaches the question only by a person's press (E2.S3): never the asker itself, and never a raise of its own
  assert.ok(!/\braise\b|permissionAsker/u.test(sourceOf('remoteAccountsHost.ts')), 'the accounts host builds or raises the question itself');
});

test('E2S1-T14 (the host): the one question is the modal of W14 with its two buttons, and the retired per-host question is in no source file and no census', () => {
  const question = host.slice(host.indexOf('const raisePermission'), host.indexOf('interface Choice'));
  assert.ok(question.includes("code: 'read-accounts-permission'") && question.includes('modal: true') && question.includes("class: 'confirmation'"), 'the question is not a modal confirmation with its code');
  assert.ok(question.includes('title: HOSTS_SAID.permissionTitle') && question.includes('detail: HOSTS_SAID.permissionDetail(sideLabel())'), 'the question does not say W14');
  assert.ok(question.includes('actions: [ALLOW_READING, NOT_NOW]'), 'the question has other buttons than the two');
  assert.equal(countIn(host, /const ALLOW_READING = 'Allow reading'/gu) + countIn(host, /const NOT_NOW = 'Not now'/gu), 2);
  assert.deepEqual(filesWith(/read-remote-session/u), [], 'the retired code is still a source');
  const census = JSON.parse(fs.readFileSync(path.join(__dirname, '..', '..', 'notification-sites.json'), 'utf8')) as { codes: readonly string[] };
  assert.ok(!census.codes.includes('read-remote-session') && census.codes.includes('read-accounts-permission') && census.codes.includes('accounts-permission-not-kept'));
});

test('E2S1-T17 (the scan): the setting is gone — the key’s text is in no source file at all, and nobody reads it', () => {
  assert.deepEqual([...filesWith(/terminalAccountsAllowNewHosts/u)], [], 'the key is named in a source file: the help, W10 and the bridge lines are gone');
  assert.deepEqual(filesWith(/getConfiguration\([^)]*\)[^;]*terminalAccounts|ALLOW_NEW_HOSTS_KEY|allowNewHostsFrom|allowsNewHosts|ignoredLayerFor/u), [], 'a source still reads the setting');
  assert.deepEqual(filesWith(/\$\{KEY\}|const KEY = /u).filter((file) => file === 'remoteHostsSaid.ts'), [], 'the constant KEY of W10 is still there');
});

test('E2S1-T18 (the scan): retired code stays gone', () => {
  assert.deepEqual(filesWith(/\bAUTOMATIC_ALLOW\b|\bautoCounts\b|\bAutomaticAllow\b/u), [], 'the automatic allow is still named');
  assert.deepEqual([...filesWith(/\ballowNew\b/u)], [], 'allowNew is still named: the bridge lines went with the QuickPick');
  assert.ok(/how: 'auto'|how === 'auto'|how !== 'auto'/u.test(sourceOf('remoteHosts.ts')), 'the parser no longer reads how: auto, so a list that holds one would be damaged');
});

const U = '2026-11-24T10:00:00.000Z';
const SIDE = (side: string): string => `A “Not this host” is kept on the side of this machine where you gave it — ${side}. “Read this host again” in any window of that side lifts it. If the host is still not read a moment later, another window had not caught up yet: choose it once more. On another side (Windows, a WSL distro, a remote machine) choose it there.`;
const NOT = '“Not this host” stops every ssh call of CoAI to this host, from the accounts round and from the chat doors.';
const AGAIN = '“Read this host again” removes your “Not this host”: the host is then read under the permission like any other.';
const FORGET = '“Forget” removes the stored older answer. It changes nothing about what is read.';
const stands = (answer: 'yes' | 'no', how: 'person' | 'auto', permitted: boolean) => ({ standing: { host: 'h', answer, how, askedUtc: U } as HostStanding, permitted });

test('E2S1-T14/T15: every word W1 to W18 equals the text of the spec', () => {
  assert.equal(HOSTS_SAID.title('h'), 'Read the host “h” over ssh, or not?');
  // W3: the standing, an older yes row, one sentence for each button offered, the side
  assert.equal(HOSTS_SAID.changeDetail(stands('no', 'person', true), ['read-again'], 'Windows'), `Your answer now: Not this host, given ${U}. ${AGAIN} ${SIDE('Windows')}`);
  assert.equal(HOSTS_SAID.changeDetail({ standing: undefined, permitted: true }, ['not-this-host'], 'Linux'), `This host is read under your permission. ${NOT} ${SIDE('Linux')}`);
  assert.equal(HOSTS_SAID.changeDetail({ standing: undefined, permitted: false }, ['not-this-host'], 'Linux'), `This host is not read: there is no permission to read hosts. ${NOT} ${SIDE('Linux')}`);
  assert.equal(HOSTS_SAID.changeDetail(stands('yes', 'person', true), ['not-this-host', 'forget'], 'WSL: Ubuntu'), `This host is read under your permission. An answer “Read” of an earlier version is stored (given ${U}); it is not used any more. ${NOT} ${FORGET} ${SIDE('WSL: Ubuntu')}`);
  assert.equal(HOSTS_SAID.rowDescription(true, true), 'not read: “Not this host”');
  assert.equal(HOSTS_SAID.rowDescription(false, true), 'read under the permission');
  assert.equal(HOSTS_SAID.rowDescription(false, false), 'not read: no permission');
  assert.equal(HOSTS_SAID.rowDetail(stands('no', 'person', true).standing), `given ${U}`);
  assert.equal(HOSTS_SAID.rowDetail(stands('yes', 'person', true).standing), 'an older “Read” answer is stored and not used');
  assert.equal(HOSTS_SAID.rowDetail(stands('yes', 'auto', true).standing), 'an automatic entry of a test build is stored and not used');
  assert.equal(HOSTS_SAID.noAnswerReadable, 'no answer can be read for this host');
  assert.equal(HOSTS_SAID.cannotRead, 'The list of hosts read over ssh cannot be read, so nothing was read. Run CoAI: hosts read over ssh and choose “Not this host” or “Read this host again” for a host there: your answer repairs the list.');
  assert.equal(HOSTS_SAID.fullOfRefusals('h'), 'The list of hosts read over ssh holds 100 hosts you refused, which is all it keeps, so your answer for “h” was not kept and nothing was read. Forget one of them in CoAI: hosts read over ssh, then answer again.');
  assert.equal(HOSTS_SAID.damagedList(3, 1, 2), 'The list of hosts read over ssh is damaged, so no host is read by itself until it is repaired. 3 answers can still be read, 1 of them “Not this host”. 2 entries cannot be read, and one of them may have been a “Not this host”. Your answer here repairs the list: the answers that can be read are kept, and the entries that cannot are dropped. A host of a dropped entry has no answer afterwards and is read under the permission like any other host. Look through the list afterwards.');
  assert.equal(HOSTS_SAID.damagedFile('Linux', 4), 'The file of hosts you refused on this side (Linux) cannot be read, so no host is read from this side until it is repaired. 4 “Not this host” can still be read and are kept. A “Not this host” that was kept only in the file may be lost, and so may a stop of the accounts round. Your answer here writes the file again, with the accounts round STOPPED and with no permission to read: look through CoAI: hosts read over ssh, choose “Allow reading…” there, then start the round in AI accounts and usage.');
  const whys = { busy: 'another window is writing', disk: 'the disk refused the write', lost: 'the write did not stay', elsewhere: 'another window of this side could not save it' } as const;
  for (const [why, phrase] of Object.entries(whys)) {
    const key = why as keyof typeof whys;
    assert.equal(HOSTS_SAID.unkeptHost('h', key, 'Linux'), `Your “Not this host” for “h” is not saved yet (${phrase}). No window of this side (Linux) reads a host over ssh until it is. Each window tries again by itself.`);
    assert.equal(HOSTS_SAID.unkeptStop(key, 'Linux'), `The stop of the accounts round is not saved yet (${phrase}). No window of this side (Linux) reads a host over ssh until it is. Each window tries again by itself.`);
    assert.equal(HOSTS_SAID.unkeptWithdrawal(key), `Your withdrawal of the permission is not saved yet (${phrase}). This window reads no host until it is; the other windows stop when the shared state reaches them.`);
  }
  assert.equal(HOSTS_SAID.unkeptHost('h', 'disk', 'Linux', false), 'Your “Not this host” for “h” is not saved yet (the disk refused the write). This window reads no host over ssh until it is. Each window tries again by itself.');
  assert.equal(HOSTS_SAID.cureWithdrawal, '“Save now” writes it at once. Until then only this window and the shared state hold it: keep this window open, and check that the extension’s storage folder can be written.');
  assert.equal(HOSTS_SAID.cureWithdrawalBusy, '“Save now” takes the hosts file over from a window that hangs and checks your withdrawal. Keep this window open until then.');
  assert.equal(HOSTS_SAID.cureMarked, '“Save now” writes it at once, also when another window holds the file and does not finish. If it still cannot be saved, check that the extension’s storage folder can be written.');
  assert.equal(HOSTS_SAID.cureUnmarked, 'Only THIS window knows your answer: the disk refused the note that tells the other windows. Keep this window open, and check that the extension’s storage folder can be written. Other windows of this side may still read hosts.');
  assert.equal(HOSTS_SAID.cureTorn, 'A note that could not be read was removed. It may have held a “Not this host” or a stop, so the accounts round is now stopped: look through CoAI: hosts read over ssh, then start the round.');
  assert.equal(HOSTS_SAID.rowDamagedList, 'the list of hosts cannot be read, so this host is not read. Choose “Not this host” or “Read this host again” for it: that repairs the list.');
  assert.equal(HOSTS_SAID.rowDamagedFile, 'the file of refused hosts cannot be read, so this host is not read. Choose “Not this host” or “Read this host again” for it: that repairs the file, leaves the round stopped and leaves no permission.');
  const waiting = 'A “Not this host”, a stop or a withdrawal is not saved yet on this side, so nothing was read. Choose “Save now” — the first row of CoAI: hosts read over ssh.';
  assert.equal(HOSTS_SAID.waiting, waiting);
  assert.equal(HOSTS_SAID.rowWaiting, waiting);
  assert.equal(HOSTS_SAID.startDamaged, 'The accounts round cannot be started: the file of refused hosts cannot be read. Answer for a host in CoAI: hosts read over ssh first.');
  assert.equal(HOSTS_SAID.startUnwritten, 'The start could not be saved, so the accounts round is still stopped. Choose this row again in a moment.');
  assert.equal(HOSTS_SAID.stoppedElsewhere, 'The accounts round is stopped. Choose this row to start it.');
  // W14
  assert.equal(HOSTS_SAID.permissionTitle, 'Allow CoAI to read the hosts of your Creds terminals?');
  assert.equal(HOSTS_SAID.permissionDetail('Windows'), '“Allow reading” lets CoAI read every host of an open “Creds: <host> / <session>” terminal with no further question — the ones open now and the ones you open later. It logs in over ssh with your own keys every 10 minutes while one is open. In a Windows window with a “Creds: wsl / …” terminal it also reads every Linux user of each running WSL distro, root too; on a distro with systemd this opens a login session that runs the user’s profile. It reads which of Claude Code, Codex and Antigravity are there, their accounts and usage; claude, codex (as “codex app-server”) and agy, as found there, are started (root’s as root). Codex and Antigravity each call their own vendor’s server with their own sign-in. One line of agy’s own log is read. Claude Code rewrites its cache files. Take or add the question reads that terminal’s Claude session. CoAI itself installs and writes nothing there. To stop: “Not this host”, “Stop the round”, or “Withdraw the permission” for all reads. The permission is for Windows only; another side asks its own.');
  // W14, the feature review of 2026-12-01: a NEW grant is told that Codex is started too, that Codex and Antigravity each call their own vendor, and that one line of agy's log is read
  const said = HOSTS_SAID.permissionDetail('Windows');
  for (const part of ['codex (as “codex app-server”)', 'root’s as root', 'Codex and Antigravity each call their own vendor’s server with their own sign-in', 'One line of agy’s own log is read']) {
    assert.ok(said.includes(part), `the permission text does not say: ${part}`);
  }
  assert.ok(!said.includes('claude and agy, as found there'), 'the old text, which left Codex out, is still there');
  // W15, W16, W17, W18
  assert.equal(HOSTS_SAID.notNow, 'Nothing was read: CoAI has no permission to read hosts. Press again and choose “Allow reading”.');
  assert.equal(HOSTS_SAID.permissionGiven, 'The permission is given. Press again to read.');
  assert.equal(HOSTS_SAID.withdrawnMeanwhile, 'The permission to read hosts was withdrawn meanwhile, so the rest was not read.');
  assert.equal(HOSTS_SAID.allowNotKept({ kind: 'unwritten', why: 'busy' }), 'The permission could not be saved (another window is writing), so nothing changed and nothing is read. Choose “Allow reading” again in a moment. If another window hangs, “Save now” takes the file over; then choose “Allow reading” again.');
  for (const why of ['disk', 'lost'] as const) {
    assert.equal(HOSTS_SAID.allowNotKept({ kind: 'unwritten', why }), `The permission could not be saved (${whys[why]}), so nothing changed and nothing is read. Choose “Allow reading” again in a moment. Check that the extension’s storage folder can be written; “Save now” tries what waits.`);
  }
  assert.equal(HOSTS_SAID.allowNotKept({ kind: 'withdrawn' }), 'The permission was withdrawn while it was being saved, so nothing is read. Choose “Allow reading” again if you want it.');
  assert.equal(HOSTS_SAID.allowNotKept({ kind: 'damaged' }), HOSTS_SAID.cannotRead);
  assert.equal(HOSTS_SAID.withdrew, 'The permission is withdrawn: CoAI reads no host. Every side of this machine stops at its next read; “Allow reading” on a side allows that side again.');
  assert.deepEqual(HOSTS_SAID.permissionRow('none'), { label: 'Allow reading…', description: 'no permission yet: nothing is read' });
  assert.deepEqual(HOSTS_SAID.permissionRow({ given: U }), { label: 'Withdraw the permission', description: `given ${U}: every host of your Creds terminals is read, but the ones you refused` });
  assert.deepEqual(HOSTS_SAID.permissionRow('waiting'), { label: 'Save now', description: 'a “Not this host”, a stop or a withdrawal is not saved yet on this side, so nothing is read' });
  assert.deepEqual(HOSTS_SAID.permissionRow('damaged'), { label: 'The list or the file of hosts cannot be read', description: 'nothing is read. Choose a host below and answer for it: that repairs it. If no host is listed, open a “Creds: <host> / <session>” terminal and run this again.' });
  assert.ok(!("ignoredWorkspace" in HOSTS_SAID) && !("ignoredFolder" in HOSTS_SAID), "W10 is deleted with its row");
});

test('E2S1-T15: the buttons of the change question, by state — each only where it does something, no "Read", and the change each sends', () => {
  const refused = stands('no', 'person', true).standing;
  const storedYes = stands('yes', 'person', true).standing;
  assert.deepEqual(buttonsOf(refused, true, false), ['read-again']);
  assert.deepEqual(buttonsOf(storedYes, false, false), ['not-this-host', 'forget']);
  assert.deepEqual(buttonsOf(undefined, false, false), ['not-this-host']);
  assert.deepEqual(buttonsOf(undefined, false, true), ['not-this-host', 'read-again']);
  assert.deepEqual(buttonsOf(refused, true, true), ['not-this-host', 'read-again'], 'over damage the two answers a host whose standing cannot be read can have');
  assert.deepEqual(changeOfButton('read-again', 'h', false), { kind: 'forget', host: 'h' });
  assert.deepEqual(changeOfButton('forget', 'h', false), { kind: 'forget', host: 'h' });
  assert.deepEqual(changeOfButton('not-this-host', 'h', false), { kind: 'person', host: 'h', answer: 'no' });
  assert.deepEqual(changeOfButton('not-this-host', 'h', true), { kind: 'mend', host: 'h', answer: 'no' });
  assert.deepEqual(changeOfButton('read-again', 'h', true), { kind: 'mend', host: 'h', answer: 'forget' });
  for (const standing of [undefined, refused, storedYes]) {
    for (const damaged of [false, true]) {
      for (const button of buttonsOf(standing, standing?.answer === 'no', damaged)) {
        const change = changeOfButton(button, 'h', damaged) as { answer?: string };
        assert.notEqual(change.answer, 'yes', 'a button sends a "yes"');
      }
    }
  }
  const host2 = sourceOf('remoteSessionHost.ts');
  assert.ok(!/'Read'|READ = /u.test(host2), 'a button Read is still named by the host');
});

test('A1-T18: the host half is wired as written', () => {
  assert.ok(!/setInterval\(/u.test(host), 'something here looks on a timer');
  assert.match(host, /registerCommand\('coai\.terminalHosts', \(\) =>/u, 'the handler of the command takes a parameter');
  assert.equal(countIn(host, /'person'\s*\)|take: 'person'/gu) === 0, true, 'the host passes the person take itself');
  assert.equal(countIn(host, /saveWaiting\(\)/gu) >= 1, true);
  // The list's choice binding in remoteAccountsHost.ts is the ONE call site of the accounts modules (E1.S4, A4-T20, in remoteAccountsList.test.ts); the round has none.
  for (const file of ['remoteAccountsRound.ts']) {
    assert.ok(!/saveWaiting\(/u.test(sourceOf(file)), `the round calls saveWaiting: ${file}`);
  }
  assert.equal(countIn(host, /kind: 'mend'/gu), 0, 'the host file builds a mend itself: the change a button sends is changeOfButton\'s');
  assert.equal(countIn(sourceOf('remoteHosts.ts'), /return \{ kind: 'mend', host, answer:/gu), 1, 'changeOfButton is not the one place a mend is built');
  // The hosts folder is named in ONE place, the chat registration (v2 E4); the old activation names it no more.
  assert.equal(countIn(sourceOf('../shell/modules/chat/register.ts'), /'terminal-hosts'/gu), 1);
  assert.equal(countIn(sourceOf('extension.ts'), /'terminal-hosts'/gu), 0, 'the old activation names the hosts folder again, beside the chat module');
  assert.equal(countIn(host, /MARKER_PREFIX = 'unsure-'/gu), 1);
  assert.deepEqual(filesWith(/claimFile\([^)]*'refused'|LOCK_ID = 'refused'/u), ['remoteRefusalsDisk.ts']);
  assert.deepEqual(filesWith(/take: 'person'|takenByPerson/u).filter((file) => file !== 'chatStoreLock.ts'), ['remoteKeeper.ts', 'remoteRefusals.ts', 'remoteRefusalsDisk.ts', 'remoteRefusalsPermit.ts', 'remoteRefusalsStore.ts']);
  assert.equal(countIn(host, /actions?: /gu) >= 1, true);
  assert.ok(!sourceOf('sideConfig.ts').includes('allowsNewHosts'), 'the setting\'s reader is still in sideConfig.ts');
});

test('A1-T14/B25/B27: the host raises the notice of an unsaved refusal, and the test door puts the file back', () => {
  assert.match(host, /unkept: \(host, why, marked\) => \{[\s\S]*?raiseUnkept\(live, host \?\? 'accounts-round'/u, 'the keeper\'s unkept seam does not raise the notice');
  const door = host.slice(host.indexOf('export const testDoorOf'));
  const files = host.slice(host.indexOf('async function restoreFiles'));
  assert.ok(files.includes('rm(join(folder, REFUSED_FILE)') && files.includes('writeFile(join(folder, REFUSED_FILE)'), 'restore does not put the refusals file back');
  const putBack = host.slice(host.indexOf('async function putBack('), host.indexOf('export const testDoorOf'));
  assert.match(putBack, /await state\.update\(TERMINAL_HOSTS_KEY, before\.list\);\n {2}await state\.update\(STATE_KEY, before\.row\);\n {2}await restoreFiles\(folder, before\);/u, 'restore does not put the list, the row and the files back in order');
  assert.ok(door.includes('await putBack(state, folder, before);') && door.includes('putBackUntilHeld('), 'restore does not put back with the one function, and read until the profile stands');
  const waits = [...door.matchAll(/await sessions\.keeper\.held\(\);/gu)].map((one) => one.index);
  assert.equal(waits.length, 2, 'restore does not wait for the keeper\'s queue both before its first write and before each write of the loop');
  const writes = [...door.matchAll(/await putBack\(state, folder, before\);/gu)].map((one) => one.index);
  assert.equal(writes.length, 2, 'restore does not put back in exactly two places (the first write and the loop)');
  assert.ok(waits.every((at, n) => at !== undefined && writes[n] !== undefined && at < (writes[n] as number)), 'restore writes before the keeper\'s queue is let finish');
  assert.ok(door.indexOf('signalChange?.()') > door.indexOf('putBackUntilHeld('), 'restore tells the listeners before the loop that can write again has settled');
  assert.ok(files.includes('MARKER_PREFIX') && files.includes('WITHDRAWN_PREFIX') && door.includes('forgetHeld()'), 'restore leaves markers, withdrawal files or what the window holds');
});

test('R9: W6\'s third sentence is for a Read this host again or a Forget, and the torn cure of W9 has a W9 title', () => {
  const none = (kind: 'unwritten'): Committed => ({ kind, why: 'busy' });
  assert.equal(notKeptSaid('h', 'no', none('unwritten')), undefined, 'an unsaved "no" said W6\'s third sentence');
  assert.equal(notKeptSaid('h', 'forget', none('unwritten')), HOSTS_SAID.notSaved('h'));
  for (const answer of ['no', 'forget'] as const) {
    assert.equal(notKeptSaid('h', answer, { kind: 'full' }), HOSTS_SAID.fullOfRefusals('h'));
    assert.equal(notKeptSaid('h', answer, { kind: 'damaged' }), HOSTS_SAID.cannotRead);
    assert.equal(notKeptSaid('h', answer, { kind: 'written', row: undefined, evicted: [] }), undefined);
  }
  assert.ok(!host.includes("case 'unwritten'"), 'the host has its own table of what was not kept');
});

test('R8: the torn cure is raised with the title of W9 and its own cure', () => {
  assert.ok(!host.includes('HOSTS_SAID.cureTorn, HOSTS_SAID.cureMarked'), 'W9\'s torn cure is passed as the title, with the marked cure as its cure');
  assert.match(host, /raiseUnkept\(live, 'accounts-round', HOSTS_SAID\.unkeptStop\('elsewhere', sideLabel\(\)\), HOSTS_SAID\.cureTorn/u, 'the torn notice has not the title of W9 and the torn cure');
});

test('R7: the host tells the person what "Save now" came to', () => {
  assert.match(host, /saveWaiting\(\)\.then\(\(result\) => after\(result\)\)/u, 'the result of "Save now" is dropped');
  assert.match(host, /pressSaid\(failedHostOf\(result\), result\)/u, 'the result of "Save now" is not turned into W6\'s words');
  assert.equal(countIn(host, /notKeptSaid\(/gu), 2, 'what was not kept is said in more than the change and the press');
});

test('A1-T15 (T15, host): the hosts list builds its choices through choicesOf, over the keeper\'s standings, and not over the profile list alone', () => {
  const body = bodyOf(host, 'async function hostRows(');
  assert.match(body, /choicesOf\(listedHosts\(keeper\.stored\(\), liveHostsOf\(\)\), standings\)/u, 'the choices are not the listed hosts joined with the standings');
  assert.equal(countIn('const rows = listedHosts(stored, live).map(hostChoice);', /choicesOf\(/gu), 0, 'companion: the scan tells a list built from the profile alone');
});

/** The reads of F1-S1, over a text: what the scan of `remoteSessionHost.ts` and its samples share. Each pattern may span lines. */
function followScan(text: string): Readonly<Record<'watches' | 'focuses', number> & Record<'nudgedWatch' | 'filtered' | 'nudgedAtStart' | 'nudgedFocus' | 'lookIsChanged' | 'offInTest' | 'afterFolder', boolean>> {
  const follow = text.includes('function followOtherWindows(') ? bodyOf(text, 'function followOtherWindows(') : '';

  return {
    watches: countIn(text, /\bwatchGlob\(/gu),
    focuses: countIn(text, /\bonDidChangeWindowState\(/gu),
    // The call is read up to its statement's end (no `;` inside it), over line breaks, and its last argument is the filtering callback.
    nudgedWatch: /watchGlob\([^;]*?,\s*onFile\s*,?\s*\)/u.test(follow),
    // Only a change of a file that carries a decision nudges: the lock and the beside-files of an atomic write would wake every window each second.
    filtered: /const onFile = [^;]*?touchesRefusals\([^;]*?\{\s*soon\.nudge\(\)/u.test(follow),
    // A write made while the watch was starting can be missed: starting it nudges once; stopping it cancels what waits.
    nudgedAtStart: /if \(on\) \{\s*soon\.nudge\(\);\s*\} else \{\s*soon\.cancel\(\);\s*\}/u.test(follow),
    nudgedFocus: /onDidChangeWindowState\(\(state\) => \{\s*if \(state\.focused\) \{\s*soon\.nudge\(\);\s*\}\s*\}\)/u.test(follow),
    // The `look` of the helper and the keeper's `changed` are ONE closure, named once.
    lookIsChanged: countIn(text, /\bconst look = /gu) === 1 && /lookSoon\(\{\s*look,/u.test(follow) && /keeperOf\(context, folder, look\)/u.test(text),
    // Neither is started in test mode: the watch only under `!test`, the focus hook only in the branch of `test ? [] :`.
    // The real watch starts after the hosts folder (and with it its parent) is made, through the one maker of the disk module (3.6).
    afterFolder: /if \(!test\) \{[\s\S]{0,200}?startAfterFolder\(\(\) => hostsFolderMade\(folder\), \(\) => \{[^;]*?watchFolder\(true\)/u.test(follow),
    offInTest: /if \(!test\) \{[\s\S]{0,200}?watchFolder\(true\)/u.test(follow) && /\.\.\.\(test \? \[\] : \[\s*vscode\.window\.onDidChangeWindowState\(/u.test(follow)
      && /followOtherWindows\(folder, look, context\.extensionMode === vscode\.ExtensionMode\.Test\)/u.test(text),
  };
}

test('F1-S1: the host has one watch of the hosts folder and one focus hook, the watch is filtered and nudges at start, both nudge the one look, the look is the keeper\'s change signal, and neither runs in test mode', () => {
  const found = followScan(host);
  assert.equal(found.watches, 1, 'the host has more or fewer than one watchGlob(');
  assert.equal(found.focuses, 1, 'the host has more or fewer than one onDidChangeWindowState(');
  assert.ok(found.nudgedWatch, 'the watch does not call the filtering callback');
  assert.ok(found.filtered, 'the callback of the watch nudges for a file that carries no decision (the lock, a beside-file)');
  assert.ok(found.nudgedAtStart, 'starting the watch does not nudge once, or stopping it does not cancel what waits');
  assert.ok(found.nudgedFocus, 'the focus hook does not call nudge when the window is focused');
  assert.ok(found.lookIsChanged, 'the look of lookSoon is not the closure the keeper gets as `changed`');
  assert.ok(found.offInTest, 'the watch or the focus hook is started in test mode');
  assert.ok(found.afterFolder, 'the watch does not start after the hosts folder is made (the storage folder above it may be absent at activation)');
  assert.equal(countIn(host, /setInterval\(/gu), 0, 'the look is on a timer that repeats');
});

/** The sanctioned shape of the follow function, on one line per statement: a sample the scan must find what it scans for in. */
const ONE_LINE_SAMPLE = `function followOtherWindows(folder, look, test) {
  const soon = lookSoon({ look, setTimer: a });
  const onFile = (path) => { if (touchesRefusals(basename(path), NAMES)) { soon.nudge(); } };
  const watchFolder = (on) => {
    unwatch = on ? watchGlob(dirname(folder), 'x/*', onFile) : undefined;
    if (on) {
      soon.nudge();
    } else {
      soon.cancel();
    }
  };
  if (!test) {
    watchFolder(true);
  }
  return [...(test ? [] : [vscode.window.onDidChangeWindowState((state) => { if (state.focused) { soon.nudge(); } })])];
}
const look = () => 1;
const sessions = keeperOf(context, folder, look);
followOtherWindows(folder, look, context.extensionMode === vscode.ExtensionMode.Test);
`;

/** The same shape over several lines, as a formatter writes it. */
const SEVERAL_LINES_SAMPLE = `function followOtherWindows(folder, look, test) {
  const soon = lookSoon({
    look,
    setTimer: a,
  });
  const onFile = (path) => {
    if (touchesRefusals(basename(path), NAMES)) {
      soon.nudge();
    }
  };
  const watchFolder = (on) => {
    unwatch = on
      ? watchGlob(
        dirname(folder),
        'x/*',
        onFile,
      )
      : undefined;
    if (on) {
      soon.nudge();
    } else {
      soon.cancel();
    }
  };
  if (!test) {
    watchFolder(true);
  }
  return [
    ...(test ? [] : [
      vscode.window.onDidChangeWindowState((state) => {
        if (state.focused) {
          soon.nudge();
        }
      }),
    ]),
  ];
}
const look = () => 1;
const sessions = keeperOf(context, folder, look);
followOtherWindows(folder, look, context.extensionMode === vscode.ExtensionMode.Test);
`;

/** What the scan reads of a text, as a list: counts first, then the flags of the sanctioned shape. */
function flagsOf(text: string): readonly (number | boolean)[] {
  const found = followScan(text);

  return [found.watches, found.focuses, found.nudgedWatch, found.filtered, found.nudgedAtStart, found.nudgedFocus, found.lookIsChanged, found.offInTest];
}

/** The several-lines sample with the watch started AFTER the hosts folder is made, as the host starts it. */
const startedAfterFolder = (sample: string): string => sample.replace('if (!test) {\n    watchFolder(true);\n  }', 'if (!test) {\n    void startAfterFolder(() => hostsFolderMade(folder), () => { if (!disposed) { watchFolder(true); } });\n  }');

/** The several-lines sample wired wrongly, one fault at a time: an unfiltered watch, no nudge at start, a watch started in test mode, a second signal. */
function wiredWrongly(sample: string): ReturnType<typeof followScan> {
  const unfiltered = sample.replace(/,\n\s*onFile,/u, ',\n        soon.nudge,').replace('if (touchesRefusals(basename(path), NAMES)) {', 'if (true) {');
  const quiet = unfiltered.replace('if (on) {\n      soon.nudge();\n    } else {', 'if (on) {\n    } else {');
  const inTest = quiet.replace('if (!test) {\n    watchFolder(true);\n  }', 'watchFolder(true);');

  return followScan(inTest.replace('keeperOf(context, folder, look)', 'keeperOf(context, folder, () => 1)'));
}

test('F1-S1 (companion): the scan finds what it scans for over one line and over several, and is red for a host that wires it wrongly', () => {
  assert.deepEqual(flagsOf(ONE_LINE_SAMPLE), [1, 1, true, true, true, true, true, true], 'the scan does not find the sanctioned shape on one line');
  assert.deepEqual(flagsOf(SEVERAL_LINES_SAMPLE), [1, 1, true, true, true, true, true, true], 'the scan does not find the sanctioned shape over several lines');
  const after = followScan(startedAfterFolder(SEVERAL_LINES_SAMPLE));
  assert.deepEqual([after.afterFolder, after.offInTest, followScan(SEVERAL_LINES_SAMPLE).afterFolder], [true, true, false], 'the scan does not tell a watch started after the folder is made from one started at once');
  const wrong = wiredWrongly(SEVERAL_LINES_SAMPLE);
  assert.deepEqual([wrong.nudgedWatch, wrong.filtered, wrong.nudgedAtStart, wrong.offInTest, wrong.lookIsChanged], [false, false, false, false, false], 'the scan does not see an unfiltered watch, no nudge at start, a watch started in test mode, or a second signal');
});
