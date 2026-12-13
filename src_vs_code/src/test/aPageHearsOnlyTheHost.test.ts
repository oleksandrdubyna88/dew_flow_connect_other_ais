import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';

import { world } from './embeddedWorld';
import { compileScript } from './mappedScript';
import { pageBundleMapped } from './runPage';

/**
 * A page hears the extension host and nothing else (v2 epoch 4 E4, SonarCloud typescript:S2819 "verify the origin of the received message"). Since the pages are tabs of the Settings page
 * (research/PLAN_settings_tabs.md) the check is the Settings script's: `embeddedPageScript.test.ts` runs it on a fake page. Here it runs over a WHOLE page — the shipped Prompts bundle, mounted by that
 * script — which must stay as it was when a message that is not the host's reaches it, and must show its rows when the host sends the same message.
 */

const FIXTURES = join(process.cwd(), 'src', 'test', 'fixtures');
const DATA = { type: 'data', prompts: JSON.parse(readFileSync(join(FIXTURES, 'prompts-json.json'), 'utf8')), commands: JSON.parse(readFileSync(join(FIXTURES, 'commands-json.json'), 'utf8')), chat: [], problems: { prompts: '', commands: '' } };

const NOT_THE_HOST: readonly [string, { origin?: string; source?: unknown }][] = [
  ['another origin', { origin: 'https://evil.example' }],
  ['the opaque origin null', { origin: 'null' }],
  ['no source', { source: null }],
];

for (const [what, from] of NOT_THE_HOST) {
  test(`the Prompts tab does not change when a message arrives from ${what}, and shows the rows when the host sends the same message`, () => {
    const w = world();
    const bundle = pageBundleMapped('prompts');
    compileScript(bundle.text, ['document', 'window', 'acquireVsCodeApi'], bundle.url)(w.document, w.win, () => { throw new Error('a page must never call acquireVsCodeApi'); });
    w.host.show('prompts');
    w.loadAll('prompts');
    const before = w.paneRoot('prompts').textContent;
    const rows = (): number => w.paneRoot('prompts').querySelectorAll('tr[data-kit-row]').length;
    const envelope = { type: 'embedded', page: 'prompts', message: DATA };

    w.hear(envelope, from);
    assert.equal(w.paneRoot('prompts').textContent, before, `the page took a message from ${what}`);
    assert.equal(rows(), 0, `the page showed rows from a message from ${what}`);

    w.hear(envelope);
    assert.notEqual(rows(), 0, 'the same message from the host showed no rows: this test would pass on a page that hears nothing');
  });
}
