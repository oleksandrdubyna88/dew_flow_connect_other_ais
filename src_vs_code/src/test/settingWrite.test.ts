import '../../scripts/inRunFolder.cjs';
import { SNIPPET_VERSION } from '../claudeSnippet';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import {
  DEFAULTS,
  OVERLAID_SETTINGS,
  settingsFrom,
} from '../settingsShape';
import { DEFAULT_VENDORS } from '../vendors';
import { everyPageHtml } from './panelPages';

test('no control that writes a role-keyed setting is labelled as a vendor', () => {
  // The regression, stated as the panel's own markup. `rounds` and `thresholds` are records keyed
  // by ROLE; every id in the panel that writes one must arrive as a role, because a role id in the
  // vendor slot silently addresses a vendor that cannot exist.
  const html = everyPageHtml({
    settings: DEFAULTS,
    vendors: DEFAULT_VENDORS,
    codexModels: [], agyModels: [],
    localEngines: {},
    server: { kind: 'absent', version: '', remembered: false, updateOffered: false },
    hostKind: 'windows',
    side: '',
    perSide: false,
    latestServerVersion: '',
    sessions: [],
    openSections: [],
    usage: [],
    usageWindow: 'week',
    cliStatus: {},
    cardPrices: {},
    snippetStatus: { kind: 'current', current: SNIPPET_VERSION },
  }, 'nonce');

  const roleKeyed = [...html.matchAll(/data-setting="(rounds|thresholds)"[^>]*/g)].map((m) => m[0]);

  assert.ok(roleKeyed.length >= 8, `expected a rounds and a threshold input per role, found ${roleKeyed.length}`);
  for (const tag of roleKeyed) {
    const vendor = /data-vendor="([^"]*)"/.exec(tag)?.[1];
    assert.equal(
      vendor,
      undefined,
      `a role-keyed setting arrived as data-vendor="${vendor}" — the provider will look for a vendor by that name and write nothing`,
    );
    assert.ok(/data-role="[A-Za-z]+"/.test(tag), `no data-role on: ${tag}`);
  }
});

test('every setting the shape reads is one a side can hold', () => {
  // The seed copies a NAMED set, so a setting this list forgets stays silently shared - and the
  // person who set a different proxy on one side finds out when a review runs against the wrong
  // company's server. This test is the reminder.
  const asked: string[] = [];
  settingsFrom((section) => { asked.push(section); return undefined; });

  const missing = asked.filter((section) => !OVERLAID_SETTINGS.includes(section));
  assert.deepEqual(missing, [], 'these settings are read but cannot be held per side');
});
