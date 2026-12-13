// A minimal stdio client of the creds MCP for the SPIKE only (epoch 4 E2, story s1, task t1). It is NOT the product client and it is NOT in
// the VSIX (scripts/** is excluded by .vscodeignore and no bundle reads it). It has its own start sites, not the shared launcher
// (`src/processLauncher.ts`), by design: the driver runs with node only, on the owner's machine, outside the product. It keeps the measures of the product client
// that the security verifies of story s2 asked for: an executable with an argument list (no shell), a minimal environment, a private working folder, a deadline
// for every call, a ceiling for one answer line (1 MiB), the whole process tree ended on stop, and a late SIGKILL only to a group that still exists (pid > 1).
import { spawn, execFile } from 'node:child_process';
import { randomUUID } from 'node:crypto';
import { mkdirSync, rmSync } from 'node:fs';
import { join, posix, win32 } from 'node:path';

/** The names of the editor's environment that the child gets. Nothing else of it (no token, no key, no proxy password). */
export const ENV_NAMES = [
  'PATH', 'PATHEXT', 'SystemRoot', 'WINDIR', 'COMSPEC', 'TEMP', 'TMP', 'TMPDIR', 'HOME', 'USERPROFILE', 'USERNAME', 'USER', 'LOGNAME',
  'APPDATA', 'LOCALAPPDATA', 'ProgramData', 'ProgramFiles', 'LANG', 'LC_ALL', 'XDG_RUNTIME_DIR', 'DOTNET_ROOT',
  // The WSL creds-mcp relays to the Windows binary named here (a path, not a secret; run 9, 2026-12-05).
  'CREDS_MCP_WINDOWS_BINARY',
];

export const PLAIN_DEADLINE_MS = 30_000;
export const CONSENT_DEADLINE_MS = 5 * 60_000;
/** The longest answer line, in bytes: a line past it ends the child and the calls end as "closed". */
export const LINE_MAX = 1024 * 1024;
/** The longest text of a refusal that is kept when it is not a `{error, hint}`. */
export const TEXT_MAX = 300;
const PROTOCOL_VERSION = '2025-06-18';
const CLIENT_INFO = { name: 'coai-spike-sessions', version: '1' };
const KILL_GRACE_MS = 2_000;
/** What is said when creds' `error` is not text. */
export const ODD_ERROR = '(creds gave an error that is not text)';

/** The environment of the child: only the allowed names that the parent has. */
export const onlyEnv = (names, source) => Object.fromEntries(names.filter((name) => source[name] !== undefined).map((name) => [name, source[name]]));

/**
 * An absolute path of the system that RUNS the driver (`path.isAbsolute`): `C:\x` is not one on Linux, `/x` is not a Windows program path of this machine. A relative base or
 * program is never used. `system` is a seam for the tests.
 */
export const isAbsolutePath = (path, system = process.platform) => typeof path === 'string' && path !== '' && (system === 'win32' ? win32.isAbsolute(path) : posix.isAbsolute(path));

const isObject = (value) => typeof value === 'object' && value !== null && !Array.isArray(value);
const cut = (text) => (text.length > TEXT_MAX ? `${text.slice(0, TEXT_MAX)}…` : text);
const textOf = (value) => (typeof value === 'string' ? cut(value) : '');

/** The outcome of a tools/call result: refusals ({error, hint}) are read before a call is believed. Texts are cut at {@link TEXT_MAX}; an `error` that is not text is a fixed word. */
export function outcomeOf(result) {
  const parts = isObject(result) && Array.isArray(result.content) ? result.content.filter((one) => one?.type === 'text' && typeof one.text === 'string') : [];
  if (parts.length === 0) {
    return { kind: 'failed', why: 'protocol', sentence: 'The answer has no text part.' };
  }
  const text = parts.map((one) => one.text).join('\n');
  let body;
  try {
    body = JSON.parse(text);
  } catch {
    return result.isError === true ? { kind: 'refused', error: cut(text), hint: '' } : { kind: 'failed', why: 'protocol', sentence: 'The answer is not JSON.' };
  }
  if (isObject(body) && 'error' in body) {
    return typeof body.error === 'string' ? { kind: 'refused', error: cut(body.error), hint: textOf(body.hint) } : { kind: 'refused', error: ODD_ERROR, hint: '' };
  }

  return result.isError === true ? { kind: 'refused', error: ODD_ERROR, hint: '' } : { kind: 'ok', body };
}

/** Whether the process group `pid` still has a member. A group id of 1 or less is never one of ours. */
export function groupExists(pid) {
  if (!Number.isInteger(pid) || pid <= 1) {
    return false;
  }
  try {
    process.kill(-pid, 0);

    return true;
  } catch (reason) {
    return reason.code === 'EPERM';
  }
}

