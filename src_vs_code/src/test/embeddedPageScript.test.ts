import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { LOAD_MS } from '../embeddedPageScript';
import { BASE, ORIGIN, world } from './embeddedWorld';

/**
 * The part of the Settings page's script that shows a page in a tab (research/PLAN_settings_tabs.md, D2 and D5), RUN: the factory `createEmbeddedHost(env)` against the DOM of `pageDom.ts`, a
 * clock a test advances and a window that records its listeners. A script or a stylesheet is an element appended to the head; the test is the network, and answers by calling its `onload` or
 * `onerror` — or by never answering.
 */

test('a place that holds no page loads nothing; the tab of a page loads its script and the two stylesheets, once, from the one folder, and mounts it only when all three have loaded', () => {
  const w = world();
  w.register('plans');

  w.host.show('models');
  assert.deepEqual(w.assets(), [], 'a place that holds no page loaded something');
  w.host.show('plans');
  assert.deepEqual(w.assets().map(w.addressOf).sort(), [`${BASE}/kit.css`, `${BASE}/pages.css`, `${BASE}/plans.js`]);
  assert.equal(w.asset('plans.js').tag, 'script');
  assert.equal(w.asset('kit.css').getAttribute('rel'), 'stylesheet');

  w.answer(w.asset('plans.js'), 'onload');
  w.answer(w.asset('kit.css'), 'onload');
  assert.equal(w.mounts.length, 0, 'the page was mounted before every file had loaded');
  w.answer(w.asset('pages.css'), 'onload');
  assert.equal(w.mounts.length, 1);
  assert.equal(w.mounts[0]?.saved, undefined, 'a first mount was handed something saved');
  assert.equal(w.mounts[0]?.root.parent, w.paneRoot('plans'), 'the page was mounted somewhere other than its own pane');
});

test('a second press, while loading and once mounted, loads nothing more and mounts nothing twice', () => {
  const w = world();
  w.register('plans');

  w.host.show('plans');
  w.host.show('plans');
  w.host.show('plans');
  assert.equal(w.assets().length, 3, 'a press while loading added elements');
  w.loadAll('plans');
  w.host.show('plans');
  w.host.show('models');
  w.host.show('plans');
  assert.equal(w.assets().length, 3, 'a press after the mount added elements');
  assert.equal(w.mounts.length, 1, 'the page was mounted more than once');
});

test('two tabs share the stylesheets: each is loaded once, and a tab mounts when its own script and the shared files have loaded', () => {
  const w = world();
  w.register('plans');
  w.register('prompts');

  w.host.show('prompts');
  w.host.show('plans');
  assert.deepEqual(w.assets().map(w.addressOf).sort(), [`${BASE}/kit.css`, `${BASE}/pages.css`, `${BASE}/plans.js`, `${BASE}/prompts.js`], 'a shared stylesheet was loaded twice');
  w.answer(w.asset('kit.css'), 'onload');
  w.answer(w.asset('pages.css'), 'onload');
  w.answer(w.asset('plans.js'), 'onload');
  assert.equal(w.mounts.length, 1, 'the tab whose script had loaded did not mount');
  w.answer(w.asset('prompts.js'), 'onload');
  assert.equal(w.mounts.length, 2);
});

test('a script that fails to load shows a visible error with a Retry button, never mounts; Retry loads a fresh script and ends mounted', () => {
  const w = world();
  w.register('plans');

  w.host.show('plans');
  w.answer(w.asset('kit.css'), 'onload');
  w.answer(w.asset('pages.css'), 'onload');
  w.answer(w.asset('plans.js'), 'onerror');
  assert.equal(w.mounts.length, 0);
  assert.match(w.paneRoot('plans').textContent, /plans tab could not be shown: plans\.js could not be loaded/);
  assert.equal(w.retry('plans').textContent, 'Retry');
  assert.equal(w.assets().some((one) => w.addressOf(one) === `${BASE}/plans.js`), false, 'the failed script stayed in the head');

  w.retry('plans').click();
  assert.deepEqual(w.assets().map(w.addressOf).sort(), [`${BASE}/kit.css`, `${BASE}/pages.css`, `${BASE}/plans.js`], 'Retry loaded something other than the failed script');
  w.answer(w.asset('plans.js'), 'onload');
  assert.equal(w.mounts.length, 1);
  assert.equal(w.paneRoot('plans').textContent.includes('could not be shown'), false, 'the error stayed after the retry');

  w.host.show('plans');
  assert.equal(w.mounts.length, 1, 'a mounted page was mounted again');
});

