import '../../scripts/inRunFolder.cjs';
import { SNIPPET_VERSION } from '../claudeSnippet';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { DEFAULTS } from '../settingsShape';
import { DEFAULT_VENDORS } from '../vendors';
import { PANEL_COMMANDS, PanelState } from '../panelView';
import { everyPanelPage } from './panelPages';

/**
 * What has to repaint, and what must not.
 *
 * <p>The panel takes two update paths: a repaint (which reloads the webview and closes any open
 * dropdown) and a patch of the live regions. Which one runs is decided by a KEY over the state,
 * and anything missing from that key is a control that can never change — which is what happened
 * to the spending chart: clicking Today, Month or Year recorded the choice and repainted nothing,
 * so the section sat on Week for good.</p>
 */

const usage = [
  { utc: new Date().toISOString(), provider: 'codex', model: 'gpt-5.6', role: 'PlanCritique',
    stage: 'PlanReview', outcome: 'Ok', tokensIn: 40_500, tokensOut: 4_500, costUsd: null, seconds: 59 },
];

const state = (over: Partial<PanelState> = {}): PanelState => ({
  settings: DEFAULTS,
  vendors: DEFAULT_VENDORS,
  codexModels: [], agyModels: [],
  localEngines: {},
  server: { kind: 'known', version: '0.6.0', remembered: false, updateOffered: true },
  hostKind: 'windows',
  side: '',
  perSide: false,
  latestServerVersion: '0.6.0',
  openSections: ['usage'],
  sessions: [],
  usage,
  usageWindow: 'week',
  cliStatus: {},
  cardPrices: {},
  snippetStatus: { kind: 'current', current: SNIPPET_VERSION },
  ...over,
});

/**
 * The other half of the guard on {@link PANEL_COMMANDS}.
 *
 * <p>The provider switches over that list with an exhaustiveness check, so a declared command
 * without a case cannot compile. This covers the reverse: a BUTTON posting a name that was never
 * declared, which the provider would ignore in silence — exactly how the Update button did
 * nothing for a day.</p>
 */
test('every button in the panel posts a command the panel declares', () => {
  // Every page: a button that moves to another page must stay in this scan.
  const posted = everyPanelPage(state({ latestServerVersion: '9.9.9' }))
    .flatMap((page) => [...page.html.matchAll(/data-command="([a-zA-Z]+)"/g)].map((m) => m[1]!));

  assert.ok(posted.includes('installServer'), 'the Update button is the one this test exists for');
  for (const command of posted) {
    assert.ok(
      (PANEL_COMMANDS as readonly string[]).includes(command),
      `the markup posts "${command}", which nothing handles — a button wired to nothing looks exactly like one whose work failed silently`,
    );
  }
});
