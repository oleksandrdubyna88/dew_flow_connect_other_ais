import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test, type TestContext } from 'node:test';
import { chmodSync, existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, rmSync, statSync, symlinkSync, utimesSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { besideName } from '../atomicFile';
import { heartbeatText } from '../chatStoreSweep';
import { changesSince, copiedLines, copyWindowData, lateLines, oneCopyInto } from '../oneFolder';

const NOW = Date.parse('2026-12-31T10:00:00Z');
const PORTS = { pid: 11, now: () => NOW };

function folders(context: TestContext): { from: string; to: string } {
  const root = mkdtempSync(join(tmpdir(), 'coai-one-folder-'));
  context.after(() => { rmSync(root, { recursive: true, force: true }); });
  const [from, to] = [join(root, 'old'), join(root, 'data')];
  mkdirSync(to);
  put(from, {
    'coai.db': 'the old rounds', 'servers/a.token': 'a sign-in', 'keys/claude/k': 'a key',
    'chat-conversations/c1.json': '{"id":"c1"}', 'chat-conversations/c2.json': '{"id":"c2"}', 'chat-conversations/c1.lock': '{}', 'chat-conversations/quarantine/q-1.json': '{}',
    'chat-conversations/housekeeping/window-7.json': heartbeatText(7, [], NOW), 'chat-usage.jsonl': 'one\n', 'pictures/p.png': 'png',
  });

  return { from, to };
}

function put(root: string, files: Readonly<Record<string, string>>): void {
  for (const [name, text] of Object.entries(files)) {
    mkdirSync(dirname(join(root, name)), { recursive: true });
    writeFileSync(join(root, name), text);
  }
}

const tree = (root: string): Record<string, string> =>
  Object.fromEntries((readdirSync(root, { recursive: true, withFileTypes: true }))
    .filter((one) => one.isFile()).map((one) => join(one.parentPath, one.name)).sort().map((path) => [path.slice(root.length + 1).replaceAll('\\', '/'), readFileSync(path, 'utf8')]));

test('the chats are copied, and nothing else: no rounds, no key, no sign-in, no lock', async (context) => {
  const { from, to } = folders(context);
  const before = tree(from);

  const outcome = await copyWindowData(from, to, PORTS);

  assert.ok(outcome.kind === 'copied');
  assert.deepEqual([outcome.files, outcome.already, outcome.read.size], [5, [], 5]);
  assert.deepEqual(Object.keys(tree(to)), ['chat-conversations/c1.json', 'chat-conversations/c2.json', 'chat-conversations/quarantine/q-1.json', 'chat-usage.jsonl', 'pictures/p.png']);
  assert.deepEqual(tree(from), before, 'the old folder is as it was');
});

test('a file that is there already stays as it is, and is named', async (context) => {
  const { from, to } = folders(context);
  put(to, { 'chat-usage.jsonl': 'another\n', 'pictures/p.png': 'png' });

  const outcome = await copyWindowData(from, to, PORTS);

  assert.deepEqual({ ...outcome, read: undefined }, { kind: 'copied', files: 3, already: ['chat-usage.jsonl'], read: undefined });
  assert.equal(tree(to)['chat-usage.jsonl'], 'another\n');
  assert.ok(outcome.kind === 'copied');
  assert.match(copiedLines(outcome).join('\n'), /3 files were copied and checked[\s\S]*1 file was there already with other content and not replaced/);
});

test('a failure on the way takes back what this run copied, and only that', async (context) => {
  const { from, to } = folders(context);
  put(to, { 'pictures/mine.png': 'mine' });
  let placed = 0;

  const outcome = await copyWindowData(from, to, {
    ...PORTS,
    place: (beside, target) => {
      placed += 1;
      if (placed === 4) {
        return Promise.reject(new Error('the disk is full'));
      }
      writeFileSync(target, readFileSync(beside));

      return Promise.resolve();
    },
  });

  assert.deepEqual(outcome, { kind: 'stopped', why: 'a file could not be copied (the disk is full)' });
  assert.deepEqual(tree(to), { 'pictures/mine.png': 'mine' });
  assert.equal(existsSync(join(to, 'chat-conversations')), false);
});

for (const [where, folder] of [['the folder of the window', 'from'], ['the folder of Claude Code', 'to']] as const) {
  test(`a chat that is open in another window stops it before the first file: ${where}`, async (context) => {
    const both = folders(context);
    put(both[folder], { 'chat-conversations/housekeeping/window-9.json': heartbeatText(9, ['c1'], NOW - 60_000) });
    const before = tree(both.to);

    const outcome = await copyWindowData(both.from, both.to, PORTS);

    assert.ok(outcome.kind === 'stopped');
    assert.match(outcome.why, /a chat is open in another window/);
    assert.deepEqual(tree(both.to), before);
  });
}

test('a window that said nothing for three minutes is gone, and a chat of this window is named as such', async (context) => {
  const { from, to } = folders(context);
  put(from, { 'chat-conversations/housekeeping/window-9.json': heartbeatText(9, ['c1'], NOW - 200_000) });
  assert.equal((await copyWindowData(from, to, PORTS)).kind, 'copied');

  put(from, { 'chat-conversations/housekeeping/window-11.json': heartbeatText(11, ['c1'], NOW) });
  const outcome = await copyWindowData(from, to, PORTS);
  assert.ok(outcome.kind === 'stopped');
  assert.match(outcome.why, /in this window/);
});

test('a chat that was written while it was copied undoes the whole copy', async (context) => {
  const { from, to } = folders(context);
  const chat = join(from, 'chat-conversations/c1.json');
  const { atime, mtime } = statSync(chat);

  // Of the same length and with the same time: only the content says it.
  const outcome = await copyWindowData(from, to, {
    ...PORTS, step: (path) => { if (path === 'pictures/p.png') { writeFileSync(chat, '{"id":"c7"}'); utimesSync(chat, atime, mtime); } },
  });

  assert.ok(outcome.kind === 'stopped');
  assert.match(outcome.why, /was changed while it was copied/);
  assert.deepEqual(tree(to), {});
});

test('a file that came into the old folder after it was listed undoes the copy too', async (context) => {
  const { from, to } = folders(context);

  const outcome = await copyWindowData(from, to, {
    ...PORTS, step: (path) => { if (path === 'pictures/p.png') { put(from, { 'chat-conversations/c3.json': '{"id":"c3"}' }); } },
  });

  assert.ok(outcome.kind === 'stopped');
  assert.match(outcome.why, /c3\.json was changed while it was copied/);
  assert.deepEqual(tree(to), {});
});

test('a copied file that became a link to the same content undoes the copy: a link is not a file of the window', { skip: process.platform === 'win32' }, async (context) => {
  const { from, to } = folders(context);
  const chat = join(from, 'chat-conversations/c1.json');
  put(from, { 'elsewhere.json': '{"id":"c1"}' });

  const outcome = await copyWindowData(from, to, {
    ...PORTS, step: (path) => { if (path === 'pictures/p.png') { rmSync(chat); symlinkSync(join(from, 'elsewhere.json'), chat); } },
  });

  assert.ok(outcome.kind === 'stopped');
  assert.match(outcome.why, /c1\.json was changed while it was copied/);
  assert.deepEqual(tree(to), {});
});

test('what another window wrote over a copied file is not taken back, and is named', async (context) => {
  const { from, to } = folders(context);

  const outcome = await copyWindowData(from, to, {
    ...PORTS,
    step: (path) => {
      if (path === 'pictures/p.png') {
        put(to, { 'chat-conversations/c1.json': '{"id":"c1","of":"another window"}', 'chat-conversations/housekeeping/window-9.json': heartbeatText(9, ['c1'], NOW) });
      }
    },
  });

  assert.ok(outcome.kind === 'stopped');
  assert.match(outcome.why, /a chat is open in another window[\s\S]*Another window changed what was copied already, so it stays there: .*c1\.json$/);
  const left = tree(to);
  assert.equal(left['chat-conversations/c1.json'], '{"id":"c1","of":"another window"}');
  assert.deepEqual(Object.keys(left), ['chat-conversations/c1.json', 'chat-conversations/housekeeping/window-9.json']);
});

test('a temporary name that is a link to another file is not written through', { skip: process.platform === 'win32' }, async (context) => {
  const { from: root, to } = folders(context);
  const from = join(root, 'another');
  const other = join(to, 'mine.txt');
  put(from, { 'chat-usage.jsonl': 'one\n' });
  put(to, { 'mine.txt': 'mine' });
  const [, sequence] = /\.(\d+)\.tmp$/.exec(besideName('x', PORTS.pid))!;
  symlinkSync(other, join(to, `chat-usage.jsonl.${PORTS.pid}.${Number(sequence) + 1}.tmp`));

  const outcome = await copyWindowData(from, to, PORTS);

  assert.equal(outcome.kind, 'stopped');
  assert.equal(readFileSync(other, 'utf8'), 'mine');
});

test('a chat that was opened while the files were compared undoes the copy', async (context) => {
  const { from, to } = folders(context);

  const outcome = await copyWindowData(from, to, {
    ...PORTS,
    step: (path) => { if (path === 'pictures/p.png (checking)') { put(from, { 'chat-conversations/housekeeping/window-12.json': heartbeatText(12, ['c1'], NOW) }); } },
  });

  assert.ok(outcome.kind === 'stopped');
  assert.match(outcome.why, /a chat is open in another window/);
  assert.deepEqual(tree(to), {});
});

test('everything that changed in the old folder after the copy is found, and said as what it is', async (context) => {
  const { from, to } = folders(context);
  const outcome = await copyWindowData(from, to, PORTS);
  assert.ok(outcome.kind === 'copied');
  assert.deepEqual(lateLines(await changesSince(from, outcome.read), from), []);

  put(from, { 'chat-conversations/c2.json': '{"id":"c2","more":1}', 'chat-conversations/c3.json': '{"id":"c3"}' });
  rmSync(join(from, 'pictures/p.png'));

  const late = await changesSince(from, outcome.read);
  assert.deepEqual(late?.map(({ path, what }) => [path.replaceAll('\\', '/'), what]), [['chat-conversations/c3.json', 'new'], ['pictures/p.png', 'gone'], ['chat-conversations/c2.json', 'changed']]);
  assert.match(lateLines(late, '/home/ann/old')[0]!, /c3\.json is new, .*p\.png was deleted, .*c2\.json was changed\. This window keeps the files as they were copied before that\. The old folder is \/home\/ann\/old\.$/);
});

test('an old folder that cannot be read after the switch is said, and is no failure', { skip: process.platform === 'win32' || process.getuid?.() === 0 }, async (context) => {
  const { from, to } = folders(context);
  const outcome = await copyWindowData(from, to, PORTS);
  assert.ok(outcome.kind === 'copied');
  for (const closed of ['chat-conversations', 'pictures/p.png']) {
    chmodSync(join(from, closed), 0);
    const late = await changesSince(from, outcome.read);
    chmodSync(join(from, closed), 0o700);

    assert.match(lateLines(late, from)[0]!, /could not be read again/, closed);
  }
  const { read } = outcome;
  assert.deepEqual(await changesSince(from, read, () => { rmSync(join(from, 'pictures/p.png'), { force: true }); }), [{ path: 'pictures/p.png', what: 'gone' }], 'deleted after it was listed');
});

test('one copy into a folder at a time, and the next may begin when it is done or has failed', async (context) => {
  const { from, to } = folders(context);
  const locks = join(from, '..', 'locks');
  const before = tree(to);
  let second: unknown;

  const first = await oneCopyInto(to, async () => {
    second = await oneCopyInto(to, () => Promise.resolve('ran'), locks);

    return 'first';
  }, locks);

  assert.equal(first, 'first');
  assert.match((second as { held: string }).held, /another window is copying into that folder/);
  assert.deepEqual(tree(to), before, 'nothing of the lock is in the folder');
  await assert.rejects(oneCopyInto(to, () => Promise.reject(new Error('failed')), locks));
  assert.equal(await oneCopyInto(to, () => Promise.resolve('ran'), locks), 'ran');
});

test('two names of a folder that is not made yet are one place', { skip: process.platform === 'win32' }, async (context) => {
  const { from } = folders(context);
  const root = join(from, '..');
  symlinkSync(root, join(root, 'alias'));
  const locks = join(root, 'locks');

  const second = await oneCopyInto(join(root, 'alias', 'new', 'data'), () => {
    mkdirSync(join(root, 'new'));

    return oneCopyInto(join(root, 'new', 'data'), () => Promise.resolve('ran'), locks);
  }, locks);

  assert.match((second as { held: string }).held, /another window/);
  symlinkSync(join(root, 'nowhere'), join(root, 'dangling'));
  assert.match((await oneCopyInto(join(root, 'dangling', 'data'), () => Promise.resolve('ran'), locks) as { held: string }).held, /cannot be reached \(ENOENT\)/);
});