test('the next press of the tab retries a failed module, as the Retry button does', () => {
  const w = world();
  w.register('plans');

  w.host.show('plans');
  w.answer(w.asset('plans.js'), 'onerror');
  w.host.show('plans');
  w.loadAll('plans');

  assert.equal(w.mounts.length, 1);
});

test('a script that loads but registers no page fails the attempt, and the Retry can succeed once it registers', () => {
  const w = world();

  w.host.show('plans');
  w.loadAll('plans');
  assert.equal(w.mounts.length, 0);
  assert.match(w.paneRoot('plans').textContent, /did not register the page/);

  w.register('plans');
  w.retry('plans').click();
  assert.equal(w.mounts.length, 1, 'a retry with a registered page did not mount it');
});

test('a mount that subscribes and then throws fails the attempt and disposes its connection; the retry that succeeds leaves ONE listener, and a host message is heard once', () => {
  const w = world();
  const heard: string[] = [];
  let attempt = 0;
  w.register('plans', {
    mount: (_root, connection) => {
      attempt += 1;
      const name = `attempt ${attempt}`;
      connection.onMessage((message) => { heard.push(`${name}: ${JSON.stringify(message)}`); });
      if (attempt === 1) {
        throw new Error('the page could not start');
      }
    },
  });
  const baseline = (w.listeners.get('message') ?? []).length;

  w.host.show('plans');
  w.loadAll('plans');
  assert.match(w.paneRoot('plans').textContent, /stopped while starting \(the page could not start\)/);
  assert.equal((w.listeners.get('message') ?? []).length, baseline, 'the failed attempt left its window listener');
  w.hear({ type: 'embedded', page: 'plans', message: { n: 0 } });
  assert.deepEqual(heard, [], 'the failed attempt still heard the host');

  w.retry('plans').click();
  assert.equal(w.mounts.length, 2);
  assert.equal((w.listeners.get('message') ?? []).length, baseline + 1, 'the retry did not leave exactly one listener of its own');
  w.hear({ type: 'embedded', page: 'plans', message: { n: 1 } });
  assert.deepEqual(heard, ['attempt 2: {"n":1}'], 'a host message was not heard exactly once, by the retry');
});

test('a request that never completes ends in failed at the timeout, the pending elements are removed, a late callback of the old attempt changes nothing, and the retry succeeds', () => {
  const w = world();
  w.register('plans');

  w.host.show('plans');
  const [oldScript, oldKit] = [w.asset('plans.js'), w.asset('kit.css')];
  w.answer(w.asset('pages.css'), 'onload');
  w.clock.advance(LOAD_MS - 1);
  assert.equal(w.mounts.length, 0);
  assert.equal(w.paneRoot('plans').textContent.includes('could not be shown'), false, 'the attempt failed before its time');
  w.clock.advance(1);
  assert.match(w.paneRoot('plans').textContent, /did not finish loading in 15 seconds/);
  assert.deepEqual(w.assets().map(w.addressOf), [`${BASE}/pages.css`], 'the pending elements stayed in the head; only the loaded stylesheet may');

  w.answer(oldScript, 'onload');
  w.answer(oldKit, 'onload');
  assert.equal(w.mounts.length, 0, 'a late callback of the old attempt mounted the page');
  assert.match(w.paneRoot('plans').textContent, /could not be shown/);

  w.retry('plans').click();
  assert.deepEqual(w.assets().map(w.addressOf).sort(), [`${BASE}/kit.css`, `${BASE}/pages.css`, `${BASE}/plans.js`], 'the retry did not load the two files that never came, and only them');
  w.answer(w.asset('kit.css'), 'onload');
  w.answer(w.asset('plans.js'), 'onload');
  assert.equal(w.mounts.length, 1);
  w.clock.advance(LOAD_MS * 3);
  assert.equal(w.paneRoot('plans').textContent.includes('could not be shown'), false, 'the timer of a finished attempt failed the page');
});

