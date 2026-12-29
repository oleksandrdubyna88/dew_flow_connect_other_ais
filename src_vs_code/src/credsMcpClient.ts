import { CredsSession, realClock, type Clock, type LateHandling } from './credsMcpSession';
import {
  CONSENT_DEADLINE_MS, failed, outcomeOfReply, PLAIN_DEADLINE_MS, spoken, WAITING_SHOWN_AFTER_MS,
  type CredsOutcome, type Reply, type WaitingCall,
} from './credsMcpWire';
import { GREET_FIELD, NAMED_START_FIELDS, SESSION_ARGS, serverVersionOf } from './credsSessionContract';
import { CREDS_TOOLS, PUT_IMAGE_TOOL, SPIKE_FACTS, type CredsSpikeFacts } from './credsSpikeFacts';
import type { TreeOps, Termination, Unsubscribe } from './processLauncher';

/**
 * The one road from the extension to the creds MCP (epoch 4 E2, story s2, task t2; SPEC section C).
 *
 * <p>The creds MCP is started as a program with an argument list (the road of the spike, `credsSpikeFacts.ts`) and spoken to with
 * `initialize` and `tools/call`. Two deadlines, from the clock the client is given:</p>
 * <ul>
 *   <li>a call that never asks the person has 30 seconds;</li>
 *   <li>a call that can open a consent dialog has 5 minutes, and `waiting()` lists it, with a way to cancel it, after a short grace.</li>
 * </ul>
 * <p>Calls are matched by their id, so a call that waits for the person holds no other call. A deadline or a cancel ends THAT call;
 * the client stays usable. When the spike measured that creds answers no second call while a dialog is open
 * (`serializesCalls`), the client queues its calls and `waiting()` says which call waits for which.</p>
 *
 * <p>The child is started again only when it answers no call: it exited, never started, or did not answer a plain call in time
 * while no consent call was waiting. Nothing is sent but the tool name and the arguments the caller gives (entry ids and the
 * checked fields of story s3); no answer body is written to a log.</p>
 */

/** One argument: text, a number or a flag, or — for the `fields` of `creds_create` and the `start` of `creds_open_terminal` only — one flat object of those. */
export type CredsArgValue = string | number | boolean | Readonly<Record<string, string | number | boolean>>;

/** The arguments of a call: entry ids and checked fields. */
export type CredsArgs = Readonly<Record<string, CredsArgValue>>;

/** A call in flight: how it will end, and the way to give it up. */
export interface CredsCall {
  readonly id: number;
  readonly tool: string;
  /** Whether the call can open a consent dialog (so it has the long deadline). */
  readonly consent: boolean;
  readonly result: Promise<CredsOutcome>;
  /** Ends this call with the sentence that the person cancelled; the client stays usable. A call that has ended is not changed. */
  readonly cancel: () => void;
}

/** An answer that came after coai stopped waiting: what was asked and what creds answered. */
export interface LateAnswer {
  readonly tool: string;
  readonly args: CredsArgs;
  readonly outcome: CredsOutcome;
}

export interface CredsClientOptions {
  readonly facts?: CredsSpikeFacts;
  readonly clock?: Clock;
  /** Where a stop that could not be confirmed is said (one sentence). Default: the console, the one surface left when a window goes away (as `killLiveGroupsAndSay`). */
  readonly report?: (sentence: string) => void;
  /** A test seam: the outside world of the end of a child's tree. Production never sets it. */
  readonly treeOps?: TreeOps;
}

/** The options with what the client uses when one is not given. */
const withDefaults = (options: CredsClientOptions): { readonly facts: CredsSpikeFacts; readonly clock: Clock; readonly report: (sentence: string) => void } =>
  ({ facts: options.facts ?? SPIKE_FACTS, clock: options.clock ?? realClock, report: options.report ?? sayOnConsole });

/** What is said, on the console, when the tree of a creds MCP child was not confirmed gone. No answer body is in it: only what the launcher says about signals and processes. */
const sayOnConsole = (sentence: string): void => { console.error(sentence); };

