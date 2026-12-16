import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { Clock } from '../credsMcpSession';
import type { TitleHost } from '../credsSessionContract';
import { ALIVE_RESET_MS, BACKOFF_MS, endedMessage, giveUpMessage, MAX_TRIES, stoppedMessage } from '../sessionReconnect';
import { EXIT_REASON_USER, SessionsReconnector, type AttachAnswer, type TerminalLike, type TerminalWindow } from '../sessionsReconnector';

/**
 * The wiring of the reconnect machines to a window's terminals (epoch 4 E2, story s3, tasks t2 and t3), with a fake window and a fake clock, for the contract of the creds
 * repository: a session call opens a TRANSIENT terminal whose process is ssh, so the terminal closes with ssh's exit code. 255 (the connection was lost) attaches once after the
 * first delay; 0 (the person detached, or tmux ended) never attaches; any other code attaches nothing by itself and says why; a close by the person, a terminal of no saved session and
 * a session that is no longer saved never attach; ten drops end with one message. The terminal is matched by the `terminal` of creds' answer.
 */

class FakeClock implements Clock {
  private now = 0;
  private nextHandle = 1;
  public readonly requested: number[] = [];
  private readonly timers = new Map<number, { at: number; action: () => void }>();

  public setTimeout = (action: () => void, ms: number): unknown => {
    this.requested.push(ms);
    const handle = this.nextHandle;
    this.nextHandle += 1;
    this.timers.set(handle, { at: this.now + ms, action });

    return handle;
  };

  public clearTimeout = (handle: unknown): void => { this.timers.delete(handle as number); };

  public advance(ms: number): void {
    const target = this.now + ms;
    for (;;) {
      const due = [...this.timers.entries()].filter(([, timer]) => timer.at <= target).sort((a, b) => a[1].at - b[1].at)[0];
      if (due === undefined) { break; }
      this.timers.delete(due[0]);
      this.now = due[1].at;
      due[1].action();
    }
    this.now = target;
  }
}

const flush = async (): Promise<void> => { for (let turn = 0; turn < 6; turn += 1) { await Promise.resolve(); } };

const KEY = 'session:t1';
const ANSWER = 'vm1 [work]';
const TITLE = 'Creds SSH: vms / vm1 [work]';

function rig(options: { readonly answers?: readonly AttachAnswer[]; readonly saved?: () => boolean } = {}) {
  const clock = new FakeClock();
  const closes = new Set<(terminal: TerminalLike) => void>();
  const window: TerminalWindow = {
    onDidCloseTerminal: (listener) => { closes.add(listener); return { dispose: () => closes.delete(listener) }; },
  };
  const attaches: string[] = [];
  const messages: [string, string][] = [];
  const keys: (string | undefined)[] = [];
  const saved = options.saved ?? (() => true);
  let isSaved = saved;
  const reconnector = new SessionsReconnector({ hosts: () => [],
    window, clock, isSaved: (key) => key === KEY && isSaved(), hostOf: () => undefined, rowKeyOf: () => undefined, say: (message, why, key) => { messages.push([why, message]); keys.push(key); },
    attach: (key) => { attaches.push(key); return Promise.resolve(options.answers?.[attaches.length - 1] ?? { kind: 'opened', terminal: ANSWER }); },
  });
  const terminal = (name: string, exitStatus?: TerminalLike['exitStatus']): TerminalLike => ({ name, exitStatus });
  const close = (one: TerminalLike): void => { closes.forEach((listener) => { listener(one); }); };

  return { clock, reconnector, attaches, messages, keys, close, terminal, setSaved: (next: () => boolean) => { isSaved = next; }, listeners: () => closes.size };
}

/** A session that the person attached: the machine has its terminal name from creds' answer. */
function attached(started = false) {
  const r = rig();
  r.reconnector.attached(KEY, 'work', ANSWER, started);

  return r;
}

