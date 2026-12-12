import { spawn, spawnSync } from 'node:child_process';
import { tmpdir } from 'node:os';
import { win32 } from 'node:path';
import { CLEAN, KILL_GRACE_MS, type GroupSignal, type Termination, type TreeOps, REAL_OPS, killTreesNow, signalGroup, terminateTree } from './processTermination';

export { CLEAN, KILL_GRACE_MS, REAL_OPS, signalGroup, terminateTree, type GroupSignal, type Termination, type TreeOps };

/**
 * The one place this extension starts a process it controls.
 *
 * <p>It is the version probe's own launcher, WIDENED rather than copied. Every guard below was
 * written against a real failure — a `.cmd` that throws synchronously instead of emitting `error`,
 * a shell probe whose grandchild outlived the kill, a bare `taskkill` that could be a file planted
 * in an opened workspace, a working directory `cmd.exe` searches before the PATH. A second launcher
 * would have had to learn each of them again, and the one already in the tree (`wslNetwork.ts`)
 * shows how that goes: it has a different stdio contract and none of this hardening.</p>
 *
 * <p><b>Why a handle and not a promise.</b> `capture` wants the whole output and then the exit code,
 * which a promise says well. A chat session wants to write a line, read lines back, and keep the
 * process for the next question — which a promise cannot say at all. One launcher answers both.</p>
 *
 * <p><b>The one deliberate exception to "one spawn site".</b> `killTree` starts `taskkill.exe`
 * itself — awaited (`spawnTaskkill`) and, for the end of a host that cannot await, synchronous (`taskkillNow`, `spawnSync`) — so this file contains three process starts rather than one. It is named here because a
 * structural guard that counts spawns will find it and should not treat it as a regression: killing
 * a tree is not launching a child, it takes no handle, produces no output anybody reads, and is
 * unref'd immediately. Raised by codex on the code round of this very change, and answered by saying
 * so rather than by hiding it behind an injected primitive that would have one implementation.</p>
 *
 * <p><b>A kill takes the whole tree, on every platform</b> (`common/security.md`, External processes). Win32: `taskkill /t /f`. Elsewhere
 * every child leads a process group of its own and a kill signals the group — SIGTERM, then SIGKILL after `KILL_GRACE_MS` — so a
 * shell, an `ssh` or a forking CLI leaves nothing running after a timeout. Until 2026-12-10 that half was `child.kill()` only
 * (`research/module_extension.md`, "The launcher kills the whole tree off Windows too").</p>
 *
 * <p><b>Two details are load-bearing.</b> The exit event fires on `close`, not `exit`: `exit` can
 * arrive with output still buffered, and a truncated banner parses to no version at all. And every
 * subscription is late-safe — output that arrived before anybody subscribed is replayed to the first
 * subscriber, because a short-lived child can print its whole answer and close before the caller's
 * next line runs.</p>
 */

/** How much stderr is worth keeping. Enough for a stack or a refusal; not a leak. */
const STDERR_TAIL_MAX = 8000;

/** Stop receiving. Returned by every stream subscription — see `ProcessHandle.onLine`. */
export type Unsubscribe = () => void;

export interface LaunchOptions {
  /** Run through the platform shell. Only the Windows shim case sets this — see `needsShell`. */
  readonly shell?: boolean;
  /** The child's working directory. Defaults per `workingDirectory` — a shell never gets the cwd. */
  readonly cwd?: string;
  /**
   * Variables ADDED to what the child would have inherited — never a replacement for it.
   *
   * <p><b>Why it exists (issue #115).</b> The server resolves its data directory from its OWN
   * environment, and a directory a person chose is persisted in a SETTING, because a VS Code window
   * has no `COAI_DATA_DIR` to read. Every read of the rounds database is a spawn of that binary, so
   * without this the panel asks the default directory about a history that lives on a NAS and reports
   * "no rounds yet" — the two halves disagreeing by construction, which is the state the storage
   * section exists to diagnose.</p>
   *
   * <p><b>Added, not replacing</b>, and the distinction is load-bearing: node hands a child exactly
   * the map it is given, so `{ COAI_DATA_DIR }` alone is a child with no `PATH`, no `SystemRoot` and
   * no `APPDATA`. On Windows that is not a wrong answer, it is a process that never starts.</p>
   */
  readonly env?: Readonly<Record<string, string>>;
  /**
   * Kill the child's WHOLE tree, with no shell in the way (E2.S2, X8).
   *
   * <p>Since the second review round of #1105 this changes nothing on ANY platform: on win32 every timeout or cancellation of every launch — a direct
   * executable with no shell as well — is `taskkill /pid <pid> /t /f`, awaited, because a child that starts children of its own (`ssh` with a `ProxyJump` or a
   * `ProxyCommand`) would leave them running after a `child.kill()`. The option stays so that the callers that ask for the tree keep saying so.</p>
   *
   * <p><b>Off win32 the option changes nothing, because the tree is ALWAYS killed</b> (`common/security.md`: the whole tree,
   * for every caller): every child leads a process group of its own and a kill signals the group — see
   * {@link signalGroup}. Until 2026-12-10 this was `child.kill()` only there, and every descendant of a timed-out `sh`, `ssh`
   * or forking CLI outlived the timeout.</p>
   */
  readonly killTree?: boolean;
  /**
   * Names taken OUT of the copy of the inherited environment, compared without case (E3.S1, § W3): Windows keys are not case-sensitive and a
   * spread of `process.env` keeps the case a key was written in. With it the child gets a full copy less those keys, never an empty map.
   */
  readonly withoutEnv?: readonly string[];
  /** A test seam: the outside world of the tree termination (`send`, the process table, the clock). Production never sets it. */
  readonly treeOps?: TreeOps;
  /** A test seam: the platform the ending takes its road for, and the `taskkill` it runs there. Production never sets it. */
  readonly endOps?: Partial<Omit<EndOps, 'tree'>>;
}