/** Whether the road's target is an absolute path of this system: a bare name would be looked for in the working directory and on a search path. */
export function isAbsoluteTarget(target: string, platform: NodeJS.Platform = process.platform): boolean {
  return platform === 'win32' ? /^(?:[A-Za-z]:[\\/]|\\\\)/u.test(target) : target.startsWith('/');
}

interface Slot {
  readonly tool: string;
  readonly settle: (outcome: CredsOutcome) => void;
  done: boolean;
  phase: WaitingCall['phase'] | undefined;
  graceTimer: unknown;
  queueTimer: unknown;
  cancelRequest: (() => void) | undefined;
}

const isTool = (name: string): boolean => (CREDS_TOOLS as readonly string[]).includes(name);

/** A plain object: not `null` (whose `typeof` is `object`) and not an array. */
const isPlainObject = (value: unknown): boolean => typeof value === 'object' && value !== null && !Array.isArray(value);

/** The two objects that a call may carry: the tool and the key. */
const OBJECT_ARGUMENTS: ReadonlyMap<string, string> = new Map([['creds_create', 'fields'], ['creds_open_terminal', 'start']]);

/** An object is an argument of exactly two calls: the `fields` of `creds_create` and the `start` of `creds_open_terminal`. Any other object under any key of any tool is not sent (security verify E2S-25). */
const objectsAllowed = (tool: string, args: CredsArgs): boolean => Object.entries(args).every(([key, value]) => typeof value !== 'object' || (OBJECT_ARGUMENTS.get(tool) === key && isPlainObject(value)));

/** How a failed `initialize` is said, by how it ended (a result is not a failure). A child that never started is a creds MCP that is not there. */
const INITIALIZE_FAILURES: { readonly [K in Exclude<Reply['kind'], 'result'>]: (session: CredsSession, cure: string) => CredsOutcome } = {
  error: () => failed('protocol'),
  timeout: () => failed('silent'),
  closed: (session, cure) => (session.startFailure !== '' ? startFailed(session.startFailure, cure) : failed('closed')),
  cancelled: () => failed('closed'),
};

/** A child that never started: only a program that is not there (`ENOENT`) is "not found"; any other reason (`EACCES`, `EPERM`, …) is said as it is, with its code and no cure of installing. */
function startFailed(reason: string, cure: string): CredsOutcome {
  const code = reason.match(/\bE[A-Z0-9]{3,}\b/u)?.[0];

  return code === undefined || code === 'ENOENT' ? failed('absent', cure) : failed('not-started', code);
}

/** A session that was let go of: its stop, which answers when its tree is gone (or says that it could not be confirmed). */
interface Retired {
  readonly session: CredsSession;
  readonly stopped: Promise<Termination>;
}

export class CredsMcpClient {
  private readonly facts: CredsSpikeFacts;
  private readonly clock: Clock;
  private readonly report: (sentence: string) => void;
  private readonly treeOps: TreeOps | undefined;
  private session: Promise<CredsSession | CredsOutcome> | undefined;
  private live: CredsSession | undefined;
  /** The sessions that were let go of, each with its stop that is under way: kept until that stop has finished (the tree is gone), so `stop()` waits for it, and then removed. */
  private retiring: readonly Retired[] = [];
  /** The new `tools/list` that a session whose first one timed out is being asked for, shared by the calls that need it. */
  private relisting: { readonly session: CredsSession; readonly done: Promise<CredsSession> } | undefined;
  private tail: Promise<unknown> = Promise.resolve();
  private nextId = 1;
  private ahead = 0;
  private disposed = false;
  private readonly slots = new Map<number, Slot>();
  private listeners: readonly (() => void)[] = [];
  /** Calls that coai gave up and creds may still answer (a local cancel or deadline does not cancel creds' dialog): by the call's id. */
  private readonly lingeringCalls = new Map<number, { readonly tool: string; readonly args: CredsArgs; readonly session: CredsSession }>();
  private lateListeners: readonly ((late: LateAnswer) => void)[] = [];

