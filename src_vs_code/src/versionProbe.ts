import { access } from 'node:fs/promises';
import { delimiter, isAbsolute, join } from 'node:path';
import { needsShell, parseCliVersion, shimCommandLine, unquoted, versionProbeCandidates } from './cliVersions';
import { hostPlatform, Platform } from './hostSide';
import { launch, LaunchOptions } from './processLauncher';

/**
 * Asking a binary what version it is, for anything on this machine that answers `--version`.
 *
 * <p>It lived inside `panelProvider.ts` and served the vendor CLIs only. It is here because the
 * server binary now needs exactly the same call with exactly the same contract, and a second spawn
 * helper is how two probes drift into behaving differently — one with a timeout, one without.</p>
 *
 * <p><b>The Windows shim is the one case that gets a shell</b>, and everything about that case is
 * narrowed before a shell sees it: the platform is checked, a bare name is resolved to an absolute
 * path so `cmd.exe` cannot find a different file of that name, and the path is refused if it could
 * escape the quoting. The empty working directory that used to be arranged here now belongs to
 * `processLauncher.workingDirectory`, which applies it to every shell launch rather than to this
 * caller only.</p>
 *
 * <p>The spawn and its hardening live in `processLauncher.ts`. What stayed here is what is about
 * VERSIONS: which binary to ask, and what an answer has to look like to count.</p>
 */

/** How long any one probe may take. A CLI that hangs must not hold up a repaint. */
const CAP_MS = 8000;

/**
 * One `--version` call, answered with the version or with nothing.
 *
 * <p>Nothing throws: an absent binary is an ordinary state of a machine, not an error to show
 * somebody. A timeout, a refusal, an unresolvable name and a non-zero exit all produce the same
 * empty string, which the panel renders as "could not be read".</p>
 *
 * <p><b>Only stdout is read, and only on exit 0.</b> A binary that refuses the argument writes to
 * stderr and exits non-zero — every `coai-mcp` up to 0.12.2 does — and that refusal must not parse
 * as a version. The exit code is part of it because a damaged or substituted executable can print a
 * plausible banner AND fail: taking the banner would let the panel report a version for a binary
 * that does not work, and suppress the update that would replace it.</p>
 */
export async function askVersion(executable: string, platform: Platform = hostPlatform()): Promise<string> {
  const exe = unquoted(executable);
  if (exe.length === 0) {
    return '';
  }
  if (!needsShell(exe, platform)) {
    return run(exe, ['--version'], false);
  }

  // A BARE `codex.cmd` must never reach the shell: `cmd.exe` searches its working directory before
  // the PATH, so opening a workspace that happens to contain a file of that name would run it on
  // the next repaint. Resolving the name ourselves means the shell is only ever handed a path we
  // found on the PATH. (gemini, this change's round.)
  const path = isAbsolute(exe) ? exe : await onPath(exe);
  const line = path.length === 0 ? '' : shimCommandLine(path);

  return line.length === 0 ? '' : run(line, [], true);
}

/** The probe itself, with the cap and the "nothing rather than an error" contract. */
function run(target: string, args: readonly string[], shell: boolean): Promise<string> {
  return capture(target, args, shell, CAP_MS).then(({ code, output }) => (code === 0 ? parseCliVersion(output) : ''));
}

/** How often a cancellable read asks whether it has been given up on. */
const STOP_POLL_MS = 200;

/**
 * Why a capture answered `code: -1` — absent when it did not (a real exit) or when the cause is not known.
 * `capped` is a child that wrote more than `CaptureOptions.maxStdoutBytes` and was killed for it.
 */
export type CaptureEnd = 'timeout' | 'not-started' | 'stopped' | 'capped';

/** Why the kill behind a `timeout`, `stopped` or `capped` end was not a clean tree kill (a refused signal, a member still running); `Captured.killFailure`. */

/**
 * What a call may ask of `capture` beyond the seven positional parameters — ONE object, so the next ask is not a ninth
 * positional (E2.S2, X8). The remote reader is the one caller that passes it.
 */
export interface CaptureOptions {
  /** The child's working directory (`launch` decides what an absent one means). */
  readonly cwd?: string;
  /** Kill the child and answer `capped` when its stdout passes this many BYTES (`Buffer.byteLength`, never `.length`). */
  readonly maxStdoutBytes?: number;
  /** Kill the whole tree of the child, with no shell in the way (`LaunchOptions.killTree`). */
  readonly killTree?: boolean;
  /** Names taken out of the child's copy of the environment, without case (`LaunchOptions.withoutEnv`, E3.S1). */
  readonly withoutEnv?: readonly string[];
}

/**
 * What a capture answers: the exit code and what the child printed, and — for a `-1` — why there is no exit code.
 * `stderrTail` is there ONLY when the call passed a `CaptureOptions`, so every caller of today gets the object it got before.
 */
export interface Captured {
  readonly code: number;
  readonly output: string;
  readonly ended?: CaptureEnd;
  readonly stderrTail?: string;
  /** Present only when the child was killed and the tree kill was NOT clean (`ProcessHandle.terminate`): a refused signal, or a member still running. */
  readonly killFailure?: string;
}

