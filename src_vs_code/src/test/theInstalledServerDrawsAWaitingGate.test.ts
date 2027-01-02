import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { existsSync, mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { ownPage } from '../gatePageShown';
import { type GateSide, GateSides, type OtherRow, type SideRun } from '../gateSides';
import { allRows, type GateRow, readGates, rowsOf } from '../gatesList';
import { PanelWorld } from './gatePanelWorld';

/**
 * Issue #1305: the page of a gate that waits is drawn by the installed `coai-mcp`, not by the process of the session that asked, which may be of an older version. A miss is an old look after an update, a page whose
 * scripts the CSP of the panel stops, or no page where the stored one would do.
 */

const POSIX = { skip: process.platform === 'win32' && 'the program is a script of /bin/sh' };
const SHA = 'c'.repeat(64);
const FILE = 'def456.design-1';
const hash = (letter: string): string => `sha256-${letter.repeat(43)}=`;
const STORED = '<!DOCTYPE html><html lang="en"><p>as it is stored</p></html>';
const DRAWN = { html: '<!DOCTYPE html><html lang="en"><p>as it is drawn now</p></html>', pageScriptHash: hash('C'), frameScriptHash: hash('D') };
const OLD = { html: STORED, pageScriptHash: hash('A'), frameScriptHash: hash('B') };

const listing = (state: string, draws: boolean, path = '/data/gate.html'): string => JSON.stringify({
  dataDir: '/data', ...(draws ? { drawsPages: true } : {}),
  files: [{ fileId: FILE, gate: 'design', repo: '/work/garden', branch: 'feat/plants', title: 'Plants', created: '2027-01-01T10:00:00Z', state, path, sha256: SHA,
    pageScriptHash: OLD.pageScriptHash, frameScriptHash: OLD.frameScriptHash, cards: [{ id: 'v1', name: 'One', summary: 's', good: [], bad: [], effort: 'S', risk: 'Low' }], recommended: 'v1' }],
});

/** The installed program of this window, which answers `--gate-draw` with these lines of a shell; and a file that it listed. */
function installed(answer: string, state = 'waiting', draws = true): { row: GateRow; executable: string; asked: () => string } {
  const home = mkdtempSync(join(tmpdir(), 'coai-draws-'));
  const executable = join(home, 'coai-mcp');
  writeFileSync(join(home, 'gate.html'), STORED);
  writeFileSync(join(home, 'drawn'), JSON.stringify(DRAWN));
  writeFileSync(executable, `#!/bin/sh\necho "$*" >> '${home}/asked'\n${answer.replace('DRAWN', `'${home}/drawn'`)}\n`, { mode: 0o755 });

  return {
    row: rowsOf(readGates(0, listing(state, draws, join(home, 'gate.html'))))[0]!, executable,
    asked: () => (existsSync(join(home, 'asked')) ? readFileSync(join(home, 'asked'), 'utf8').trim() : ''),
  };
}

/** What a panel shows: the page in its frame, and the two hashes that its CSP lets run. */
function shown(world: PanelWorld): typeof DRAWN {
  const csp = world.doc.querySelector('meta[http-equiv="Content-Security-Policy"]')!.getAttribute('content')!;
  const [pageScriptHash, frameScriptHash] = [...csp.matchAll(/'(sha256-[^']+)'/g)].map((one) => one[1]!);

  return { html: world.id('gate').getAttribute('srcdoc')!, pageScriptHash: pageScriptHash!, frameScriptHash: frameScriptHash! };
}

const opened = async ({ row, executable }: { row: GateRow; executable: string }): Promise<PanelWorld> => {
  const world = new PanelWorld(row, { executable: () => executable });
  await world.open();

  return world;
};

test('a waiting gate shows the page that the installed server draws, under the hashes of that page, and keeps it after the choice', POSIX, async () => {
  for (const state of ['waiting', 'picking']) {
    const server = installed('cat DRAWN', state);
    const world = await opened(server);

    assert.deepEqual(shown(world), DRAWN, state);
    assert.equal(server.asked(), `--gate-draw --file ${FILE} --sha256 ${SHA}`);
    await world.listed({ ...server.row, state: 'chosen', chosen: 'v1', by: 'person' });
    assert.equal(world.written, 2, 'the choice draws the panel again');
    assert.deepEqual(shown(world), DRAWN, 'the page in the frame is the one that was chosen on, and its scripts still run');
    world.close();
  }
});

test('the stored page is shown under its own hashes when the server gives none, and the server is not asked about a file it would not draw', POSIX, async () => {
  const broken = JSON.stringify({ ...DRAWN, frameScriptHash: "x' 'unsafe-inline" });
  for (const answer of ['exit 1', 'echo "not a page"', 'echo null', `printf %s '{"html":""}'`, `printf %s '${broken.replace(/'/g, `'\\''`)}'`]) {
    const server = installed(answer);
    assert.deepEqual(shown(await opened(server)), OLD, answer);
    assert.notEqual(server.asked(), '', answer);
  }
  assert.deepEqual(shown(await opened({ ...installed(''), executable: '/no/such/coai-mcp' })), OLD, 'the program is gone');
  assert.deepEqual(shown(await opened({ ...installed(''), executable: '' })), OLD, 'no program is installed');

  for (const [state, draws] of [['chosen', true], ['neither', true], ['waiting', false]] as const) {
    const server = installed('cat DRAWN', state, draws);
    assert.deepEqual(shown(await opened(server)), OLD, state);
    assert.equal(server.asked(), '', 'a decided file stays as it was shown, and an older server does not know the mode');
  }

  let waits = 0;
  const late = await ownPage(installed('').row, (_args, ms) => { waits = ms; return Promise.reject(new Error('it hangs')); });
  assert.deepEqual(late, OLD);
  assert.ok(waits > 0 && waits <= 3000, 'a server that hangs does not hold the page for long');
});

test('a file that changed since it was listed opens nothing, and neither does one whose stored page is empty', POSIX, async () => {
  const world = await opened(installed('exit 75'));
  assert.equal(world.written, 0, 'the page on the disk is of other content than the row');
  assert.match(world.errors.join(), /it changed since the list was read; look for gate files again/);

  const server = installed('exit 1');
  writeFileSync(server.row.path, '\n');
  const empty = await opened(server);
  assert.equal(empty.written, 0);
  assert.match(empty.errors.join(), /the stored page is empty/);
});

test('another side draws its own page, or says that the file changed; the stored one is asked for after a broken answer, but not where each call asks the person', async () => {
  const fine: SideRun = { code: 0, output: JSON.stringify(DRAWN) };
  const cut: SideRun = { code: 0, output: fine.output.slice(0, 50) };
  const page = async (answer: SideRun, { state = 'waiting', draws = true, textOnly = false } = {}): Promise<{ said: unknown; asked: string[] }> => {
    const asked: string[] = [];
    const side: GateSide = {
      key: 'wsl:Garden', label: 'WSL: Garden', ...(textOnly ? { textOnly: true as const } : {}),
      run: (args) => {
        asked.push(args[0]!);
        return Promise.resolve(args[0] === '--gates-json' ? { code: 0, output: listing(state, draws) } : args[0] === '--gate-draw' ? answer : { code: 0, output: STORED });
      },
    };
    const sides = new GateSides([{ name: { key: 'wsl', label: 'WSL' }, sides: () => Promise.resolve([side]) }], () => undefined);
    await sides.look();
    const row = allRows({ kind: 'rows', rows: [] }, sides.state())[0] as OtherRow;

    return { said: await sides.page(row), asked: asked.slice(1) };
  };

  assert.deepEqual(await page(fine), { said: DRAWN, asked: ['--gate-draw'] });
  assert.deepEqual(await page(cut), { said: OLD, asked: ['--gate-draw', '--gate-page'] });
  assert.deepEqual(await page(fine, { state: 'chosen' }), { said: OLD, asked: ['--gate-page'] });
  assert.deepEqual(await page(fine, { draws: false }), { said: OLD, asked: ['--gate-page'] });
  assert.deepEqual(await page({ code: 75, output: '' }), { said: { why: 'it changed since the list was read; look for gate files again' }, asked: ['--gate-draw'] });
  const once = await page(cut, { textOnly: true });
  assert.deepEqual(once.asked, ['--gate-draw'], 'the person is asked once');
  assert.deepEqual(once.said, { why: 'its answer was not a page' }, 'and told so, in place of an empty page');
});