  public constructor(options: CredsClientOptions = {}) {
    const given = withDefaults(options);
    this.facts = given.facts;
    this.clock = given.clock;
    this.report = given.report;
    this.treeOps = options.treeOps;
  }

  /** How many sessions that were let go of are still being stopped. */
  public get stopping(): number {
    return this.retiring.length;
  }

  /** What the road says about its miss: the cure that the "not found" sentence names, or empty. */
  private get cure(): string {
    return this.facts.roadSentence ?? '';
  }

  /** The calls that wait for the person, or for another call: what the view shows. */
  public waiting(): readonly WaitingCall[] {
    return [...this.slots.entries()].flatMap(([id, slot]) => (slot.phase === undefined || slot.done ? [] : [{ id, tool: slot.tool, phase: slot.phase }]));
  }

  /** Tells `listener` whenever `waiting()` changes. */
  public onWaiting(listener: () => void): Unsubscribe {
    this.listeners = [...this.listeners, listener];

    return () => { this.listeners = this.listeners.filter((known) => known !== listener); };
  }

  /** Whether a call of `tool` for the same `entry` and `session` that coai gave up may still be answered: a second call could open a second terminal. */
  public lingering(tool: string, args: CredsArgs): boolean {
    return [...this.lingeringCalls.values()].some((one) => one.tool === tool && one.args.entry === args.entry && one.args.session === args.session);
  }

  /** Tells `listener` whenever creds answers a call that coai had given up (a late "opened"). */
  public onLate(listener: (late: LateAnswer) => void): Unsubscribe {
    this.lateListeners = [...this.lateListeners, listener];

    return () => { this.lateListeners = this.lateListeners.filter((known) => known !== listener); };
  }

  /** Cancels the call `only` when it is one of those that `waiting()` lists; with no id, every call that it lists. */
  public cancelWaiting(only?: number): void {
    for (const waiting of this.waiting().filter((one) => only === undefined || one.id === only)) {
      this.slots.get(waiting.id)?.cancelRequest?.();
    }
  }

  /**
   * The fields of `creds_open_terminal`'s `start` that this creds MCP declares in its `tools/list` (creds-mcp 0.14.0 declares them; 0.13.0 does not), read before a session call is built so that an older creds is
   * never sent a field it refuses. It starts the child as any call would; no child, a failed list or a list without them is the empty set.
   */
  public async startFields(): Promise<ReadonlySet<string>> {
    return (await this.startFacts()).fields;
  }

  /**
   * The start fields and the version (`serverInfo.version` of its `initialize` answer, when it may be shown: `serverVersionOf`) of ONE child, read together BEFORE a session call, so that what is said
   * of a call names the child that was asked. No child or a failed open is no field and no version. `listTimedOut` says that the child gave no list in time: its fields are then not known, not absent.
   */
  public async startFacts(): Promise<{ readonly fields: ReadonlySet<string>; readonly version: string | undefined; readonly listTimedOut: boolean }> {
    const opened = this.disposed ? undefined : await this.open().catch(() => undefined);

    return opened instanceof CredsSession
      ? { fields: opened.toolArguments.get(START_KEY) ?? new Set(), version: opened.serverVersion, listTimedOut: opened.listTimedOut }
      : { fields: new Set(), version: undefined, listTimedOut: false };
  }

  /** Whether this creds MCP says that it can store an image: `no` when its tool list lacks the tool, `unknown` when there is no child or no list. Asked BEFORE the clipboard is read. */
  public async takesImages(): Promise<'yes' | 'no' | 'unknown'> {
    const opened = this.disposed ? undefined : await this.open().catch(() => undefined);

    return opened instanceof CredsSession ? takesImage((await this.withList(opened)).tools) : 'unknown';
  }

