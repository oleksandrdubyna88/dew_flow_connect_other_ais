import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { ChatPageState, NO_MARKS, chatPageHtml } from '../chatPage';
import { ChatModelChoice } from '../chatContracts';
import { chatCommandOf } from '../chatMessages';

/**
 * The page and the host, joined — issue #288.
 *
 * <p><b>Why this file exists.</b> A page test can be green while a host test is green and the thing
 * between them is wrong: the page can post a command by a name the parser does not know, or leave
 * out a field the host needs, and every assertion on either side passes. That is not hypothetical
 * here — `forgetAChatRow.test.ts` was written because the chat ✕ had perfect markup and the page
 * dropped half its message, and a reviewer asked for exactly this coverage before a line of the
 * queue was written.</p>
 *
 * <p>So this drives the whole crossing that CAN be driven without a `vscode` host: the page's own
 * script is run, its controls are pressed, what it posts goes through the real parser, and the
 * decoded commands are applied to the real queue. Only the extension-host wiring beyond that —
 * `chatCommand.ts`, which needs `vscode` — is out of reach, and it is the one piece the compiler
 * checks end to end.</p>
 */

const MODELS: readonly ChatModelChoice[] = [
  { id: 'antigravity', label: 'Gemini 3.8 Flash', caption: 'local · keeps the conversation' },
];

function state(over: Partial<ChatPageState> = {}): ChatPageState {
  return {
    id: 'conversation-1',
    title: 'привет',
    promptId: '',
    passage: 'The reviewers are read-only.',
    messages: [],
    models: MODELS,
    providers: [],
    reask: '',
    canRetry: false,
    attached: '',
    spend: '',
    promptPresets: [],
    modelPresets: [],
    providerId: 'antigravity',
    chosenModelId: 'antigravity',
    fromSession: true,
    asked: [],
    carryFrom: 0,
    modelId: 'antigravity',
    running: false,
    capped: false,
    turn: 0,
    waiting: [],
    failure: '',
    draft: '',
    marks: NO_MARKS,
    uiScale: 0,
    access: 'text',
    agentOffered: false,
    textTone: 0,
    ...over,
  };
}

interface Running {
  readonly posted: readonly Record<string, unknown>[];
  readonly click: (on: string, matching?: Record<string, Record<string, unknown>>) => void;
  readonly box: { value: string; disabled: boolean };
  /** A host state message, delivered the way the webview delivers one. */
  readonly push: (data: Record<string, unknown>) => void;
  /** An element as the page's script holds it, to set a control's state or read it back. */
  readonly element: (id: string) => Record<string, unknown>;
  /** A `change` event on a control, the way a checkbox delivers one. */
  readonly change: (on: string) => void;
}

/**
 * The page, RUN — its script executed the way the webview executes it.
 *
 * <p>Deliberately small: the only elements it needs are the ones the queue touches. A click is
 * delivered to the region's delegated listener with a target that answers `closest` the way a real
 * one would, which is how the waiting rows are reached — they are replaced wholesale on every push,
 * so nothing may be bound to an individual row.</p>
 */
