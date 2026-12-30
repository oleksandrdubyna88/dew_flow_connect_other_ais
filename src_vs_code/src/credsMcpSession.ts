import { mkdtempSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { launch, type ProcessHandle, type Termination, type TreeOps } from './processLauncher';
import { readLine, replyOf, type Reply } from './credsMcpWire';
import type { CredsRoad } from './credsSpikeFacts';

/**
 * One child of the creds MCP and its JSON-RPC lines (epoch 4 E2, story s2, task t2).
 *
 * <p>The child is started as an executable with an argument list and never through a shell, and its WHOLE tree is ended when it is
 * killed (`killTree`): the creds MCP may start children of its own. Every request has a ceiling from the clock it is given, and a
 * request that waits holds no other: answers are matched by their id.</p>
 *
 * <p>No answer body is written to a log here or anywhere else in the client.</p>
 */

/** The clock of the client: a seam, so a test moves five minutes in no time. */
export interface Clock {
  readonly setTimeout: (action: () => void, ms: number) => unknown;
  readonly clearTimeout: (handle: unknown) => void;
}

/** The clock of the editor host. */
export const realClock: Clock = {
  setTimeout: (action, ms) => setTimeout(action, ms),
  clearTimeout: (handle) => { clearTimeout(handle as ReturnType<typeof setTimeout>); },
};

/** A request in flight: its answer, and the way to give it up. */
export interface Request {
  readonly reply: Promise<Reply>;
  readonly cancel: () => void;
}

/** What the session needs besides the road: the names of the environment the child is given. */
export interface SessionOptions {
  readonly envNames: readonly string[];
  /** A test seam: the outside world of the end of the tree (signals, process table), as the launcher's. Production never sets it. */
  readonly treeOps?: TreeOps;
}

/**
 * The variable by which creds-mcp learns which window asks (`Endpoints.WindowVariable` of the creds repository): it asks that window first for a session terminal, else the newest one, and with two windows the tab
 * then opens in the wrong one. Its value is the pid of the extension host, which this extension and creds share (both are `ui` extensions). A hint and no permission; a wrong value changes nothing.
 */
const WINDOW_VARIABLE = 'CREDS_WINDOW';

/** One answer line may not be longer than this many characters: a child that sends an endless line is ended, and its calls end as unreadable answers. */
export const MAX_LINE_CHARS = 1_048_576;

/**
 * The longest line that `chunk` finishes or leaves open, and the length of the unfinished tail, given the length of the open line before it. A line that this
 * chunk completes counts with what came before it: ten spaces and a newline can finish a line that is already over the limit.
 */
export const linesAfter = (before: number, chunk: string): { readonly longest: number; readonly tail: number } => {
  let longest = 0;
  let start = 0;
  let open = before;
  for (let end = chunk.indexOf('\n'); end !== -1; end = chunk.indexOf('\n', start)) {
    longest = Math.max(longest, open + end - start);
    start = end + 1;
    open = 0;
  }

  return { longest: Math.max(longest, open + chunk.length - start), tail: open + chunk.length - start };
};

/**
 * What a request that coai may give up needs besides its answer: `answered` gets the answer that comes after the request ended by a cancel or by its deadline (or `closed`, when the child ends first), once;
 * `kept` is called at the moment the session starts to keep the request, BEFORE the one who waits for it is told that it ended, so the guard of the call exists whenever anybody can see that the call is gone.
 */
export interface LateHandling {
  readonly answered: (reply: Reply) => void;
  readonly kept: () => void;
}

/** The protocol version this client speaks. */
const PROTOCOL_VERSION = '2025-06-18';

/** The versions whose `initialize`, `tools/list` and `tools/call` are the ones this client speaks: the one it asks for, which the released server answers, and the other dated versions of that wire. */
export const SPOKEN_VERSIONS: readonly string[] = [PROTOCOL_VERSION, '2025-11-25', '2025-03-26', '2024-11-05'];

/** Whether the result of `initialize` names a version that this client speaks. */
const speaks = (result: unknown): boolean => {
  const version = (result as { readonly protocolVersion?: unknown } | null)?.protocolVersion;

  return typeof version === 'string' && SPOKEN_VERSIONS.includes(version);
};

/** The name the client gives itself in `initialize`: no person, project or machine in it. */
const CLIENT_INFO = { name: 'coai-extension', version: '1' };

export class CredsSession {
  private readonly handle: ProcessHandle;
  /** The working directory of the child: a folder of its own, private to this user, and removed when the child has exited. */
  private readonly workDir = mkdtempSync(join(tmpdir(), 'coai-creds-'));
  private readonly pending = new Map<number, (reply: Reply) => void>();
  /** Requests that coai gave up (a cancel or its deadline) and that creds may still answer: the answer is handed to the handler, once. */
  private readonly late = new Map<number, (reply: Reply) => void>();
  private nextId = 1;
  private ended = false;
  private killed = false;
  private lineLength = 0;
  private startError = '';

  /** The tools the child lists; `undefined` until it has listed them, or when it cannot say. */
  public tools: ReadonlySet<string> | undefined;
  /** For each listed tool that declares its arguments (`inputSchema.properties`): the names of the arguments it takes. A tool that does not say is not in the map. */
  public toolArguments: ReadonlyMap<string, ReadonlySet<string>> = new Map();
  /** Whether the last `tools/list` of this child got NO answer in time (a timeout, not an answer that lacks the arguments): the list may still be read by asking again. */
  public listTimedOut = false;
  /** The version that the child named in its `initialize` answer, when it may be shown (`serverVersionOf`); `undefined` when it named none. */
  public serverVersion: string | undefined;

  public constructor(road: CredsRoad, private readonly clock: Clock, options: SessionOptions) {
    // Its own process group, ended as a group (SIGTERM, then SIGKILL; `taskkill /t` on Windows); only the names of the allow-list of the environment; a private
    // folder as the working directory, so neither the opened workspace nor a shared temp folder is where a program is searched for. The launcher's own line framing is bounded by the
    // limit that the session measures (WIRE-7), and a write that fails after it was made (the child closed its stdin) ends the session: nothing can be sent to it (WIRE-5).
    this.handle = launch(road.target, road.args, {
      killTree: true, onlyEnv: options.envNames, env: { [WINDOW_VARIABLE]: String(process.pid) }, cwd: this.workDir, maxLineChars: MAX_LINE_CHARS, onStdinError: () => { this.kill(); },
      ...(options.treeOps === undefined ? {} : { treeOps: options.treeOps }),
    });
    // The raw stream is subscribed at once: the launcher keeps what nobody has read, and the child lives as long as the window. It also measures the line.
    this.handle.onStdout((chunk) => { this.measure(chunk); });
    this.handle.onLine((line) => { this.onLine(line); });
    this.handle.onExit(() => { this.end(); });
    this.handle.onError((reason) => {
      this.startError = reason;
      this.end();
    });
  }

  /** Whether the child is really gone: it exited or failed to start. A killed child is not ended until it has exited. */
  public get isEnded(): boolean {
    return this.ended;
  }

  /** Whether this session can take no more requests (the child is gone, or it was killed and is on its way out): a new session is needed. */
  public get isUnusable(): boolean {
    return this.ended || this.killed;
  }

  /** The reason the child could not be started, or an empty string. */
  public get startFailure(): string {
    return this.startError;
  }

  /**
   * Sends a request. It ends by an answer, by `ms` on the clock, by `cancel` or by the end of the child — the first of these. With `late`, a request that ends by `cancel` or by the clock stays known:
   * creds does not cancel a dialog because coai stopped waiting, so its answer may come later, and it is handed to `late.answered` once (or `closed` when the child ends first). Re-review finding 5.
   */
  public request(method: string, params: unknown, ms: number, late?: LateHandling): Request {
    if (this.isUnusable) {
      return { reply: Promise.resolve({ kind: 'closed' }), cancel: () => undefined };
    }
    const id = this.nextId;
    this.nextId += 1;
    let settle: (reply: Reply) => void = () => undefined;
    const reply = new Promise<Reply>((resolve) => { settle = resolve; });
    const timer = this.clock.setTimeout(() => { finish({ kind: 'timeout' }); }, ms);
    const finish = (value: Reply): void => {
      if (this.pending.delete(id)) {
        this.clock.clearTimeout(timer);
        this.keepLate(id, value, late);
        settle(value);
      }
    };
    this.pending.set(id, finish);
    if (!this.handle.writeLine(JSON.stringify({ jsonrpc: '2.0', id, method, params }))) {
      finish({ kind: 'closed' });
    }

    return { reply, cancel: () => { this.cancel(id, finish); } };
  }

  /** A request that ended by a cancel or by its deadline may still be answered: its handler is kept until the answer or the end of the child (no time cut-off: creds does not cancel its dialog). */
  private keepLate(id: number, value: Reply, late: LateHandling | undefined): void {
    if (late !== undefined && (value.kind === 'timeout' || value.kind === 'cancelled')) {
      this.late.set(id, late.answered);
      late.kept();
    }
  }

  private cancel(id: number, finish: (reply: Reply) => void): void {
    if (this.pending.has(id)) {
      this.sendNotification('notifications/cancelled', { requestId: id, reason: 'The person stopped waiting.' });
      finish({ kind: 'cancelled' });
    }
  }

  /** Sends a notification: no answer is expected. */
  public sendNotification(method: string, params?: unknown): void {
    this.handle.writeLine(JSON.stringify({ jsonrpc: '2.0', method, ...(params === undefined ? {} : { params }) }));
  }

  /** The `initialize` request and the notification that follows its answer. */
  public initialize(ms: number): Request {
    const request = this.request('initialize', { protocolVersion: PROTOCOL_VERSION, capabilities: {}, clientInfo: CLIENT_INFO }, ms);

    return { cancel: request.cancel, reply: request.reply.then((reply) => this.afterInitialize(reply)) };
  }

  private afterInitialize(reply: Reply): Reply {
    if (reply.kind !== 'result') {
      return reply;
    }
    if (!speaks(reply.result)) {
      // A version that this client does not speak ends the session (MCP lifecycle): a protocol failure, before `notifications/initialized` and before any list.
      return { kind: 'error', code: -32602, message: 'Unsupported protocol version' };
    }
    this.sendNotification('notifications/initialized');

    return reply;
  }

  /**
   * Ends the child and its tree. Every request in flight ends as `closed` at once; the session is `ended` when the child has really exited, and not
   * before. A child that has already exited is not signalled (a pid can be reused). Safe to call twice.
   */
  public kill(): void {
    if (!this.ended && !this.killed) {
      this.handle.kill();
    }
    this.killed = true;
    this.finishAll({ kind: 'closed' });
  }

  /**
   * Ends the child and its tree and answers when they are GONE (the launcher's `terminate`: SIGTERM, then SIGKILL after its grace to what ignored it). For the end of the window.
   * It asks the launcher also when the child has exited: `ended` is the leader's close, and a descendant may outlive it. The launcher signals nothing for a tree it knows is gone.
   * The answer is the launcher's: `clean: false` says that a signal was refused or that part of the tree was still running when the wait ended (WIRE-6) — never turned into success here.
   */
  public stop(): Promise<Termination> {
    this.killed = true;
    this.finishAll({ kind: 'closed' });

    return this.handle.terminate();
  }

  private end(): void {
    this.ended = true;
    this.finishAll({ kind: 'closed' });
    try {
      rmSync(this.workDir, { recursive: true, force: true });
    } catch {
      // A folder that cannot be removed now (Windows keeps a working directory) is a few bytes in the temp folder, not a failure of the session.
    }
  }

  private finishAll(reply: Reply): void {
    const open = [...this.pending.values()];
    for (const finish of open) {
      finish(reply);
    }
    const gone = [...this.late.values()];
    this.late.clear();
    for (const handler of gone) {
      handler({ kind: 'closed' });
    }
  }



  /** An answer line that never ends is a child to end: its requests end as an answer that cannot be read. */
  private measure(chunk: string): void {
    const { longest, tail } = linesAfter(this.lineLength, chunk);
    this.lineLength = tail;
    if (longest > MAX_LINE_CHARS && !this.killed) {
      this.finishAll({ kind: 'error', code: -32700, message: 'The answer line is too long.' });
      this.kill();
    }
  }

  private onLine(line: string): void {
    const message = readLine(line);
    if (message.kind === 'request') {
      // coai offers the server nothing (no roots, no sampling): every request of the server is answered "no such method", so the server never waits for us.
      this.handle.writeLine(JSON.stringify({ jsonrpc: '2.0', id: message.id, error: { code: -32601, message: 'Method not found' } }));
    } else {
      this.deliver(replyOf(message));
    }
  }

  private deliver(answer: ReturnType<typeof replyOf>): void {
    if (answer === undefined) {
      return;
    }
    const late = this.late.get(answer.id);
    if (late !== undefined) {
      this.late.delete(answer.id);
      late(answer.reply);

      return;
    }
    this.pending.get(answer.id)?.(answer.reply);
  }
}