  /** Calls one tool. It never throws: every end is an outcome. */
  public call(tool: string, args: CredsArgs = {}): CredsCall {
    const id = this.nextId;
    this.nextId += 1;
    const consent = this.facts.consentTools.includes(tool);
    let settle: (outcome: CredsOutcome) => void = () => undefined;
    const result = new Promise<CredsOutcome>((resolve) => { settle = resolve; });
    const slot: Slot = { tool, settle, done: false, phase: undefined, graceTimer: undefined, queueTimer: undefined, cancelRequest: undefined };
    this.slots.set(id, slot);
    slot.cancelRequest = () => { this.end(id, slot, failed('cancelled')); };
    this.begin(id, slot, args, consent);

    return { id, tool, consent, result, cancel: () => { slot.cancelRequest?.(); } };
  }

  /** Ends the child and its tree and every call in flight, without waiting for the tree: the same shutdown as {@link stop}. Later calls end as `closed`. */
  public dispose(): void {
    void this.stop();
  }

  /**
   * The end of the window, and the ONE shutdown that {@link dispose} is too: the live session joins the sessions that are being stopped, and every caller gets the answer that ends when ALL their trees are GONE
   * (the launcher's `terminate`: SIGTERM, then SIGKILL after its grace to what ignored it) — a second call while the first still waits, and a call after `dispose`, wait for the same trees (re-review WIRE-1).
   * The tree is asked for also when the leader has already exited: a descendant may outlive it. On Windows that last case cannot be answered: there is no group and `taskkill /t` needs a living root, so a descendant
   * of a child that exited BY ITSELF is neither ended nor seen there (the known limit of processClosed.ts; WIRE-10). The editor host may stop before a timer fires, so a child that ignores SIGTERM must not be left to one.
   */
  public stop(): Promise<void> {
    if (this.live !== undefined) {
      this.retire(this.live);
    }
    const ended = this.retiring.map((one) => one.stopped);
    this.closeAll();

    // A stop that rejects has been said by `finished`: `stop()` and `dispose()` never reject for it.
    return Promise.allSettled(ended).then(() => undefined);
  }

  private closeAll(): void {
    this.disposed = true;
    this.lingeringCalls.clear();
    this.live = undefined;
    this.session = undefined;
    for (const [id, slot] of [...this.slots]) {
      this.end(id, slot, failed('closed'));
    }
  }

  private begin(id: number, slot: Slot, args: CredsArgs, consent: boolean): void {
    const refused = this.refusalBeforeStart(slot.tool, args);
    if (refused !== undefined) {
      this.end(id, slot, refused);

      return;
    }
    this.queueIfBusy(id, slot);
    this.ahead += 1;
    const run = this.previousCall().then(() => this.run(id, slot, args, consent));
    this.tail = run.catch(() => undefined).finally(() => { this.ahead -= 1; });
    // The unit boundary: whatever goes wrong inside one call ends that call, never the client.
    run.catch(() => { this.end(id, slot, failed('protocol')); });
  }

  private refusalBeforeStart(tool: string, args: CredsArgs): CredsOutcome | undefined {
    if (this.disposed) {
      return failed('closed');
    }
    if (!isTool(tool)) {
      return failed('unknown-tool', tool);
    }

    return objectsAllowed(tool, args) ? undefined : failed('protocol');
  }

  /** In queue mode the next call starts when the one before it has ended; otherwise at once. */
  private previousCall(): Promise<unknown> {
    return this.facts.serializesCalls ? this.tail : Promise.resolve();
  }

  /** In queue mode a call that waits behind another is shown as queued, and its wait has the consent ceiling. */
  private queueIfBusy(id: number, slot: Slot): void {
    if (this.facts.serializesCalls && this.ahead > 0) {
      this.show(slot, 'queued');
      slot.queueTimer = this.clock.setTimeout(() => { this.end(id, slot, failed('deadline', spoken(CONSENT_DEADLINE_MS))); }, CONSENT_DEADLINE_MS);
    }
  }

