import { spawn } from 'node:child_process';
import { tmpdir } from 'node:os';
import { win32 } from 'node:path';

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
 * itself, so this file contains two `spawn` calls rather than one. It is named here because a
 * structural guard that counts spawns will find it and should not treat it as a regression: killing
 * a tree is not launching a child, it takes no handle, produces no output anybody reads, and is
 * unref'd immediately. Raised by codex on the code round of this very change, and answered by saying
 * so rather than by hiding it behind an injected primitive that would have one implementation.</p>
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
   * <p>Without a shell, a kill is `child.kill()` only. A child that starts children of its own — `ssh` with a
   * `ProxyJump` or a `ProxyCommand` — would leave them running after a timeout, so a caller that launches one asks
   * for the tree. On win32 the kill is then `taskkill /pid <pid> /t /f` and `child.kill()`; off win32 nothing changes
   * (`SIGTERM` to the child), as for a shell.</p>
   */
  readonly killTree?: boolean;
  /**
   * Names taken OUT of the copy of the inherited environment, compared without case (E3.S1, § W3): Windows keys are not case-sensitive and a
   * spread of `process.env` keeps the case a key was written in. With it the child gets a full copy less those keys, never an empty map.
   */
  readonly withoutEnv?: readonly string[];
  /**
   * The ONLY inherited names the child gets (an allow-list), compared without case. Everything else of this process's environment is left out, so a token in the
   * editor's environment never reaches the child. `env` additions still go on top. Absent: the whole environment, as before.
   */
  readonly onlyEnv?: readonly string[];
  /**
   * Off win32 and with no shell: start the child in a process group of its own, and make `kill` signal the GROUP — SIGTERM now, SIGKILL after
   * `killGraceMs` if any member is still there. A child that starts children of its own then ends with all of them, and one that ignores SIGTERM
   * still ends. On win32 the tree kill is `taskkill /t /f`, as for `killTree`. Absent: the old kill (SIGTERM to the child only, or the
   * `killTree` rules); only the creds MCP client sets it.
   */
  readonly killGroup?: boolean;
  /** The grace between SIGTERM and SIGKILL of a `killGroup` kill, in milliseconds. */
  readonly killGraceMs?: number;
}

/** The grace between SIGTERM and SIGKILL when the caller names none. */
export const KILL_GRACE_MS = 2000;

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
  only?: readonly string[],
): NodeJS.ProcessEnv | undefined {
  return changesNothing(additions, without, only) ? undefined : minus({ ...allowed(inherited, only), ...additions }, without);
}

/** The inherited environment, or — with an allow-list — only the names on it (compared without case). */
function allowed(inherited: NodeJS.ProcessEnv, only: readonly string[] | undefined): NodeJS.ProcessEnv {
  if (only === undefined) {
    return inherited;
  }
  const names = new Set(only.map((name) => name.toLowerCase()));

  return Object.fromEntries(Object.entries(inherited).filter(([key]) => names.has(key.toLowerCase())));
}

/** No addition and no name to take out: the spawn is handed no `env` key at all. */
const changesNothing = (additions: Readonly<Record<string, string>> | undefined, without: readonly string[], only: readonly string[] | undefined): boolean =>
  (additions === undefined || Object.keys(additions).length === 0) && without.length === 0 && only === undefined;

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
  /** Kill what we started — the whole tree when a shell is in the way. Safe to call twice. */
  kill(): void;
}

/**
 * A handle that can also be ended AND waited for: what a window's end needs, because the process of the editor host may stop before a timer fires.
 *
 * <p>`killAndWait` does what `kill` does, and its promise ends when the child's tree has ended — or when `boundMs` is over, after the group that is still
 * there has been sent SIGKILL, synchronously. A child that ignores SIGTERM is therefore ended before the promise ends, never by a timer that may not run.</p>
 */
