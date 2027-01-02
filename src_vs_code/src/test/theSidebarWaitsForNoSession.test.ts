import assert from 'node:assert/strict';
import { afterEach, test } from 'node:test';
import { askedSoFar, NEVER, panel, type Rig, until, words } from './panelRig';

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

  list(GATE);
  await until('the gate', () => [...page.documents, ...page.posted.map((one) => JSON.stringify(one))].some((one) => one.includes('Where the plants stand')));
  assert.deepEqual(askedSoFar().filter((what) => /sessions|usage/.test(what)), [], 'a paint reads no session file and no ledger');
});
