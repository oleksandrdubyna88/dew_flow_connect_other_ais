import * as assert from 'node:assert/strict';
import * as vscode from 'vscode';

import { queueChatPresetEdit, settleChatPresetEdits } from '../../chatPresetsHost';
import { presetEdit } from '../../chatPresetsMessages';
import { activated, until } from './hostHelpers';

/**
 * What a paint waits for before it reads the settings (research/PLAN_typing_keeps_the_text.md, point 4), in a REAL editor: a prompt
 * preset typed into the Chat tab is written to the real user settings, and a paint that asks `settleChatPresetEdits` first
 * finds the typed text there — however little time passed since the last key.
 *
 * <p><b>What it drives for real.</b> The shipped extension, activated; the real configuration store; the real settled-write
 * queue of the presets (`chatPresetsHost.ts`), which keeps a typed field for 300 ms before it writes. The page's own message
 * is read by `presetEdit`, as the host reads it after the webview.</p>
 *
 * <p><b>What it does NOT drive, and why.</b> The webview itself. A host cannot reach a webview's DOM or type into it: the
 * extension API has no call that raises a key or an input event in a webview, and every scenario here says so (`revisionScenario`,
 * `defaultPhrasesScenario`, `backupSettingsScenario`). So "type across a delayed repaint in the real Settings page" cannot be
 * written at this layer; that half is the page script run in the DOM shim (`typingPage.test.ts`) and the slot, the page and the
 * queue on one clock (`typingKeepsTheText.test.ts`). And the modules here are the compiled test copy, not the bundle: the
 * queue under test is this copy's own, which is the one thing the paint's wait is made of.</p>
 */

const ID = 'host-typed-prompt';

const config = (): vscode.WorkspaceConfiguration => vscode.workspace.getConfiguration('coai');

/** The text the saved prompt holds in the user layer, or undefined while there is no such prompt. */
function savedText(): string | undefined {
  const rows = config().inspect('chatPromptPresets')?.globalValue;
  const row = (Array.isArray(rows) ? rows : []).find((one: unknown) => typeof one === 'object' && one !== null && (one as Record<string, unknown>)['id'] === ID);

  return row === undefined ? undefined : String((row as Record<string, unknown>)['text']);
}

/** One typed edit of the prompt's text, as the page posts it. */
const typed = (text: string): ReturnType<typeof presetEdit> => presetEdit({ type: 'edit', list: 'prompt', id: ID, field: 'text', value: text });

export async function aTypedPromptIsWrittenBeforeAPaintReadsIt(): Promise<void> {
  const extension = vscode.extensions.getExtension('remsoftdev.connect-other-ais');
  assert.ok(extension !== undefined, 'the extension under test is not installed in this host');
  await activated(extension);
  const before = config().inspect('chatPromptPresets')?.globalValue;
  try {
    await config().update('chatPromptPresets', [{ id: ID, name: 'Typed', text: 'before', main: true }], vscode.ConfigurationTarget.Global);
    await until(() => savedText() === 'before', 'the prompt never reached the real settings');

    // The person types; the host keeps the text for 300 ms before it writes.
    const written = queueChatPresetEdit(typed('before, and what was typed since'));
    assert.equal(savedText(), 'before', 'the typed text was written at once: the settle time is gone, and so is the write-per-pause rule');

    // A paint begins now: it must find the typed text, without waiting for the 300 ms.
    await settleChatPresetEdits();
    assert.equal(savedText(), 'before, and what was typed since', 'a paint that waited for the presets read the text from before the typing');
    await written;

    // And again, with the person still typing after the paint began: the last write wins, in order.
    void queueChatPresetEdit(typed('one'));
    await settleChatPresetEdits();
    assert.equal(savedText(), 'one');
    void queueChatPresetEdit(typed('one, two'));
    await settleChatPresetEdits();
    assert.equal(savedText(), 'one, two', 'the second typed text was not written before the second paint');
  } finally {
    await config().update('chatPromptPresets', before, vscode.ConfigurationTarget.Global);
  }
}