test('a drop (code 255) of an attached session attaches once after the first delay, attach only; a later clean end (code 0) attaches nothing and forgets the session', async () => {
  const r = attached();
  r.close(r.terminal(TITLE, { code: 255, reason: 2 }));
  r.clock.advance(BACKOFF_MS[0] - 1);
  await flush();
  assert.deepEqual(r.attaches, []);
  r.clock.advance(1);
  await flush();
  assert.deepEqual(r.attaches, [KEY], 'one attach, through the one action');
  assert.equal(r.reconnector.stateOf(KEY)?.phase, 'alive');
  r.close(r.terminal(TITLE, { code: 0, reason: 2 }));
  r.clock.advance(10 * 60_000);
  await flush();
  assert.deepEqual(r.attaches, [KEY], 'code 0: the person detached or tmux ended, so no attach follows, however long we wait');
  assert.deepEqual(r.reconnector.tracked(), []);
  assert.deepEqual(r.messages, [], 'a clean end says nothing');
});

test('any other non-zero code attaches nothing by itself and says why, with the code and the way out', async () => {
  for (const code of [1, 2, 127, 130]) {
    const r = attached();
    r.close(r.terminal(TITLE, { code, reason: 2 }));
    r.clock.advance(10 * 60_000);
    await flush();
    assert.deepEqual(r.attaches, [], `code ${code}`);
    assert.deepEqual(r.messages, [['ended', endedMessage('work', code)]]);
    assert.match(endedMessage('work', code), new RegExp(`exit code ${code}\\b`, 'u'));
    assert.deepEqual(r.reconnector.tracked(), []);
  }
  assert.match(endedMessage('work', 1), /no such session|restarted/u, 'the usual meaning of tmux code 1 is said');
  assert.doesNotMatch(endedMessage('work', 2), /no such session/u, 'it is said only for the code that has that meaning');
});

test('exit 127 of a session that was opened with a start says that claude was not found on the host, and never tries again; without a start it says only that a program was not found', async () => {
  const first = attached(true);
  first.close(first.terminal(TITLE, { code: 127, reason: 2 }));
  first.clock.advance(10 * 60_000);
  await flush();
  assert.deepEqual(first.attaches, [], 'never retried');
  assert.deepEqual(first.messages, [['ended', endedMessage('work', 127, true)]]);
  assert.match(endedMessage('work', 127, true), /claude/u);
  assert.match(endedMessage('work', 127, true), /not found/u);
  assert.match(endedMessage('work', 127, true), /PATH/u);
  assert.doesNotMatch(endedMessage('work', 127, false), /Claude Code/u, 'with no start nothing says that claude was asked for');
  assert.match(endedMessage('work', 127, false), /not found/u);
  assert.deepEqual(endedMessage('work', 2, true), endedMessage('work', 2, false), 'the start changes the words of 127 only');
});

test('a reconnect makes the machine forget that a start was sent: the terminal it attaches is a plain attach', async () => {
  const r = attached(true);
  r.close(r.terminal(TITLE, { code: 255, reason: 2 }));
  r.clock.advance(BACKOFF_MS[0]);
  await flush();
  assert.deepEqual(r.attaches, [KEY]);
  r.close(r.terminal(TITLE, { code: 127, reason: 2 }));
  await flush();
  assert.deepEqual(r.messages, [['ended', endedMessage('work', 127, false)]]);
});

test('a close by the person, a close with no code, a terminal of another session or of no creds, and a session that is no longer saved start no try', async () => {
  const person = attached();
  person.close(person.terminal(TITLE, { code: 255, reason: EXIT_REASON_USER }));
  person.clock.advance(10 * 60_000);
  await flush();
  assert.deepEqual(person.attaches, []);
  assert.deepEqual(person.messages, []);

  const none = attached();
  none.close(none.terminal(TITLE, { code: undefined, reason: 2 }));
  none.clock.advance(10 * 60_000);
  await flush();
  assert.deepEqual([none.attaches, none.messages], [[], []], 'no code is no signal');

  const other = attached();
  for (const name of ['bash', 'Creds SSH: vms / vm1 [other]', 'Creds SSH: vms / xvm1 [work]', 'Creds: vm1 / work']) {
    other.close(other.terminal(name, { code: 255, reason: 2 }));
  }
  other.clock.advance(10 * 60_000);
  await flush();
  assert.deepEqual(other.attaches, [], 'only the terminal that creds answered for is the session\'s');
  assert.deepEqual(other.reconnector.tracked(), [KEY], 'and the machine of the session is untouched');

  const removed = attached();
  removed.setSaved(() => false);
  removed.close(removed.terminal(TITLE, { code: 255, reason: 2 }));
  removed.clock.advance(10 * 60_000);
  await flush();
  assert.deepEqual(removed.attaches, [], 'a session removed in creds is not attached again');
});