/** Ends a process tree: `taskkill /t /f` by absolute path on Windows; SIGTERM to the group, then SIGKILL to what is left (only a group that still exists), elsewhere. */
export function killTree(child, graceMs) {
  const pid = child.pid;
  if (pid === undefined || child.exitCode !== null || child.signalCode !== null) {
    return;
  }
  if (process.platform === 'win32') {
    const root = process.env.SystemRoot ?? 'C:\\Windows';
    execFile(win32.join(root, 'System32', 'taskkill.exe'), ['/pid', String(pid), '/t', '/f'], { windowsHide: true }, () => undefined).on('error', () => undefined);
    child.kill();

    return;
  }
  const signal = (name) => { try { process.kill(-pid, name); } catch { /* the group is gone */ } };
  signal('SIGTERM');
  setTimeout(() => { if (groupExists(pid)) { signal('SIGKILL'); } }, graceMs).unref();
}

/**
 * A private working folder under `parent`, the run folder: a killed window leaves nothing outside `out/`, and no folder is made under the machine's temp folder (the leftovers guard of this repository
 * refuses a raw temp call). The folder has a name that nobody can guess and is private to the owner (mode 0700).
 */
function privateFolder(parent) {
  if (typeof parent !== 'string' || parent === '') {
    throw new Error('a parent folder for the work folder is required (the run folder)');
  }
  const folder = join(parent, `work-${randomUUID()}`);
  mkdirSync(folder, { recursive: true, mode: 0o700 });

  return folder;
}

/** The spawn options common to every program the driver starts: no shell, only the allow-listed environment, a private working folder, its own group off Windows. */
const spawnOptions = (cwd, env) => ({ shell: false, windowsHide: true, cwd, stdio: ['pipe', 'pipe', 'ignore'], detached: process.platform !== 'win32', env: onlyEnv(ENV_NAMES, env ?? process.env) });

/** `<target> --version`: the first line of its answer, or why there is none. Started the same safe way as the child (private folder, allow-listed environment, the tree ended on a timeout). */
export function versionOf(target, { workParent, timeoutMs = 10_000, env } = {}) {
  return new Promise((resolve) => {
    const cwd = privateFolder(workParent);
    const child = spawn(target, ['--version'], spawnOptions(cwd, env));
    let out = '';
    let ended = false;
    const finish = (value) => {
      if (!ended) {
        ended = true;
        clearTimeout(timer);
        killTree(child, 500);
        setTimeout(() => { try { rmSync(cwd, { recursive: true, force: true }); } catch { /* removed later */ } }, 700).unref();
        resolve(value);
      }
    };
    const timer = setTimeout(() => { finish('no answer (timeout)'); }, timeoutMs);
    child.stdout.on('data', (chunk) => { out += chunk.toString('utf8'); if (out.length > 4096) { finish(cut(out.split(/\r?\n/u)[0])); } });
    child.stdin.on('error', () => undefined);
    child.on('error', (reason) => { finish(`no answer (${reason.code ?? 'error'})`); });
    // `close`, not `exit`: the last of the output may still be in the pipe when the program has ended.
    child.on('close', (code) => { finish(code === 0 ? cut(out.split(/\r?\n/u)[0]) : `no answer (exit code ${code})`); });
    child.stdin.end();
  });
}

/** One child of the creds MCP, started as an executable with an argument list. */
export class McpStdio {
  /**
   * @param {{target: string, args?: string[], env?: object, killGraceMs?: number, workParent?: string}} options
   */
  constructor(options) {
    this.options = options;
    this.nextId = 1;
    this.pending = new Map();
    this.workDir = privateFolder(options.workParent);
    this.exited = false;
    this.childEnded = false;
    this.stopped = false;
    this.overflowed = false;
    this.startFailure = '';
    this.buffered = '';
    this.exitPromise = new Promise((resolve) => { this.onExited = resolve; });
    this.child = spawn(options.target, options.args ?? [], spawnOptions(this.workDir, options.env));
    this.child.on('error', (reason) => { this.startFailure = reason.code ?? 'error'; this.childEnded = true; this.#endAll(); this.#removeWorkDir(); this.onExited(); });
    this.child.on('exit', () => { this.childEnded = true; this.#endAll(); this.#removeWorkDir(); this.onExited(); });
    this.child.stdin.on('error', () => undefined);
    this.child.stdout.on('data', (chunk) => { this.#data(chunk.toString('utf8')); });
  }

  /** Lines are cut here, not by readline, so that one line without a newline cannot grow without a ceiling. */
  #data(piece) {
    this.buffered += piece;
    for (let at = this.buffered.indexOf('\n'); at >= 0; at = this.buffered.indexOf('\n')) {
      const line = this.buffered.slice(0, at);
      this.buffered = this.buffered.slice(at + 1);
      if (line.length > LINE_MAX) {
        this.#overflow();

        return;
      }
      this.#line(line);
    }
    if (this.buffered.length > LINE_MAX) {
      this.#overflow();
    }
  }

  #overflow() {
    this.buffered = '';
    this.overflowed = true;
    this.#endAll();
    killTree(this.child, this.options.killGraceMs ?? KILL_GRACE_MS);
  }

  #line(line) {
    let message;
    try {
      message = JSON.parse(line);
    } catch {
      return;
    }
    if (!isObject(message) || typeof message.id !== 'number' || (message.method !== undefined)) {
      return;
    }
    const waiter = this.pending.get(message.id);
    if (waiter !== undefined) {
      this.pending.delete(message.id);
      clearTimeout(waiter.timer);
      waiter.resolve(isObject(message.error) ? { kind: 'error', code: message.error.code, message: cut(String(message.error.message ?? '')) } : { kind: 'result', result: message.result });
    }
  }

  #removeWorkDir() {
    try { rmSync(this.workDir, { recursive: true, force: true }); } catch { /* the next sweep removes it */ }
  }

  #endAll() {
    this.exited = true;
    for (const [id, waiter] of this.pending) {
      this.pending.delete(id);
      clearTimeout(waiter.timer);
      waiter.resolve({ kind: 'closed' });
    }
  }

  #send(message) {
    if (!this.exited) {
      this.child.stdin.write(`${JSON.stringify({ jsonrpc: '2.0', ...message })}\n`);
    }
  }