/** What ending a child needs from the outside: the signals and the table off win32, `taskkill` on it. Injected so the Windows road is a test on any machine. */
export interface EndOps {
  readonly tree: TreeOps;
  readonly platform: () => NodeJS.Platform;
  readonly taskkill: (pid: number) => Promise<Taskkilled>;
}

const REAL_END: EndOps = { tree: REAL_OPS, platform: () => process.platform, taskkill: (pid) => spawnTaskkill(pid) };

/**
 * What a child's environment actually is: this process's, with the caller's additions on top.
 *
 * <p>Its own exported function so the rule is TESTED rather than trusted — the same reason
 * {@link workingDirectory} is one.</p>
 *
 * <p>Absent and empty answer alike: `undefined`, so `spawn` is handed no `env` key at all and takes
 * its own inherited-environment path. Passing `{}` would be an EMPTY environment, which is the
 * failure the field's own remark describes; passing `{ ...process.env }` would be a copy nobody
 * asked for, made on every version probe and every repaint.</p>
 */
export function childEnvironment(
  additions: Readonly<Record<string, string>> | undefined,
  inherited: NodeJS.ProcessEnv = process.env,
  without: readonly string[] = [],
): NodeJS.ProcessEnv | undefined {
  return changesNothing(additions, without) ? undefined : minus({ ...inherited, ...additions }, without);
}

/** No addition and no name to take out: the spawn is handed no `env` key at all. */
const changesNothing = (additions: Readonly<Record<string, string>> | undefined, without: readonly string[]): boolean =>
  (additions === undefined || Object.keys(additions).length === 0) && without.length === 0;

/** The environment less the names, compared without case: Windows keys are not case-sensitive. */
function minus(env: NodeJS.ProcessEnv, without: readonly string[]): NodeJS.ProcessEnv {
  const out = new Set(without.map((name) => name.toLowerCase()));

  return Object.fromEntries(Object.entries(env).filter(([key]) => !out.has(key.toLowerCase())));
}

export interface ProcessHandle {
  /**
   * The child's process id, or 0 when it never started.
   *
   * <p>For the LEDGER, and for nothing else here: a chat child is written down as it starts so a
   * force-killed editor cannot leave an authenticated CLI running. Killing by this number is only
   * safe against a process whose identity has been re-checked — see `chatLedger.ts`, and the note
   * on `killTree` below for why the launcher itself never does it.</p>
   */
  readonly pid: number;
  /** Write one line (a newline is appended). `false` when the pipe is already gone. */
  writeLine(line: string): boolean;
  /**
   * Write, then CLOSE the input — for a child that reads its whole prompt and then works.
   *
   * <p>`codex exec -` is the case: it reads instructions from stdin and waits for more until the
   * stream ends, so a turn written without this simply never starts. A persistent vendor must never
   * be sent it — closing the pipe there ends the conversation.</p>
   */
  writeAndEnd(text: string): boolean;
  /** Raw stdout as it arrives. Replayed to the first subscriber; unsubscribe when done. */
  onStdout(listener: (chunk: string) => void): Unsubscribe;
  /** Whole stdout lines, split across chunk boundaries, each delivered once. */
  onLine(listener: (line: string) => void): Unsubscribe;
  /** The exit code, once, on `close`. Never fires after `onError`. Late-safe. */
  onExit(listener: (code: number) => void): void;
  /** The child could not be started, or died of its own error. Fires once. Late-safe. */
  onError(listener: (reason: string) => void): void;
  /** The tail of what the child wrote to stderr — or why it never started. */
  stderrTail(): string;
  /**
   * Kill what we started and everything it started, without waiting. Safe to call twice; the same ending as {@link terminate}.
   *
   * <p>For the caller that is going away anyway (a closing tab, a disposing host). A caller that TIMES OUT or CANCELS and then reports
   * the run as ended awaits {@link terminate} instead, so that it does not report a tree that was only asked to go.</p>
   */
  kill(): void;
  /**
   * Kill the whole tree and answer when it is GONE (`common/security.md`: before the launcher returns). Never rejects; the same promise on every call.
   *
   * <p>Off win32: SIGTERM to the child's group and to every descendant that left it, SIGKILL after `KILL_GRACE_MS` to whatever ignored
   * it, then it waits until nothing of the tree runs. On win32: `taskkill /t /f` when a shell is in the way or the launch asked for
   * `killTree`, awaited until it exits. The answer is `{ clean: true }` only when no signal was refused and the tree is gone; a refusal
   * (`EPERM`) is `{ clean: false, failed }`, with the child ended alone by `child.kill()` as the fallback — never reported as a tree kill.</p>
   */
  terminate(): Promise<Termination>;
}

