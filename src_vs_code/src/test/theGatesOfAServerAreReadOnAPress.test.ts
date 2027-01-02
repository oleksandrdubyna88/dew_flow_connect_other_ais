import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { randomBytes } from 'node:crypto';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import type { CredsOutcome } from '../credsMcpWire';
import { type OpenTerminal, serversRoad } from '../gateRoadServers';
import { storedPage } from '../gatePageShown';
import { GateSides, type OtherRow } from '../gateSides';
import { gateLogHtml } from '../gateLog';
import { type GateSideName, allRows, gatesBody } from '../gatesList';
import { SessionsLane, credsInTurn } from '../sessionsLane';
import type { SshResolve } from '../sshConfigMatch';
import { capture } from '../versionProbe';

/**
 * Issue #1218: a session on a server waits at a gate. The person presses ⟳, and only then is a server asked: without a press nothing may connect and no window of CredsForDevs may open. Going to the wrong server, or a page
 * or a note that arrives cut, is a choice in the wrong place. The remote command is the real text, run by a real `/bin/sh` in the scratch home of that server.
 */

const SHA = 'c'.repeat(64);
const FILE = 'def456.design-1';
/** Larger than what creds lets through as it is (256 KB). */
const PAGE = `<!DOCTYPE html><p>Приклад</p>${randomBytes(3000).toString('hex').repeat(60)}`;
const CREDS_CUT = 256 * 1024;
const NOTE = 'ширші кнопки "please"; $(exit 1) \'x\'\n';
const own = { kind: 'rows', rows: [] } as const;
const POSIX = { skip: process.platform === 'win32' && 'the words of a call are run by /bin/sh' };

/** A server: its home with a `coai-mcp` where Claude Code's user file says it is. */
class Server {
  readonly home = mkdtempSync(join(tmpdir(), 'coai-server-'));
  constructor(title: string) {
    const bin = join(this.home, 'coai-mcp');
    const file = { fileId: FILE, gate: 'design', repo: '/work/garden', branch: 'feat/plants', title, created: '2026-12-30T10:00:00Z', state: 'waiting', path: '/data/gate.html', sha256: SHA,
      pageScriptHash: `sha256-${'A'.repeat(43)}=`, frameScriptHash: `sha256-${'B'.repeat(43)}=`, cards: [{ id: 'v1', name: 'One', summary: 's', good: [], bad: [], effort: 'S', risk: 'Low' }], recommended: 'v1' };
    writeFileSync(join(this.home, 'listing'), JSON.stringify({ dataDir: '/data', files: [file] }));
    writeFileSync(join(this.home, 'page'), PAGE);
    writeFileSync(join(this.home, '.claude.json'), JSON.stringify({ mcpServers: { coai: { command: bin } } }, null, 2));
    writeFileSync(bin, `#!/bin/sh\necho "$*" >> "$HOME/asked"\ncase "$1" in\n  --gates-json) cat "$HOME/listing" ;;\n  --gate-page) cat "$HOME/page" ;;\n  --gate-choose) cat > "$HOME/note"; printf %s '{"sentence":"Recorded."}' ;;\nesac\n`, { mode: 0o755 });
  }
  /** What the login shell of the server does with a command line. */
  run = (line: string, input = '') => capture('/bin/sh', ['-c', line], false, 10_000, undefined, { HOME: this.home }, input, { cwd: tmpdir() });
  asked = (): string[] => (existsSync(join(this.home, 'asked')) ? readFileSync(join(this.home, 'asked'), 'utf8').trim().split('\n') : []);
  note = (): string => readFileSync(join(this.home, 'note'), 'utf8');
}

/** The terminal of a session as creds starts it. */
const session = (entry: string, destination: string, port?: string): OpenTerminal => ({
  name: `Creds SSH: ${entry} [work]`, ended: false,
  creationOptions: { shellPath: 'C:\\Windows\\System32\\OpenSSH\\ssh.exe', shellArgs: ['-t', ...(port === undefined ? [] : ['-p', port]), '--', destination, "tmux attach-session -t '=work'"] },
});

/** A person's home with this SSH configuration. */
function homeWith(config: string): string {
  const home = mkdtempSync(join(tmpdir(), 'coai-home-'));
  mkdirSync(join(home, '.ssh', 'more'), { recursive: true });
  writeFileSync(join(home, '.ssh', 'config'), 'Include more/*.conf\nHost *\n  ForwardAgent yes\n');
  writeFileSync(join(home, '.ssh', 'more', 'servers.conf'), config);

  return home;
}

/** `ssh -G` over a table of names; a name that is not in it is its own address. */
const resolver = (places: Record<string, string>): SshResolve => (words) => {
  const target = words[words.indexOf('--') + 1]!;
  const [user, host] = target.includes('@') ? target.split('@') : ['me', target];
  const [place, port = '22', as] = (places[host!] ?? host!).split(':');

  return Promise.resolve(`user ${as ?? user}\nhostname ${place}\nport ${words.includes('-p') ? words[words.indexOf('-p') + 1] : port}\n`);
};

