import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { mkdirSync } from 'node:fs';
import { createRequire } from 'node:module';
import { join } from 'node:path';
import { test } from 'node:test';
import { ids } from './idsOfTheShell';
import { ownedTemp } from './ownedTemp';
import { extensionContext, INSTALL_LOG, installEditor, LOADED, recordingEditor, writeShell } from './shellHarness';

/**
 * The install module through the shell (v2 E4, story s5-install-module): `coai.installServer` is its command, nothing of it runs while `activate` registers, and the first
 * command starts it only after that command has answered. The last two cases run the REAL module, bundled the way `npm run bundle` builds it, over a fake
 * `coai-mcp` file in the extension's storage: one that answers exit 64 (a binary from before `--setup-clients`) and one that refuses a client.
 *
 * <p>Where the install work starts AFTER the sidebar's `menuReady` is `theSidebarDrawsItsRealMenu.test.ts`; the order of its own steps and its notices are
 * `installWork.test.ts` and `setupClients.test.ts`.</p>
 */

type Door = { readonly install: () => Promise<{ readonly install?: { readonly finished: Promise<void>; readonly adoptedCommands: () => readonly string[] } } | undefined> };

interface World {
  readonly dir: string;
  readonly editor: ReturnType<typeof recordingEditor>;
  readonly context: Record<string, unknown>;
  readonly entry: { readonly activate: (context: unknown) => Door; readonly deactivate: () => Thenable<void> | undefined };
  readonly doors: Door;
  readonly installLog: () => readonly string[];
  readonly restore: () => void;
}

/** The shell in a scratch folder, activated against the recording editor; the install module is the stub unless `install` is `real`. */
async function shell(what: string, install: 'stub' | 'real' = 'stub'): Promise<World> {
  const dir = ownedTemp(what);
  await writeShell(dir, { install });
  const data = join(dir, 'data');
  mkdirSync(data, { recursive: true });
  process.env['COAI_DATA_DIR'] = data;
  const holder = globalThis as unknown as Record<symbol, unknown>;
  holder[LOADED] = [];
  holder[INSTALL_LOG] = [];
  holder[Symbol.for('coai.shell')] = undefined;
  const editor = recordingEditor();
  const restoreEditor = installEditor(editor);
  const context = extensionContext(dir, 3);
  const entry = createRequire(__filename)(join(dir, 'extension.js')) as World['entry'];
  const doors = entry.activate(context);

  return {
    dir, editor, context, entry, doors,
    installLog: () => [...((holder[INSTALL_LOG] as string[] | undefined) ?? [])],
    restore: () => { restoreEditor(); delete process.env['COAI_DATA_DIR']; },
  };
}

const settle = (): Promise<void> => new Promise((resolve) => { setImmediate(resolve); });

test('coai.installServer is the install module\'s command: it reaches the module and never the legacy one', async () => {
  const world = await shell('install-command');
  try {
    await world.editor.commands.get('coai.installServer')?.();
    await settle();

    assert.ok(world.installLog().includes('command:coai.installServer'), 'the install module did not receive the command');
    assert.deepEqual([...((globalThis as unknown as Record<symbol, string[]>)[LOADED] ?? [])], [], 'the command loaded the legacy module or the sidebar (their tripwires)');
    const { INSTALL_COMMANDS } = ids();
    assert.deepEqual([...INSTALL_COMMANDS], ['coai.installServer']);
    assert.equal(ids().MODULE_INSTALL, 'install');
  } finally {
    await world.entry.deactivate();
    world.restore();
  }
});

/* ---------------------------------------------------------------------------------------------- *
 * The REAL module over a fake coai-mcp in the extension's storage (POSIX: the fake is a script).
 * ---------------------------------------------------------------------------------------------- */