/**
 * Where a child runs.
 *
 * <p>Its own function so the rule can be TESTED rather than trusted: a shell that is handed no
 * working directory inherits the extension host's, which in VS Code is the opened workspace — and
 * `cmd.exe` searches the working directory before the PATH. A workspace holding a file named like
 * the tool being probed would then run with the host's privileges. The caller may still choose a
 * directory; what it may not do is leave a shell pointed at somebody's checkout by omission.
 * (gemini, the code round.)</p>
 */
export function workingDirectory(shell: boolean, cwd: string | undefined): string | undefined {
  if (cwd !== undefined) {
    return cwd;
  }

  return shell ? tmpdir() : undefined;
}

/**
 * Start a process, or answer with a handle that is already in the error state.
 *
 * <p><b>`spawn` can THROW rather than emit `error`</b>, and it does for a real case: node refuses a
 * `.cmd` without a shell with a synchronous `EINVAL` (the 2024 argument-injection fix). Measured on
 * `codex.cmd`, where the exception escaped `render` and the panel stopped repainting — which is why
 * the try/catch is around the call itself and not only in an `error` handler.</p>
 */
export function launch(target: string, args: readonly string[], options: LaunchOptions = {}): ProcessHandle {
  const shell = options.shell === true;
  const cwd = workingDirectory(shell, options.cwd);
  const env = childEnvironment(options.env, process.env, options.withoutEnv);

  let child: ReturnType<typeof spawn> | undefined;
  let failure = '';
  try {
    child = spawn(target, [...args], {
      shell,
      windowsHide: true,
      ...ownGroup(),
      ...(cwd === undefined ? {} : { cwd }),
      ...(env === undefined ? {} : { env }),
    });
  } catch (reason) {
    failure = reason instanceof Error ? reason.message : String(reason);
  }

  return child === undefined ? failedHandle(failure) : liveHandle(child, { ...REAL_END, ...options.endOps, tree: options.treeOps ?? REAL_OPS });
}

/**
 * Off win32 the child leads a process group of its own (`setsid`: group id = its pid), so that a kill can reach its whole tree.
 *
 * <p>`detached` is not `unref`: the pipes stay ours, the launcher still waits for `close`, and the child is still ours to kill. What
 * changes is what the child is NOT part of any more — the extension host's group and session: it has no controlling terminal and a
 * signal sent to the host's group (a terminal's hangup, a Ctrl+C in the shell that started the editor) no longer reaches it. Every
 * child here has piped stdio, so none reads a terminal; and a chat child that outlives a force-killed editor is the case
 * `chatLedger.ts` already exists for. On win32 `detached` means a console of its own, so it is not set there: `taskkill /t` is that
 * platform's tree.</p>
 */
function ownGroup(): { readonly detached?: true } {
  return process.platform === 'win32' ? {} : { detached: true };
}

/**
 * A handle for a child that never started.
 *
 * <p>Its `stderrTail` carries the REASON rather than an empty string. A caller that shows "could not
 * be read" and nothing else leaves somebody guessing between a missing binary, a denied permission
 * and a rejected argument — three different things to do next. (local and gemini, the code round.)</p>
 */
function failedHandle(reason: string): ProcessHandle {
  return {
    pid: 0,
    writeLine: () => false,
    writeAndEnd: () => false,
    onStdout: () => () => undefined,
    onLine: () => () => undefined,
    onExit: () => undefined,
    onError: (listener) => {
      listener(reason);
    },
    stderrTail: () => reason,
    kill: () => undefined,
    terminate: () => Promise.resolve(CLEAN),
  };
}

/**
 * A stream of values that holds what it emitted until somebody is listening.
 *
 * <p>The replay is the point. A child can write its whole answer and close before the caller's next
 * statement runs, and an `onLine` that only appends a listener loses that answer for ever — codex
 * and gemini raised it independently. What is held is handed to the FIRST subscriber and then
 * dropped: a second subscriber joining later is joining a conversation in progress, and pretending
 * otherwise would deliver one line twice.</p>
 */
