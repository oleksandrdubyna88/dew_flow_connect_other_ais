import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { chmodSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, statSync, symlinkSync, utimesSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { imageOf, NOT_AN_IMAGE, type ClipboardAnswer } from '../clipboardImage';
import type { CredsArgs } from '../credsMcpClient';
import { storedPath, storeScript } from '../imageStore';
import { BAD_ANSWER, CREDS_TOO_OLD, CREDS_UNREAD, NOT_A_SESSION, NOT_MATCHED, pasteImageInto, TERMINAL_CHANGED, TERMINAL_GONE, type PasteDeps, type PasteTerminal } from '../pasteImage';
import { localIdOf } from '../sessionLocalId';
import type { LocalHere } from '../sessionsLocal';

/**
 * Paste an image into a Claude session (issue #1187). Critical only: a screenshot must never reach another server or session than the terminal shows, what is typed must never hold an Enter or anything
 * else that the far side chose, only an image is sent, and the stored file is private.
 */

const PNG = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==', 'base64');
const PATH = '/home/dev/.coai-images/00112233445566778899aabbccddeeff.png';
const HERE: LocalHere = { machine: '0123abcd', host: 'deadbeef', hostLabel: 'pc', window: { kind: 'windows', system32: 'C:\\Windows\\System32' }, home: 'C:\\Users\\me' };
const UBUNTU = localIdOf({ kind: 'wsl', machine: HERE.machine, distro: 'Ubuntu' });

/** The words creds 0.15.0 starts a session terminal with (`sshCommand.ts` and `sshSessionCommand.ts` of creds). */
const sshWords = (destination: string, command: string, port: readonly string[] = []): readonly string[] => ['-t', '-i', '/k', ...port, '-o', 'StrictHostKeyChecking=yes', '--', destination, command];
const ATTACH = "tmux attach-session -t '=work'";

interface Press {
  readonly name?: string;
  readonly run?: PasteTerminal['creationOptions'];
  readonly deps?: Partial<PasteDeps>;
  readonly creds?: Partial<PasteDeps['creds']>;
  readonly answer?: Record<string, unknown>;
  readonly clipboard?: ClipboardAnswer;
}

/** One press on a terminal of the saved session `work` on the entry `prod` (dev@prod.example, port 22); what was read, stored and typed is recorded. */
async function press(given: Press = {}): Promise<{ readonly said: string | undefined; readonly typed: unknown[]; readonly stored: CredsArgs[]; readonly read: number }> {
  const typed: unknown[] = [];
  const stored: CredsArgs[] = [];
  let read = 0;
  const terminal: PasteTerminal = {
    name: given.name ?? 'Creds SSH: prod [work]',
    creationOptions: given.run ?? { shellPath: 'C:\\Windows\\System32\\OpenSSH\\ssh.exe', shellArgs: sshWords('dev@prod.example', ATTACH) },
    sendText: (...sent) => { typed.push(sent); },
    show: () => undefined,
  };
  const port = (own: Record<string, unknown>) => ({
    call: (_tool: string, args: CredsArgs) => {
      stored.push(args);

      return { result: Promise.resolve({ kind: 'ok' as const, body: { stored: true, session: args.session, path: PATH, bytes: PNG.length, ...own, ...given.answer } }) };
    },
  });
  const said = await pasteImageInto({
    active: () => terminal,
    isOpen: () => true,
    here: HERE,
    records: () => [{ hostEntryId: UBUNTU, sessionName: 'work', hostName: 'WSL: Ubuntu' }],
    local: port({}),
    creds: {
      read: () => Promise.resolve(true),
      sessions: () => [{ terminal: 'prod [work]', folder: '', hostEntryId: 'e1', session: 'work' }],
      hosts: () => [{ id: 'e1', name: 'prod', folder: '' }],
      addressOf: () => ({ destination: 'dev@prod.example', port: 22 }),
      takesImages: () => Promise.resolve('yes'),
      port: port({ destination: 'dev@prod.example', port: 22 }),
      ...given.creds,
    },
    clipboard: () => { read += 1; return Promise.resolve(given.clipboard ?? imageOf(PNG)); },
    ...given.deps,
  });

  return { said, typed, stored, read };
}

test('the image of an ssh session goes to its host entry and its path is pasted, never followed by Enter (#1187)', async () => {
  const done = await press();
  assert.equal(done.said, undefined);
  assert.deepEqual(done.stored, [{ entry: 'e1', session: 'work', destination: 'dev@prod.example', port: 22, format: 'png', data: PNG.toString('base64') }]);
  assert.deepEqual(done.typed, [[`\u001b[200~${PATH}\u001b[201~`, false]]);
});

const LOCAL = 'coai local: WSL: Ubuntu [work]';
const wsl = (distro: string, session: string) => ({ shellPath: 'C:\\Windows\\System32\\wsl.exe', shellArgs: ['-d', distro, '--cd', '~', '--exec', 'tmux', 'attach-session', '-t', `=${session}`] });

test('a terminal that is not surely the saved session: the clipboard is not read and nothing is sent (#1187)', async () => {
  const ssh = 'C:\\Windows\\System32\\OpenSSH\\ssh.exe';
  const cases: readonly (readonly [string, Press, string])[] = [
    ['an old tab of an entry that was moved to another server', { run: { shellPath: ssh, shellArgs: sshWords('dev@old.example', ATTACH) } }, NOT_MATCHED],
    ['a tab on another port of the host', { run: { shellPath: ssh, shellArgs: sshWords('dev@prod.example', ATTACH, ['-p', '2222']) } }, NOT_MATCHED],
    ['a tab that an option sends to another host', { run: { shellPath: ssh, shellArgs: ['-o', 'HostName=old.example', ...sshWords('dev@prod.example', ATTACH)] } }, NOT_MATCHED],
    ['a tab behind a jump host, which creds does not list', { run: { shellPath: ssh, shellArgs: ['-J', 'bastion', ...sshWords('dev@prod.example', ATTACH)] } }, NOT_MATCHED],
    ['a tab of a session whose name only starts the same', { run: { shellPath: ssh, shellArgs: sshWords('dev@prod.example', 'tmux new-session -A -s work-2') } }, NOT_MATCHED],
    ['a plain shell renamed to the title', { run: { shellPath: 'pwsh.exe', shellArgs: [] } }, NOT_MATCHED],
    ['two entries that share the title', { creds: { hosts: () => [{ id: 'e1', name: 'prod', folder: '' }, { id: 'e2', name: 'prod', folder: '' }] } }, NOT_MATCHED],
    ['a list that creds did not give', { creds: { read: () => Promise.resolve(false) } }, CREDS_UNREAD],
    ['a creds without the tool', { creds: { takesImages: () => Promise.resolve('no') } }, CREDS_TOO_OLD],
    ['a plain shell with the title of a saved WSL session', { name: LOCAL, run: { shellPath: 'pwsh.exe', shellArgs: [] } }, NOT_MATCHED],
    ['another distro under that title', { name: LOCAL, run: wsl('Debian', 'work') }, NOT_MATCHED],
    ['another tmux session under that title', { name: LOCAL, run: wsl('Ubuntu', 'work-2') }, NOT_MATCHED],
    ['a terminal of nobody', { name: 'pwsh' }, NOT_A_SESSION],
  ];
  for (const [name, given, sentence] of cases) {
    const done = await press(given);
    assert.deepEqual([done.said, done.read, done.stored, done.typed], [sentence, 0, [], []], name);
  }
});

test('a WSL session needs no creds: its image is stored by the local road and pasted (#1187)', async () => {
  const done = await press({ name: LOCAL, run: wsl('Ubuntu', 'work'), creds: { read: () => Promise.reject(new Error('creds was asked')) } });
  assert.equal(done.said, undefined);
  assert.equal(done.stored[0].entry, UBUNTU);
  assert.equal(done.typed.length, 1);
});

/** A terminal that is open for the first `looks` looks. */
function closesAfter(looks: number): () => boolean {
  let left = looks;

  return () => { left -= 1; return left >= 0; };
}

test('nothing is pasted for an answer about another server or image, a path that could type something, or a terminal that closed (#1187)', async () => {
  const cases: readonly (readonly [string, Press, string])[] = [
    ['another server', { answer: { destination: 'dev@old.example' } }, BAD_ANSWER],
    ['another port', { answer: { port: 2222 } }, BAD_ANSWER],
    ['another session', { answer: { session: 'other' } }, BAD_ANSWER],
    ['a part of the image', { answer: { bytes: PNG.length - 1 } }, BAD_ANSWER],
    ['a path with an Enter', { answer: { path: '/tmp/x\rrm -rf ~\r.png' } }, BAD_ANSWER],
    ['a path that ends the paste', { answer: { path: '/tmp/x\u001b[201~.png' } }, BAD_ANSWER],
    ['a terminal closed while the image was stored', { deps: { isOpen: closesAfter(1) } }, TERMINAL_GONE],
  ];
  for (const [name, given, sentence] of cases) {
    const done = await press(given);
    assert.deepEqual([done.said, done.typed], [sentence, []], name);
  }
});

test('the person went to another terminal while creds was read: what they copied since is not read for the first one (#1187)', async () => {
  let looks = 0;
  const first = { name: 'Creds SSH: prod [work]', creationOptions: { shellPath: 'ssh', shellArgs: sshWords('dev@prod.example', ATTACH) }, sendText: () => assert.fail('something was typed'), show: () => undefined };
  const done = await press({ deps: { active: () => { looks += 1; return looks === 1 ? first : { ...first, name: 'other' }; } } });
  assert.deepEqual([done.said, done.read, done.stored], [TERMINAL_CHANGED, 0, []]);
});

test('a terminal closed while the clipboard was read: the image is not stored (#1187)', async () => {
  const done = await press({ deps: { isOpen: () => false } });
  assert.deepEqual([done.said, done.stored, done.typed], [TERMINAL_GONE, [], []]);
});

test('a text file named like a picture is refused by its bytes and nothing is stored (#1187)', async () => {
  const done = await press({ clipboard: imageOf(Buffer.from('DB_PASSWORD=x, copied as notes.png')) });
  assert.deepEqual([done.said, done.stored, done.typed], [NOT_AN_IMAGE, [], []]);
});

const DAY_AGO = new Date(Date.now() - 25 * 60 * 60 * 1000);
const NAME = 'f'.repeat(32);
const OLD = 'a'.repeat(32);

/** Runs the real script in a home folder of its own; the file is the script's stdin, as in production. */
function store(home: string) {
  return spawnSync('/bin/sh', [], { input: storeScript({ format: 'png', bytes: PNG }, NAME), env: { PATH: process.env.PATH, HOME: home }, encoding: 'utf8' });
}

test('the script stores a private file and removes only our own files of the day before (#1187)', { skip: process.platform === 'win32' }, () => {
  const home = mkdtempSync(join(tmpdir(), 'coai-image-'));
  const folder = join(home, '.coai-images');
  mkdirSync(folder);
  chmodSync(folder, 0o755);
  for (const name of [`${OLD}.png`, `${OLD}.part`, 'holiday.png', `${OLD}.png.txt`]) {
    writeFileSync(join(folder, name), 'x');
    utimesSync(join(folder, name), DAY_AGO, DAY_AGO);
  }
  writeFileSync(join(folder, `${'b'.repeat(32)}.png`), 'of today');
  const path = storedPath(store(home).stdout, NAME, 'png');
  assert.ok(path !== undefined);
  assert.deepEqual(readFileSync(path), PNG);
  assert.equal(statSync(path).mode & 0o777, 0o600);
  assert.equal(statSync(folder).mode & 0o777, 0o700);
  assert.deepEqual(readdirSync(folder).sort(), [`${OLD}.png.txt`, `${'b'.repeat(32)}.png`, `${NAME}.png`, 'holiday.png']);
});

test('a folder that is a symlink is refused: nothing is written or removed behind it (#1187)', { skip: process.platform === 'win32' }, () => {
  const home = mkdtempSync(join(tmpdir(), 'coai-image-'));
  const target = join(home, 'elsewhere');
  mkdirSync(target);
  writeFileSync(join(target, `${OLD}.png`), 'x');
  utimesSync(join(target, `${OLD}.png`), DAY_AGO, DAY_AGO);
  symlinkSync(target, join(home, '.coai-images'));
  assert.equal(storedPath(store(home).stdout, NAME, 'png'), undefined);
  assert.deepEqual(readdirSync(target), [`${OLD}.png`]);
});
