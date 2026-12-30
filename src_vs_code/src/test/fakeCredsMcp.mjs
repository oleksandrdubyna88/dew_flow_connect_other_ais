#!/usr/bin/env node
// A fake creds MCP for the tests of the sessions client: a node script that speaks the same lines (JSON-RPC 2.0, one message per
// line, over stdin and stdout) and answers like the creds MCP of `dew_flow_creds_for_devs` (src_mcp): every tool answer is ONE text
// part holding a JSON string, and a refusal is a normal result whose body is {"error","hint"}.
//
// It holds no secret and reads no real data. What it answers comes from its own arguments (`--key=value`, never a secret):
//   --list=<base64 JSON>      the body of creds_list           --folders=<base64 JSON>   the body of creds_folders
//   --tools=a,b               the tools tools/list names (default: the six tools coai calls)
//   --silent                  never answers `initialize`       --hang=<tool>             never answers that tool
//   (always)                  creds_exec, creds_open_terminal and creds_run need the argument `entry` (creds-mcp 0.11.1: exec {entry, command}, terminal {entry}, run {entry});
//                             a call without it fails at once with "An error occurred invoking '<tool>'." and an error result, as the real server did for `id`
//   --refuse=<tool>           answers that tool with {error, hint}
//   --rpc-error=<tool>        answers that tool with a JSON-RPC error (not a result), once it would answer (a consent tool: after --hold)
//   --protocol-version=<v>    `initialize` is answered with this protocolVersion instead of the one that was asked for; `none` leaves the member out
//   --refuse-first=<n>        with --refuse: only the first <n> calls of that tool are refused, the next ones are answered
//   --old-creds               a creds-mcp from before the tmux session road: tools/list lists no `session` argument of creds_open_terminal, and the tool ignores it and answers {opened: true}
//   --list-silent-first=<n>   the first <n> tools/list requests (counted over this child) get no answer at all, the next ones are answered: a list that times out and then works
//   --list-fails              tools/list is answered with a JSON-RPC error (the list cannot be read)
//   --no-schema               tools/list lists every tool with no `inputSchema` at all
//   --no-properties           tools/list gives every tool an `inputSchema` with no `properties`
//   --old-window              a NEW creds-mcp that reached a window older than the argument: a call with `session` is refused with the sentence of creds plan section 6.5
//   --no-start                a creds-mcp that knows `session` and not `start` (creds plan section 16): tools/list lists no `start` argument
//   --no-start-echo           a window that knows `session` and not `start`: it opens the session and its answer has no `start`
//   --old-window-start        a NEW creds-mcp that reached such a window: a call with `start` is refused with the sentence of creds plan section 16
//   --wrong-start-echo        an answer whose `start` is not the one that was sent
//   --named-start             a creds-mcp 0.14.0: tools/list declares the properties of `start` (name, sessionId and resumeIfSaved included), the call takes them and the answer echoes them
//   --reused                  a session call answers `reused: true` (a tab for the same entry and session was already open)
//   --window-pid=<n>          the `window.pid` of the answer of a session call (default 4242); --window-remote=<text> its `remote` (default wsl)
//   --create-id=<id>          creds_create answers {id: <id>} (the id of the entry it made)
//   --die-on=<tool>           exits (code 3) when that tool is called
//   --die-first=<n>           with --die-on and --die-count=<file>: only the first <n> calls (over every child of the run: each death appends one byte to the file) end the child; later ones are answered
//   --hold=<file>             a consent tool (creds_create, creds_run, creds_open_terminal, creds_exec) answers only when <file> exists:
//                             the person has not answered the dialog until then
//   --serialize               answers no second call while one waits (the fact S4 may record)
//   --record=<file>           appends one JSON line per message it receives: method, tool name and the NAMES of the arguments only (and the entry id, the session mode and the SHA-256 of a command)
//                             (its first line, `start`, holds its pid, its working directory, its argv and the NAMES of its environment — never a value)
//   --grandchild              starts a child of its own and records its pid (`grandchild`): a tree to end
//   --ignore-term             ignores SIGTERM (it and its grandchild): only SIGKILL ends it
//   --hold-command=<text>     with --hold: only a call whose `command` argument contains <text> waits (the others answer at once)
//   --exec-sha                creds_exec answers {stdout: "<sha256 of the PNG in its printf line>  <file>", exitCode: 0} (the spike's PNG road)
//   --overflow=<tool>         answers that tool with two million characters and no newline
//   --padded=<tool>           answers that tool with a VALID line of 1,048,570 spaces and then, in a second write, the JSON with ten more spaces: a completed line of 1,048,580 characters
//   --unversioned=<tool>      before the real answer to that tool, writes two lines that are NOT JSON-RPC 2.0 answers: one with no `jsonrpc` member and one with `jsonrpc: "1.0"`, both for the same id (a client must ignore them)
//   --close-stdin-after-init  closes its end of stdin (the descriptor) when `initialize` has been read and BEFORE it answers, records `stdin-closed`, and stays alive: every line that the client writes after the answer fails with EPIPE, never by a race
//   --ignore-eof              does not end when its stdin ends (a child that ignores the end of stdin)
//   --life=<ms>               exits by itself (code 4) after <ms> milliseconds, so a test that forgets to stop it leaves nothing running
//                             (the records of a tools/call also hold `commandSha256`, the sha256 of its `command` argument or of `fields.command`, never the text)
import { appendFileSync, closeSync, existsSync, statSync } from 'node:fs';
import { createHash } from 'node:crypto';
import { spawn } from 'node:child_process';
import { createInterface } from 'node:readline';