function runPage(over: Partial<ChatPageState> = {}): Running {
  const html = chatPageHtml(state(over), 'n0nce');
  const body = html.split('<script nonce="n0nce">')[1]?.split('</script>')[0] ?? '';
  assert.ok(body.length > 0, 'the page has no script to run');

  const posted: Record<string, unknown>[] = [];
  let onMessage: ((event: { data: unknown }) => void) | undefined;
  const listeners = new Map<string, (event: { target: unknown }) => void>();
  const box = { value: '', disabled: false, style: {}, scrollHeight: 0, focus() {}, addEventListener() {} };
  const made = (id: string): Record<string, unknown> => ({
    id,
    innerHTML: '',
    textContent: '',
    hidden: false,
    value: '',
    disabled: false,
    className: '',
    style: {},
    dataset: {},
    scrollTop: 0,
    scrollHeight: 0,
    clientHeight: 0,
    getAttribute: () => null,
    setAttribute() {},
    querySelectorAll: () => [],
    addEventListener(kind: string, fn: (event: { target: unknown }) => void) {
      listeners.set(`${id}:${kind}`, fn);
    },
  });
  const elements = new Map<string, Record<string, unknown>>();
  const document_ = {
    getElementById(id: string) {
      if (id === 'say') { return box; }
      const held = elements.get(id) ?? made(id);
      elements.set(id, held);

      return held;
    },
    addEventListener() {},
    querySelectorAll: () => [],
    querySelector: () => made('any'),
    body: made('body'),
    activeElement: undefined,
  };

  new Function('document', 'window', 'acquireVsCodeApi', body)(
    document_,
    {
      addEventListener(kind: string, fn: (event: { data: unknown }) => void) {
        if (kind === 'message') { onMessage = fn; }
      },
      matchMedia: () => ({ matches: false, addEventListener() {} }),
      requestAnimationFrame: () => 0,
      setTimeout: () => 0,
      ResizeObserver: class { observe() {} disconnect() {} },
    },
    () => ({
      postMessage: (message: Record<string, unknown>) => posted.push(message),
      getState: () => undefined,
      setState() {},
    }),
  );

  return {
    posted,
    box,
    element: (id: string) => document_.getElementById(id) as Record<string, unknown>,
    change: (on: string) => {
      const fire = listeners.get(`${on}:change`);
      assert.ok(fire, `the page registered no change listener on #${on}, so this test drives nothing`);
      fire({ target: document_.getElementById(on) });
    },
    push: (data: Record<string, unknown>) => {
      assert.ok(onMessage, 'the page is not listening for host state, so this test delivers nothing');
      onMessage({ data });
    },
    click: (on: string, matching: Record<string, Record<string, unknown>> = {}) => {
      const fire = listeners.get(`${on}:click`);
      assert.ok(fire, `the page registered no click listener on #${on}, so this test drives nothing`);
      // `closest` the way a real one behaves: it answers the nearest element matching the
      // SELECTOR the page asks for, and null for anything else. A harness that always answered
      // null could never reach a delegated handler — which is how the first draft of this file
      // claimed to cover the withdrawal crossing while never once clicking a waiting row.
      // (codex, the code round.)
      fire({ target: { closest: (selector: string) => matching[selector] ?? null } });
    },
  };
}

test('two questions typed in a row both reach the host, in the order they were typed', () => {
  // The whole of issue #288, at the seam. The second press used to reach nothing at all, because
  // the page had disabled its own composer the instant the first one was sent.
  const page = runPage({ running: false });

  page.box.value = 'the first question';
  page.click('send');
  page.box.value = 'and the second, while the first is still running';
  page.click('send');

  const sent = page.posted
    .map((message) => chatCommandOf(message))
    .filter((command) => command.kind === 'send');

  assert.deepEqual(
    sent.map((command) => (command.kind === 'send' ? command.text : '')),
    ['the first question', 'and the second, while the first is still running'],
    'the two presses did not arrive as two questions in order',
  );
});

test('the host’s push is what ticks the box, and what disables it during a turn', () => {
  const page = runPage({ agentOffered: true });
  page.push({ type: 'state', running: true, capped: false, access: 'agent', agentOffered: true });

  assert.equal(page.element('agent')['checked'], true);
  assert.equal(page.element('agent')['disabled'], true, 'the box could be changed mid-answer');
  assert.equal(page.element('agentBox')['className'], 'agent agentOn');

  page.push({ type: 'state', running: false, capped: false, access: 'text', agentOffered: false });
  assert.equal(page.element('agent')['checked'], false);
  assert.equal(page.element('agent')['disabled'], false);
  assert.equal(page.element('agentBox')['hidden'], true, 'a Team-server model was left offered the box');
});

// ------------------------------------------------------------------------------------------------
// Issue #492: the spending line and the Re-ask caption follow the conversation. Both were drawn at the
// first render and never again, because the state the host PUSHED left them out.
// ------------------------------------------------------------------------------------------------