  private async run(id: number, slot: Slot, args: CredsArgs, consent: boolean): Promise<void> {
    if (slot.done) {
      return;
    }
    this.clock.clearTimeout(slot.queueTimer);
    this.show(slot, undefined);
    this.armWaiting(slot, consent, 'starting');
    const opened = await this.listed(await this.open(), slot.tool, args);
    if (slot.done) {
      return;
    }
    this.clock.clearTimeout(slot.graceTimer);
    this.show(slot, undefined);
    const usable = this.usable(opened, slot.tool, args);
    if (usable instanceof CredsSession) {
      await this.send(id, slot, usable, args, consent);
    } else {
      this.end(id, slot, usable);
    }
  }

  /** The session when it can be asked for `tool` with `args`; else the outcome that says why not (no creds MCP, or one too old for the tool or for one of its arguments). */
  private usable(opened: CredsSession | CredsOutcome, tool: string, args: CredsArgs): CredsSession | CredsOutcome {
    return opened instanceof CredsSession ? (toolProblem(opened, tool, args) ?? opened) : opened;
  }

  private async send(id: number, slot: Slot, session: CredsSession, args: CredsArgs, consent: boolean): Promise<void> {
    if (slot.done) {
      return; // a listener that was told that the row is gone (the `starting` row) may have cancelled the call: nothing is sent for it
    }
    const late = consent ? this.lateHandling(id, slot.tool, args, session) : undefined;
    const request = session.request('tools/call', { name: slot.tool, arguments: args }, consent ? CONSENT_DEADLINE_MS : PLAIN_DEADLINE_MS, late);
    slot.cancelRequest = () => { request.cancel(); this.end(id, slot, failed('cancelled')); };
    this.armWaiting(slot, consent, 'consent');
    const reply = await request.reply;
    this.end(id, slot, this.outcomeOf(reply, slot.tool, consent, session));
  }

  /**
   * A call that coai gave up (a cancel, or its own deadline) stays tracked, with the guard of its session, until creds answers it or the child ends (re-review round 2, finding 6): creds does not cancel
   * its dialog, so no time cut-off is right, and nothing else is opened for the same host entry and session meanwhile. The guard is set at the moment the session keeps the late handler — before anybody is told that
   * the call is gone, and so before a listener can stop the client (re-review WIRE-2) — and it ends when that handler is drained: by the answer, or by `closed` when the child ends or the client stops.
   */
  private lateHandling(id: number, tool: string, args: CredsArgs, session: CredsSession): LateHandling {
    return {
      kept: () => { this.lingeringCalls.set(id, { tool, args, session }); },
      answered: (reply) => { this.lateReply(id, tool, args, reply); },
    };
  }

  /** creds answered a call that coai had given up (or the child ended first, which is `closed`). */
  private lateReply(id: number, tool: string, args: CredsArgs, reply: Reply): void {
    this.lingeringCalls.delete(id);
    // The end of the child is announced too (`closed`): no answer can come any more, so the create that waited for it is over.
    const outcome = outcomeOfReply(reply, { tool, consent: true });
    for (const listener of this.lateListeners) {
      listener({ tool, args, outcome });
    }
  }

  /** A consent call is shown as waiting, for creds to start and say what it can do (`starting`) or for the person (`consent`), once it has waited a little: a call that creds answers from its policy never flickers in the view. */
  private armWaiting(slot: Slot, consent: boolean, phase: 'starting' | 'consent'): void {
    if (consent) {
      slot.graceTimer = this.clock.setTimeout(() => { this.show(slot, phase); }, WAITING_SHOWN_AFTER_MS);
    }
  }

  private outcomeOf(reply: Reply, tool: string, consent: boolean, session: CredsSession): CredsOutcome {
    if (reply.kind === 'timeout') {
      this.afterTimeout(consent, session);
    }

    return outcomeOfReply(reply, { tool, consent });
  }

  /** A consent call that is not answered is a person who did not answer. A plain call that is not answered, while no consent call waits, is a child that is wedged. */
  private afterTimeout(consent: boolean, session: CredsSession): void {
    if (!consent && !this.hasConsentCallInFlight()) {
      session.kill();
    }
  }

