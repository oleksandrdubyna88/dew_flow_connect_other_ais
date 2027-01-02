import assert from 'node:assert/strict';
import { mock, test } from 'node:test';
import type { SessionFile } from '../rounds';
import { type FileStamp, HANGS_MS, SessionFiles } from '../sessionFiles';

/** The session files behind the Review rounds page (issue #1291), on a disk and a clock that the test holds. */

mock.timers.enable({ apis: ['setTimeout'] });

const LONG_AGO: FileStamp = { size: 10, mtime: 0 };
const session = (id: string, status = 'done'): SessionFile => ({ state: { sessionId: id, repoPath: '', branch: '', stage: '', awaitingResolve: false }, rounds: [{ stage: 'CodeReview', number: 1, status } as never] });
const never = (): Promise<never> => new Promise(() => undefined);

interface Disk {
  readonly files: Map<string, { stamp: FileStamp; session: SessionFile }>;
  readonly read: string[];
  folder: string;
  hangs: (name: string) => boolean;
  onRead: (name: string) => void;
  /** The most calls that ran at the same time. */
  most: number;
}

function disk(...names: readonly string[]): { readonly on: Disk; readonly sessions: SessionFiles } {
  const on: Disk = { files: new Map(names.map((name) => [name, { stamp: LONG_AGO, session: session(name) }])), read: [], folder: '/a', hangs: () => false, onRead: () => undefined, most: 0 };
  let running = 0;
  const call = async <T>(name: string, answer: () => T): Promise<T> => {
    running += 1;
    on.most = Math.max(on.most, running);
    await (on.hangs(name) ? never() : new Promise((next) => { setImmediate(next); }));
    running -= 1;

    return answer();
  };
  const sessions = new SessionFiles({
    folder: () => on.folder, changed: () => undefined, now: () => 1_000_000,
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
      mock.timers.tick(HANGS_MS);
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

  // The disk goes away: what is known stays, and it costs one more thread at most, however often somebody looks.
  on.hangs = () => true;
  on.files.forEach((file) => { file.stamp = { size: 11, mtime: 1 }; });
  on.most = 0;
  for (const _again of [1, 2, 3]) {
    await ended(sessions.look());
  }
  assert.ok(on.most <= 2, `${on.most} calls hang`);
  assert.deepEqual(names(sessions), ['a', 'b', 'd', 'e', 'f']);

  // Another folder on a healthy disk is read all the same.
  on.folder = '/b';
  on.hangs = () => false;
  await ended(sessions.look());
  assert.deepEqual([names(sessions).length, sessions.state().filling], [6, '']);
});

test('CRITICAL: only what changed is read again: another stamp, a round that ran, a file written just before it was read, a change during the look', async () => {
  const { on, sessions } = disk('still', 'grown', 'runs', 'fresh');
  on.files.get('runs')!.session = session('runs', 'running');
  on.files.get('fresh')!.stamp = { size: 10, mtime: 999_500 };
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
  await ended(sessions.look());
  assert.equal(sessions.state().filling, '');
  assert.ok(!names(sessions).includes('grown'));
});