/**
 * Everything a binary printed, or nothing at all.
 *
 * <p>Expressed over the one launcher rather than owning a spawn of its own. The contract its three
 * callers rely on is unchanged and is stated here rather than left to be re-derived: a synchronous
 * throw, a spawn error, a timeout and an unreadable exit all answer `code: -1` with empty output,
 * and only a real close carries what the child printed. A caller that must say WHICH of them it was
 * reads `ended` (`CaptureEnd`): `timeout`, `not-started` (the spawn failed) or `stopped` (given up on);
 * it is absent for a real exit and for an end nobody could name.</p>
 *
 * <p><b>Giving up (`giveUp`: the cap, a cancel, the output cap) ends the child's WHOLE tree and answers only when that is DONE.</b>
 * `child.kill()` reaches `cmd.exe` and NOT what the shim started under it, so a shell probe that times out would leave the grandchild running —
 * every 8 seconds, for as long as the panel repaints (codex's and the local reviewer's rounds). And a kill that is only ASKED for is not a tree
 * that is gone: `common/security.md` has the launcher kill the tree before it returns, so the answer waits for `terminate`, which resolves when
 * nothing of the tree runs, and carries a refused one as `killFailure`. While it waits, the child's own exit is not an answer: the read was
 * given up on first.</p>
 *
 * <p><b>The output is taken on `close`, not `exit`</b> — the launcher's own rule, and the reason is
 * this function: `exit` can arrive with output still buffered, and a truncated banner parses to no
 * version at all.</p>
 */
export function capture(
  target: string,
  args: readonly string[],
  shell: boolean,
  capMs: number,
  /**
   * Asked repeatedly while the child runs: true means stop waiting and KILL it.
   *
   * <p>Added for the batch findings read, where one process answers for a whole selection. Without
   * it a person who cancels an export waits for a child they have already given up on — the cap is
   * a ceiling on a child that has stopped answering, not on one that is working exactly as asked.
   * Three reviewers of that story named it, and it is a regression against the per-round path,
   * which could stop between batches.</p>
   *
   * <p>Polled rather than driven by a signal because the callers hold a VS Code cancellation token,
   * which is a question rather than an event source at this boundary.</p>
   */
  stop?: () => boolean,
  /**
   * Variables the child needs beyond what it inherits.
   *
   * <p>One kind of caller fills this in: a read of the rounds database, which spawns a server that
   * resolves its own data directory from its own environment. `serverRun` in `roundsDbRead.ts` is
   * the door that does it — a version probe does not care where the data lives.</p>
   */
  env?: Readonly<Record<string, string>>,
  /** What the child reads on stdin — a model check's row (`--check-model`, the "one model catalog" plan E3.3); empty for every probe.*/
  input = '',
  /** The working folder, a byte cap on stdout and the tree kill — and, when it is given, the stderr tail in the answer (E2.S2). */
  options?: CaptureOptions,
): Promise<Captured> {
  return new Promise((resolve) => {
    const child = launch(target, args, launchOptions(shell, env, options));
    const overCap = byteCap(options?.maxStdoutBytes);
    let output = '';
    let answered = false;
    let ending: CaptureEnd | undefined;
    const answer = (code: number, text: string, ended?: CaptureEnd, killFailure?: string): void => {
      if (answered) {
        return;
      }
      answered = true;
      clearTimeout(timer);
      clearInterval(watch);
      resolve(captured(code, text, ended, options === undefined ? undefined : child.stderrTail(), killFailure));
    };
    // Giving up ends the child's WHOLE tree and answers when that is DONE (see the note on `capture`).
    const giveUp = (why: CaptureEnd): void => {
      if (answered || ending !== undefined) {
        return;
      }
      ending = why;
      clearTimeout(timer);
      clearInterval(watch);
      void child.terminate().then((end) => answer(-1, '', why, end.clean ? undefined : end.failed));
    };
    const watch = polling(stop, () => giveUp('stopped'));

    const timer = setTimeout(() => giveUp('timeout'), capMs);

    // NOTHING IS COMING: an open pipe is a promise this function cannot keep, and a child that waits on one waits for the cap (the Claude CLI's
    // "no stdin data received in 3s", measured by the live contract check of issue #301: twelve seconds per probe).
    child.writeAndEnd(input);

    child.onStdout((chunk) => {
      if (answered || ending !== undefined) {
        return; // the cap (or the end) has answered or is being answered: nothing more is kept, and nothing is killed twice
      }
      output += chunk;
      if (overCap(chunk)) {
        giveUp('capped');
      }
    });
    const unlessEnding = (code: number, text: string, ended?: CaptureEnd): void => (ending === undefined ? answer(code, text, ended) : undefined);
    child.onError(() => unlessEnding(-1, '', 'not-started'));
    child.onExit((code) => unlessEnding(code, output));
  });
}

/**
 * Asks `stop` every `STOP_POLL_MS` and calls `onStop` when it says yes; no timer at all when there is no `stop`.
 *
 * <p>`undefined` rather than an interval that asks a question nobody wants answered: a probe with no way to be cancelled
 * must not pay for a timer every 200 ms for its whole life.</p>
 */