const options = Object.fromEntries(process.argv.slice(2).map((one) => {
  const at = one.indexOf('=');

  return at < 0 ? [one.slice(2), 'true'] : [one.slice(2, at), one.slice(at + 1)];
}));
const decode = (text) => (text === undefined ? [] : JSON.parse(Buffer.from(text, 'base64').toString('utf8')));
const CONSENT = new Set(['creds_create', 'creds_run', 'creds_open_terminal', 'creds_exec']);
const TOOLS = options.tools === undefined
  ? ['creds_list', 'creds_folders', 'creds_create', 'creds_run', 'creds_open_terminal', 'creds_exec']
  : options.tools.split(',').filter((name) => name !== '');

// The arguments of creds_open_terminal as tools/list names them (contract/mcp-tools-v1.json): `entry`, and — from the session road on — `session` and `sessionMode`.
const schemaOf = (name) => (name !== 'creds_open_terminal'
  ? { type: 'object' }
  : { type: 'object', properties: { entry: { type: 'string' }, ...(options['old-creds'] === 'true' ? {} : { session: { type: ['string', 'null'], default: null }, sessionMode: { type: ['string', 'null'], default: null } }), ...(options['old-creds'] === 'true' || options['no-start'] === 'true' ? {} : { start: startSchema() }) }, required: ['entry'] });

/** The schema of `start`: creds-mcp 0.13.0 declares no properties; 0.14.0 (`--named-start`) declares them all. */
function startSchema() {
  return options['named-start'] === 'true' ? { type: ['object', 'null'], properties: Object.fromEntries(START_KEYS.map((key) => [key, {}])), required: ['program'], default: null } : { default: null };
}

/** The answer to tools/list: the contract's schemas, or one of the broken lists of the flags above. */
const listAnswer = (id) => {
  if (options['list-fails'] === 'true') { return { id, error: { code: -32000, message: 'tools/list is not available' } }; }
  const schema = (name) => (options['no-properties'] === 'true' ? { type: 'object' } : schemaOf(name));

  return { id, result: { tools: TOOLS.map((name) => ({ name, description: name, ...(options['no-schema'] === 'true' ? {} : { inputSchema: schema(name) }) })) } };
};

/** The `protocolVersion` of the answer to `initialize`: the one that was asked for (as the released server answers), or what `--protocol-version` says. */
const versionMember = (asked) => (options['protocol-version'] === 'none' ? {} : { protocolVersion: options['protocol-version'] ?? asked });

const send = (message) => process.stdout.write(`${JSON.stringify({ jsonrpc: '2.0', ...message })}\n`);
const text = (body) => ({ content: [{ type: 'text', text: JSON.stringify(body) }] });
const record = (entry) => { if (options.record !== undefined) { appendFileSync(options.record, `${JSON.stringify(entry)}\n`); } };

