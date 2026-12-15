import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { chmodSync, existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { join } from 'node:path';
import { test } from 'node:test';
import type { Plugin } from 'esbuild';
import { shQuoted } from '../remoteScript';
import { ownedTemp } from './ownedTemp';
import { reapOurs } from './reapOurs';
import { bundleText, extensionContext, installEditor, LOADED, recordingEditor, writeShell } from './shellHarness';

/**
 * The wiring from the end of the window to the end of the creds MCP child (epoch 4 E2, story s2; security verify E2S-6).
 *
 * <p>The REAL entry and the REAL sessions module, bundled the way `npm run bundle` builds them, run in a scratch folder against a recording editor. The ONLY
 * change is the road: the bundle's copy of `credsSpikeFacts.ts` names the fake creds MCP (`fakeCredsMcp.mjs`) instead of "not measured". The view asks for its rows,
 * so the module starts the child; `deactivate` of the entry must end it. Without `client.dispose()` in the module, or without the module in the entry's list, the
 * child lives on.</p>
 */

const FAKE = join(process.cwd(), 'src', 'test', 'fakeCredsMcp.mjs');

/** The sessions bundle's road resolver (`credsRoad.ts`) with a road to the fake child: what the module does with the answer is the real code, where the program is looked for is not (that is `credsRoad.test.ts`). */
const roadTo = (record: string): Plugin => ({
  name: 'resolver-with-a-road',
  setup(build) {
    build.onLoad({ filter: /credsRoad\.ts$/ }, (args) => {
      const text = readFileSync(args.path, 'utf8');
      const head = 'export function findCredsRoad(ports: RoadPorts): RoadAnswer {';
      assert.ok(text.includes(head), 'the road resolver still has the signature that this test replaces');
      const road = JSON.stringify({ target: process.execPath, args: [FAKE, `--record=${record}`, '--ignore-term', '--grandchild'] });

      return { contents: text.replace(head, `${head}\n  if (ports.platform !== '') { return { found: true, road: ${road}, envNames: [] }; }`), loader: 'ts' };
    });
  },
});

/** The system-wide program of creds, which `install.sh` puts in `/usr/local/bin` and which the road falls back to after the HOME: a machine that has it must not change what this test sees. */
const SYSTEM_WIDE = '/usr/local/bin/creds-mcp';

/** The real "is this a file" of the road, except that the system-wide program is never there: the HOME of the test is the only place that can hold the creds MCP, and every other lookup stays the real one. */
const withoutSystemWide: Plugin = {
  name: 'no-system-wide-creds',
  setup(build) {
    build.onLoad({ filter: /credsRoad\.ts$/ }, (args) => {
      const text = readFileSync(args.path, 'utf8');
      const head = 'export function isFileOnDisk(path: string): boolean {';
      assert.ok(text.includes(head), 'the road still has the "is this a file" that this test narrows');

      return { contents: text.replace(head, `${head}\n  if (path === ${JSON.stringify(SYSTEM_WIDE)}) { return false; }`), loader: 'ts' };
    });
  },
};

const alive = (pid: number): boolean => { try { process.kill(pid, 0); return true; } catch { return false; } };

interface Started {
  readonly entry: { readonly activate: (context: unknown) => unknown; readonly deactivate: () => Thenable<void> | undefined };
  readonly provider: { readonly getChildren: (element: undefined) => Thenable<unknown[]> };
  readonly restore: () => void;
}

/** The REAL entry, activated against a recording editor, with the sessions bundle built with `plugins`. */
async function startWindow(dir: string, plugins: readonly Plugin[]): Promise<Started> {
  await writeShell(dir);
  mkdirSync(join(dir, 'modules'), { recursive: true });
  writeFileSync(join(dir, 'modules', 'sessions.js'), await bundleText('sessions', [...plugins]));
  const data = join(dir, 'data');
  mkdirSync(data, { recursive: true });
  process.env['COAI_DATA_DIR'] = data;
  const holder = globalThis as unknown as Record<symbol, unknown>;
  holder[LOADED] = [];
  holder[Symbol.for('coai.shell')] = undefined;
  const editor = recordingEditor();
  const restoreEditor = installEditor(editor);
  const entry = createRequire(__filename)(join(dir, 'extension.js')) as Started['entry'];
  entry.activate(extensionContext(dir, 3));
  const provider = editor.treeProviders.get('coai.sessions') as Started['provider'] | undefined;
  assert.ok(provider !== undefined, 'the entry registered the view');

  return { entry, provider, restore: () => { restoreEditor(); delete process.env['COAI_DATA_DIR']; } };
}

const recordOf = (record: string): readonly Record<string, unknown>[] => (existsSync(record) ? readFileSync(record, 'utf8').split('\n').filter((line) => line !== '').map((line) => JSON.parse(line) as Record<string, unknown>) : []);

test('the view starts the creds MCP child, and the entry\'s deactivate ends it (module deactivate -> client.dispose)', async () => {
  const dir = ownedTemp('sessions-deactivate');
  const record = join(dir, 'record.jsonl');
  const { entry, provider, restore } = await startWindow(dir, [roadTo(record)]);
  try {
    assert.equal(existsSync(record), false, 'activate starts no child');

    const rows = await provider.getChildren(undefined);

    assert.ok(rows.length > 0, 'the view answered rows');
    const pid = Number(recordOf(record).find((one) => one.method === 'start')?.pid);
    assert.ok(alive(pid), 'the child is running while the window is open');

    await entry.deactivate();

    const end = Date.now() + 1_000;
    while (alive(pid) && Date.now() < end) {
      await new Promise((resolve) => setTimeout(resolve, 20));
    }
    assert.equal(alive(pid), false, 'the child outlived the answer of deactivate: it ignores SIGTERM, so only the SIGKILL that deactivate waits for ends it');
  } finally {
    // A failed assertion must not leave the child running: the end of the window is asked first (it ends the child on every platform, `reapOurs` only on Linux), and what is still ours after that - a broken wiring - is ended by pid.
    try {
      await entry.deactivate();
    } finally {
      reapOurs(recordOf(record));
      restore();
    }
  }
});

/** A Linux host: the program of creds in `~/.local/bin` of a HOME of its own is the fake child, written as the shebang script that the installer's file is. */
function installedInHome(dir: string, record: string): void {
  const bin = join(dir, 'home', '.local', 'bin');
  mkdirSync(bin, { recursive: true });
  const target = join(bin, 'creds-mcp');
  writeFileSync(target, `#!/bin/sh\nexec ${shQuoted(process.execPath)} ${shQuoted(FAKE)} ${shQuoted(`--record=${record}`)} --ignore-term --grandchild "$@"\n`);
  chmodSync(target, 0o755);
}

test('a Linux host: the module finds the creds MCP in the HOME of the editor, and a window without it says so and finds it when the view is read again', { skip: process.platform === 'win32' }, async () => {
  const dir = ownedTemp('sessions-road-home');
  const record = join(dir, 'record.jsonl');
  const savedHome = process.env['HOME'];
  const savedWsl = process.env['WSL_DISTRO_NAME'];
  process.env['HOME'] = join(dir, 'home');
  delete process.env['WSL_DISTRO_NAME'];
  mkdirSync(process.env['HOME'], { recursive: true });
  const { entry, provider, restore } = await startWindow(dir, [withoutSystemWide]);
  try {
    const before = await provider.getChildren(undefined);
    assert.equal(existsSync(record), false, 'no program of creds in the HOME: no child is started');
    assert.match(JSON.stringify(before), /The creds MCP was not found\. .*Install the MCP Server/u, 'the view says what to install');

    installedInHome(dir, record);
    await provider.getChildren(undefined);

    const started = recordOf(record).find((one) => one.method === 'start');
    assert.ok(started !== undefined, 'the program found in the HOME is started when the view is read again');
    await entry.deactivate();
  } finally {
    try {
      await entry.deactivate();
    } finally {
      reapOurs(recordOf(record));
      restore();
    }
    if (savedHome === undefined) { delete process.env['HOME']; } else { process.env['HOME'] = savedHome; }
    if (savedWsl !== undefined) { process.env['WSL_DISTRO_NAME'] = savedWsl; }
  }
});
