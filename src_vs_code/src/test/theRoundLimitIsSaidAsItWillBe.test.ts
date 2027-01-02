import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { catalogHtml } from '../catalogPage';
import { DEFAULTS } from '../settingsShape';
import { DEFAULT_VENDORS } from '../vendors';
import { panelState } from './panelPageHarness';
import { pageTree, selectorsOf } from './pageTree';
import { runPageHtml } from './pageScriptHarness';

/**
 * Issue #1281: a limit that is too short throws away the answers of reviewers that were still at work, so the page has to count the
 * own limit of a card, as the server does (`RoundDeadline`).
 */

function said(minutes: number, byHand: number): string {
  const settings = { ...DEFAULTS, roundTimeoutMinutes: byHand, reviewerTimeoutMinutes: 10, maxConcurrency: 2 };
  // One card reviews code; one is off and one reviews no code, and their longer limits must not be counted.
  const card = { ...DEFAULT_VENDORS[0]!, enabled: true, code: true, timeoutMinutes: minutes };
  const vendors = [card, { ...card, id: 'off', enabled: false, timeoutMinutes: 700 }, { ...card, id: 'plans', code: false, timeoutMinutes: 700 }];
  const html = catalogHtml(panelState('limits', { settings, vendors }), 'test-nonce', 'reviews/limits');
  const tree = pageTree(html);
  runPageHtml(html, selectorsOf(tree, ['[data-setting]', '[data-tab]', '[data-pane]']), undefined, { value: undefined });

  return tree.one((node) => node.id === 'roundTimeoutNote', 'the sentence under the round limit').text();
}

test('the sentence under the round limit counts the own limit of a card, warns about a shorter one, and stops at eight hours', () => {
  assert.match(said(45, 0), /at most 2 waves × 45 min = 90 min$/, 'four roles of one card, two at once');
  assert.match(said(45, 20), /shorter than one reviewer's 45 min/);
  assert.match(said(479, 0), /cut to 480 min/);
});