if (options.life !== undefined) {
  setTimeout(() => { process.exit(4); }, Number(options.life)).unref?.();
}
record({ method: 'start', pid: process.pid, cwd: process.cwd(), argv: process.argv.slice(2), env: Object.keys(process.env) });

if (options['ignore-term'] === 'true') {
  process.on('SIGTERM', () => undefined);
}
if (options.grandchild === 'true') {
  // It says when it is ready (its SIGTERM handler is in place), so a test never signals a grandchild that has not started yet.
  const ready = String.raw`require('fs').appendFileSync(process.argv[1],JSON.stringify({method:'grandchild-ready'})+'\n');setInterval(()=>{},1000);setTimeout(()=>process.exit(),120000)`;
  const script = options['ignore-term'] === 'true' ? `process.on('SIGTERM',()=>{});${ready}` : ready;
  const child = spawn(process.execPath, ['-e', script, options.record ?? (process.platform === 'win32' ? 'NUL' : '/dev/null')], { stdio: 'ignore' });
  record({ method: 'grandchild', pid: child.pid });
}

let busy = false;
let lists = 0;
const waiting = [];

const argsById = new Map();

/** Whether this call ends the child (`--die-on`, limited by `--die-first` over the deaths that the `--die-count` file has counted). */
const dies = (name) => {
  if (options['die-on'] !== name) { return false; }
  const file = options['die-count'];
  if (file === undefined || options['die-first'] === undefined) { return true; }
  const seen = existsSync(file) ? statSync(file).size : 0;
  if (seen >= Number(options['die-first'])) { return false; }
  appendFileSync(file, 'x');

  return true;
};

let refused = 0;

const NEEDS_ENTRY = new Set(['creds_exec', 'creds_open_terminal', 'creds_run']);

// The three argument sentences and the old-window sentence are word for word those of creds-mcp (`SessionRule.cs` of the creds repository, creds plan sections 6.1 and 6.5).
const BAD_NAME = 'session must be 1 to 64 characters: letters, digits, "_" and "-", and it must not start with "-".';
const BAD_MODE = 'sessionMode must be "create-or-attach" or "attach-only".';
const MODE_NEEDS_SESSION = 'sessionMode needs session.';
const OLD_WINDOW = "A terminal opened, but it is a plain shell and not the tmux session: that window's CredsForDevs is older than the session argument.";
const OLD_WINDOW_HINT = 'Ask the person to update the CredsForDevs extension and to close that terminal, then call again.';
const NAME = /^\w[\w-]{0,63}$/u;
// The start sentences of creds plan section 16, word for word those of `SessionRule.cs`.
const START_NEEDS_SESSION = 'start needs session.';
const START_ATTACH_ONLY = 'start cannot be used with sessionMode "attach-only": a reconnect never starts anything.';
const START_BAD_SHAPE = 'start must be an object with the fields program, resume and folder only.';
const START_BAD_PROGRAM = 'start.program must be "claude".';
const START_BAD_RESUME = 'start.resume must be a session id: 8-4-4-4-12 hexadecimal digits.';
const START_BAD_FOLDER = 'start.folder must be an absolute path on the host: it starts with "/", has 1 to 1024 characters, and uses only letters, digits, spaces and these characters: / . _ - + @';
const OLD_WINDOW_START = "A terminal opened and attached the tmux session, but that window's CredsForDevs is older than the start argument, so Claude Code was not started.";
const RESUME_ID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/iu;
const FOLDER = /^\/[A-Za-z0-9 ._+@/-]{0,1023}$/u;

/** The fields of `start` this fake takes: those of 0.13.0, or all of 0.14.0 with `--named-start`. */
const START_KEYS = options['named-start'] === 'true' ? ['program', 'resume', 'folder', 'name', 'sessionId', 'resumeIfSaved'] : ['program', 'resume', 'folder'];

/** The sentence that refuses `start`, or undefined: the order of creds-mcp (a session, a mode that starts, the shape, the program, the id, the folder). */
function startRefusal(session, mode, start) {
  if (start === undefined || start === null) {
    return undefined;
  }
  if (session === null) {
    return START_NEEDS_SESSION;
  }
  if (mode === 'attach-only') {
    return START_ATTACH_ONLY;
  }
  if (typeof start !== 'object' || Array.isArray(start) || !Object.keys(start).every((key) => START_KEYS.includes(key))) {
    return START_BAD_SHAPE;
  }
  if (start.program !== 'claude') {
    return START_BAD_PROGRAM;
  }
  if ('resume' in start && !(typeof start.resume === 'string' && RESUME_ID.test(start.resume))) {
    return START_BAD_RESUME;
  }

  return 'folder' in start && !(typeof start.folder === 'string' && FOLDER.test(start.folder)) ? START_BAD_FOLDER : undefined;
}