  /** A request with a deadline; it never throws. */
  request(method, params, deadlineMs) {
    if (this.exited) {
      return Promise.resolve({ kind: 'closed' });
    }
    const id = this.nextId;
    this.nextId += 1;

    return new Promise((resolve) => {
      const timer = setTimeout(() => { this.pending.delete(id); resolve({ kind: 'timeout' }); }, deadlineMs);
      this.pending.set(id, { resolve, timer });
      this.#send({ id, method, params });
    });
  }

  async initialize(deadlineMs = PLAIN_DEADLINE_MS) {
    const reply = await this.request('initialize', { protocolVersion: PROTOCOL_VERSION, capabilities: {}, clientInfo: CLIENT_INFO }, deadlineMs);
    if (reply.kind === 'result') {
      this.#send({ method: 'notifications/initialized' });
    }

    return reply;
  }

  async toolNames(deadlineMs = PLAIN_DEADLINE_MS) {
    const reply = await this.request('tools/list', {}, deadlineMs);
    const tools = reply.kind === 'result' && isObject(reply.result) && Array.isArray(reply.result.tools) ? reply.result.tools : undefined;

    return tools === undefined ? { kind: reply.kind } : { kind: 'ok', names: tools.map((one) => cut(String(one?.name))) };
  }

  /** One tools/call: `{outcome, ms}`. A call that can open a dialog gets the consent deadline unless `deadlineMs` says otherwise. */
  async call(tool, args, { consent = false, deadlineMs } = {}) {
    const started = Date.now();
    const reply = await this.request('tools/call', { name: tool, arguments: args }, deadlineMs ?? (consent ? CONSENT_DEADLINE_MS : PLAIN_DEADLINE_MS));
    const outcome = reply.kind === 'result' ? outcomeOf(reply.result) : { kind: 'failed', why: reply.kind, sentence: reply.kind === 'error' ? `JSON-RPC error ${reply.code}: ${reply.message}` : `The call ended: ${reply.kind}.` };

    return { outcome, ms: Date.now() - started };
  }

  /**
   * Closes the child's stdin, as a client does, and says whether the child ended by itself within `waitMs` (the fact "the creds MCP exits at the end of stdin"):
   * `'yes'`, `'no'`, or `'not measured'` when the child had already ended, had been stopped, or had overflowed BEFORE stdin was closed (security verify E2S-26).
   */
  async endOfStdin(waitMs = 2_000) {
    if (this.childEnded || this.stopped || this.overflowed) {
      return 'not measured';
    }
    this.child.stdin.end();
    const timer = new Promise((resolve) => { setTimeout(() => { resolve('no'); }, waitMs).unref(); });

    return Promise.race([this.exitPromise.then(() => 'yes'), timer]);
  }

  /** Ends the tree and removes the private folder. The answer comes when the tree has ended, or after `boundMs` (the late SIGKILL has been sent by then). */
  async stop(boundMs = (this.options.killGraceMs ?? KILL_GRACE_MS) + 1_000) {
    this.stopped = true;
    killTree(this.child, this.options.killGraceMs ?? KILL_GRACE_MS);
    this.#endAll();
    const timer = new Promise((resolve) => { setTimeout(resolve, boundMs).unref(); });
    await Promise.race([this.exitPromise, timer]);
    this.#removeWorkDir();
  }
}