test('a stylesheet whose error comes late, after the script loaded, fails the attempt before mount; the retry loads that stylesheet again and nothing else', () => {
  const w = world();
  w.register('plans');

  w.host.show('plans');
  w.answer(w.asset('kit.css'), 'onload');
  w.answer(w.asset('plans.js'), 'onload');
  assert.equal(w.mounts.length, 0, 'the page was mounted while a stylesheet was still pending');
  w.answer(w.asset('pages.css'), 'onerror');
  assert.equal(w.mounts.length, 0);
  assert.match(w.paneRoot('plans').textContent, /pages\.css could not be loaded/);

  w.retry('plans').click();
  assert.equal(w.assets().filter((one) => w.addressOf(one) === `${BASE}/pages.css`).length, 1, 'the failed stylesheet was not made again');
  assert.equal(w.assets().filter((one) => w.addressOf(one) === `${BASE}/plans.js`).length, 1, 'a script that had loaded was loaded again');
  w.answer(w.asset('pages.css'), 'onload');
  assert.equal(w.mounts.length, 1);
});

test('an asset that failed abandons the ones its attempt still waits for, so the Retry asks for them again instead of waiting on a request nobody watches', () => {
  const w = world();
  w.register('plans');

  w.host.show('plans');
  w.answer(w.asset('kit.css'), 'onerror');
  assert.match(w.paneRoot('plans').textContent, /kit\.css could not be loaded/);
  assert.deepEqual(w.assets().map(w.addressOf), [], 'the stylesheet and the script that were still pending stayed in the head');

  w.retry('plans').click();
  assert.deepEqual(w.assets().map(w.addressOf).sort(), [`${BASE}/kit.css`, `${BASE}/pages.css`, `${BASE}/plans.js`], 'the retry did not ask again for what it had not got');
  w.loadAll('plans');
  assert.equal(w.mounts.length, 1, 'the retry did not end mounted');
});

test('an asset that failed takes away only what no other tab waits for: the files the other tab still needs stay loading, and the one that failed alone is made again by a Retry', () => {
  const w = world();
  w.register('plans');
  w.register('prompts');

  w.host.show('plans');
  w.host.show('prompts');
  w.answer(w.asset('plans.js'), 'onerror');
  assert.match(w.paneRoot('plans').textContent, /plans\.js could not be loaded/);
  assert.deepEqual(w.assets().map(w.addressOf).sort(), [`${BASE}/kit.css`, `${BASE}/pages.css`, `${BASE}/prompts.js`], 'the failure took away what the other tab still waits for, or left the dead script');

  w.loadAll('prompts');
  assert.equal(w.mounts.length, 1, 'the other tab did not mount');
  w.retry('plans').click();
  w.loadAll('plans');
  assert.equal(w.mounts.length, 2, 'the retry did not end mounted');
});

test('a module with no address for its files fails with a sentence instead of loading nothing in silence', () => {
  const w = world({ base: '' });
  w.register('plans');

  w.host.show('plans');

  assert.deepEqual(w.assets(), []);
  assert.match(w.paneRoot('plans').textContent, /gave this page no address/);
});