/** The start as creds-mcp puts it on the wire and a window echoes it: the id in lower case. */
const wireStart = (start) => ({
  program: 'claude', ...(start.resume === undefined ? {} : { resume: start.resume.toLowerCase() }), ...(start.folder === undefined ? {} : { folder: start.folder }),
  ...(start.name === undefined ? {} : { name: start.name }), ...(start.sessionId === undefined ? {} : { sessionId: start.sessionId.toLowerCase() }), ...(start.resumeIfSaved === true ? { resumeIfSaved: true } : {}),
});

/**
 * The `terminal` of an answer: creds titles a tab with the NAME of the entry it opened, though the call may name the entry by its id (coai sends the id). The fake reads the name from the list it
 * was given (`--list`), the way creds reads it from the vault; an entry that the list does not hold is echoed as it was sent.
 */
function terminalOf(entry, session) {
  const listed = decode(options.list);
  const known = (Array.isArray(listed) ? listed : []).find((one) => one?.id === entry || one?.name === entry);

  return `${typeof known?.name === 'string' ? known.name : String(entry)} [${session}]`;
}

/** The answer of creds_open_terminal: what the creds repository's contract says, or a plain {opened: true} for a call with no session or an older creds. */
function openAnswer(args) {
  const session = args?.session ?? null;
  const mode = args?.sessionMode ?? null;
  if (options['old-creds'] === 'true' || (session === null && mode === null)) {
    return { opened: true };
  }
  if (session !== null && (typeof session !== 'string' || !NAME.test(session))) {
    return { error: BAD_NAME, hint: 'Fix the argument and call again.' };
  }
  if (mode !== null && mode !== 'create-or-attach' && mode !== 'attach-only') {
    return { error: BAD_MODE, hint: 'Fix the argument and call again.' };
  }
  if (session === null) {
    return { error: MODE_NEEDS_SESSION, hint: 'Fix the argument and call again.' };
  }
  const start = args?.start ?? null;
  const refusal = startRefusal(session, mode, start === null ? undefined : start);
  if (refusal !== undefined) {
    return { error: refusal, hint: 'Fix the argument and call again.' };
  }
  if (options['old-window'] === 'true') {
    return { error: OLD_WINDOW, hint: OLD_WINDOW_HINT };
  }
  if (start !== null && options['old-window-start'] === 'true') {
    return { error: OLD_WINDOW_START, hint: OLD_WINDOW_HINT };
  }
  const echo = start === null || options['no-start-echo'] === 'true' ? {} : { start: options['wrong-start-echo'] === 'true' ? { program: 'claude' } : wireStart(start) };

  return {
    opened: true, ...echo, session, sessionMode: mode ?? 'create-or-attach', reused: options.reused === 'true',
    terminal: terminalOf(args.entry, session), window: { pid: Number(options['window-pid'] ?? 4242), remote: options['window-remote'] ?? 'wsl' },
  };
}

function body(name, args) {
  if (options.refuse === name && (options['refuse-first'] === undefined || refused < Number(options['refuse-first']))) {
    refused += 1;
    return { error: 'No CredsForDevs window answered.', hint: 'Open the folder in VS Code with the CredsForDevs extension installed and unlock the vault.' };
  }
  if (name === 'creds_list') {
    return decode(options.list);
  }
  if (name === 'creds_folders') {
    return decode(options.folders);
  }

  if (name === 'creds_create' && options['create-id'] !== undefined) {
    return { id: options['create-id'] };
  }
  if (name === 'creds_open_terminal') {
    return openAnswer(args);
  }
  if (name === 'creds_exec' && options['exec-sha'] === 'true') {
    const match = /printf %s '([A-Za-z0-9+/=]*)'/u.exec(String(args?.command));
    if (match !== null) {
      return { stdout: `${createHash('sha256').update(Buffer.from(match[1], 'base64')).digest('hex')}  /tmp/fake.png\n`, stderr: '', exitCode: 0 };
    }
  }

  return { ok: true, tool: name };
}