test('a session removed while its try waits: the tree read again cancels the try', async () => {
  const r = attached();
  r.close(r.terminal(TITLE, { code: 255, reason: 2 }));
  r.setSaved(() => false);
  r.reconnector.sessionsChanged();
  r.clock.advance(10 * 60_000);
  await flush();
  assert.deepEqual(r.attaches, []);
  assert.deepEqual(r.reconnector.tracked(), []);
});

test('two failed attaches and one that works: the delays are 1, 2 and 4 seconds', async () => {
  const r = rig({ answers: [{ kind: 'failed' }, { kind: 'failed' }, { kind: 'opened', terminal: ANSWER }] });
  r.reconnector.attached(KEY, 'work', ANSWER);
  r.close(r.terminal(TITLE, { code: 255, reason: 2 }));
  for (const wait of [1000, 2000, 4000]) {
    r.clock.advance(wait);
    await flush();
  }
  assert.equal(r.attaches.length, 3);
  assert.deepEqual(r.clock.requested.filter((ms) => ms !== ALIVE_RESET_MS).slice(0, 3), [1000, 2000, 4000], 'the delays asked of the clock, apart from the 30 s of "it held"');
  assert.equal(r.reconnector.stateOf(KEY)?.phase, 'alive');
  assert.deepEqual(r.messages, []);
});

test('ten drops in a row end with the one message', async () => {
  const r = attached();
  for (let drop = 1; drop <= MAX_TRIES + 1; drop += 1) {
    r.close(r.terminal(TITLE, { code: 255, reason: 2 }));
    // Exactly the delay of this try: a longer wait would let the 30 s of "it held" pass and reset the count.
    r.clock.advance(BACKOFF_MS[Math.min(drop, BACKOFF_MS.length) - 1]);
    await flush();
  }
  assert.equal(r.attaches.length, MAX_TRIES);
  assert.deepEqual(r.messages, [['gave-up', giveUpMessage('work')]]);
});

test('the terminal name of the answer of an attach that the machine made is the one it watches next (a rename of the entry does not lose the session)', async () => {
  const r = rig({ answers: [{ kind: 'opened', terminal: 'vm1-renamed [work]' }] });
  r.reconnector.attached(KEY, 'work', ANSWER);
  r.close(r.terminal(TITLE, { code: 255, reason: 2 }));
  r.clock.advance(1000);
  await flush();
  r.close(r.terminal('Creds SSH: vms / vm1-renamed [work]', { code: 255, reason: 2 }));
  r.clock.advance(2000);
  await flush();
  assert.equal(r.attaches.length, 2, 'the second drop, seen under the new name, starts the next try');
});

test('two sessions of one host: a close is matched to its own session, by the longest name that fits', async () => {
  const r = rig();
  r.reconnector.attached(KEY, 'work', ANSWER);
  r.reconnector.attached('session:t2', 'a / vm1 [work]', 'a / vm1 [work]');
  assert.deepEqual([...r.reconnector.tracked()].sort(), [KEY, 'session:t2'].sort());
  r.close(r.terminal('Creds SSH: x / a / vm1 [work]', { code: 0, reason: 2 }));
  assert.deepEqual(r.reconnector.tracked(), [KEY], 'the longer name took the close, the other session is untouched');
});

test('dispose removes the listeners and the timers', async () => {
  const r = attached();
  r.close(r.terminal(TITLE, { code: 255, reason: 2 }));
  r.reconnector.dispose();
  assert.equal(r.listeners(), 0);
  r.clock.advance(10 * 60_000);
  await flush();
  assert.deepEqual(r.attaches, []);
});

// ── Re-review finding 2 (2026-12-12): no retry of what a retry cannot mend; ONE message with the key for a manual attach ──────────────────────────────────────────

