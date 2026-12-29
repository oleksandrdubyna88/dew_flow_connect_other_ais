import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { catalogBody } from '../catalogPage';
import { type PanelState } from '../panelView';
import { readRoleModels } from '../roleModels';
import { DEFAULTS } from '../settingsShape';

/**
 * Settings › Setup › Role models (issue #1163): the person reads here which models coai's own jobs try, in which order, and what each AI app has built in.
 * A table drawn out of order would tell them a fail-over order coai does not use; a place the page does not draw would hide the vendor notes. So the page body —
 * the markup the webview paints — is built from a roles answer in the server's shape (`coai-mcp --roles --format json`) and the place is read out of it.
 */

function state(over: Partial<PanelState>): PanelState {
  return {
    settings: DEFAULTS,
    vendors: [],
    codexModels: [],
    agyModels: [],
    localEngines: {},
    server: { kind: 'known', version: '2.7.0', remembered: false, updateOffered: false },
    hostKind: 'linux',
    side: '',
    perSide: false,
    sessions: [],
    openSections: [],
    usage: [],
    usageWindow: 'day',
    latestServerVersion: '2.7.0',
    cliStatus: {},
    cardPrices: {},
    snippetStatus: { kind: 'current', current: 14 },
    teamServers: [],
    ...over,
  };
}

/** The markup of the place, cut out of the whole page body. */
function place(body: string): string {
  const start = body.indexOf('id="cpane-setup-roles"');
  assert.ok(start >= 0, 'the Setup tab has a Role models pane');

  return body.slice(start, body.indexOf('\n</div></div>', start));
}

const ANSWER = JSON.stringify({
  mainAi: { vendor: 'claude', cli: 'claude', version: '' },
  roles: {
    coder: { models: [{ model: 'sonnet', vendor: 'claude' }, { model: 'opus', vendor: 'claude' }, { model: 'sol', vendor: 'codex' }] },
    ba: { models: [] },
  },
  complexityBands: [{ min: 0, max: 2, model: 'haiku', vendor: 'claude' }],
  unrecognised: [{ key: 'COAI_ROLES_MODELS', sentence: 'COAI_ROLES_MODELS is not a JSON object.' }],
});

test('the role table keeps the order coai tries the models in, and the three vendors are closed sections', () => {
  const html = place(catalogBody(state({ roleModels: readRoleModels(0, ANSWER) })));

  assert.match(html, /<th scope="row">coder<\/th><td><code>claude\/sonnet<\/code> → <code>claude\/opus<\/code> → <code>codex\/sol<\/code><\/td>/);
  assert.match(html, /<th scope="row">ba<\/th><td><span class="hint">no model set<\/span><\/td>/);
  assert.match(html, /0–2: claude\/haiku/);
  assert.match(html, /Not used \(the default stands\): COAI_ROLES_MODELS is not a JSON object\./, 'a setting the server could not read is named, not hidden');
  const vendors = [...html.matchAll(/<details class="more" data-vendor-roles="(\w+)"( open)?>/g)];
  assert.deepEqual(vendors.map((one) => one[1]), ['claude', 'codex', 'agy']);
  assert.ok(vendors.every((one) => one[2] === undefined), 'each vendor section starts closed');
  assert.match(html, /Checked 2026-12-29/);
});

test('a server too old for the mode says so instead of an empty table', () => {
  const html = place(catalogBody(state({ roleModels: readRoleModels(64, '') })));

  assert.match(html, /too old to show this table: update the server/);
  assert.doesNotMatch(html, /data-role-models/);
});
