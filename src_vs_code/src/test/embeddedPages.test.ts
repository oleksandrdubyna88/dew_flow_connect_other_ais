import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { EmbeddedPages, NOT_LOADED, type EmbeddedDoor, type EmbeddedPorts } from '../embeddedPages';

/**
 * The Settings host's side of the embedded pages (research/PLAN_settings_tabs.md, D3 and D4), RUN with a fake of each editor piece: when the pages module loads, what a tab's message and the module's answer look like, what
 * the Plans host is told and when, and what happens when the Settings panel closes while the module loads, or the module cannot be loaded at all.
 */

interface World {
  readonly pages: EmbeddedPages;
  readonly posted: Record<string, unknown>[];
  /** What the module was told is the shown page, in order. */
  readonly shown: (string | undefined)[];
  readonly heard: { page: unknown; raw: unknown }[];
  readonly logged: string[];
  readonly state: { visible: boolean; loads: number };
  /** Ends a load the test holds; with `fail` it rejects instead. */
  release: (fail?: boolean) => void;
}

function world(options: { hold?: boolean; failFirst?: boolean; visible?: boolean } = {}): World {
  const posted: Record<string, unknown>[] = [];
  const shown: (string | undefined)[] = [];
  const heard: { page: unknown; raw: unknown }[] = [];
  const logged: string[] = [];
  const state = { visible: options.visible ?? false, loads: 0 };
  let release: (fail?: boolean) => void = () => undefined;
  const door: EmbeddedDoor = {
    hear: async (page, raw, send) => { heard.push({ page, raw }); send({ type: 'answer', of: raw }); },
    shown: (active) => { shown.push(active); },
  };
  const ports: EmbeddedPorts = {
    load: () => {
      state.loads += 1;
      if (options.failFirst === true && state.loads === 1) {
        return Promise.reject(new Error('the module is not there'));
      }
      if (options.hold === true) {
        return new Promise<EmbeddedDoor>((resolve, reject) => { release = (fail) => { if (fail === true) { reject(new Error('the module is not there')); } else { resolve(door); } }; });
      }

      return Promise.resolve(door);
    },
    post: (message) => { posted.push({ ...message }); },
    active: () => (state.visible ? 'plans' : undefined),
    log: (message, error) => { logged.push(`${message}: ${(error as Error).message}`); },
  };

  return { pages: new EmbeddedPages(ports), posted, shown, heard, logged, state, release: (fail) => { release(fail); } };
}

test('the module loads on the first message of a tab, once, and the answer goes back in the envelope of that page', async () => {
  const w = world();

  assert.equal(w.state.loads, 0, 'the module was loaded before any tab spoke');
  await w.pages.hear('plans', { type: 'ready' });
  await w.pages.hear('prompts', { type: 'ready' });

  assert.equal(w.state.loads, 1, 'the module was loaded twice');
  assert.deepEqual(w.heard, [{ page: 'plans', raw: { type: 'ready' } }, { page: 'prompts', raw: { type: 'ready' } }]);
  assert.deepEqual(w.posted, [{ type: 'embedded', page: 'plans', message: { type: 'answer', of: { type: 'ready' } } }, { type: 'embedded', page: 'prompts', message: { type: 'answer', of: { type: 'ready' } } }]);
});

test('a page id that is not text is ignored without loading anything', async () => {
  const w = world();

  for (const page of [undefined, null, 7, {}, ['plans']]) {
    await w.pages.hear(page, { type: 'ready' });
  }

  assert.equal(w.state.loads, 0);
  assert.deepEqual(w.posted, []);
});

test('first-load sync: the Plans host is told the state of NOW at the moment of the load, for a tab shown straight away and for one that is not', async () => {
  const shownNow = world({ visible: true });
  await shownNow.pages.hear('plans', { type: 'ready' });
  assert.deepEqual(shownNow.shown, ['plans'], 'a Settings panel opened straight onto Plans left the Plans host thinking it was hidden');

  const hiddenNow = world({ visible: false });
  await hiddenNow.pages.hear('prompts', { type: 'ready' });
  assert.deepEqual(hiddenNow.shown, [undefined]);
});

test('changed() tells the Plans host only once the module is loaded; it never loads the module; dispose says the tab is not shown', async () => {
  const w = world({ visible: true });

  w.pages.changed();
  assert.equal(w.state.loads, 0, 'a visibility change loaded the module');
  assert.deepEqual(w.shown, []);

  await w.pages.hear('plans', { type: 'ready' });
  w.state.visible = false;
  w.pages.changed();
  w.state.visible = true;
  w.pages.changed();
  assert.deepEqual(w.shown, ['plans', undefined, 'plans']);

  w.pages.dispose();
  assert.equal(w.shown.at(-1), undefined, 'closing the panel did not say the Plans tab is hidden');
  const told = w.shown.length;
  w.pages.changed();
  assert.equal(w.shown.length, told, 'a disposed controller still told the Plans host something');
});

test('the Settings panel closes while the module loads: nothing is posted, the Plans host is not told "shown" and hears no message', async () => {
  const w = world({ hold: true, visible: true });

  const pending = w.pages.hear('plans', { type: 'ready' });
  w.pages.dispose();
  w.release();
  await pending;

  assert.deepEqual(w.posted, [], 'a closed panel was posted to');
  assert.deepEqual(w.heard, [], 'the module heard a message of a panel that was gone');
  assert.equal(w.shown.includes('plans'), false, 'the Plans host was told its tab was shown after the panel closed');
});

test('the Settings panel closes while an answer is on its way: the answer is dropped', async () => {
  const posted: unknown[] = [];
  let answer: (message: Record<string, unknown>) => void = () => undefined;
  const pages = new EmbeddedPages({
    load: () => Promise.resolve({ hear: (_page, _raw, send) => { answer = send; return Promise.resolve(); }, shown: () => undefined }),
    post: (message) => { posted.push(message); },
    active: () => undefined,
    log: () => undefined,
  });

  await pages.hear('plans', { type: 'ready' });
  pages.dispose();
  answer({ type: 'late' });

  assert.deepEqual(posted, []);
});

test('a module that cannot be loaded is logged, the tab gets the failure envelope with one fixed sentence and no detail, and the next message loads it again', async () => {
  const w = world({ failFirst: true });

  await w.pages.hear('plans', { type: 'ready' });
  assert.deepEqual(w.posted, [{ type: 'embedded', page: 'plans', failed: true, text: NOT_LOADED }]);
  assert.equal(JSON.stringify(w.posted).includes('not there'), false, 'the text of the error went to the page');
  assert.match(w.logged[0] ?? '', /could not be loaded for the plans tab: the module is not there/);

  await w.pages.hear('plans', { type: 'ready' });
  assert.equal(w.state.loads, 2, 'a Retry did not try the load again');
  assert.deepEqual(w.heard, [{ page: 'plans', raw: { type: 'ready' } }]);
});

test('a load that is rejected after the panel closed posts nothing', async () => {
  const w = world({ hold: true });

  const pending = w.pages.hear('plans', { type: 'ready' });
  w.pages.dispose();
  w.release(true);
  await pending;

  assert.deepEqual(w.posted, []);
});
