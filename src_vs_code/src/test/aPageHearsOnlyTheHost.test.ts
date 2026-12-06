import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';

import { compileScript, mappedBundle } from './mappedScript';
import { PAGE_ORIGIN, runPage, type MessageFrom } from './runPage';

/**
 * A page hears the extension host and nothing else (v2 epoch 4 E4, SonarCloud typescript:S2819 "verify the origin of the received message"). What a genuine host message looks like inside a
 * webview is written down at `connect` in `pages/connect.ts`, with where it was read: its `origin` is the page's own origin and its `source` is the outer frame, which is neither `null`
 * nor the page's own window. Both halves run: `connect` itself on a fake window, and a whole page, which must stay as it was when a message that is not the host's reaches it.
 */

type Listener = (event: unknown) => void;

interface Connected {
  readonly heard: unknown[];
  readonly win: { origin: string; addEventListener: (type: string, listener: Listener) => void };
  /** A `message` event heard by the window, with the fields a browser gives it. */
  hear: (event: { readonly data: unknown; readonly origin: string; readonly source: unknown }) => void;
}

/** `connect` as the shipped page bundle holds it (mapped, so the coverage of `pages/connect.ts` is seen), on a fake window whose own origin is `origin`. */
async function connected(origin = PAGE_ORIGIN): Promise<Connected> {
  const bundle = mappedBundle(process.cwd(), 'connect', 'pages/connect.ts', { platform: 'browser', format: 'cjs', minify: true });
  const holder = { exports: {} as { connect?: (win: unknown, doc: unknown) => { onMessage: (listener: (message: unknown) => void) => void } } };
  const listeners: Listener[] = [];
  const win = { origin, addEventListener: (type: string, listener: Listener): void => { if (type === 'message') { listeners.push(listener); } } };
  const api = { postMessage: (): void => undefined, setState: (): void => undefined, getState: (): undefined => undefined };
  const doc = { querySelector: (): { getAttribute: () => string } => ({ getAttribute: () => 'demo' }) };
  compileScript(bundle.text, ['module', 'exports', 'acquireVsCodeApi'], bundle.url)(holder, holder.exports, () => api);
  const heard: unknown[] = [];
  holder.exports.connect?.(win, doc).onMessage((message) => { heard.push(message); });

  return { heard, win, hear: (event) => { for (const listener of listeners) { listener(event); } } };
}

const OUTER_FRAME = { name: 'the outer frame of the webview' };

test('a message the editor forwarded (the page\'s own origin, from the outer frame) is heard with its data', async () => {
  const page = await connected();

  page.hear({ data: { type: 'data', n: 1 }, origin: PAGE_ORIGIN, source: OUTER_FRAME });
  page.hear({ data: 'plain text', origin: PAGE_ORIGIN, source: OUTER_FRAME });

  assert.deepEqual(page.heard, [{ type: 'data', n: 1 }, 'plain text']);
});

test('a message from another origin is not heard, whatever it says and wherever it claims to come from', async () => {
  const page = await connected();
  const foreign = ['https://evil.example', 'null', '', 'https://other.vscode-cdn.net', `${PAGE_ORIGIN}.evil.example`, PAGE_ORIGIN.replace('https', 'http'), `${PAGE_ORIGIN}/`];

  for (const origin of foreign) {
    page.hear({ data: { type: 'data' }, origin, source: OUTER_FRAME });
  }

  assert.deepEqual(page.heard, [], 'a message from an origin that is not the page\'s own reached the listener');
});

test('a message with no source, and one the page sent to itself, is not heard even from the page\'s own origin', async () => {
  const page = await connected();

  page.hear({ data: 'no source', origin: PAGE_ORIGIN, source: null });
  page.hear({ data: 'from myself', origin: PAGE_ORIGIN, source: page.win });

  assert.deepEqual(page.heard, []);
});

test('in a frame whose own origin is the opaque \'null\' nothing is the host\'s, because every opaque frame has that origin', async () => {
  const page = await connected('null');

  page.hear({ data: 'from another opaque frame', origin: 'null', source: OUTER_FRAME });

  assert.deepEqual(page.heard, []);
});

// ---------------------------------------------------------------------------------------------------------------------------------------------- a whole page

const FIXTURES = join(process.cwd(), 'src', 'test', 'fixtures');
const DATA = { type: 'data', prompts: JSON.parse(readFileSync(join(FIXTURES, 'prompts-json.json'), 'utf8')), commands: JSON.parse(readFileSync(join(FIXTURES, 'commands-json.json'), 'utf8')), chat: [], problems: { prompts: '', commands: '' } };

const NOT_THE_HOST: readonly [string, MessageFrom][] = [
  ['another origin', { origin: 'https://evil.example' }],
  ['no source', { source: null }],
];

for (const [what, from] of NOT_THE_HOST) {
  test(`the Prompts page does not change when a message arrives from ${what}, and shows the rows when the host sends the same message`, async () => {
    const page = await runPage('prompts');
    const before = page.text();

    page.deliver(DATA, from);
    assert.equal(page.text(), before, `the page took a message from ${what}`);
    assert.equal(page.all('tr[data-kit-row]').length, 0, `the page showed rows from a message from ${what}`);

    page.deliver(DATA);
    assert.notEqual(page.all('tr[data-kit-row]').length, 0, 'the same message from the host showed no rows: this test would pass on a page that hears nothing');
  });
}