  private hasConsentCallInFlight(): boolean {
    return [...this.slots.values()].some((slot) => !slot.done && this.facts.consentTools.includes(slot.tool));
  }

  /**
   * The session, started now when there is none or the last one is gone. One start is shared by every call that asks while it runs. A start that REJECTS (no private folder could be made, so no
   * child exists) is not remembered: a later call starts again, and only the attempt that failed is forgotten, never a newer one (re-review WIRE-3).
   */
  private open(): Promise<CredsSession | CredsOutcome> {
    this.dropEnded();
    if (this.session === undefined) {
      const attempt = this.start();
      this.session = attempt;
      void attempt.catch(() => { if (this.session === attempt) { this.session = undefined; } });
    }

    return this.session;
  }

  private dropEnded(): void {
    if (this.live?.isUnusable === true) {
      this.forget(this.live);
    }
  }

  private async start(): Promise<CredsSession | CredsOutcome> {
    const session = this.newSession();
    if (session === undefined) {
      return failed('absent', this.cure);
    }
    this.live = session;
    const reply = await session.initialize(PLAIN_DEADLINE_MS).reply;
    const outcome = initializeFailure(session, reply, this.cure);
    if (outcome !== undefined) {
      this.forget(session);

      return outcome;
    }
    session.serverVersion = reply.kind === 'result' ? serverVersionOf(reply.result) : undefined;

    return this.withTools(session);
  }

  /** The session, with the tools and the arguments that the child lists (when it can say). */
  private async withTools(session: CredsSession): Promise<CredsSession> {
    const listed = await session.request('tools/list', {}, PLAIN_DEADLINE_MS).reply;
    const names = listed.kind === 'result' ? toolNames(listed.result) : undefined;
    session.tools = names;
    session.toolArguments = listed.kind === 'result' && names !== undefined ? toolArgumentNames(listed.result) : new Map();
    session.listTimedOut = listed.kind === 'timeout';

    return session;
  }

  /**
   * A call that carries an argument of the session road needs the list of the child (it is sent only when the list declares them). A list that got NO answer in time is not the final word on a child that
   * answers other calls: such a call asks for it once more, and the calls that meet the same wait share that one request (re-review WIRE-4). An answer that lacks the arguments, or an error, is final, and
   * a list that times out again leaves the call refused before it is sent, as before.
   */
  private listed(opened: CredsSession | CredsOutcome, tool: string, args: CredsArgs): Promise<CredsSession | CredsOutcome> {
    return listIsWorthAsking(opened, tool, args) ? this.withList(opened) : Promise.resolve(opened);
  }

  /** The session with its list: one that timed out is asked for once more, and the calls that meet the same wait share that request. */
  private withList(opened: CredsSession): Promise<CredsSession> {
    if (!lacksList(opened)) {
      return Promise.resolve(opened);
    }
    if (this.relisting?.session === opened) {
      return this.relisting.done;
    }
    const done: Promise<CredsSession> = this.withTools(opened).finally(() => { if (this.relisting?.done === done) { this.relisting = undefined; } });
    this.relisting = { session: opened, done };

    return done;
  }

  /** A session on the road of the facts, or `undefined` when there is no road or its target is not an absolute path. */
  private newSession(): CredsSession | undefined {
    const road = this.facts.road;
    if (road === undefined || !isAbsoluteTarget(road.target)) {
      return undefined;
    }

    return new CredsSession(road, this.clock, { envNames: this.facts.envNames, ...(this.treeOps === undefined ? {} : { treeOps: this.treeOps }) });
  }

  /** Ends the tree of a session that is let go of, also when its leader has exited and a descendant may still run; it stays listed until that has finished. */
  private retire(session: CredsSession): void {
    if (this.retiring.some((one) => one.session === session)) {
      return;
    }
    const retired: Retired = { session, stopped: session.stop() };
    this.retiring = [...this.retiring, retired];
    // Registered before any caller of `stop()` can wait on it, so a stop that is not clean has been SAID when `stop()` answers; and said once, though a session leaves `retiring` when its stop is over (WIRE-6).
    void retired.stopped.then((outcome) => { this.finished(retired, outcome); }, (reason: unknown) => { this.finished(retired, { clean: false, failed: String(reason) }); });
  }