export interface EndableProcessHandle extends ProcessHandle {
  killAndWait(boundMs: number): Promise<void>;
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
export function launch(target: string, args: readonly string[], options: LaunchOptions = {}): EndableProcessHandle {
  const shell = options.shell === true;
  const cwd = workingDirectory(shell, options.cwd);
  const env = childEnvironment(options.env, process.env, options.withoutEnv, options.onlyEnv);
  const group = ownGroup(shell, options);

  let child: ReturnType<typeof spawn> | undefined;
  let failure = '';
  try {
    child = spawn(target, [...args], {
      shell,
      windowsHide: true,
      ...(group === undefined ? {} : { detached: true }),
      ...(cwd === undefined ? {} : { cwd }),
      ...(env === undefined ? {} : { env }),
    });
  } catch (reason) {
    failure = reason instanceof Error ? reason.message : String(reason);
  }

  return child === undefined ? failedHandle(failure) : liveHandle(child, killsTree(shell, options), group);
}

/** The grace of a group kill when the child gets a process group of its own (off win32, no shell, asked for), else `undefined`. */
function ownGroup(shell: boolean, options: LaunchOptions): number | undefined {
  return options.killGroup === true && groupsExist(shell) ? graceOf(options) : undefined;
}

/** Process groups are a POSIX thing, and a shell is always killed as a tree. */
const groupsExist = (shell: boolean): boolean => !shell && process.platform !== 'win32';

const graceOf = (options: LaunchOptions): number => options.killGraceMs ?? KILL_GRACE_MS;

/** Whether a kill must take the whole tree: a shell is always in the way, and a caller may ask for it with none. */
function killsTree(shell: boolean, options: LaunchOptions): boolean {
  return shell || options.killTree === true;
}

/**
 * A handle for a child that never started.
 *
 * <p>Its `stderrTail` carries the REASON rather than an empty string. A caller that shows "could not
 * be read" and nothing else leaves somebody guessing between a missing binary, a denied permission
 * and a rejected argument — three different things to do next. (local and gemini, the code round.)</p>
 */
function failedHandle(reason: string): EndableProcessHandle {
  return {
    killAndWait: () => Promise.resolve(),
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

function liveHandle(child: ReturnType<typeof spawn>, shell: boolean, groupGraceMs: number | undefined): EndableProcessHandle {
  const stdout = replayingFan<string>();
  const lines = replayingFan<string>();
  const exited = onceFan<number>();
  const errored = onceFan<string>();
  const splitter = lineSplitter((line) => lines.emit(line));
  const stderr = { tail: '' };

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
    splitter.flush();
    exited.fire(code ?? -1);
  });

  const kill = (): void => {
    const failed = killTree(child, shell, groupGraceMs);
    if (failed.length > 0) {
      // Not swallowed: a tree kill that could not even start is why a vendor process is still
      // running, and that sentence belongs where the caller already looks. (codex, the code round.)
      stderr.tail = `${stderr.tail}\n[coai] tree kill failed: ${failed}`.slice(-STDERR_TAIL_MAX);
    }
  };
  const gone = new Promise<void>((resolve) => { exited.on(() => { resolve(); }); errored.on(() => { resolve(); }); });

  return {
    pid: child.pid ?? 0,
    writeLine: (line) => writeLine(child, line),
    writeAndEnd: (text) => writeAndEnd(child, text),
    onStdout: stdout.on,
    onLine: lines.on,
    onExit: exited.on,
    onError: errored.on,
    stderrTail: () => stderr.tail,
    kill,
    killAndWait: (boundMs) => {
      kill();

      return waitUntilGone(child, groupGraceMs !== undefined, boundMs, gone);
    },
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
 * Kill what we started — the whole tree when a shell is between us and the real process.
 *
 * <p><b>`child.kill()`, never `process.kill(pid)`</b>: a probe that exits in the same tick the timer
 * fires has a pid that no longer exists, and Windows reuses pids — so killing by number can throw
 * `ESRCH` or, worse, terminate whatever now holds that number. `child.kill()` on an exited child is
 * a no-op. (codex, an earlier code round.)</p>
 *
 * <p><b>`taskkill` by ABSOLUTE path.</b> `CreateProcess` searches the application directory and the
 * working directory before the system one, so a bare `taskkill` could be a file planted in an opened
 * workspace, run with the extension host's privileges.</p>
 *
 * @returns why the tree kill could not be started, or an empty string when it was
 */
function killTree(child: ReturnType<typeof spawn>, shell: boolean, groupGraceMs: number | undefined): string {
  const pid = child.pid;
  if (pid === undefined || hasExited(child)) {
    child.kill();

    return '';
  }
  if (groupGraceMs !== undefined) {
    return killGroup(pid, groupGraceMs);
  }

  return killOne(child, pid, shell);
}

/** A child that is still running and has no group of its own: the whole tree through `taskkill` on win32 when asked for, else the child alone. */
function killOne(child: ReturnType<typeof spawn>, pid: number, shell: boolean): string {
  if (!shell || process.platform !== 'win32') {
    child.kill();

    return '';
  }

  const failed = spawnTaskkill(pid);
  child.kill();

  return failed;
}

/** Whether node has seen the child end. Windows reuses pids, so a tree kill by number is not sent to a child that has already gone. */
const hasExited = (child: ReturnType<typeof spawn>): boolean => child.exitCode !== null || child.signalCode !== null;

/**
 * SIGTERM to the child's process group now, and SIGKILL to the group after `graceMs` — the timer does not keep the process alive. The group id is
 * the child's pid, because the child was started as the leader of its own group; a group that has no member left answers ESRCH, which is not a failure.
 *
 * @returns why the signal could not be sent, or an empty string
 */
function killGroup(pid: number, graceMs: number): string {
  const failed = signalGroup(pid, 'SIGTERM');
  // The late SIGKILL goes only to a group that is still there: a group with no member left has an id that may belong to something else by now.
  setTimeout(() => { if (groupExists(pid)) { signalGroup(pid, 'SIGKILL'); } }, graceMs).unref();

  return failed;
}

/** Whether the process group `pid` still has a member. A group id of 1 or less is never one of ours. */
function groupExists(pid: number): boolean {
  if (!isGroupId(pid)) {
    return false;
  }
  try {
    process.kill(-pid, 0);

    return true;
  } catch (reason) {
    return (reason as NodeJS.ErrnoException).code === 'EPERM';
  }
}

/** Resolves when the child's tree has ended, or when `boundMs` is over — after SIGKILL to what is still there. */
function waitUntilGone(child: ReturnType<typeof spawn>, grouped: boolean, boundMs: number, exited: Promise<void>): Promise<void> {
  const pid = child.pid;
  if (pid === undefined) {
    return Promise.resolve();
  }

  return grouped ? waitForGroup(pid, boundMs) : waitForExit(child, boundMs, exited);
}

async function waitForGroup(pid: number, boundMs: number): Promise<void> {
  const end = Date.now() + boundMs;
  while (groupExists(pid) && Date.now() < end) {
    await new Promise((resolve) => setTimeout(resolve, 20));
  }
  if (groupExists(pid)) {
    signalGroup(pid, 'SIGKILL');
  }
}

function waitForExit(child: ReturnType<typeof spawn>, boundMs: number, exited: Promise<void>): Promise<void> {
  if (hasExited(child)) {
    return Promise.resolve();
  }

  return new Promise((resolve) => {
    const timer = setTimeout(() => { child.kill('SIGKILL'); resolve(); }, boundMs);
    void exited.then(() => { clearTimeout(timer); resolve(); });
  });
}

/** Signals the process group `pid`; a pid of 1 or less (every process, or init) is refused. Exported so a test can see that nothing is sent. */
export function signalGroup(pid: number, signal: NodeJS.Signals): string {
  if (!isGroupId(pid)) {
    return `refused to signal the process group ${pid}`;
  }
  try {
    process.kill(-pid, signal);

    return '';
  } catch (reason) {
    return signalFailure(reason);
  }
}

/** A group id that can be one of ours: 1 would be init's, and 0 or a negative number would address every process. */
const isGroupId = (pid: number): boolean => Number.isInteger(pid) && pid > 1;

/** Why a signal could not be sent; no member left (ESRCH) is not a failure. */
const signalFailure = (reason: unknown): string => ((reason as NodeJS.ErrnoException).code === 'ESRCH' ? '' : (reason instanceof Error ? reason.message : String(reason)));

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
 * @returns why it could not be started, or an empty string
 */
function spawnTaskkill(pid: number): string {
  let failed = '';
  try {
    spawn(TASKKILL, ['/pid', String(pid), '/t', '/f'], { windowsHide: true, cwd: tmpdir() })
      .on('error', (reason: Error) => {
        failed = reason.message;
      })
      .unref();
  } catch (reason) {
    failed = reason instanceof Error ? reason.message : String(reason);
  }

  return failed;
}

/**
 * The system utility, not whatever is called that on the PATH or in a workspace.
 *
 * <p>`WINDIR` before the literal: a Windows installed on `D:` with `SystemRoot` stripped from a
 * custom child environment would otherwise point the tree kill at a path that does not exist, and
 * the failure would be silent apart from a line in the stderr tail. (gemini, the second code round.)</p>
 */
const TASKKILL = win32.join(system32(), 'taskkill.exe');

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
