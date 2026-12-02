import { launch, type ProcessHandle } from './processLauncher';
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

/** The protocol version this client speaks. */
const PROTOCOL_VERSION = '2025-06-18';

/** The name the client gives itself in `initialize`: no person, project or machine in it. */
const CLIENT_INFO = { name: 'coai-extension', version: '1' };

export class CredsSession {
  private readonly handle: ProcessHandle;
  private readonly pending = new Map<number, (reply: Reply) => void>();
  private nextId = 1;
  private ended = false;
  private startError = '';

  /** The tools the child lists; `undefined` until it has listed them, or when it cannot say. */
  public tools: ReadonlySet<string> | undefined;

  public constructor(road: CredsRoad, private readonly clock: Clock) {
    this.handle = launch(road.target, road.args, { killTree: true });
    this.handle.onLine((line) => { this.onLine(line); });
    this.handle.onExit(() => { this.end(); });
    this.handle.onError((reason) => {
      this.startError = reason;
      this.end();
    });
  }

  /** Whether the child is gone (it exited, failed to start or was killed): a new session is needed. */
  public get isEnded(): boolean {
    return this.ended;
  }

  /** The reason the child could not be started, or an empty string. */
  public get startFailure(): string {
    return this.startError;
  }

  /** Sends a request. It ends by an answer, by `ms` on the clock, by `cancel` or by the end of the child — the first of these. */
  public request(method: string, params: unknown, ms: number): Request {
    if (this.ended) {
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
        settle(value);
      }
    };
    this.pending.set(id, finish);
    if (!this.handle.writeLine(JSON.stringify({ jsonrpc: '2.0', id, method, params }))) {
      finish({ kind: 'closed' });
    }

    return { reply, cancel: () => { this.cancel(id, finish); } };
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
    if (reply.kind === 'result') {
      this.sendNotification('notifications/initialized');
    }

    return reply;
  }

  /** Ends the child and its tree. Every request in flight ends as `closed`. Safe to call twice. */
  public kill(): void {
    this.handle.kill();
    this.end();
  }

  private end(): void {
    this.ended = true;
    const open = [...this.pending.values()];
    for (const finish of open) {
      finish({ kind: 'closed' });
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
    if (answer !== undefined) {
      this.pending.get(answer.id)?.(answer.reply);
    }
  }
}
