#!/usr/bin/env node
// A fake creds MCP for the tests of the sessions client: a node script that speaks the same lines (JSON-RPC 2.0, one message per
// line, over stdin and stdout) and answers like the creds MCP of `dew_flow_creds_for_devs` (src_mcp): every tool answer is ONE text
// part holding a JSON string, and a refusal is a normal result whose body is {"error","hint"}.
//
// It holds no secret and reads no real data. What it answers comes from its own arguments (`--key=value`, never a secret):
//   --list=<base64 JSON>      the body of creds_list           --folders=<base64 JSON>   the body of creds_folders
//   --tools=a,b               the tools tools/list names (default: the six tools coai calls)
//   --silent                  never answers `initialize`       --hang=<tool>             never answers that tool
//   --refuse=<tool>           answers that tool with {error, hint}
//   --die-on=<tool>           exits (code 3) when that tool is called
//   --hold=<file>             a consent tool (creds_create, creds_run, creds_open_terminal, creds_exec) answers only when <file> exists:
//                             the person has not answered the dialog until then
//   --serialize               answers no second call while one waits (the fact S4 may record)
//   --record=<file>           appends one JSON line per message it receives: method, tool name and the NAMES of the arguments only
//                             (its first line, `start`, holds its pid, its working directory, its argv and the NAMES of its environment — never a value)
//   --grandchild              starts a child of its own and records its pid (`grandchild`): a tree to end
//   --ignore-term             ignores SIGTERM (it and its grandchild): only SIGKILL ends it
//   --overflow=<tool>         answers that tool with two million characters and no newline
import { appendFileSync, existsSync } from 'node:fs';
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

const send = (message) => process.stdout.write(`${JSON.stringify({ jsonrpc: '2.0', ...message })}\n`);
const text = (body) => ({ content: [{ type: 'text', text: JSON.stringify(body) }] });
const record = (entry) => { if (options.record !== undefined) { appendFileSync(options.record, `${JSON.stringify(entry)}\n`); } };

record({ method: 'start', pid: process.pid, cwd: process.cwd(), argv: process.argv.slice(2), env: Object.keys(process.env) });

if (options['ignore-term'] === 'true') {
  process.on('SIGTERM', () => undefined);
}
if (options.grandchild === 'true') {
  // It says when it is ready (its SIGTERM handler is in place), so a test never signals a grandchild that has not started yet.
  const ready = "require('fs').appendFileSync(process.argv[1],JSON.stringify({method:'grandchild-ready'})+'\\n');setInterval(()=>{},1000)";
  const script = options['ignore-term'] === 'true' ? `process.on('SIGTERM',()=>{});${ready}` : ready;
  const child = spawn(process.execPath, ['-e', script, options.record ?? (process.platform === 'win32' ? 'NUL' : '/dev/null')], { stdio: 'ignore' });
  record({ method: 'grandchild', pid: child.pid });
}

let busy = false;
const waiting = [];

function body(name) {
  if (options.refuse === name) {
    return { error: 'No CredsForDevs window answered.', hint: 'Open the folder in VS Code with the CredsForDevs extension installed and unlock the vault.' };
  }
  if (name === 'creds_list') {
    return decode(options.list);
  }
  if (name === 'creds_folders') {
    return decode(options.folders);
  }

  return { ok: true, tool: name };
}

function answer(id, name) {
  if (options.overflow === name) {
    process.stdout.write('x'.repeat(2_000_000));

    return;
  }
  send({ id, result: text(body(name)) });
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
  if (options.hold !== undefined && CONSENT.has(name)) {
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
  record({ method: 'tools/call', tool: name, argumentNames: Object.keys(params?.arguments ?? {}) });
  if (options['die-on'] === name) {
    process.exit(3);
  }
  if (busy) {
    waiting.push({ id, name });

    return;
  }
  run(id, name);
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
    if (options.silent !== 'true') {
      send({ id: message.id, result: { protocolVersion: message.params?.protocolVersion, capabilities: { tools: {} }, serverInfo: { name: 'fake-creds-mcp', version: '0' } } });
    }
  } else if (message.method === 'tools/list') {
    send({ id: message.id, result: { tools: TOOLS.map((name) => ({ name, description: name, inputSchema: { type: 'object' } })) } });
  } else if (message.method === 'tools/call') {
    onCall(message.id, message.params);
  } else {
    send({ id: message.id, error: { code: -32601, message: 'Method not found' } });
  }
});