function replayingFan<T>(): { emit(value: T): void; on(listener: (value: T) => void): Unsubscribe } {
  let listeners: readonly ((value: T) => void)[] = [];
  /**
   * What was emitted before anybody subscribed — APPENDED, never rebuilt.
   *
   * <p>This is the one array in this file that is mutated, and the reason is a measurement.
   * `held = [...held, value]` copies the whole buffer on every event, so a child writing n lines
   * that nobody reads costs O(n²): 130 000 emits took **64.09 s** that way and **0.01 s** with an
   * append. A caller that only wants stdout never subscribes to `onLine`, so every line of every
   * such call paid it — and `coai-mcp --log`, whose 4.9 MB arrive in 368 ms, then took **19.7 s** to
   * reach `close`. That is past the 8-second cap in `capture`, which answers `(-1, '')` and throws
   * the payload away, which is why the Review rounds page showed no findings and no decisions at
   * all: three separate complaints, one copy.</p>
   *
   * <p>`coding-style.md` forbids mutating what a CALLER can see. Nothing can see this one: it is
   * private to the closure, never returned, never passed to a listener — the drain hands the array
   * away and puts a fresh one here, so the only mutation left is the append itself, which is what
   * every accumulator in this extension already does. The values themselves are never touched.</p>
   */
  let held: T[] = [];
  let opened = false;

  return {
    emit(value: T): void {
      if (!opened) {
        held.push(value);
        return;
      }
      for (const listener of listeners) {
        listener(value);
      }
    },
    on(listener: (value: T) => void): Unsubscribe {
      opened = true;
      listeners = [...listeners, listener];
      // Swapped for a fresh array rather than emptied, so the drain costs one reference and not a
      // shift of every element — and it is taken BEFORE the loop, so a listener that emits while it
      // is being replayed to cannot see a half-drained buffer.
      const pending = held;
      held = [];
      for (const value of pending) {
        listener(value);
      }

      // Without this, a chat session that subscribes per turn leaves every past turn's callback in
      // the list, and turn 100's answer is delivered to ninety-nine stale handlers. (codex, gemini.)
      return () => {
        listeners = listeners.filter((known) => known !== listener);
      };
    },
  };
}

/** A thing that happens at most once, and is still heard by whoever asks afterwards. */
function onceFan<T>(): { fire(value: T): boolean; on(listener: (value: T) => void): void } {
  let listeners: readonly ((value: T) => void)[] = [];
  let fired: { value: T } | undefined;

  return {
    fire(value: T): boolean {
      if (fired !== undefined) {
        return false;
      }
      fired = { value };
      for (const listener of listeners) {
        listener(value);
      }

      return true;
    },
    on(listener: (value: T) => void): void {
      if (fired !== undefined) {
        listener(fired.value);
        return;
      }
      listeners = [...listeners, listener];
    },
  };
}

/**
 * Whole lines out of a stream that arrives in arbitrary pieces.
 *
 * <p>A line is only whole once its terminator has arrived; whatever follows the last one waits for
 * the next chunk. This is the split a naive `chunk.split('\n')` gets wrong exactly when the pipe is
 * busiest. `flush` exists because a child that prints without a final newline still printed a line.</p>
 */
function lineSplitter(deliver: (line: string) => void): { push(text: string): void; flush(): void } {
  let pending = '';

  return {
    push(text: string): void {
      pending += text;
      const parts = pending.split(/\r?\n/);
      pending = parts.pop() ?? '';
      for (const line of parts) {
        deliver(line);
      }
    },
    flush(): void {
      if (pending.length === 0) {
        return;
      }
      const last = pending;
      pending = '';
      deliver(last);
    },
  };
}

function liveHandle(child: ReturnType<typeof spawn>, ops: EndOps): ProcessHandle {
  const stdout = replayingFan<string>();
  const lines = replayingFan<string>();
  const exited = onceFan<number>();
  const errored = onceFan<string>();
  const splitter = lineSplitter((line) => lines.emit(line));
  const stderr = { tail: '' };
  const closed = { done: false };
  const ending = terminator(child, ops, closed, (failed) => {
    // Not swallowed: a tree kill that could not be done is why a vendor process is still running, and that sentence belongs where
    // the caller already looks. (codex, the code round.)
    stderr.tail = `${stderr.tail}\n[coai] tree kill failed: ${failed}`.slice(-STDERR_TAIL_MAX);
  });
  trackLive(child);

  // Decode as text on the STREAM, not per chunk: a Cyrillic character split across a chunk boundary
  // becomes two replacement characters if each half is decoded alone, and the passages this launcher
  // exists to carry are routinely Russian. (gemini, the code round.)
  child.stdout?.setEncoding('utf8');
  child.stderr?.setEncoding('utf8');

  child.stdout?.on('data', (text: string) => {
    stdout.emit(text);
    splitter.push(text);
  });
  child.stderr?.on('data', (text: string) => {
    stderr.tail = `${stderr.tail}${text}`.slice(-STDERR_TAIL_MAX);
  });

  // EPIPE on a pipe whose reader has gone arrives ASYNCHRONOUSLY, so no try/catch around `write` can
  // see it. Unhandled, node makes it a fatal exception and the extension host dies with it — the one
  // finding in this round that took a whole editor down. (gemini, Blocking.)
  child.stdin?.on('error', () => undefined);

  child.on('error', (reason: Error) => {
    // The reason goes into the tail as well as to the listener. A missing binary does NOT throw
    // synchronously on Windows — it arrives here, asynchronously — so a caller that only reads
    // `stderrTail` to explain a failure would have found it empty for the commonest failure there
    // is. Caught by the test written for the failed-handle half of the same finding.
    stderr.tail = `${stderr.tail}[coai] ${reason.message}`.slice(-STDERR_TAIL_MAX);
    errored.fire(reason.message);
  });
  child.on('close', (code) => {
    // BEFORE anything listens: a listener that ends the child in its own exit callback must already know whether anything is left to end.
    settleAfterClose(child, ops, closed);
    splitter.flush();
    exited.fire(code ?? -1);
  });

  return {
    pid: child.pid ?? 0,
    writeLine: (line) => writeLine(child, line),
    writeAndEnd: (text) => writeAndEnd(child, text),
    onStdout: stdout.on,
    onLine: lines.on,
    onExit: exited.on,
    onError: errored.on,
    stderrTail: () => stderr.tail,
    kill: ending.kill,
    terminate: ending.terminate,
  };
}

