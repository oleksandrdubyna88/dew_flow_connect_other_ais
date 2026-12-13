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
 * The pages module through the SHELL (v2 epoch 4 E4 s1 t2; its pages are tabs of the Settings page since research/PLAN_settings_tabs.md): the real entry, the real `pages` module (its list of pages replaced by a fixture), a tripwire in place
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

test('activation registers the three page commands and the coaiPage serializer, and loads nothing: no module, no panel', async () => {
  const world = await shell('pages-activate');
  try {
    const { COMMANDS, PANEL_PAGE } = ids();
    assert.equal(PANEL_PAGE, 'coaiPage');
    for (const command of ['coai.openPage', 'coai.openPromptsPage', 'coai.showPlans']) {
      assert.ok(COMMANDS.includes(command), `${command} is not in COMMANDS of shell/ids.ts`);
      assert.ok(world.editor.commands.has(command), `the shell registers no ${command}`);
    }
    assert.ok(world.editor.serializers.has('coaiPage'), 'the shell registers no coaiPage serializer');
    assert.deepEqual(world.loaded(), [], 'activation loaded a module');
    assert.deepEqual(world.editor.calls.filter((call) => /createWebviewPanel/.test(call)), [], 'activation made a panel');
  } finally {
    await world.entry.deactivate();
    world.restore();
  }
});

test('the three page commands are run by the legacy module, which owns Settings, and by no other module: the pages module has no command', async () => {
  const world = await shell('pages-command');
  try {
    for (const command of ['coai.openPage', 'coai.openPromptsPage', 'coai.showPlans']) {
      const run = world.editor.commands.get(command) as Handler;
      await assert.rejects(async () => run('prompts'), /the legacy module was loaded/, `${command} did not go to the legacy module`);
    }
    assert.deepEqual(world.loaded().filter((one) => one !== 'legacy'), [], 'a page command loaded a module other than the legacy one');
    assert.equal(world.loaded().includes('pages'), false, 'a page command loaded the pages module');
  } finally {
    await world.entry.deactivate();
    world.restore();
  }
});

test('a restored coaiPage tab is closed through the serializer the shell registered, Settings opens on its tab, and no module other than pages is loaded', async () => {
  const world = await shell('pages-restore');
  try {
    const serializer = world.editor.serializers.get('coaiPage');
    assert.ok(serializer !== undefined);
    const panel = fakePanel('coaiPage', 'Old');
    await serializer.deserializeWebviewPanel(panel, { page: 'plans' });

    assert.equal(panel.disposed, true, 'the old tab was kept');
    assert.ok(world.editor.calls.includes('commands.executeCommand:coai.openSettings'), 'Settings was not opened on the tab of the restored page');
    assert.deepEqual(world.loaded(), [], 'a restore loaded a tripwire module');
  } finally {
    await world.entry.deactivate();
    world.restore();
  }
});
