import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { join } from 'node:path';
import { test } from 'node:test';

import { ids } from './idsOfTheShell';
import { fakePanel, fixtureRegistry } from './pagesHarness';
import { ownedTemp } from './ownedTemp';
import { bundleText, extensionContext, installEditor, LOADED, recordingEditor, writeShell } from './shellHarness';

/**
 * The pages module through the SHELL (v2 epoch 4 E4 s1 t2): the real entry, the real `pages` module (its list of pages replaced by a fixture), a tripwire in place
 * of the legacy and the sidebar modules. What a test reads is which modules the loader required and what the fake editor was asked to make.
 */

type Handler = (...args: unknown[]) => unknown;

async function shell(what: string): Promise<{ readonly editor: ReturnType<typeof recordingEditor>; readonly context: Record<string, unknown>; readonly entry: { readonly activate: (context: unknown) => unknown; readonly deactivate: () => Thenable<void> | undefined }; readonly loaded: () => readonly string[]; readonly restore: () => void }> {
  const dir = ownedTemp(what);
  await writeShell(dir);
  writeFileSync(join(dir, 'modules', 'pages.js'), await bundleText('pages', [fixtureRegistry()]));
  const holder = globalThis as unknown as Record<symbol, unknown>;
  holder[LOADED] = [];
  holder[Symbol.for('coai.shell')] = undefined;
  const editor = recordingEditor();
  const restore = installEditor(editor);
  const context = extensionContext(dir, 1);
  const entry = createRequire(__filename)(join(dir, 'extension.js')) as { activate: (context: unknown) => unknown; deactivate: () => Thenable<void> | undefined };
  entry.activate(context);

  return { editor, context, entry, loaded: () => [...((holder[LOADED] as string[] | undefined) ?? [])], restore };
}

test('activation registers the page command and the coaiPage serializer, and loads nothing: no module, no panel', async () => {
  const world = await shell('pages-activate');
  try {
    const { PAGE_COMMANDS, PANEL_PAGE } = ids();
    assert.deepEqual([...PAGE_COMMANDS], ['coai.openPage', 'coai.openPromptsPage', 'coai.showPlans']);
    assert.equal(PANEL_PAGE, 'coaiPage');
    assert.ok(world.editor.commands.has('coai.openPage'), 'the shell registers no coai.openPage');
    assert.ok(world.editor.commands.has('coai.openPromptsPage'), 'the shell registers no coai.openPromptsPage');
    assert.ok(world.editor.serializers.has('coaiPage'), 'the shell registers no coaiPage serializer');
    assert.deepEqual(world.loaded(), [], 'activation loaded a module');
    assert.deepEqual(world.editor.calls.filter((call) => /createWebviewPanel/.test(call)), [], 'activation made a panel');
  } finally {
    await world.entry.deactivate();
    world.restore();
  }
});

test('the page command reaches the pages module and nothing else, and the page it opens is one panel of the one type', async () => {
  const world = await shell('pages-command');
  const made: ReturnType<typeof fakePanel>[] = [];
  (world.editor.vscode.window as Record<string, unknown>)['createWebviewPanel'] = (type: string, title: string, _column: unknown, options: Record<string, unknown>) => {
    const panel = fakePanel(type, title, options);
    made.push(panel);

    return panel;
  };
  try {
    const open = world.editor.commands.get('coai.openPage') as Handler;
    await open('demo');
    await open('demo');

    assert.deepEqual(world.loaded(), [], 'the page command loaded the legacy module or the sidebar');
    assert.equal(made.length, 1);
    assert.equal(made[0]?.viewType, 'coaiPage');
    await assert.rejects(async () => open('no-such-page'), /legal pages: demo, second/);
  } finally {
    await world.entry.deactivate();
    world.restore();
  }
});

test('a restored page tab is taken over through the serializer the shell registered, with no other module', async () => {
  const world = await shell('pages-restore');
  try {
    const serializer = world.editor.serializers.get('coaiPage');
    assert.ok(serializer !== undefined);
    const panel = fakePanel('coaiPage', 'Old');
    await serializer.deserializeWebviewPanel(panel, { page: 'demo' });

    assert.equal(panel.disposed, false);
    assert.equal(panel.title, 'Demo page');
    assert.match(panel.webview.html, /<script nonce="[^"]+" src="[^"]*dist\/pages\/demo\.js"><\/script>/);
    assert.deepEqual(world.loaded(), []);
  } finally {
    await world.entry.deactivate();
    world.restore();
  }
});
