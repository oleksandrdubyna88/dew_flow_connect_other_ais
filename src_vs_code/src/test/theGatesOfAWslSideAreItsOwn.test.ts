import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { chmodSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { storedPage } from '../gatePageShown';
import { GateSides, type OtherRow } from '../gateSides';
import { wslRoad, type WslExec } from '../gateRoadWsl';
import { allRows, gateKey, type GateRow, gatesBody, type SideGates } from '../gatesList';
import { capture } from '../versionProbe';

/**
 * Issue #1217: a session in a WSL distro waits at a gate and the person looks at a Windows window. A miss is an agent that waits for ever behind "no files", or a choice recorded on a side where nobody reads it.
 * The road is real up to `wsl.exe`: the words of each call are run by a real `/bin/sh` in a scratch home, whose `coai-mcp` is a script that notes its words and its stdin.
 */

const SHA = 'a'.repeat(64);
const FILE = 'abc123.architecture-1';
const PAGE = '<!DOCTYPE html><p>Приклад — page</p>';
const listing = (state: string): string => JSON.stringify({
  dataDir: '/data/side',
  files: [{
    fileId: FILE, gate: 'architecture', repo: '/work/garden', branch: 'feat/plants', title: 'Where the plants live', created: '2026-12-30T10:00:00Z', state, path: '/data/side/gates/x/gate.html', sha256: SHA,
    pageScriptHash: `sha256-${'A'.repeat(43)}=`, frameScriptHash: `sha256-${'B'.repeat(43)}=`, cards: [{ id: 'v1', name: 'One', summary: 's', good: [], bad: [], effort: 'S', risk: 'Low' }], recommended: 'v1',
  }],
});

/** A distro: its home, with a `coai-mcp` where `~/.claude.json` says it is, and what that one was asked. */
class Distro {
  readonly home = mkdtempSync(join(tmpdir(), 'coai-distro-'));
  constructor(server?: string) {
    if (server !== undefined) {
      const bin = join(this.home, 'my tools', 'coai-mcp');
      const wrong = join(this.home, 'coai-mcp'); // another server's: it must never be started
      writeFileSync(wrong, '#!/bin/sh\nexit 64\n', { mode: 0o755 });
      mkdirSync(join(this.home, 'my tools'));
      writeFileSync(bin, `#!/bin/sh\nprintf '%s|' "$@" >> "$HOME/asked"\necho >> "$HOME/asked"\n${server}\n`);
      chmodSync(bin, 0o755);
      writeFileSync(join(this.home, '.claude.json'), JSON.stringify({ projects: { '/x': { mcpServers: { coai: { command: '/bin/false/coai-mcp' } } } }, mcpServers: { other: { command: wrong }, coai: { type: 'stdio', command: bin, args: [] } } }, null, 2));
    }
  }
  asked = (): string[] => readFileSync(join(this.home, 'asked'), 'utf8').trim().split('\n');
}

/** The same file, as this window's own side would list it. */
const ownRow = ({ side: _side, ...row }: OtherRow): GateRow => row;

async function until(done: () => boolean): Promise<void> {
  while (!done()) {
    await new Promise((resolve) => { setTimeout(resolve, 5); });
  }
}

const SERVER = `case "$1" in
  --gates-json) cat "$HOME/listing" ;;
  --gate-page) printf %s '${PAGE}' ;;
  --gate-choose-images) if [ -e "$HOME/old" ]; then exit 64; fi; cat > "$HOME/images"; printf %s '{"sentence":"Recorded: One (v1)."}' ;;
  --gate-choose) cat > "$HOME/note"; printf %s '{"sentence":"Recorded: One (v1)."}' ;;
esac`;

test('the gate files of the running distros are listed, opened and chosen by their own coai-mcp, and a side that was not read is named', { skip: process.platform === 'win32' && 'the words of a call are run by /bin/sh' }, async () => {
  const garden = new Distro(SERVER);
  const distros: Record<string, Distro> = {
    Garden: garden,
    Old: new Distro(`printf %s '{"files":[]}'`), // 3.1.0 passes the flag over: it may have read another folder
    Relative: new Distro('echo "[coai-mcp] the coai entry names a relative data folder" >&2; exit 74'),
    Bare: new Distro(),
  };
  writeFileSync(join(garden.home, 'listing'), listing('waiting'));
  let broken = false;
  let history = false;
  let held: Promise<unknown> = Promise.resolve();
  let running = ['Garden', 'Old', 'Relative', 'Bare', 'Hung'];
  const exec: WslExec = async (args, call) => {
    if (broken) {
      return args.includes('--running') ? { code: 0xffffffff, output: [...'Error code: Wsl/Service/E_UNEXPECTED'].map((one) => `${one}\0`).join('') } : { code: 0, output: 'Garden\n' };
    }
    if (args[0] === '--list') {
      assert.deepEqual(args, ['--list', '--running', '--quiet']);
      return { code: 0, output: [...`${running.join('\r\n')}\r\n`].map((one) => `${one}\0`).join('') };
    }
    const [flag, distro, cd, home, word, file, ...rest] = args;
    assert.deepEqual([flag, cd, home, word], ['-d', '--cd', '~', '--exec']);
    assert.ok(running.includes(distro!), 'a stopped distro is never called: wsl.exe would start it');
    if (distro === 'Hung') {
      return { code: -1, output: '', ended: 'timeout' };
    }
    const late = held; // an answer that is on its way while the person chooses
    const run = await capture(file!, rest, false, call.ms, undefined, { HOME: distros[distro!]!.home }, call.input ?? '', { cwd: tmpdir() });
    await late;
    return run;
  };
  const landed: SideGates[] = [];
  const sides = new GateSides([wslRoad(exec)], (one) => { if (one !== undefined) { landed.push(one); } }, () => history);
  const own = { kind: 'rows', rows: [] } as const;

  assert.match(gatesBody(own, 'architecture', sides.state()), /Reading the gate files/, 'no side has answered: "no files" may not be said');
  await sides.look();
  const body = gatesBody(own, 'architecture', sides.state());
  assert.match(body, /WSL: Garden · garden · feat\/plants/);
  assert.match(body, /Update coai-mcp in WSL: Old to see its gate files\./);
  assert.match(body, /WSL: Relative was not read: the coai entry names a relative data folder\./);
  assert.match(body, /WSL: Bare was not read: no coai-mcp was found there\./);
  assert.match(body, /WSL: Hung was not read: it did not answer in 15 seconds\./);
  const empty = gatesBody(own, 'design', sides.state());
  assert.match(empty, /No design gate file waits for you here or in WSL: Garden\. /, 'only a side that was read is counted as empty');
  assert.match(empty, /WSL: Hung was not read/);

  const key = /data-id="([^"]+)"/.exec(body)![1];
  const row = allRows(own, sides.state())[0] as OtherRow;
  assert.equal(key, `wsl:Garden/${FILE}`);
  assert.notEqual(gateKey(ownRow(row)), key, 'a file of this window with the same id is another file: its panel and its choice are its own');
  assert.deepEqual(await sides.page(row), storedPage(row, PAGE));
  const note = 'ширші кнопки "please"; $(exit 1)\n';
  writeFileSync(join(garden.home, 'listing'), listing('chosen'));
  assert.deepEqual(await sides.choose(row, 'v1', note, []), { type: 'result', done: true, sentence: 'Recorded: One (v1).', recorded: true });
  assert.equal(readFileSync(join(garden.home, 'note'), 'utf8'), note, 'the note is on stdin, never a word of a shell');
  assert.deepEqual(garden.asked(), [
    '--gates-json|--claude-folder|',
    `--gate-page|--claude-folder|--file|${FILE}|--sha256|${SHA}|`,
    `--gate-choose|--claude-folder|--file|${FILE}|--sha256|${SHA}|--choice|v1|--note-file|-|`,
  ], 'each call reads the folder of Claude Code on that side');
  await sides.again(row);
  assert.equal(landed.at(-1)!.rows[0]!.state, 'chosen', 'the open panel hears it');

  // A list that was read before the choice and arrives after it must not offer the choice again.
  writeFileSync(join(garden.home, 'listing'), listing('waiting'));
  let release = (): void => undefined;
  held = new Promise<void>((resolve) => { release = resolve; });
  const older = sides.look();
  await until(() => garden.asked().length === 5);
  held = Promise.resolve();
  writeFileSync(join(garden.home, 'listing'), listing('chosen'));
  await sides.again(row);
  release();
  await older;
  assert.equal(allRows(own, sides.state())[0]!.state, 'chosen');

  // The log page opens while a short list is on its way: it asks for the long one at once, and the short one does not replace it.
  held = new Promise<void>((resolve) => { release = resolve; });
  const asked = garden.asked().length;
  const short = sides.look();
  await until(() => garden.asked().length > asked);
  held = Promise.resolve();
  history = true;
  await sides.look();
  assert.equal(garden.asked().at(-1), '--gates-json|--history|--claude-folder|');
  const landings = landed.length;
  release();
  await short;
  assert.equal(landed.length, landings, 'the short list came too late');

  broken = true;
  await sides.look();
  assert.equal(allRows(own, sides.state()).length, 1, 'a list of distros that failed is no news of a stopped one: the file stays');
  assert.match(gatesBody(own, 'design', sides.state()), /WSL was not read: /);
  broken = false;
  running = ['Old'];
  assert.deepEqual(await sides.choose(row, 'v1', '', []), { type: 'result', done: false, sentence: 'Not sent: WSL: Garden is not running.' });
  await sides.look();
  assert.deepEqual(allRows(own, sides.state()), [], 'a distro that stopped leaves the lists');
});