  private finished(retired: Retired, outcome: Termination): void {
    this.retiring = this.retiring.filter((one) => one !== retired);
    if (!outcome.clean) {
      this.report(`ConnectOtherAIs: the tree of a creds MCP child was not confirmed gone when its stop ended: ${outcome.failed}`);
    }
  }

  private forget(session: CredsSession): void {
    this.retire(session);
    if (this.live === session) {
      this.live = undefined;
      this.session = undefined;
    }
  }

  private show(slot: Slot, phase: WaitingCall['phase'] | undefined): void {
    if (slot.phase !== phase) {
      slot.phase = phase;
      this.changed();
    }
  }

  /** Ends one call, once: its timers stop, it leaves `waiting()`, and its promise is answered. */
  private end(id: number, slot: Slot, outcome: CredsOutcome): void {
    if (slot.done) {
      return;
    }
    slot.done = true;
    this.clock.clearTimeout(slot.graceTimer);
    this.clock.clearTimeout(slot.queueTimer);
    const wasShown = slot.phase !== undefined;
    this.slots.delete(id);
    slot.settle(outcome);
    if (wasShown) {
      this.changed();
    }
  }

  private changed(): void {
    for (const listener of this.listeners) {
      listener();
    }
  }
}

/** The outcome of an `initialize` that was not answered with a result (the child is ended), or `undefined` when it was. */
function initializeFailure(session: CredsSession, answered: Reply, cure: string): CredsOutcome | undefined {
  if (answered.kind === 'result') {
    return undefined;
  }
  session.kill();

  return INITIALIZE_FAILURES[answered.kind](session, cure);
}

/** What a tool list says about images: a list that was not read says nothing. */
function takesImage(tools: ReadonlySet<string> | undefined): 'yes' | 'no' | 'unknown' {
  if (tools === undefined) {
    return 'unknown';
  }

  return tools.has(PUT_IMAGE_TOOL) ? 'yes' : 'no';
}

/** Whether the list of the child lacks the tool. A list that was not read lacks nothing, but an image is sent only to a creds that names its tool. */
const lacksTool = (session: CredsSession, tool: string): boolean => (session.tools === undefined ? tool === PUT_IMAGE_TOOL : !session.tools.has(tool));

/** Why `tool` cannot be asked with `args` of this creds MCP: it lacks the tool, or one of its arguments. `undefined` when it can. */
function toolProblem(session: CredsSession, tool: string, args: CredsArgs): CredsOutcome | undefined {
  if (lacksTool(session, tool)) {
    return failed('too-old', tool);
  }

  return takesArguments(session, tool, args) ? undefined : failed('too-old-argument', tool);
}

/** Whether a live session got no answer to its list in time. */
const lacksList = (session: CredsSession): boolean => session.listTimedOut && !session.isUnusable;

/** Whether `opened` is a live session whose list got no answer in time and `tool` with `args` needs that list. */
const listIsWorthAsking = (opened: CredsSession | CredsOutcome, tool: string, args: CredsArgs): opened is CredsSession =>
  opened instanceof CredsSession && lacksList(opened) && carriedSessionArguments(tool, args).length > 0;

/** The arguments of the session road that a call of `tool` carries: only `creds_open_terminal` has them. */
const carriedSessionArguments = (tool: string, args: CredsArgs): readonly string[] => (tool === 'creds_open_terminal' ? SESSION_ARGS.filter((name) => name in args) : []);