/** The whole prompt and then EOF, or `false` when the pipe has gone. Never throws. */
function writeAndEnd(child: ReturnType<typeof spawn>, text: string): boolean {
  const stdin = child.stdin;
  if (stdin === null || stdin.destroyed || stdin.writableEnded) {
    return false;
  }
  try {
    stdin.end(text);

    return true;
  } catch {
    return false;
  }
}

/** One line into the child, or `false` when the pipe has gone. Never throws. */
function writeLine(child: ReturnType<typeof spawn>, line: string): boolean {
  const stdin = child.stdin;
  if (stdin === null || stdin.destroyed || stdin.writableEnded) {
    return false;
  }
  try {
    stdin.write(`${line}\n`);

    return true;
  } catch {
    // A pipe that closed between the check and the write is a state, not an exception: the caller
    // learns the turn failed from `onExit`/`onError`, which is where it can say so.
    return false;
  }
}

/**
 * The kill and the awaitable termination of one child, which are ONE ending: the first call starts it and every later call is the same promise.
 *
 * <p>A termination that was not clean is written into the stderr tail through `note`, so the sentence is where a caller already looks,
 * and it is ALSO the value `terminate` answers — the tail alone was not enough for a caller to act on.</p>
 *
 * <p><b>A child whose tree is GONE is never signalled again.</b> `close` means the leader was reaped, and the leader's pid is free for any new process once its
 * group has no member left. A `kill()` or `terminate()` that arrives after the tree is gone — a timer that fires in the same tick the child ended, a tab closing late —
 * would aim SIGTERM at a stranger. It answers clean and sends nothing. `close` alone is not that proof: a descendant that redirected its output outlives the leader's
 * `close`, and the group id stays the group's for as long as it does — see {@link settleAfterClose}.</p>
 */
function terminator(
  child: ReturnType<typeof spawn>,
  ops: EndOps,
  closed: { done: boolean },
  note: (failed: string) => void,
): Pick<ProcessHandle, 'kill' | 'terminate'> {
  let ending: Promise<Termination> | undefined;
  const terminate = (): Promise<Termination> => {
    ending ??= (closed.done ? Promise.resolve(CLEAN) : endTree(child, ops, closed)).then((outcome) => {
      if (!outcome.clean) {
        note(outcome.failed);
      }

      return outcome;
    });

    return ending;
  };

  return { terminate, kill: () => void terminate() };
}

/**
 * End the child and everything it started, on every platform, and answer when that is done.
 *
 * <p><b>Off win32 the group is signalled, not the pid</b> (`processTermination.ts`): the child leads a group of its own (`ownGroup`), so
 * `kill(-pid)` reaches every member that stayed in it — also after the child itself has exited, which is the shell that printed its answer
 * and left a worker holding the output pipe — and the members that left it by `setsid` are found by the parent chain on Linux.
 * `child.kill()` is only the fallback for a refused signal, and the answer is then `clean: false`.</p>
 *
 * <p><b>On win32 every ending is the tree's:</b> `taskkill /t /f` for every launch — a direct executable with no shell and no `killTree` as well, because
 * its children are the tree — awaited until it exits. A probe that exits in the same tick the timer fires has a pid that no longer exists, and Windows reuses
 * pids, so the single-pid fallback is `child.kill()` — a no-op on an exited child — and not `process.kill(pid)` (codex, an earlier code round); it runs ONLY
 * when `taskkill` failed, and its answer stays `clean: false`: a tree that was left to a single-pid kill is not a tree kill.</p>
 *
 * <p><b>`taskkill` by ABSOLUTE path.</b> `CreateProcess` searches the application directory and the working directory before the system
 * one, so a bare `taskkill` could be a file planted in an opened workspace, run with the extension host's privileges.</p>
 */
function endTree(child: ReturnType<typeof spawn>, ops: EndOps, closed: { readonly done: boolean }): Promise<Termination> {
  const pid = child.pid;
  if (pid === undefined) {
    child.kill();

    return Promise.resolve(CLEAN);
  }
  if (ops.platform() !== 'win32') {
    return terminateTree(pid, () => void child.kill(), ops.tree);
  }

  return ops.taskkill(pid).then((outcome) => (outcome === 'not-found' ? rootGone(child, closed) : aloneIfFailed(child)(outcome)));
}