test('the connection: post wraps the page\'s message in the envelope, and only a message of the host for THIS page reaches its listeners', () => {
  const w = world();
  const heard: unknown[] = [];
  w.register('plans', { mount: (_root, connection) => { connection.onMessage((message) => { heard.push(message); }); connection.post({ type: 'ready' }); } });

  w.host.show('plans');
  w.loadAll('plans');
  assert.deepEqual(w.posted, [{ type: 'embedded', page: 'plans', message: { type: 'ready' } }]);

  const envelope = (page: string, message: unknown): unknown => ({ type: 'embedded', page, message });
  w.hear(envelope('plans', { type: 'tree' }));
  w.hear(envelope('prompts', { type: 'data' }));
  w.hear({ type: 'showTab', id: 'plans' });
  w.hear({ type: 'embedded', page: 'plans', failed: true, text: 'x' }, { origin: 'https://evil.example' });
  w.hear('plain text');
  w.hear(null);
  assert.deepEqual(heard, [{ type: 'tree' }]);
});

test('a message the host did not send is not heard: another origin, no source, the page\'s own window, and every message in a frame whose origin is the opaque null', () => {
  const w = world();
  const heard: unknown[] = [];
  w.register('plans', { mount: (_root, connection) => { connection.onMessage((message) => { heard.push(message); }); } });
  w.host.show('plans');
  w.loadAll('plans');
  const data = { type: 'embedded', page: 'plans', message: 'm' };

  for (const origin of ['https://evil.example', 'null', '', 'https://other.vscode-cdn.net', `${ORIGIN}.evil.example`, ORIGIN.replace('https', 'http'), `${ORIGIN}/`]) {
    w.hear(data, { origin });
  }
  w.hear(data, { source: null });
  w.hear(data, { source: undefined });
  w.hear(data, { source: w.win });
  assert.deepEqual(heard, [], 'a message that is not the host\'s reached the page');

  w.hear(data);
  assert.deepEqual(heard, ['m'], 'the same message from the host was not heard: this test would pass on a page that hears nothing');

  const opaque = world();
  const opaqueHeard: unknown[] = [];
  (opaque.win as { origin: string }).origin = 'null';
  opaque.register('plans', { mount: (_root, connection) => { connection.onMessage((message) => { opaqueHeard.push(message); }); } });
  opaque.host.show('plans');
  opaque.loadAll('plans');
  opaque.hear(data, { origin: 'null' });
  assert.deepEqual(opaqueHeard, [], 'in a frame of the opaque origin a message was taken for the host\'s');
});

test('save merges only into embedded[id] of the saved state: subs, the other tab\'s record and every other key are untouched, null clears a key, and a mount is handed what was kept', () => {
  const w = world({ state: { subs: { reviews: 'reviews/gate' }, focusAfter: 'x', embedded: { prompts: { open: 'prompt:a', draft: 'text' } } } });
  w.register('plans');
  w.register('prompts');

  w.host.show('plans');
  w.loadAll('plans');
  const plans = w.mounts[0]?.connection;
  assert.ok(plans !== undefined);
  assert.equal(w.mounts[0]?.saved, undefined, 'the plans tab was handed the prompts tab\'s record');
  plans.save({ selected: '/work/v2', folded: ['a'] });
  assert.deepEqual(w.state(), { subs: { reviews: 'reviews/gate' }, focusAfter: 'x', embedded: { prompts: { open: 'prompt:a', draft: 'text' }, plans: { selected: '/work/v2', folded: ['a'] } } });
  plans.save({ folded: null, reported: 'p' });
  assert.deepEqual((w.state() as { embedded: Record<string, unknown> }).embedded['plans'], { selected: '/work/v2', reported: 'p' });
  assert.equal(w.setStates.length, 2, 'a save called setState more than once');

  w.host.show('prompts');
  w.loadAll('prompts');
  assert.deepEqual(w.mounts[1]?.saved, { open: 'prompt:a', draft: 'text' }, 'the prompts tab was not handed what it kept');
});