test('an attach that creds refused, a person declined, a cancel, no creds MCP or an old creds (stopped) is tried ONCE; ONE message names why and carries the key of the session for the manual attach', async () => {
  const sentence = 'You said no. Ask again when you mean it.';
  const r = rig({ answers: [{ kind: 'stopped', sentence }] });
  r.reconnector.attached(KEY, 'work', ANSWER);

  r.close(r.terminal(TITLE, { code: 255, reason: 2 }));
  r.clock.advance(BACKOFF_MS[0]);
  await flush();
  r.clock.advance(60 * 60_000);
  await flush();

  assert.deepEqual(r.attaches, [KEY], 'one try, never a second');
  assert.deepEqual(r.messages, [['stopped', stoppedMessage('work', sentence)]]);
  assert.deepEqual(r.keys, [KEY], 'the module offers the attach of this row');
  assert.match(stoppedMessage('work', sentence), /Attach/u);
  assert.match(stoppedMessage('work', sentence), /You said no\./u);
});

test('a transient failure (failed) still goes through the ten tries; only "stopped" ends them at once', async () => {
  const r = rig({ answers: Array.from({ length: MAX_TRIES }, () => ({ kind: 'failed' as const })) });
  r.reconnector.attached(KEY, 'work', ANSWER);

  r.close(r.terminal(TITLE, { code: 255, reason: 2 }));
  for (let i = 0; i < MAX_TRIES; i += 1) {
    r.clock.advance(60_000);
    await flush();
  }

  assert.equal(r.attaches.length, MAX_TRIES);
  assert.deepEqual(r.messages.map((one) => one[0]), ['gave-up']);
});

test('an automatic attach that answers after the person attached by hand does not take the tracking over: the terminal of the manual attach is still the one that is watched', async () => {
  const clock = new FakeClock();
  const closes = new Set<(terminal: TerminalLike) => void>();
  const window: TerminalWindow = { onDidCloseTerminal: (listener) => { closes.add(listener); return { dispose: () => closes.delete(listener) }; } };
  const answers: ((answer: AttachAnswer) => void)[] = [];
  const attaches: string[] = [];
  const reconnector = new SessionsReconnector({ hosts: () => [],
    window, clock, isSaved: () => true, hostOf: () => undefined, rowKeyOf: () => undefined, say: () => undefined,
    attach: (key) => { attaches.push(key); return new Promise<AttachAnswer>((resolve) => { answers.push(resolve); }); },
  });
  reconnector.attached(KEY, 'work', 'vm1 [first]');
  const close = (name: string, code: number): void => { closes.forEach((listener) => { listener({ name, exitStatus: { code, reason: 2 } }); }); };

  close('Creds SSH: vms / vm1 [first]', 255);
  clock.advance(BACKOFF_MS[0]);
  await flush();
  assert.equal(attaches.length, 1, 'the automatic attach is waiting for creds');
  reconnector.attached(KEY, 'work', 'vm1 [by hand]');
  answers[0]?.({ kind: 'opened', terminal: 'vm1 [automatic]' });
  await flush();
  close('Creds SSH: vms / vm1 [by hand]', 255);
  clock.advance(BACKOFF_MS[0]);
  await flush();

  assert.equal(attaches.length, 2, 'the drop of the terminal the person attached is seen: it is still tracked under its own name');
});

test('SESSIONS-8: an automatic attach that answers after its session was forgotten and made again does not write into the new tracking, even when both have counted one attach by hand', async () => {
  const clock = new FakeClock();
  const closes = new Set<(terminal: TerminalLike) => void>();
  const window: TerminalWindow = { onDidCloseTerminal: (listener) => { closes.add(listener); return { dispose: () => closes.delete(listener) }; } };
  const answers: ((answer: AttachAnswer) => void)[] = [];
  const attaches: string[] = [];
  let saved = true;
  const reconnector = new SessionsReconnector({ hosts: () => [],
    window, clock, isSaved: () => saved, hostOf: () => undefined, rowKeyOf: () => undefined, say: () => undefined,
    attach: (key) => { attaches.push(key); return new Promise<AttachAnswer>((resolve) => { answers.push(resolve); }); },
  });
  const close = (name: string, code: number): void => { closes.forEach((listener) => { listener({ name, exitStatus: { code, reason: 2 } }); }); };
  reconnector.attached(KEY, 'work', 'vm1 [first]');
  close('Creds SSH: vms / vm1 [first]', 255);
  clock.advance(BACKOFF_MS[0]);
  await flush();
  assert.equal(attaches.length, 1, 'the automatic attach waits for creds; the old tracking has counted one attach by hand');

  saved = false;
  reconnector.sessionsChanged();
  assert.deepEqual(reconnector.tracked(), [], 'the session was forgotten while the attach waits');
  saved = true;
  reconnector.attached(KEY, 'work', 'vm1 [replacement]');
  answers[0]?.({ kind: 'opened', terminal: 'vm1 [stale]' });
  await flush();
  close('Creds SSH: vms / vm1 [replacement]', 255);
  clock.advance(BACKOFF_MS[0]);
  await flush();

  assert.equal(attaches.length, 2, 'the drop of the replacement terminal is seen: the stale answer did not rename the tracked terminal');
});