/**
 * Whether the creds MCP's own list of arguments for `tool` has every argument of the session road that `args` carries (`session`, `sessionMode`, `start` of `creds_open_terminal`). An older creds does not list them
 * and ignores them, so it would open a plain shell and say nothing: the call is ended here, before any dialog is raised. FAIL CLOSED (code gate finding 7): a call that carries one of them is sent only
 * when `tools/list` was read and declares the tool's properties; a failed list, a tool with no `inputSchema` and an `inputSchema` with no `properties` all end it as "update creds". A call that carries
 * none of them is not judged.
 */
function takesArguments(session: CredsSession, tool: string, args: CredsArgs): boolean {
  const carried = carriedSessionArguments(tool, args);
  if (carried.length === 0) {
    return true;
  }
  const known = session.toolArguments.get(tool);

  return known !== undefined && carried.every((name) => known.has(name)) && startFieldsKnown(session, args);
}

/** Whether every NEW field of the `start` that a call carries (`name`, `sessionId`, `resumeIfSaved`, `greet`) is declared by the list: an older creds-mcp refuses them, and its window would too. FAIL CLOSED like the arguments. */
function startFieldsKnown(session: CredsSession, args: CredsArgs): boolean {
  const start = asRecord(args.start);
  const carried = start === undefined ? [] : [...NAMED_START_FIELDS, GREET_FIELD].filter((name) => name in start);
  const known = session.toolArguments.get(START_KEY);

  return carried.every((name) => known?.has(name) === true);
}

const asRecord = (value: unknown): Record<string, unknown> | undefined => (isPlainObject(value) ? (value as Record<string, unknown>) : undefined);

/** The property names of a tool's `inputSchema.properties`, or `undefined` when the tool does not declare them. */
const schemaProperties = (tool: Record<string, unknown>): Record<string, unknown> | undefined => asRecord(asRecord(tool.inputSchema)?.properties);

/** One listed tool as its name and the names of its properties, or `undefined` when it is no tool or declares none. */
function propertyNames(listed: unknown): readonly [string, ReadonlySet<string>] | undefined {
  const tool = asRecord(listed);
  if (tool === undefined || typeof tool.name !== 'string') {
    return undefined;
  }
  const properties = schemaProperties(tool);

  return properties === undefined ? undefined : [tool.name, new Set(Object.keys(properties))];
}

/** The key under which the names of `creds_open_terminal`'s `start.properties` are kept beside the tools' own argument names. */
const START_KEY = 'creds_open_terminal.start';

/** The names of the properties of `start` that the listed `creds_open_terminal` declares, as one more entry of the map; none when it declares none. */
function startPropertyNames(listed: unknown): readonly (readonly [string, ReadonlySet<string>])[] {
  const tool = asRecord(listed);
  const start = tool?.name === 'creds_open_terminal' ? startSchemaOf(tool) : undefined;

  return start === undefined ? [] : [[START_KEY, new Set(Object.keys(start))]];
}

/** The `properties` of the `start` property of a tool's `inputSchema`, or `undefined`. */
const startSchemaOf = (tool: Record<string, unknown>): Record<string, unknown> | undefined => asRecord(asRecord(schemaProperties(tool)?.start)?.properties);

/** For each tool of a `tools/list` result that has an `inputSchema.properties` object: the names of its properties; and the names of `creds_open_terminal`'s `start` properties under {@link START_KEY}. */
function toolArgumentNames(result: unknown): ReadonlyMap<string, ReadonlySet<string>> {
  const tools = asRecord(result)?.tools;

  return new Map((Array.isArray(tools) ? tools : []).flatMap((one: unknown) => { const found = propertyNames(one); return [...(found === undefined ? [] : [found]), ...startPropertyNames(one)]; }));
}

/** The names in a `tools/list` result, or `undefined` when the result has no list. */
function toolNames(result: unknown): ReadonlySet<string> | undefined {
  const tools = (result as { readonly tools?: unknown } | null)?.tools;
  if (!Array.isArray(tools)) {
    return undefined;
  }

  return new Set(tools.flatMap((tool: unknown) => {
    const name = (tool as { readonly name?: unknown } | null)?.name;

    return typeof name === 'string' ? [name] : [];
  }));
}