test('a server is asked only on a press, over plain ssh where exactly one Host line leads to it, and never asked again by a choice', POSIX, async () => {
  const roses = new Server('Roses');
  const places: Record<string, string> = { roses: '10.0.0.1:2222:root', other: '10.0.0.2:22:root' };
  const calls: (readonly string[])[] = [];
  let logOpen = true;
  const terminals: OpenTerminal[] = [session('rose garden', 'root@10.0.0.1', '2222'), { ...session('closed', 'root@10.0.0.2'), ended: true }];
  const sides = new GateSides([serversRoad({
    terminals: () => terminals,
    creds: () => { throw new Error('creds is not needed'); },
    ssh: (args, call) => { calls.push(args); return roses.run(args.at(-1)!, call.input); },
    resolve: resolver(places),
    home: homeWith('Host roses\nHost other\nHost web-?\n'),
  })], () => undefined, () => logOpen);

  assert.match(gatesBody(own, 'design', sides.state()), /No design gate file waits for you\. /, 'before a press the lists wait for no server');
  await sides.look();
  sides.lookIfDue(0);
  assert.equal(calls.length, 0, 'the timer, the view and the log page connect to nothing');
  logOpen = false; // the press comes from the sidebar, and still asks for the finished files too: the page may be opened later, and asks nobody

  await Promise.all([sides.request(), sides.request()]);
  assert.match(gatesBody(own, 'design', sides.state()), />rose garden · garden · feat\/plants<\/b>/);
  const [row] = allRows(own, sides.state()) as OtherRow[];
  assert.equal(row!.side.textOnly, undefined, 'plain ssh carries the pictures of a note');
  assert.deepEqual(await sides.page(row!), storedPage(row!, PAGE));
  terminals.pop();
  assert.deepEqual(await sides.choose(row!, 'v1', NOTE, []), { type: 'result', done: true, sentence: 'Recorded.', recorded: true });
  await sides.again(row!);
  assert.equal(roses.note(), NOTE);
  assert.match(gatesBody(own, 'design', sides.state()), /No design gate file waits for you here or in rose garden\. /, 'a decided file leaves the sidebar');
  assert.match(gateLogHtml(own, sides.state()), /rose garden · garden · feat\/plants[\s\S]*Variant 1 · One<\/td>\s*<td>You</, 'and is in the log');
  assert.deepEqual(roses.asked(), [
    '--gates-json --history --claude-folder',
    `--gate-page --claude-folder --file ${FILE} --sha256 ${SHA}`,
    `--gate-choose --claude-folder --file ${FILE} --sha256 ${SHA} --choice v1 --note-file -`,
  ], 'one call for each, and no read after the choice');
  for (const args of calls) {
    assert.deepEqual(args.slice(-3, -1), ['--', 'roses']);
    for (const option of ['-T', 'BatchMode=yes', 'ConnectTimeout=5', 'StrictHostKeyChecking=yes', 'UpdateHostKeys=no', 'ClearAllForwardings=yes', 'ForwardAgent=no', 'RequestTTY=no']) {
      assert.ok(args.includes(option), option);
    }
  }

  places['roses'] = '10.9.9.9:2222:root';
  assert.deepEqual(await sides.choose(row!, 'v1', NOTE, []), { type: 'result', done: false, sentence: 'rose garden: its entry in the SSH configuration leads elsewhere now; look for gate files again.' });
  assert.equal(calls.length, 3, 'an alias that leads to another server now is not followed');
});

