import assert from 'node:assert/strict';
import { mock, test } from 'node:test';
import type { SessionFile } from '../rounds';
import { type FileStamp, SessionFiles } from '../sessionFiles';

/** The session files behind the Review rounds page (issue #1291), on a disk and a clock that the test holds. */

mock.timers.enable({ apis: ['setTimeout', 'Date'], now: 1_000_000 });

/** Longer than any call may take. */
const TOO_LONG_MS = 11_000;

const LONG_AGO: FileStamp = { size: 10, mtime: 0 };
const session = (id: string, status = 'done'): SessionFile => ({ state: { sessionId: id, repoPath: '', branch: '', stage: '', awaitingResolve: false }, rounds: [{ stage: 'CodeReview', number: 1, status } as never] });
const never = (): Promise<never> => new Promise(() => undefined);

interface Disk {
  readonly files: Map<string, { stamp: FileStamp; session: SessionFile | undefined }>;
  readonly read: string[];
  folder: string;
  hangs: (name: string) => boolean;
  onRead: (name: string) => void;
  /** The calls that run now, and the most that ran at the same time. */
  running: number;
  most: number;
  /** How often the disk was asked. */
  asked: number;
  /** How often the owner was told. */
  told: number;
}

function disk(...names: readonly string[]): { readonly on: Disk; readonly sessions: SessionFiles } {
  const on: Disk = { files: new Map(names.map((name) => [name, { stamp: LONG_AGO, session: session(name) }])), read: [], folder: '/a', hangs: () => false, onRead: () => undefined, running: 0, most: 0, asked: 0, told: 0 };
  const call = async <T>(name: string, answer: () => T): Promise<T> => {
    on.asked += 1;
    on.running += 1;
    on.most = Math.max(on.most, on.running);
    await (on.hangs(name) ? never() : new Promise((next) => { setImmediate(next); }));
    on.running -= 1;

    return answer();
  };
  const sessions = new SessionFiles({
    folder: () => on.folder, changed: () => { on.told += 1; },
    list: () => call('', () => [...on.files.keys()]),
    stat: (_folder, name) => call(name, () => on.files.get(name)?.stamp),
    read: (_folder, name) => { on.read.push(name); return call(name, () => { const { session: said } = on.files.get(name)!; on.onRead(name); return said; }); },
  });

  return { on, sessions };
}

/** The look, while whatever hangs reaches its limit. */
async function ended(look: Promise<void>): Promise<void> {
  let over = false;
  void look.then(() => { over = true; });
  for (let turns = 0; !over && turns < 500; turns += 1) {
    await new Promise((next) => { setImmediate(next); });
    if (turns % 50 === 49) {
      mock.timers.tick(TOO_LONG_MS);
    }
  }
  assert.ok(over, 'the look never ended');
}

const names = (sessions: SessionFiles): readonly string[] => sessions.state().sessions.map((one) => one.state.sessionId).sort();

test('CRITICAL: a file that hangs holds no other one, is not asked twice, and the page is told that something is missing', async () => {
  const { on, sessions } = disk('a', 'b', 'c', 'd', 'e', 'f');
  on.hangs = (name) => name === 'c';
  await ended(sessions.look());
  assert.deepEqual(names(sessions), ['a', 'b', 'd', 'e', 'f']);
  assert.equal(sessions.state().filling, 'unread');
  assert.ok(on.most <= 3, `${on.most} calls at once leave no thread for the rest of the window`);

  const asked = on.asked;
  await ended(sessions.look());
  assert.deepEqual([on.running, on.asked - asked], [1, 6], 'the listing and the five others, and not the one that hangs');

  // The disk goes away: what is known stays, and it costs one more thread at most, however often somebody looks.
  on.hangs = () => true;
  on.files.forEach((file) => { file.stamp = { size: 11, mtime: 1 }; });
  on.most = 0;
  for (const _again of [1, 2, 3]) {
    await ended(sessions.look());
    assert.equal(sessions.state().filling, 'unread', 'what hangs is not known, whatever a listing says');
  }
  assert.ok(on.most <= 2, `${on.most} calls hang`);
  assert.deepEqual(names(sessions), ['a', 'b', 'd', 'e', 'f']);

  // Another folder on a healthy disk is read all the same, and by itself: nobody has looked at it yet, however short ago the old one was read.
  on.folder = '/b';
  on.hangs = () => false;
  sessions.lookOnce();
  await ended(sessions.look());
  assert.deepEqual([names(sessions).length, sessions.state().filling], [6, '']);
});

test('CRITICAL: a folder that is left while its disk hangs costs the next one no more threads than one folder may have', async () => {
  const { on, sessions } = disk('a', 'b', 'c', 'd', 'e', 'f');
  await ended(sessions.look());
  on.files.forEach((file) => { file.stamp = { size: 11, mtime: 1 }; });
  on.hangs = (name) => ['b', 'c', 'd'].includes(name);
  const old = sessions.look();
  for (let turns = 0; on.running < 3 && turns < 500; turns += 1) {
    await new Promise((next) => { setImmediate(next); });
  }
  assert.equal(on.running, 3);
  on.folder = '/b';
  on.hangs = () => false;
  on.most = 0;
  await ended(sessions.look());
  await ended(old);
  assert.ok(on.most <= 3, `${on.most} calls at once leave no thread for the rest of the window`);
  assert.equal(sessions.state().filling, 'unread');
});

test('CRITICAL: only what changed is read again: another stamp, a round that ran, a file written just before it was read, a change during the look', async () => {
  const { on, sessions } = disk('still', 'grown', 'runs', 'fresh');
  on.files.get('runs')!.session = session('runs', 'running');
  on.files.get('fresh')!.stamp = { size: 10, mtime: Date.now() - 500 };
  await ended(sessions.look());
  assert.deepEqual([names(sessions).length, sessions.state().filling], [4, '']);

  on.files.get('grown')!.stamp = { size: 12, mtime: 5 };
  on.read.length = 0;
  await ended(sessions.look());
  assert.deepEqual([...on.read].sort(), ['fresh', 'grown', 'runs']);

  // `still` was passed already when its round begins, and that is when somebody asks for a look.
  let asked: Promise<void> = Promise.resolve();
  on.onRead = () => { on.files.set('still', { stamp: { size: 14, mtime: 9 }, session: session('still, later') }); on.onRead = () => undefined; asked = sessions.look(); };
  await ended(sessions.look());
  await ended(asked);
  assert.ok(names(sessions).includes('still, later'), 'the change would stay unseen until somebody looks again');

  // A text that is not whole leaves what was read before, and the page is told, until the next look reads it.
  on.onRead = (name) => { if (name === 'fresh') { throw new SyntaxError('half a text'); } };
  await ended(sessions.look());
  assert.deepEqual([names(sessions).includes('fresh'), sessions.state().filling], [true, 'unread']);
  on.onRead = () => undefined;
  on.files.delete('grown');
  on.files.set('runs', { stamp: { size: 2, mtime: 9 }, session: undefined });
  await ended(sessions.look());
  assert.equal(sessions.state().filling, '');
  assert.deepEqual(names(sessions), ['fresh', 'still, later'], 'one left the folder, and one is no session any more');

  // Every row is made again when the page is told, so a look that found nothing new says nothing.
  on.files.get('fresh')!.stamp = LONG_AGO;
  on.files.delete('runs');
  await ended(sessions.look());
  on.told = 0;
  await ended(sessions.look());
  assert.equal(on.told, 0);
});