test('a note with pictures goes whole through stdin of the side that owns the file; an older server and a lost answer are told apart', { skip: process.platform === 'win32' && 'the words of a call are run by /bin/sh' }, async () => {
  const garden = new Distro(SERVER);
  writeFileSync(join(garden.home, 'listing'), listing('waiting'));
  let lost = false;
  const exec: WslExec = async (args, call) => {
    if (args[0] === '--list') {
      return { code: 0, output: [...'Garden\r\n'].map((one) => `${one}\0`).join('') };
    }
    return lost ? { code: -1, output: '', ended: 'timeout' } : capture(args[5]!, args.slice(6), false, call.ms, undefined, { HOME: garden.home }, call.input ?? '', { cwd: tmpdir() });
  };
  const sides = new GateSides([wslRoad(exec)], () => undefined);
  await sides.look();
  const row = allRows({ kind: 'rows', rows: [] }, sides.state())[0] as OtherRow;
  // 8 MB: more than a pipe holds, so a server that ends without reading it breaks the pipe.
  const images = [{ n: 1, type: 'image/png', base64: 'A'.repeat(8 * 1024 * 1024), text: 'ширше' }];

  writeFileSync(join(garden.home, 'old'), '');
  const old = await sides.choose(row, 'v1', 'n', images);
  assert.deepEqual([old.done, old.say], [false, 'oldServer'], 'nothing was recorded there, so the pictures stay');
  lost = true;
  const unknown = await sides.choose(row, 'v1', 'n', images);
  assert.deepEqual([unknown.done, unknown.say], [false, 'notKnown']);
  lost = false;
  rmSync(join(garden.home, 'old'));
  assert.deepEqual(await sides.choose(row, 'v1', 'n', images), { type: 'result', done: true, sentence: 'Recorded: One (v1).', recorded: true });
  assert.equal(garden.asked().at(-1), `--gate-choose-images|--claude-folder|--file|${FILE}|--sha256|${SHA}|--choice|v1|--in|-|`);
  assert.deepEqual(JSON.parse(readFileSync(join(garden.home, 'images'), 'utf8')), { note: 'n', images });
});