// ── SESSIONS-7: the row key of a session that stays saved changes (creds entry gone, record stays, or the reverse) ─────────────────────────────────────────────────

/** A rig whose tree can change a session's row key: `rows` is the set of row keys the view shows now, all of them of host entry h1 and session work. */
function movingRig(isSaved?: (key: string, session: string) => boolean, rowOf?: (session: string) => string | undefined) {
  const clock = new FakeClock();
  const closes = new Set<(terminal: TerminalLike) => void>();
  const window: TerminalWindow = { onDidCloseTerminal: (listener) => { closes.add(listener); return { dispose: () => closes.delete(listener) }; } };
  const attaches: string[] = [];
  const rows = new Set<string>(['session:t1']);
  const reconnector = new SessionsReconnector({ hosts: () => [],
    window, clock, isSaved: isSaved ?? ((key) => rows.has(key)), say: () => undefined,
    hostOf: (key) => (rows.has(key) ? { hostEntryId: 'h1', folder: undefined } : undefined),
    rowKeyOf: (hostEntryId, session) => (rowOf === undefined ? (hostEntryId === 'h1' && session === 'work' ? [...rows][0] : undefined) : rowOf(session)),
    attach: (key) => { attaches.push(key); return Promise.resolve({ kind: 'opened', terminal: ANSWER }); },
  });
  const close = (code: number): void => { closes.forEach((listener) => { listener({ name: TITLE, exitStatus: { code, reason: 2 } }); }); };

  return { clock, reconnector, attaches, rows, close };
}

test('SESSIONS-7: a session that is saved in both stores keeps its reconnect when only its row key changes (its creds entry is gone and its record stays), and a later drop attaches under the new key', async () => {
  const r = movingRig();
  r.reconnector.attached('session:t1', 'work', ANSWER);

  r.rows.clear();
  r.rows.add('record:h1/work');
  r.reconnector.sessionsChanged();
  assert.deepEqual(r.reconnector.tracked(), ['record:h1/work'], 'the same session, under the key of the row that shows it now');
  r.close(255);
  r.clock.advance(BACKOFF_MS[0]);
  await flush();

  assert.deepEqual(r.attaches, ['record:h1/work'], 'the drop is seen and the attach asks for the row that exists');
});

test('SESSIONS-7: the reverse change (a record row becomes the row of a creds entry that was added) keeps the reconnect too', async () => {
  const r = movingRig();
  r.rows.clear();
  r.rows.add('record:h1/work');
  r.reconnector.attached('record:h1/work', 'work', ANSWER);

  r.rows.clear();
  r.rows.add('session:t1');
  r.reconnector.sessionsChanged();
  r.close(255);
  r.clock.advance(BACKOFF_MS[0]);
  await flush();

  assert.deepEqual(r.attaches, ['session:t1']);
});

test('SESSIONS-7: a session that is removed from both sources still cancels its tracking', () => {
  const r = movingRig();
  r.reconnector.attached('session:t1', 'work', ANSWER);

  r.rows.clear();
  r.reconnector.sessionsChanged();

  assert.deepEqual(r.reconnector.tracked(), []);
});

test('SESSIONS-7: a session whose row key moved onto a key that is tracked already leaves one machine, not two', () => {
  const r = movingRig();
  r.rows.add('record:h1/work');
  r.reconnector.attached('session:t1', 'work', ANSWER);
  r.reconnector.attached('record:h1/work', 'work', ANSWER);

  r.rows.delete('session:t1');
  r.reconnector.sessionsChanged();

  assert.deepEqual(r.reconnector.tracked(), ['record:h1/work']);
});

// ── SESSIONS-4: a terminal title is not a host entry id ────────────────────────────────────────────────────────────────────────────────────────────────────