test('a disposed connection is silent: post, save and a host message do nothing', () => {
  const w = world();
  const heard: unknown[] = [];
  w.register('plans', { mount: (_root, connection) => { connection.onMessage((message) => { heard.push(message); }); } });
  w.host.show('plans');
  w.loadAll('plans');
  const connection = w.mounts[0]?.connection;
  assert.ok(connection !== undefined);

  connection.dispose();
  connection.post({ type: 'ready' });
  connection.save({ a: 1 });
  connection.onMessage((message) => { heard.push(message); });
  w.hear({ type: 'embedded', page: 'plans', message: 1 });

  assert.deepEqual(w.posted, []);
  assert.deepEqual(w.setStates, []);
  assert.deepEqual(heard, []);
});

test('the host says the page failed on its side: the mounted page is taken down with the host\'s sentence and a Retry, its connection is disposed, only the host can say it, and Retry mounts again', () => {
  const w = world();
  w.register('plans');
  w.host.show('plans');
  w.loadAll('plans');
  const first = w.mounts[0]?.connection;
  assert.ok(first !== undefined);

  w.hear({ type: 'embedded', page: 'plans', failed: true, text: 'the extension could not load the code that serves this tab' }, { origin: 'https://evil.example' });
  assert.equal(w.paneRoot('plans').textContent.includes('could not be shown'), false, 'a failure said by another origin took the page down');

  w.hear({ type: 'embedded', page: 'plans', failed: true, text: 'the extension could not load the code that serves this tab' });
  assert.match(w.paneRoot('plans').textContent, /plans tab could not be shown: the extension could not load the code that serves this tab\./);
  first.post({ type: 'ready' });
  assert.deepEqual(w.posted, [], 'the page that was taken down could still post');

  w.retry('plans').click();
  assert.equal(w.mounts.length, 2, 'Retry did not mount again');
  assert.equal(w.assets().length, 3, 'the retry loaded files that had loaded');
});

test('the document going away (pagehide) disposes every live connection', () => {
  const w = world();
  w.register('plans');
  w.host.show('plans');
  w.loadAll('plans');
  const connection = w.mounts[0]?.connection;
  assert.ok(connection !== undefined);

  for (const listener of w.listeners.get('pagehide') ?? []) { listener({}); }
  connection.post({ type: 'ready' });

  assert.deepEqual(w.posted, [], 'a connection of a document that went away could still post');
});

test('a tab whose time ran out takes away only what nobody else waits for: a shared stylesheet that is slow stays loading for the other tab, which mounts when it comes', () => {
  const w = world();
  w.register('prompts');
  w.register('plans');

  w.host.show('prompts');
  w.clock.advance(5_000);
  w.host.show('plans');
  w.answer(w.asset('pages.css'), 'onload');
  w.answer(w.asset('plans.js'), 'onload');
  const kit = w.asset('kit.css');

  w.clock.advance(LOAD_MS - 5_000);
  assert.match(w.paneRoot('prompts').textContent, /prompts tab could not be shown: it did not finish loading/, 'the first tab did not time out at its time');
  assert.equal(w.assets().includes(kit), true, 'the slow shared stylesheet was taken away although the Plans tab still waited for it');
  assert.equal(w.assets().some((one) => w.addressOf(one) === `${BASE}/prompts.js`), false, 'the script only the Prompts tab waited for stayed in the head');
  assert.equal(w.paneRoot('plans').textContent.includes('could not be shown'), false, 'the Plans tab failed with the Prompts tab');

  w.answer(kit, 'onload');
  assert.equal(w.mounts.length, 1, 'the Plans tab did not mount when the shared stylesheet came');
  assert.equal(w.mounts[0]?.root.parent, w.paneRoot('plans'));
  w.clock.advance(LOAD_MS * 3);
  assert.equal(w.paneRoot('plans').textContent.includes('could not be shown'), false, 'the timer of a mounted tab failed it');

  w.retry('prompts').click();
  assert.equal(w.assets().filter((one) => w.addressOf(one) === `${BASE}/prompts.js`).length, 1, 'Retry of the first tab did not load its script again');
  w.answer(w.asset('prompts.js'), 'onload');
  assert.equal(w.mounts.length, 2, 'the first tab did not mount after its Retry');
});
