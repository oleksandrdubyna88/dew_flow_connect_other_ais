// A minimal stdio client of the creds MCP for the SPIKE only (epoch 4 E2, story s1, task t1). It is NOT the product client and it is NOT in
// the VSIX (scripts/** is excluded by .vscodeignore and no bundle reads it). It keeps the measures of the product client that the security
// verify of story s2 asked for: an executable with an argument list (no shell), a minimal environment, a private working folder, a deadline
// for every call, and the whole process tree ended on stop.
import { spawn, execFile } from 'node:child_process';
import { mkdtempSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, win32 } from 'node:path';
import { createInterface } from 'node:readline';

/** The names of the editor's environment that the child gets. Nothing else of it (no token, no key, no proxy password). */
export const ENV_NAMES = [
  'PATH', 'PATHEXT', 'SystemRoot', 'WINDIR', 'COMSPEC', 'TEMP', 'TMP', 'TMPDIR', 'HOME', 'USERPROFILE', 'USERNAME', 'USER', 'LOGNAME',
  'APPDATA', 'LOCALAPPDATA', 'ProgramData', 'ProgramFiles', 'LANG', 'LC_ALL', 'XDG_RUNTIME_DIR', 'DOTNET_ROOT',
];

export const PLAIN_DEADLINE_MS = 30_000;
export const CONSENT_DEADLINE_MS = 5 * 60_000;
const PROTOCOL_VERSION = '2025-06-18';
const CLIENT_INFO = { name: 'coai-spike-sessions', version: '1' };
const KILL_GRACE_MS = 2_000;

/** The environment of the child: only the allowed names that the parent has. */
export const onlyEnv = (names, source) => Object.fromEntries(names.filter((name) => source[name] !== undefined).map((name) => [name, source[name]]));

const isObject = (value) => typeof value === 'object' && value !== null && !Array.isArray(value);

/** The outcome of a tools/call result: refusals ({error, hint}) are read before a call is believed. */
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
    return result.isError === true ? { kind: 'refused', error: text, hint: '' } : { kind: 'failed', why: 'protocol', sentence: 'The answer is not JSON.' };
  }
  if (isObject(body) && typeof body.error === 'string') {
    return { kind: 'refused', error: body.error, hint: typeof body.hint === 'string' ? body.hint : '' };
  }

  return result.isError === true ? { kind: 'refused', error: text, hint: '' } : { kind: 'ok', body };
}

/** Ends a process tree: `taskkill /t /f` by absolute path on Windows; SIGTERM to the group, then SIGKILL to what is left, elsewhere. */
function killTree(child, graceMs) {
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
  setTimeout(() => signal('SIGKILL'), graceMs).unref();
}

/** One child of the creds MCP, started as an executable with an argument list. */
export class McpStdio {
  /**
   * @param {{target: string, args?: string[], env?: object, killGraceMs?: number}} options
   */
  constructor(options) {
    this.options = options;
    this.nextId = 1;
    this.pending = new Map();
    this.workDir = mkdtempSync(join(tmpdir(), 'coai-spike-'));
    this.exited = false;
    this.startFailure = '';
    this.child = spawn(options.target, options.args ?? [], {
      shell: false, windowsHide: true, cwd: this.workDir, stdio: ['pipe', 'pipe', 'ignore'], detached: process.platform !== 'win32',
      env: onlyEnv(ENV_NAMES, options.env ?? process.env),
    });
    this.child.on('error', (reason) => { this.startFailure = reason.code ?? 'error'; this.#endAll(); this.#removeWorkDir(); });
    this.child.on('exit', () => { this.#endAll(); this.#removeWorkDir(); });
    this.child.stdin.on('error', () => undefined);
    createInterface({ input: this.child.stdout }).on('line', (line) => this.#line(line));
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
      waiter.resolve(isObject(message.error) ? { kind: 'error', code: message.error.code, message: String(message.error.message ?? '') } : { kind: 'result', result: message.result });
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

    return tools === undefined ? { kind: reply.kind } : { kind: 'ok', names: tools.map((one) => String(one?.name)) };
  }

  /** One tools/call: `{outcome, ms}`. A call that can open a dialog gets the consent deadline unless `deadlineMs` says otherwise. */
  async call(tool, args, { consent = false, deadlineMs } = {}) {
    const started = Date.now();
    const reply = await this.request('tools/call', { name: tool, arguments: args }, deadlineMs ?? (consent ? CONSENT_DEADLINE_MS : PLAIN_DEADLINE_MS));
    const outcome = reply.kind === 'result' ? outcomeOf(reply.result) : { kind: 'failed', why: reply.kind, sentence: reply.kind === 'error' ? `JSON-RPC error ${reply.code}: ${reply.message}` : `The call ended: ${reply.kind}.` };

    return { outcome, ms: Date.now() - started };
  }

  /** Ends the tree and removes the private folder. */
  stop() {
    killTree(this.child, this.options.killGraceMs ?? KILL_GRACE_MS);
    this.#endAll();
  }
}