/** Two sessions on two host entries that share a name ("prod", in the folders staging and live) and a session name ("work"): their terminal text is the same, only the folder in the title differs. */
function twinRig(folders: readonly [string | undefined, string | undefined], listed: readonly TitleHost[] = [], tracked: readonly string[] = ['record:h-s/work', 'record:h-l/work']) {
  const clock = new FakeClock();
  const closes = new Set<(terminal: TerminalLike) => void>();
  const window: TerminalWindow = { onDidCloseTerminal: (listener) => { closes.add(listener); return { dispose: () => closes.delete(listener) }; } };
  const attaches: string[] = [];
  const hosts = new Map<string, { hostEntryId: string; folder: string | undefined }>([['record:h-s/work', { hostEntryId: 'h-s', folder: folders[0] }], ['record:h-l/work', { hostEntryId: 'h-l', folder: folders[1] }]]);
  const reconnector = new SessionsReconnector({
    window, clock, isSaved: (key) => hosts.has(key), say: () => undefined, hosts: () => listed, hostOf: (key) => hosts.get(key), rowKeyOf: () => undefined,
    attach: (key) => { attaches.push(key); return Promise.resolve({ kind: 'opened', terminal: 'prod [work]' }); },
  });
  tracked.forEach((key) => { reconnector.attached(key, 'work', 'prod [work]'); });
  const close = (title: string, code: number): void => { closes.forEach((listener) => { listener({ name: title, exitStatus: { code, reason: 2 } }); }); };

  return { clock, reconnector, attaches, close };
}

test('SESSIONS-4: the drop of a terminal reconnects the session of the host entry whose folder is in the title (live), and not the other host entry\'s session of the same names', async () => {
  const r = twinRig(['staging', 'live']);

  r.close('Creds SSH: live / prod [work]', 255);
  r.clock.advance(BACKOFF_MS[0]);
  await flush();

  assert.deepEqual(r.attaches, ['record:h-l/work'], 'the live session, only (the staging one is the first that the plain title match would find)');
  assert.deepEqual([...r.reconnector.tracked()].sort(), ['record:h-l/work', 'record:h-s/work']);
});

test('SESSIONS-4: a title that cannot be told apart (the folders are not known) is no session: no reconnect and nothing forgotten for either', async () => {
  const r = twinRig([undefined, undefined]);

  r.close('Creds SSH: staging / prod [work]', 255);
  r.clock.advance(BACKOFF_MS[0]);
  await flush();

  assert.deepEqual(r.attaches, []);
  assert.equal(r.reconnector.tracked().length, 2);
});

test('the drop of a terminal of ANOTHER host entry of the same name, whose session is not tracked, does not reconnect the tracked one', async () => {
  const hosts = [{ id: 'h-s', name: 'prod', folder: 'staging' }, { id: 'h-l', name: 'prod', folder: 'live' }];
  const r = twinRig(['staging', 'live'], hosts, ['record:h-s/work']);

  r.close('Creds SSH: live / prod [work]', 255);
  r.clock.advance(BACKOFF_MS[0]);
  await flush();
  assert.deepEqual(r.attaches, [], 'not its terminal');
  r.close('Creds SSH: staging / prod [work]', 255);
  r.clock.advance(BACKOFF_MS[0]);
  await flush();

  assert.deepEqual(r.attaches, ['record:h-s/work'], 'its own terminal');
});

test('a creds entry that was edited into another session keeps its row key, but a drop of the old terminal does not attach the new session: the tracking ends, or follows its session to another row', async () => {
  const shown = new Map([['session:t1', 'work']]);
  const r = movingRig((key, session) => shown.get(key) === session, (session) => [...shown].find(([, name]) => name === session)?.[0]);
  r.reconnector.attached('session:t1', 'work', ANSWER);

  shown.set('session:t1', 'other');
  r.close(255);
  r.clock.advance(10 * 60_000);
  await flush();
  assert.deepEqual(r.attaches, [], 'the row shows another session now');

  shown.set('session:t1', 'work');
  r.reconnector.attached('session:t1', 'work', ANSWER);
  shown.set('session:t1', 'other');
  shown.set('record:h1/work', 'work');
  r.reconnector.sessionsChanged();
  assert.deepEqual(r.reconnector.tracked(), ['record:h1/work'], 'the same session has another row: followed');
});
