import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { type PanelState } from '../panelView';
import { paintKeys } from './panelPages';
import { DEFAULTS } from '../settingsShape';
import type { Vendor } from '../vendors';

/**
 * A probe that lands after the first paint must be able to reach the screen.
 *
 * <p>Several of the panel's answers are started by a render and never awaited — the server's
 * `--providers` verdict, the Claude CLI's model list — and each repaints by calling `render()` again
 * when it lands (`panelProvider.ts`, `refreshProviders`). That second render only repaints when the
 * paint KEY changed. The key used to be a hand-kept list of fields, and a field the page drew but the
 * list did not name was a badge that arrived in the state and never on the screen: the render ran,
 * found the key it had painted last time, and posted only the live regions
 * (`research/PLAN_settings_page.md`, F1).</p>
 *
 * <p>So the guarantee is stated from the person's side, both ways round: whatever the page would draw
 * differently, the key differs for — and whatever only a LIVE region or the page itself changes, the
 * key does not, or a five-second tick would reload the webview under whatever the person was doing.
 * Two of F1's fields are not in the table because their fixtures need a whole admin catalog or a
 * local consultant endpoint; the fix covers them by construction, since the key is now the markup.</p>
 */

const row = (over: Partial<Vendor> & Pick<Vendor, 'id' | 'runtime'>): Vendor => ({
  model: '',
  enabled: true,
  plan: true,
  code: true,
  baseUrl: '',
  executablePath: '',
  pricePerMillionIn: 0,
  pricePerMillionOut: 0,
  ...over,
});

const VENDORS: readonly Vendor[] = [
  row({ id: 'codex', runtime: 'codex', model: 'gpt-5.6' }),
  row({ id: 'antigravity', runtime: 'antigravity', model: 'gemini-3-pro' }),
  row({ id: 'claude', runtime: 'claude', model: 'sonnet' }),
  row({ id: 'remsoftdev-claude', runtime: 'remote', remoteVendor: 'claude', model: 'haiku', baseUrl: 'https://coai.example.com' }),
];

function state(over: Partial<PanelState> = {}): PanelState {
  return {
    settings: DEFAULTS,
    vendors: VENDORS,
    codexModels: [],
    agyModels: [],
    localEngines: {},
    server: { kind: 'known', version: '0.40.2', remembered: false, updateOffered: false },
    hostKind: 'windows',
    side: '',
    perSide: false,
    sessions: [],
    openSections: [],
    usage: [],
    usageWindow: 'day',
    latestServerVersion: '0.40.2',
    cliStatus: {},
    cardPrices: {},
    snippetStatus: { kind: 'current', current: 14 },
    teamServers: [],
    ...over,
  };
}

/** Changes only a live region, the page itself, or the caret can make — none of them may reload the page. */
const NOT_A_REPAINT: ReadonlyArray<readonly [string, Partial<PanelState>]> = [
  // F10: the page opened it itself, so a key that moved with it reloaded the webview to show what was
  // already on screen, a few seconds later, dropping the scroll position and any open dropdown.
  ['the person opens a section', { openSections: ['bugz'] }],
  ['the page reports where the caret is', { focus: { id: 'model|codex||', start: 2, end: 2 } }],
];

for (const [what, over] of NOT_A_REPAINT) {
  test(`the paint key stays put when ${what}`, () => {
    assert.equal(paintKeys(state(over)), paintKeys(state()), `${what}: that would reload the whole webview on the next tick`);
  });
}
