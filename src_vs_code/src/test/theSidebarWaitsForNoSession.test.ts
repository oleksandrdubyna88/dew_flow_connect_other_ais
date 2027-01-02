import assert from 'node:assert/strict';
import { afterEach, test } from 'node:test';
import { askedSoFar, NEVER, panel, type Rig, until, words } from './panelRig';
import { runPanel } from './panelPageHarness';
import type { PanelState } from '../panelView';

/**
 * The sidebar's sections stand on their own feet (issue #1291): every render used to read each session file, one after another, and nothing was drawn before the
 * last of 1500 had answered.
 */

let rig: Rig | undefined;
afterEach(() => { rig?.provider.dispose(); });

const GATE = JSON.stringify({
  dataDir: '/d',
  files: [{
    fileId: `${'a'.repeat(32)}.design-1`, gate: 'design', repo: '/work/garden', branch: 'b', title: 'Where the plants stand', created: '2026-12-30T10:00:00Z', state: 'waiting', path: '/d/gate.html',
    sha256: 'a'.repeat(64), pageScriptHash: `sha256-${'A'.repeat(43)}=`, frameScriptHash: `sha256-${'B'.repeat(43)}=`,
    cards: [{ id: 'v1', name: 'One', summary: 's', good: [], bad: [], effort: 'S', risk: 'Low' }], recommended: 'v1',
  }],
});

test('CRITICAL: phrases stand on the first page and gates come with their own list, while the sessions and everything else never answer', async () => {
  let list: (text: string) => void = () => undefined;
  const gates = new Promise<string>((resolve) => { list = resolve; });
  rig = panel((what) => (what.includes('--gates-json') ? gates : NEVER), { phrases: [{ id: 'p', name: 'Water the plants', text: 'Please water them.' }] });
  const page = rig.openSidebar();
  await until('the first page', () => page.documents.length > 0);
  assert.ok(words(page.documents[0]!).includes('Water the plants'), 'the phrases are settings: they wait for nothing');

  // Somebody is in a control of the sidebar: the document is not replaced under them, and the gate is patched into it all the same.
  const shown = runPanel({} as PanelState, { html: page.documents.at(-1)! });
  const documents = page.documents.length;
  page.say({ type: 'focus', editing: true, id: 'bugz-model', start: 0, end: 0 });
  const before = page.posted.length;
  list(GATE);
  await until('the gate', () => page.posted.slice(before).some((one) => one['type'] === 'live' && JSON.stringify(one).includes('Where the plants stand')));
  page.posted.slice(before).forEach((one) => { shown.deliver(one); });
  assert.ok(shown.region('live-designGates').includes('Where the plants stand'), 'the page did not draw the gate it was sent');
  assert.equal(page.documents.length, documents);
  assert.deepEqual(askedSoFar().filter((what) => /sessions|usage/.test(what)), [], 'a paint reads no session file and no ledger');
});
