import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import {
  API_RUNTIME_SINCE,
} from '../apiRuntime';
import { serverSettingsJson } from '../serverSettingsFile';
import { DEFAULTS, envBlock } from '../settingsShape';
import { DEFAULT_VENDORS, Vendor } from '../vendors';

/**
 * The `api` runtime's version gate and its dialect (PLAN_feature_review.md §4.13, S1.2 part iv).
 *
 * <p><b>The seam is the settings FILE, not the panel.</b> An older `coai-mcp` reads the file and turns a
 * runtime it does not know into codex WITH the base URL — a Grok review through the Codex CLI against
 * xAI's endpoint, under the row's own name. So a row against an older installed server is not only
 * disabled in the card: it is kept out of what the writer emits, while every other row still crosses.
 * The installed version therefore has to reach the writer, which it never did before this story.</p>
 */

const GROK: Vendor = {
  id: 'grok', runtime: 'api', model: 'grok-4', enabled: true, plan: true, code: true,
  baseUrl: 'https://api.x.ai/v1', executablePath: '', pricePerMillionIn: 0, pricePerMillionOut: 0, dialect: 'openai',
};
const OLDER = '0.35.0';

test('envBlock and the settings file thread the installed version down to the vendor rows', () => {
  const env = envBlock(DEFAULTS, [...DEFAULT_VENDORS, GROK], OLDER);
  assert.ok(env['COAI_VENDORS'] !== undefined, 'a list that differs from the defaults is still emitted');
  assert.ok(!env['COAI_VENDORS'].includes('grok'));
  assert.ok(env['COAI_VENDORS'].includes('codex'));

  const written = JSON.parse(serverSettingsJson(DEFAULTS, [...DEFAULT_VENDORS, GROK], '0.53.1', OLDER)) as Record<string, string>;
  assert.ok(!written['COAI_VENDORS']!.includes('grok'));
  const current = JSON.parse(serverSettingsJson(DEFAULTS, [...DEFAULT_VENDORS, GROK], '0.53.1', API_RUNTIME_SINCE)) as Record<string, string>;
  assert.ok(current['COAI_VENDORS']!.includes('grok'));
});