function polling(stop: (() => boolean) | undefined, onStop: () => void): ReturnType<typeof setInterval> | undefined {
  return stop === undefined ? undefined : setInterval(() => {
    if (stop()) {
      onStop();
    }
  }, STOP_POLL_MS);
}

/** The entries of an object that have a value: an absent option is a MISSING key, as it was before the options object. */
function present<T extends object>(entries: T): { [K in keyof T]?: Exclude<T[K], undefined> } {
  return Object.fromEntries(Object.entries(entries).filter(([, value]) => value !== undefined)) as { [K in keyof T]?: Exclude<T[K], undefined> };
}

/** What `launch` is asked: the shell and the environment as before, and each option only when it was given. */
function launchOptions(shell: boolean, env: Readonly<Record<string, string>> | undefined, options: CaptureOptions = {}): LaunchOptions {
  return { shell, ...present({ env, cwd: options.cwd, killTree: options.killTree, withoutEnv: options.withoutEnv }) };
}

/**
 * A counter of stdout BYTES that answers whether the cap is passed; with no cap it never says so.
 *
 * <p>Bytes, not `chunk.length`: the stream is decoded as UTF-8 before it gets here, so a string of 8 MiB of characters can
 * be 24 MiB of bytes, and a cap that counts characters is three times too big for Cyrillic or Chinese text.</p>
 */
function byteCap(limit: number | undefined): (chunk: string) => boolean {
  let seen = 0;

  return (chunk) => {
    if (limit === undefined) {
      return false;
    }
    seen += Buffer.byteLength(chunk);

    return seen > limit;
  };
}

/** The answer object: the keys `ended` and `stderrTail` are there only when they have a value, so an old caller sees the old shape. */
function captured(code: number, output: string, ended: CaptureEnd | undefined, stderrTail: string | undefined, killFailure?: string): Captured {
  return { code, output, ...present({ ended, stderrTail, killFailure }) };
}

/**
 * Where a bare executable name actually is, or empty when the PATH does not have it.
 *
 * <p>The name already carries its extension (`versionProbeCandidates` supplies `codex.cmd`), so
 * this is a directory walk and not a PATHEXT search. Empty rather than a guess: handing an
 * unresolved name to a shell is exactly the case this exists to prevent.</p>
 *
 * <p>It lives here rather than in the launcher, and that is a decision rather than an accident: it
 * needs `unquoted` from `cliVersions`, and a low-level process primitive that imports a CLI-domain
 * module has its layers inverted — a circular hazard the moment CLI code wants to launch something.
 * The launcher starts processes; knowing which file a vendor's bare name means is this file's job.
 * (gemini, the code round.)</p>
 */
/**
 * The FILE a vendor's bare name means, or empty when the PATH does not have one.
 *
 * <p>`spawn` does not search PATHEXT: `spawn('codex')` on Windows fails with `ENOENT` even though
 * `codex.cmd` is right there on the PATH and every shell finds it. The version probe has known this
 * since it was written — `versionProbeCandidates` is its list — and the chat needed the same answer
 * for the same reason, so it is exported rather than written twice.</p>
 *
 * <p>Caught by the live check of the three-adapter change: both new vendors are npm shims here, and
 * a chat with either of them would have failed at the first turn with a message about `spawn`.</p>
 *
 * @param executable an absolute path, which is returned as it is, or a bare name to look up
 */
export async function resolvedExecutable(executable: string, platform: Platform = hostPlatform()): Promise<string> {
  const exe = unquoted(executable);
  if (exe.length === 0 || isAbsolute(exe)) {
    return exe;
  }
  for (const candidate of versionProbeCandidates(exe, platform)) {
    const found = await onPath(candidate);
    if (found.length > 0) {
      return found;
    }
  }

  return '';
}

async function onPath(name: string): Promise<string> {
  const path = process.env['PATH'] ?? '';
  const key = `${path}\0${name}`;
  const known = resolvedOnPath.get(key);
  if (known !== undefined) {
    return known;
  }

  let found = '';
  for (const dir of path.split(delimiter)) {
    if (dir.length === 0) {
      continue;
    }
    const candidate = join(unquoted(dir), name);
    try {
      await access(candidate);
      found = candidate;
      break;
    } catch {
      // Not here; the next directory is not an error.
    }
  }
  resolvedOnPath.set(key, found);

  return found;
}

/**
 * Where each bare name resolved to, MISSES INCLUDED, keyed by the PATH it was resolved against.
 *
 * <p>A miss is the expensive case — it walks every directory — and it is also the common one, since
 * the candidate list tries `codex.cmd` on a machine that may only have `codex.exe`. Without this,
 * a long PATH costs its whole length in `access` calls per candidate per probe. Keying on the PATH
 * itself means a machine whose PATH changes re-resolves rather than trusting a stale answer.
 * (codex and gemini, an earlier code round.)</p>
 */
const resolvedOnPath = new Map<string, string>();