/** How long after `taskkill` found no root process the leader's output pipes get to close, before the answer says a descendant may still run. */
export const ROOT_GONE_WAIT_MS = 1000;

/**
 * `taskkill /pid N /t /f` found no process N (exit code 128): the root had exited already. That is NOT proof that its tree is gone — `taskkill` walks the tree from
 * the root, and a descendant of a root that has gone is out of its reach. What can be seen from here is the root's output pipes: when they close within
 * {@link ROOT_GONE_WAIT_MS} nothing that holds them is left (a descendant that redirected its output is still invisible — the limit of this platform, stated in
 * `module_extension.md`); when they stay open a descendant holds them, and the answer says so instead of claiming a tree that was not looked at.
 */
async function rootGone(child: ReturnType<typeof spawn>, closed: { readonly done: boolean }): Promise<Termination> {
  return await closedWithin(child, closed, ROOT_GONE_WAIT_MS)
    ? CLEAN
    : { clean: false, failed: `taskkill: process ${String(child.pid)} was not found (exit code 128) but its output pipes are still open, so a descendant of it may still run and cannot be found from here` };
}

/** Whether the child's `close` has happened, or does within `ms`. */
function closedWithin(child: ReturnType<typeof spawn>, closed: { readonly done: boolean }, ms: number): Promise<boolean> {
  if (closed.done) {
    return Promise.resolve(true);
  }

  return new Promise((resolve) => {
    const timer = setTimeout(() => resolve(false), ms);
    timer.unref();
    child.once('close', () => {
      clearTimeout(timer);
      resolve(true);
    });
  });
}

/** `child.kill()` only after a `taskkill` that failed, and the answer passes through unchanged — a failed tree kill is never reported clean. */
const aloneIfFailed = (child: ReturnType<typeof spawn>) => (outcome: Termination): Termination => {
  if (!outcome.clean) {
    child.kill();
  }

  return outcome;
};

/** The registry of the children this PROCESS launched, and the one exit hook: one value for every bundle that holds a copy of this module. */
interface LiveSlot {
  readonly children: Map<number, ReturnType<typeof spawn>>;
  exitHooked: boolean;
}

/** The key of the process-wide slot: `Symbol.for` is the same symbol in every bundle and every copy of this module. */
export const LIVE_SLOT = Symbol.for('coai.liveChildren');

/**
 * The children this process launched and that have not closed, by pid — what a host that goes away must not leave running.
 *
 * <p>Each esbuild bundle (the legacy one, the chat one) embeds its OWN copy of this module, and a module-level map would be one registry per copy: the
 * extension's `deactivate` would end the trees of the bundle it runs in and leave the others' running. The registry and the exit-hook flag live on
 * `globalThis[Symbol.for('coai.liveChildren')]` instead, so every copy writes to and reads from the same one.</p>
 */
function live(): LiveSlot {
  const holder = globalThis as { [LIVE_SLOT]?: LiveSlot };

  return (holder[LIVE_SLOT] ??= { children: new Map(), exitHooked: false });
}

/** The pids of the live children (the group ids, off win32). */
export const liveGroups = (): readonly number[] => [...live().children.keys()];

/** How long the synchronous Windows tree kills of a going-away host may take in all, and each of them at most. */
export const SHUTDOWN_BUDGET_MS = 4000;
const SHUTDOWN_EACH_MS = 2000;

/** The outside world of the end of a host, injected so every branch — the Windows one on a machine that is not Windows — is a test. */
export interface ShutdownOps {
  readonly platform: () => NodeJS.Platform;
  /** The signals and the process table of the POSIX road. */
  readonly tree: TreeOps;
  /** `taskkill /pid N /t /f`, synchronous and bounded by `ms`: `undefined` when it ended the tree (or found none), else why not. */
  readonly taskkill: (pid: number, ms: number) => string | undefined;
  readonly now: () => number;
}

const REAL_SHUTDOWN: ShutdownOps = { platform: () => process.platform, tree: REAL_OPS, taskkill: taskkillNow, now: () => Date.now() };

/**
 * SIGKILL to every live child's group and descendants, synchronously — the end of a host that is going away (`deactivate`, and the process's own
 * `exit`, which nothing can await). Returns the refusals; {@link killLiveGroupsAndSay} puts them in the log.
 *
 * <p>Off win32 the table is read ONCE for all the live children (`killTreesNow`). On win32 each registered tree is ended with a bounded synchronous
 * `taskkill /pid N /t /f` — `child.kill()` would end the shell and leave what it started, as it did before — within {@link SHUTDOWN_BUDGET_MS} in all,
 * so a window that is closing is never held longer; a tree whose `taskkill` failed or was left out of the budget is reported, and the child alone is
 * ended by `child.kill()` as the fallback. Written and unit-tested through the seam, **not run on Windows** (`module_tests.md`).</p>
 */
