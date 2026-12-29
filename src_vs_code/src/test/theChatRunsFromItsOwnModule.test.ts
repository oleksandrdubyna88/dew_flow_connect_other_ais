import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { mkdirSync, readFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { join } from 'node:path';
import { test } from 'node:test';
import { ids } from './idsOfTheShell';
import { ownedTemp } from './ownedTemp';
import { extensionContext, installEditor, LOADED, recordingEditor, ROOT, SPY, type Spy, writeShell } from './shellHarness';

/**
 * Chat runs WITHOUT the legacy module (v2 E4, story s4-chat-carried, tasks t2 and t3).
 *
 * <p><b>RUN, not read.</b> The shell is built the way `npm run bundle` builds it and written to a scratch folder: the real entry, the real `runtime`
 * and `chat` modules, and a TRIPWIRE in place of the legacy and the sidebar modules (a file that records its id and throws when it is required). The
 * entry's `activate` registers into a recording editor; the thunks it registered are then called as VS Code calls them. What each test reads is what
 * happened: which modules the loader required, what the chat module registered and started, what reached the disk.</p>
 *
 * <p>The host half of the story — the same commands in a real editor, with the legacy module loaded beside — is `src/test/host/scenarios.ts` (CI job
 * "extension · a real editor"); this box cannot run it.</p>
 */

type Door = { readonly chat: () => Promise<{ readonly chat?: { readonly adoptedCommands: () => readonly string[]; readonly adoptedSerializer: () => boolean } }> };

interface World {
  readonly dir: string;
  readonly editor: ReturnType<typeof recordingEditor>;
  readonly context: Record<string, unknown>;
  /** What `activate` returned: the doors a test host starts the modules through. */
  readonly doors: Door;
  readonly entry: { readonly activate: (context: unknown) => Door; readonly deactivate: () => Thenable<void> | undefined };
  readonly spy: Spy;
  readonly loaded: () => readonly string[];
  readonly restore: () => void;
}

/** The shell in a scratch folder, activated against the recording editor, with a data directory of its own that exists (a named root that is missing is refused). */
async function shell(what: string, mode = 1): Promise<World> {
  const dir = ownedTemp(what);
  await writeShell(dir, { spies: true });
  const data = join(dir, 'data');
  mkdirSync(data, { recursive: true });
  process.env['COAI_DATA_DIR'] = data;
  const spy: Spy = { drained: 0, started: 0, disposed: 0 };
  const holder = globalThis as unknown as Record<symbol, unknown>;
  holder[SPY] = spy;
  holder[LOADED] = [];
  // Nothing from an earlier world: the loader publishes its handle once per `globalThis`.
  holder[Symbol.for('coai.shell')] = undefined;
  const editor = recordingEditor();
  const restoreEditor = installEditor(editor);
  const context = extensionContext(dir, mode);
  const entry = createRequire(__filename)(join(dir, 'extension.js')) as World['entry'];
  const doors = entry.activate(context);

  return {
    dir, editor, context, doors, entry, spy,
    loaded: () => [...((holder[LOADED] as string[] | undefined) ?? [])],
    restore: () => { restoreEditor(); delete process.env['COAI_DATA_DIR']; },
  };
}

const manifest = JSON.parse(readFileSync(join(ROOT, 'package.json'), 'utf8')) as { readonly contributes: { readonly commands: readonly { readonly command: string }[] } };

test('every chat command and the coaiChat serializer are the shell\'s registrations, and each one reaches a handler in the chat module', async () => {
  const world = await shell('chat-handlers', 3);
  try {
    const registered = [...world.editor.commands.keys()];
    const declared = manifest.contributes.commands.map((one) => one.command);
    assert.deepEqual([...registered].sort(), [...declared].sort(), 'the shell registers other commands than the manifest declares');
    assert.ok(world.editor.serializers.has('coaiChat'), 'the shell registers no coaiChat serializer');

    const chat = (await world.doors.chat()).chat;
    assert.ok(chat !== undefined, 'the chat module offers no test door in test mode');
    const { CHAT_COMMANDS } = ids();
    assert.deepEqual([...chat.adoptedCommands()].sort(), [...CHAT_COMMANDS].sort(), 'the chat module did not hold exactly the commands the shell routes to it');
    assert.equal(chat.adoptedSerializer(), true, 'the chat module holds no coaiChat serializer');
    assert.deepEqual(world.loaded(), [], 'starting chat loaded the legacy module');
    assert.equal(world.spy.started, 1);
  } finally {
    await world.entry.deactivate();
    world.restore();
  }
});