function answer(id, name) {
  if (NEEDS_ENTRY.has(name) && typeof argsById.get(id)?.entry !== 'string') {
    send({ id, result: { content: [{ type: 'text', text: `An error occurred invoking '${name}'.` }], isError: true } });
    busy = false;
    argsById.delete(id);

    return;
  }
  if (options['rpc-error'] === name) {
    send({ id, error: { code: -32603, message: 'Internal error' } });
    argsById.delete(id);
    busy = false;

    return;
  }
  if (options.overflow === name) {
    process.stdout.write('x'.repeat(2_000_000));

    return;
  }
  if (options.padded === name) {
    const line = JSON.stringify({ jsonrpc: '2.0', id, result: text(body(name, argsById.get(id))) });
    process.stdout.write(' '.repeat(1_048_570));
    setTimeout(() => { process.stdout.write(`${' '.repeat(10)}${line}\n`); }, 150);
    argsById.delete(id);
    busy = false;

    return;
  }
  if (options.unversioned === name) {
    const bogus = text({ bogus: true });
    process.stdout.write(`${JSON.stringify({ id, result: bogus })}\n${JSON.stringify({ jsonrpc: '1.0', id, result: bogus })}\n`);
  }
  send({ id, result: text(body(name, argsById.get(id))) });
  argsById.delete(id);
  busy = false;
  const next = waiting.shift();
  if (next !== undefined) {
    run(next.id, next.name);
  }
}

function run(id, name) {
  busy = options.serialize === 'true';
  if (options.hang === name) {
    return;
  }
  const held = options['hold-command'] === undefined || String(argsById.get(id)?.command).includes(options['hold-command']);
  if (options.hold !== undefined && CONSENT.has(name) && held) {
    const timer = setInterval(() => {
      if (existsSync(options.hold)) {
        clearInterval(timer);
        answer(id, name);
      }
    }, 15);

    return;
  }
  answer(id, name);
}

function onCall(id, params) {
  const name = String(params?.name);
  const args = params?.arguments ?? {};
  const fieldCommand = typeof args.fields?.command === 'string' ? args.fields.command : undefined;
  const command = typeof args.command === 'string' ? args.command : fieldCommand;
  record({ method: 'tools/call', tool: name, argumentNames: Object.keys(args), ...(typeof args.entry === 'string' ? { entry: args.entry } : {}), ...(typeof args.sessionMode === 'string' ? { sessionMode: args.sessionMode } : {}), ...(command === undefined ? {} : { commandSha256: createHash('sha256').update(command).digest('hex') }) });
  argsById.set(id, params?.arguments);
  if (dies(name)) {
    process.exit(3);
  }
  if (busy) {
    waiting.push({ id, name });

    return;
  }
  run(id, name);
}

if (options['ignore-eof'] === 'true') {
  setInterval(() => undefined, 1000);
}
createInterface({ input: process.stdin }).on('line', (line) => {
  const message = JSON.parse(line);
  if (message.method !== undefined && message.id === undefined) {
    record({ method: message.method, ...(message.method === 'notifications/cancelled' ? { cancelled: true } : {}) });

    return;
  }
  if (message.method === undefined) {
    return;
  }
  if (message.method !== 'tools/call') {
    record({ method: message.method });
  }
  if (message.method === 'initialize') {
    if (options['close-stdin-after-init'] === 'true') {
      process.stdin.on('error', () => undefined);
      setInterval(() => undefined, 1000);
      closeSync(0);
      record({ method: 'stdin-closed' });
    }
    if (options.silent !== 'true') {
      send({ id: message.id, result: { ...versionMember(message.params?.protocolVersion), capabilities: { tools: {} }, serverInfo: { name: 'fake-creds-mcp', version: '0' } } });
    }
  } else if (message.method === 'tools/list') {
    lists += 1;
    if (lists > Number(options['list-silent-first'] ?? 0)) {
      send(listAnswer(message.id));
    }
  } else if (message.method === 'tools/call') {
    onCall(message.id, message.params);
  } else {
    send({ id: message.id, error: { code: -32601, message: 'Method not found' } });
  }
});