export function killLiveGroups(ops: ShutdownOps = REAL_SHUTDOWN): readonly string[] {
  return ops.platform() === 'win32' ? taskkillEach([...live().children], ops) : killTreesNow(liveGroups(), ops.tree);
}

/** One `taskkill /t /f` per registered tree, each within what is left of the budget. */
function taskkillEach(live: ReadonlyArray<readonly [number, ReturnType<typeof spawn>]>, ops: ShutdownOps): readonly string[] {
  const until = ops.now() + SHUTDOWN_BUDGET_MS;

  return live.flatMap(([pid, child]) => {
    const left = until - ops.now();
    const failure = left <= 0
      ? 'skipped: the time a closing host may spend on this ran out'
      : ops.taskkill(pid, Math.min(left, SHUTDOWN_EACH_MS));
    if (failure === undefined) {
      return [];
    }
    child.kill();

    return [`taskkill /pid ${pid} /t /f: ${failure}`];
  });
}

/**
 * {@link killLiveGroups}, and a line in the log for what it could not end: the console is the only surface left when a host goes away, and a tree that
 * was not ended is why a vendor process is still running.
 */
export function killLiveGroupsAndSay(ops?: ShutdownOps, say: (line: string) => void = console.error): void {
  const refused = killLiveGroups(ops);
  if (refused.length > 0) {
    say(`ConnectOtherAIs: ${refused.length} process tree(s) were not fully ended when this window closed: ${refused.join('; ')}`);
  }
}

/** Written down as the child starts, struck out when it closes — and the first one hooks the process's `exit`, once. */
function trackLive(child: ReturnType<typeof spawn>): void {
  const pid = child.pid;
  if (pid === undefined) {
    return;
  }
  live().children.set(pid, child);
  hookExit();
}

/** Struck out of the registry — only when its tree is gone. */
function forget(child: ReturnType<typeof spawn>): void {
  const { children } = live();
  if (child.pid !== undefined && children.get(child.pid) === child) {
    children.delete(child.pid);
  }
}

/** How often a group that outlived its leader is looked at, to learn that it is gone. */
export const GROUP_WATCH_MS = 1000;

/**
 * The leader has closed. Whether its tree is gone decides whether it is written off — and not `close` alone.
 *
 * <p>`close` fires when the leader has exited and its stdio pipes have closed. A descendant that redirected its own stdio (`sleep 30 >/dev/null 2>&1 &`) outlives
 * it, still in the group, and a registry that forgot the child at `close` would leave that descendant to `deactivate`, the exit hook and a late `terminate()`
 * alike. So off win32 the group is probed with signal 0: **empty — the child is written off** (`closed.done`, struck out of the registry, never signalled again, because
 * its pid is free for a stranger); **not empty — the child stays registered and signalling it stays right**: the kernel keeps the group id, so the pid cannot be
 * given to another process while a member is left. The group is then looked at every {@link GROUP_WATCH_MS} (an unreferenced timer) and written off when it empties,
 * which bounds the instant in which an emptied group's id could be reused and still be aimed at. On win32 `taskkill /t` is the tree and the leader's
 * `close` is all there is to see.</p>
 */
function settleAfterClose(child: ReturnType<typeof spawn>, ops: EndOps, closed: { done: boolean }): void {
  const pid = child.pid;
  if (pid === undefined || ops.platform() === 'win32' || signalGroup(pid, 0, ops.tree.send) === 'gone') {
    closed.done = true;
    forget(child);

    return;
  }
  const watcher = setInterval(() => {
    if (signalGroup(pid, 0, ops.tree.send) === 'gone') {
      clearInterval(watcher);
      closed.done = true;
      forget(child);
    }
  }, GROUP_WATCH_MS);
  watcher.unref();
}

function hookExit(): void {
  const slot = live();
  if (!slot.exitHooked) {
    slot.exitHooked = true;
    process.on('exit', () => killLiveGroupsAndSay());
  }
}

/**
 * The second `spawn` in this file, in a function named so an audit can find it.
 *
 * <p>A guard that counts spawn calls will see two here and should see two: killing a tree is not
 * launching a child. It takes no handle, produces no output anybody reads, and is unref'd at once.
 * It is a named function rather than a line inside `killTree` for exactly that reason — the
 * exception should be greppable, not buried. (local, the second code round.)</p>
 *
 * <p>Both options are load-bearing, not copied habit. `windowsHide` keeps a console window from
 * flashing over the editor every time a probe times out — eight seconds apart, for as long as the
 * panel repaints. `cwd` is the temp directory for the same reason every shell launch gets one:
 * `CreateProcess` searches the working directory before the system one.</p>
 *
 * <p>`.on('error')` comes BEFORE `.unref()`: a taskkill that fails to spawn emits `error` on a child
 * nobody is listening to, and node turns that into a fatal exception in the extension host.
 * (gemini, the first code round.)</p>
 *
 * <p>`stdio: 'ignore'`, as `taskkillNow` has it: nobody reads its output, and a pipe that is not drained can fill and hold `taskkill` on a big tree until the wait runs out.</p>
 *
 * <p>Awaited, since the termination is: it answers when `taskkill` has exited (0, or 128 for a tree that was already gone), failed to start, or
 * has not answered in {@link TASKKILL_WAIT_MS}. Not exercised on this machine (no Windows): see `module_tests.md`.</p>
 */
