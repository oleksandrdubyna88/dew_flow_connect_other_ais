import '../../scripts/inRunFolder.cjs';
import { SNIPPET_VERSION } from '../claudeSnippet';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { escapeHtml, limitsSection, PanelState } from '../panelView';
import { everyPageHtml } from './panelPages';
import { DEFAULTS } from '../settingsShape';
import { DEFAULT_VENDORS } from '../vendors';

const state = (over: Partial<PanelState> = {}): PanelState => ({
  settings: DEFAULTS,
  vendors: DEFAULT_VENDORS,
  agyModels: [],
  codexModels: [
    { id: 'gpt-5.6-sol', label: 'GPT-5.6-Sol' },
    { id: 'gpt-5.4-mini', label: 'GPT-5.4-Mini' },
  ],
  localEngines: {},
  server: { kind: 'absent', version: '', remembered: false, updateOffered: false },
  hostKind: 'windows',
  side: '',
  perSide: false,
  sessions: [],
  openSections: ['reviewers', 'language', 'prompts', 'gate', 'limits', 'keys', 'server', 'usage', 'rounds'],
  usage: [],
  usageWindow: 'week',
  cliStatus: {},
  cardPrices: {},
  snippetStatus: { kind: 'current', current: SNIPPET_VERSION },
  latestServerVersion: '',
  ...over,
});

test('the script runs only under the given nonce', () => {
  const html = everyPageHtml(state(), 'abc123');
  assert.ok(html.includes("script-src 'nonce-abc123'"));
  assert.ok(html.includes('<script nonce="abc123">'));
  assert.ok(!html.includes('<script>'), 'a bare script tag would be blocked, and hides the mistake');
});

test('escapeHtml handles the four characters that matter', () => {
  assert.equal(escapeHtml('<a href="x">&</a>'), '&lt;a href=&quot;x&quot;&gt;&amp;&lt;/a&gt;');
});

test('the round limit shown counts the longest limit of a card, as the server does (issue #1281)', () => {
  const vendors = DEFAULT_VENDORS.map((v, i) => ({ ...v, enabled: i === 0, code: i === 0, timeoutMinutes: 45 }));
  const shown = limitsSection(state({ vendors }));
  const waves = Number(/at most (\d+) wave/.exec(shown)?.[1]);

  assert.match(shown, new RegExp(`× 45 min = ${waves * 45} min`));
});

// ---------- where this window keeps its data (issue #115) ----------
