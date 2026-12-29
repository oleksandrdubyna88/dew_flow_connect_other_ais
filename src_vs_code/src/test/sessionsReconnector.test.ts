import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { Clock } from '../credsMcpSession';
import type { TitleHost } from '../credsSessionContract';
import { BACKOFF_MS, stoppedMessage } from '../sessionReconnect';
import { SessionsReconnector, type AttachAnswer, type TerminalLike, type TerminalWindow } from '../sessionsReconnector';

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

// ── SESSIONS-7: the row key of a session that stays saved changes (creds entry gone, record stays, or the reverse) ─────────────────────────────────────────────────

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