export function spawnTaskkill(pid: number, start: typeof spawn = spawn, waitMs: number = TASKKILL_WAIT_MS): Promise<Taskkilled> {
  return new Promise((resolve) => {
    let timer: NodeJS.Timeout | undefined;
    // ONE way out, whichever of exit, error, timeout or a throwing spawn comes first: the timer is cleared there, so a taskkill that answered does not leave
    // a five-second handle behind (`unref` keeps it from holding the host open, not from firing).
    const settle = (outcome: Taskkilled): void => {
      clearTimeout(timer);
      resolve(outcome);
    };
    const failed = (why: string): void => settle({ clean: false, failed: `taskkill: ${why}` });
    try {
      const helper = start(taskkillPath(), ['/pid', String(pid), '/t', '/f'], { windowsHide: true, cwd: tmpdir(), stdio: 'ignore' });
      helper.on('error', (reason: Error) => failed(reason.message));
      helper.on('close', (code) => settle(taskkillAnswer(code)));
      helper.unref();
      // A helper that has not answered is asked to stop, so that no taskkill is left running behind an answer that says it failed.
      timer = setTimeout(() => {
        helper.kill();
        failed(`no answer within ${waitMs} ms, so the helper was stopped`);
      }, waitMs).unref();
    } catch (reason) {
      failed(reason instanceof Error ? reason.message : String(reason));
    }
  });
}

/** What `taskkill` answered, as a value: 0 ended the tree; 128 found no such process (the root had exited, which says nothing about its descendants); anything else is a failure. */
export type Taskkilled = Termination | 'not-found';

function taskkillAnswer(code: number | null): Taskkilled {
  if (code === 0) {
    return CLEAN;
  }

  return code === TASKKILL_NOT_FOUND ? 'not-found' : { clean: false, failed: `taskkill: exit code ${String(code)}` };
}

/**
 * The same `taskkill /t /f`, SYNCHRONOUS and bounded: for the end of a host, where nothing can be awaited. `undefined` when it ended the tree or found none
 * (128), else the reason — an exit code, a spawn error, or the timeout.
 */
function taskkillNow(pid: number, ms: number): string | undefined {
  return taskkillSyncAnswer(spawnSync(taskkillPath(), ['/pid', String(pid), '/t', '/f'], { windowsHide: true, cwd: tmpdir(), timeout: ms, stdio: 'ignore' }));
}

/** What a synchronous `taskkill` came to, in words: `undefined` when it ended the tree, else why not — a spawn error, 128 (the root had exited), or its exit code. */
export function taskkillSyncAnswer(ran: { readonly status: number | null; readonly error?: Error | undefined }): string | undefined {
  if (ran.error !== undefined) {
    return ran.error.message;
  }
  if (ran.status === TASKKILL_NOT_FOUND) {
    return 'the process was not found (exit code 128): its root had already exited, so a descendant of it could not be looked for';
  }

  return ran.status === 0 ? undefined : `exit code ${String(ran.status)}`;
}

/** `taskkill` answers 128 for a process that is no longer there. That is the ROOT; whether anything it started still runs is not something 128 says. */
const TASKKILL_NOT_FOUND = 128;

/** How long the awaited `taskkill` may take before the termination says it did not answer. */
const TASKKILL_WAIT_MS = 5000;

/**
 * The system utility, not whatever is called that on the PATH or in a workspace.
 *
 * <p>`WINDIR` before the literal: a Windows installed on `D:` with `SystemRoot` stripped from a
 * custom child environment would otherwise point the tree kill at a path that does not exist, and
 * the failure would be silent apart from a line in the stderr tail. (gemini, the second code round.)</p>
 *
 * <p>A function, not a module-level constant: a constant is a statement with an effect, so a bundle of any page that reaches this module through
 * `wslNetwork.ts` would keep the module's `node:path` import and fail where there is no `require` (`roundsBlock.test.ts` builds exactly that).</p>
 */
const taskkillPath = (): string => win32.join(system32(), 'taskkill.exe');

/**
 * The Windows system folder, by the ONE rule: `SystemRoot`, then `WINDIR`, then `C:\Windows`.
 *
 * <p>Exported because two absolute paths are built from it — `taskkill.exe` here and the system `ssh.exe` of the remote
 * reader (`remoteSsh.ts`) — and a rule written twice is how they would stop agreeing. A Windows path is always built with
 * `win32`, whatever machine runs the code. (E2.S2.)</p>
 */
export function system32(env: NodeJS.ProcessEnv = process.env): string {
  return win32.join(env['SystemRoot'] ?? env['WINDIR'] ?? 'C:\\Windows', 'System32');
}