test('a server that the SSH configuration does not name for certain goes through creds: whole answers, a note, and a refusal in one line', POSIX, async () => {
  const servers: Record<string, Server> = { t: new Server('Tulips'), l: new Server('Lilies') };
  const list = [
    { id: 't', kind: 'ssh', name: 'tulips', folder: 'farm', user: 'root', host: '10.0.0.3', port: 22 },
    { id: 'l', kind: 'ssh', name: 'lilies', folder: 'farm', user: 'root', host: '10.0.0.4' },
    { id: 'x', kind: 'ssh', name: 'tulips', folder: 'old', user: 'root', host: '10.0.0.9' },
  ];
  const asked: string[] = [];
  let windows = 0;
  let declined = false;
  let locked = false;
  const exec = async (id: string, command: string): Promise<CredsOutcome> => {
    asked.push(id);
    windows += 1;
    await new Promise((resolve) => { setTimeout(resolve, 5); });
    assert.equal(windows, 1, 'never two windows of creds at once');
    windows -= 1;
    if (declined && id === 't') {
      return { kind: 'refused', error: 'The person declined this request.', hint: 'Do not try again.' };
    }
    assert.ok(command.length <= 8000);
    const run = await servers[id]!.run(command);

    return { kind: 'ok', body: { exitCode: run.code, stdout: run.output.slice(0, CREDS_CUT), stderr: run.stderrTail ?? '', stdoutTruncated: run.output.length > CREDS_CUT, stderrTruncated: false, timedOut: false, durationMs: 1 } };
  };
  const creds = { call: (tool: string, args: Readonly<Record<string, unknown>>) => ({ result: tool === 'creds_list'
    ? Promise.resolve<CredsOutcome>(locked ? { kind: 'refused', error: 'The vault is locked. Unlock it.', hint: '' } : { kind: 'ok', body: list })
    : exec(String(args['entry']), String(args['command'])) }) };
  const lane = new SessionsLane({ setTimeout }, [0]);
  const sides = new GateSides([serversRoad({
    // Two lines lead to tulips, which has a plain Connect terminal too; lilies has only such a one, whose words nobody can read.
    terminals: () => [{ name: 'Creds SSH: farm / tulips', ended: false, creationOptions: { shellPath: '/bin/bash' } }, session('not opened to agents', 'root@10.0.0.3'), session('tulips', 'root@10.0.0.3'), session('not opened either', 'root@10.0.0.4'), { name: 'Creds SSH: farm / lilies', ended: false, creationOptions: { shellPath: '/bin/bash' } }],
    creds: (...call) => credsInTurn(lane, creds, ...call),
    ssh: () => { throw new Error('no line of the configuration is certain'); },
    resolve: resolver({ one: '10.0.0.3:22:root', two: '10.0.0.3:22:root', lilies: '10.0.0.4:22:gardener' }),
    home: homeWith("Host one # the first\nHost 'two'\nHost lilies\n"),
  })], () => undefined);

  // A session is being opened: its window of creds stands, and creds would refuse a second one.
  let opened = (): void => undefined;
  void lane.run('a session', () => new Promise<object>((resolve) => { opened = () => { resolve({}); }; }));
  const pressed = sides.request();
  await new Promise((resolve) => { setTimeout(resolve, 20); });
  assert.deepEqual(asked, []);
  opened();
  await pressed;
  const body = gatesBody(own, 'design', sides.state());
  assert.match(body, /tulips · garden · feat\/plants/);
  assert.match(body, /lilies · garden · feat\/plants/);
  assert.deepEqual(asked, ['t', 'l'], 'each server once');
  const [row] = allRows(own, sides.state()) as OtherRow[];
  assert.deepEqual(row!.side.server, { names: ['not opened to agents', 'tulips', 'farm / tulips'], place: 'root@10.0.0.3:22', entry: 't' }, 'each name that a terminal of it may have, and its entry');
  assert.equal(row!.side.textOnly, true, 'the panel takes no picture for it');
  assert.deepEqual(await sides.page(row!), storedPage(row!, PAGE));
  const long = await sides.choose(row!, 'neither', 'x'.repeat(8000), []);
  assert.equal(long.done, false);
  assert.match(long.sentence, /shorten it by \d+ characters/);
  assert.deepEqual(await sides.choose(row!, 'neither', NOTE, []), { type: 'result', done: true, sentence: 'Recorded.', recorded: true });
  assert.equal(servers['t']!.note(), NOTE);
  assert.match(gateLogHtml(own, sides.state()), /tulips · garden · feat\/plants[\s\S]*Redraw asked/);

  list[0]!.host = '10.0.0.8';
  assert.deepEqual(await sides.choose(row!, 'v1', NOTE, []), { type: 'result', done: false, sentence: 'tulips: its entry in CredsForDevs has changed; look for gate files again.' });
  list[0]!.host = '10.0.0.3';

  locked = true;
  await sides.request();
  assert.match(gatesBody(own, 'design', sides.state()), /lilies · garden [\s\S]*lilies was not read: The vault is locked\.</, 'the files of a server that could not be asked stay beside the reason');
  locked = false;

  declined = true;
  asked.length = 0;
  await sides.request();
  await sides.look();
  assert.match(gatesBody(own, 'architecture', sides.state()), /No architecture gate file waits for you here or in lilies\. [^\n]*\n<div class="gate-side warn">tulips was not read: The person declined this request\.<\/div>/);
  assert.deepEqual(asked, ['t', 'l'], 'asked once, not again, and the next server had its turn');
});

test('two servers whose terminals have one title are marked: the title does not say which of them it is', POSIX, async () => {
  const sides = await serversRoad({
    terminals: () => [session('rose', 'me@10.0.0.1'), session('rose', 'me@10.0.0.2'), session('lily', 'me@10.0.0.3')],
    creds: () => Promise.resolve({ kind: 'refused', error: 'The vault is locked.', hint: '' }),
    resolve: resolver({}),
    home: homeWith(''),
  }).sides();

  assert.deepEqual((sides as readonly GateSideName[]).map((side) => side.server), [{ names: ['rose'], place: 'me@10.0.0.1:22', shared: true }, { names: ['rose'], place: 'me@10.0.0.2:22', shared: true }, { names: ['lily'], place: 'me@10.0.0.3:22' }]);
});
