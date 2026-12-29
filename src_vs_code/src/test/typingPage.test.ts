import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { catalogHtml } from '../catalogPage';
import type { PromptPreset } from '../chatPresets';
import type { ChatSettings } from '../chatSettings';
import type { PanelFocus, PanelState } from '../panelView';
import { PageClock, panelState } from './panelPageHarness';
import { pageTree, selectorsOf } from './pageTree';
import { runPageHtml } from './pageScriptHarness';

/**
 * The page's half of the typing hold (`typingScript.ts`, `research/PLAN_typing_keeps_the_text.md`, points 2, 3 and 6): every text control says
 * when somebody types in it, the page has the last word before a repaint, and the caret comes back into the right box — the
 * page's script RUN over the page as drawn.
 */

const prompt = (id: string, name: string, text: string, main = false): PromptPreset => ({ id, name, text, main });

function stateWith(prompts: readonly PromptPreset[], focus?: PanelFocus): PanelState {
  const chat: ChatSettings = {
    prompt: 'Explain', promptChoice: '', models: [], conflicts: [], unreadable: [], language: 'en', autoSend: 'keyboard', model: '', modelName: '', prompts,
  };

  return { ...panelState('reviewers'), chat, roles: { rows: [], texts: {}, serverVersion: '', perSide: false, stranded: [] }, ...(focus === undefined ? {} : { focus }) };
}

const AT_LOAD = ['[data-setting]', '[data-prompt]', '[data-command]', '[data-tab]', '[data-pane]'];

const PROMPTS = [prompt('p1', 'Explain', 'The first.', true), prompt('p2', 'Review', 'The second.')];

test('a saved box is saved before the page answers: a text box in a setting saves when it is left, and a question may come first', () => {
  const html = catalogHtml(stateWith(PROMPTS), 'test-nonce', 'models');
  const tree = pageTree(html);
  const named = tree.find((node) => node.dataset.setting !== undefined && node.tagName === 'INPUT' && node.type === 'text')[0];
  assert.ok(named !== undefined, 'the Models tab draws no text setting to type in');
  const clock = new PageClock();
  const page = runPageHtml(html, { ...selectorsOf(tree, AT_LOAD), 'textarea, input': [named] }, clock, { value: undefined });
  named.value = 'typed, not yet left';

  page.message({ type: 'mayRepaint', n: 4 });

  const kinds = page.posted.map((one) => one['type']);
  assert.ok(kinds.indexOf('setting') >= 0, 'the typed value was not written before the answer');
  assert.ok(kinds.indexOf('setting') < kinds.indexOf('repaintAnswer'), 'the answer overtook the save it was waiting for');
});
