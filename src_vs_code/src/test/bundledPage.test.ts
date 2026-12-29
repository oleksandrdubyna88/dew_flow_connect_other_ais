import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import {
  bundledPage, LOG, runningPage, STARTED,
} from './roundsLogPageHarness';
import { bundleOf } from './bundleOf';
import { pageOf } from './notificationsHarness';

/**
 * The page is checked as it SHIPS — bundled and minified — not as it compiles.
 *
 * <p>0.29.10 shipped a Review rounds page that came up as a header row over nothing. The same HTML
 * rendered all ninety-eight rows in node and in headless Chromium; only the installed extension
 * failed, with `rowMatches is not defined`. The page embeds its sort and filter functions by their
 * SOURCE TEXT so the tested function is the one that runs — and esbuild, minifying, renames a
 * function that is not a top-level export. The page received `function m(a, b, c, d)` and called
 * `rowMatches()`.</p>
 *
 * <p>Every test in this suite ran against `out/`, which is compiled and not bundled, so none of them
 * could see it. This one bundles the module the way `npm run bundle` does and asserts on what the
 * page then produces. It is slow by the standards of this suite (a second or so) and it is the only
 * test that can catch this class of defect at all.</p>
 */

/** Every function the page embeds by its SOURCE TEXT, and therefore every one this file guards. */
const EMBEDDED = ['compareRows', 'rowMatches', 'inView', 'money', 'cost3', 'costTitle', 'asInstant', 'reviewedFromHtml', 'writtenWithHtml'];

test('the page script the bundle produces parses and runs', () => {
  const { script } = bundledPage();
  // Cut after the opening tag rather than matching it: a regexp shaped like an HTML tag filter is
  // one CodeQL flags on sight (js/bad-tag-filter), and it is right that the shape is fragile — the
  // nonce cannot contain a '>' but a reader has to know that to believe the pattern.
  const body = script.slice(script.indexOf('>') + 1);

  // Parses at all — the cheapest half of what the webview does with it.
  assert.doesNotThrow(() => new Function(body), 'the page script is not valid JavaScript');

  // And runs: a stub DOM and the VS Code API bridge, exactly as the webview provides them.
  const seen: Record<string, { innerHTML: string; textContent: string; hidden: boolean }> = {};
  const element = () => ({
    innerHTML: '', textContent: '', hidden: false, value: '', className: '',
    addEventListener() {}, getAttribute: () => null, setAttribute() {}, removeAttribute() {}, querySelectorAll: () => [],
  });
  const document_ = {
    getElementById: (id: string) => (seen[id] ??= element() as never),
    querySelectorAll: () => [],
    addEventListener() {},
  };
  assert.doesNotThrow(
    () => new Function('document', 'window', 'acquireVsCodeApi', body)(
      document_, { addEventListener() {} }, () => ({ postMessage() {}, setState() {} })),
    'the page script threw on its first render',
  );
  assert.equal(seen['failed']?.textContent ?? '', '', 'the page reported an error to itself on first render');
  assert.match(
    seen['rows']?.innerHTML ?? '',
    /<tr/,
    'the page rendered no rows, so nothing that formats a row was ever called');
  // And that the row went through the cell that reads the database's own counts: a page which
  // rendered the badge but not this would look right and still hide whether the gate was closed.
  assert.match(
    seen['rows']?.innerHTML ?? '',
    /9 ✓ 4 ✗/,
    'the status cell did not render what the gate closed at');
});

/* ------------------------------------------------------------------------------------------------
 * A SKIPPED round, run rather than matched (story S3.3 of todo/PLAN_feature_review.md).
 *
 * The feature gate records a round nobody could serve as `skipped` with its reason (D1), and that
 * round does not block the release. Drawn as `done` it read as a review that happened; opened, it said
 * "written by an older server", because a skip has no reviewers. Both are false. The assertions below
 * are what went red with the `skipped` branches deleted from the page and from `statusOf`.
 * --------------------------------------------------------------------------------------------- */

const SKIPPED_SESSION = {
  state: { sessionId: 's2', repoPath: 'D:/repo', branch: ':feature', stage: 'FeatureReview', awaitingResolve: false },
  rounds: [{
    stage: 'FeatureReview', number: 1, verdict: 'skipped', gatingCount: 0,
    reviewers: 'no reviewer ran', status: 'done',
    startedUtc: STARTED.toISOString(), completedUtc: STARTED.toISOString(),
    subject: 'PLAN_feature_review', reviewerStates: [],
    note: 'no vendor is ticked to review features', repeats: 3,
  }],
};

/** The same round as the database has it: nobody decided anything, and nothing was found. */
const SKIPPED_LOG = {
  ...LOG,
  rounds: [{
    repoPath: 'D:/repo', branch: ':feature', stage: 'FeatureReview', number: 1,
    startedUtc: STARTED.toISOString(), sessionId: 's2', accepted: -1, rejected: -1,
    findings: [], cursor: `${STARTED.toISOString()}|1`, foundCount: 0,
  }],
};

test('a skipped round is its own neutral state — "skipped — did not block" — never "done"', () => {
  const page = runningPage([SKIPPED_SESSION], SKIPPED_LOG);
  const rows = page.seen['rows']?.innerHTML ?? '';

  assert.match(rows, /<tr/, 'the page rendered no rows at all');
  assert.match(rows, /class="badge skipped"/, 'the skipped round is not drawn in a state of its own');
  assert.match(rows, /skipped — did not block/, 'the badge does not say that the skip did not block the release');
  assert.doesNotMatch(rows, /class="badge done"/, 'a round that never ran is drawn as one that did');
  assert.match(rows, /feature review/, 'the stage is shown as the raw enum');
});

test('a function embedded by its source calls nothing the minifier can rename', () => {
  // The rule this file exists for, stated as a CHECK rather than left to a runtime error. A function
  // embedded by `.toString()` lands in a scope where only its own name was re-declared, so any other
  // module-level binding it calls arrives under the minified name - `R`, `q`, `Ee` - and the page
  // dies the moment that line runs. Self-contained is the whole contract.
  const { script } = bundledPage();

  for (const name of EMBEDDED) {
    assert.deepEqual(
      strangers(embedded(script, name), name),
      [],
      `${name} calls a name that only exists inside the bundle - inline what it needs`);
  }
});

/** The source of one embedded function, from `var name = function` to its closing brace. */
function embedded(script: string, name: string): string {
  const start = script.indexOf(`var ${name} = function`);
  assert.notEqual(start, -1, `${name} is not embedded in the page`);
  let depth = 0;
  for (let at = script.indexOf('{', start); at < script.length; at++) {
    depth += script[at] === '{' ? 1 : script[at] === '}' ? -1 : 0;
    if (depth === 0) {
      return script.slice(start, at + 1);
    }
  }

  return assert.fail(`${name} is never closed`);
}

/**
 * Names this function calls that it did not declare and cannot see.
 *
 * <p>Short ones only: a minifier writes one to three characters and nothing here is written that way
 * by hand, so `R(` inside an embedded function is a call into the bundle's own scope. Methods are
 * skipped - `a.b()` is a property of something already in hand.</p>
 */
function strangers(body: string, name: string): string[] {
  const declared = [...body.matchAll(/\b(?:function|var|let|const)\s+([A-Za-z_$][\w$]*)/g)].map((m) => m[1]);
  const params = body.slice(body.indexOf('(') + 1, body.indexOf(')')).split(',').map((p) => p.trim());
  const mine = new Set([name, 'if', 'for', 'while', 'switch', 'catch', 'return', 'typeof', ...declared, ...params]);

  return [...new Set(
    [...body.matchAll(/(?:^|[^\w$.])([A-Za-z_$][\w$]{0,2})\s*\(/g)]
      .map((m) => m[1] as string)
      .filter((called) => !mine.has(called)))];
}

/* ------------------------------------------------------------------------------------------------
 * The SECOND page. Until 2026-09-08 this file bundled one module, so "a page module imports nothing
 * from the host" was a rule the chat page could have broken on its first day without anything
 * noticing. The split adds a parameter rather than a copy: one bundler, two entry points.
 * ---------------------------------------------------------------------------------------------- */

/**
 * The chat page as it ships: bundled, minified, then rendered.
 *
 * @param over what this render needs that the default state does not — a failure to show, a retry to
 *   offer. Spread LAST, so a scenario names only the field it is about.
 */
function bundledChatPage(over: Record<string, unknown> = {}): { bundle: string; html: string } {
  const bundle = bundleOf('chatPage.ts', 'chatPageHtml');
  const shim = { exports: {} as Record<string, unknown> };
  new Function('module', 'exports', bundle)(shim, shim.exports);
  const module_ = shim.exports as unknown as {
    chatPageHtml: (state: unknown, nonce: string) => string;
  };
  const html = module_.chatPageHtml(
    {
      id: 'conversation-1',
      title: 'привет',
      passage: 'The reviewers are read-only.',
      messages: [{ role: 'model', text: 'because the worktree is pinned' }],
      models: [
        { id: 'antigravity', label: 'Gemini', caption: 'local' },
        { id: 'remsoftdev-codex', label: 'GPT (team)', caption: 'remote · no memory' },
      ],
      providers: [
        { id: 'antigravity', label: 'Gemini', caption: 'local', models: [{ id: 'g', label: 'G' }] },
      ],
      providerId: 'antigravity',
      reask: '',
      promptPresets: [],
      modelPresets: [],
      modelId: 'g',
      running: false,
      // Typed `unknown` on purpose here — this suite drives the BUNDLE rather than the source — so
      // the compiler cannot supply this the way it does at every real construction site.
      waiting: [],
      failure: '',
      draft: '',
      promptId: '',
      chosenModelId: 'antigravity',
      fromSession: true,
      asked: [],
      marks: { role: '', task: '', service: [] },
      uiScale: 0,
      access: 'text',
      agentOffered: false,
      textTone: 0,
      canRetry: false,
      ...over,
    },
    'n0nce',
  );

  return { bundle, html };
}

/**
 * The shipped script, run against a stub DOM — the page exactly as it ships.
 *
 * <p>One stub, not one per test. The rounds log has been broken twice by a minifier renaming a
 * binding out from under it, and a second copy of this harness would drift from the first — which
 * is the very thing it exists to catch.</p>
 */
function stubClassList(): StubClassList {
  const on = new Set<string>();

  return {
    add: (name: string) => { on.add(name); },
    remove: (name: string) => { on.delete(name); },
    contains: (name: string) => on.has(name),
    toggle: (name: string, force?: boolean) => {
      const want = force === undefined ? !on.has(name) : force;
      if (want) { on.add(name); } else { on.delete(name); }

      return want;
    },
  };
}

/** What a real element's `classList` does, as much of it as the page uses. */
interface StubClassList {
  add(name: string): void;
  remove(name: string): void;
  contains(name: string): boolean;
  toggle(name: string, force?: boolean): boolean;
}

/** One stubbed element. Typed rather than cast: a cast is a promise kept by hand, and it comes due. */
interface StubNode extends Record<string, unknown> {
  readonly classList: StubClassList;
}

function runPage(over: Record<string, unknown> = {}): {
  readonly html: string;
  readonly rendered: Map<string, string>;
  readonly nodes: Record<string, StubNode>;
  readonly listeners: Record<string, Record<string, Array<() => void>>>;
  readonly onWindow: Record<string, Array<(event: { data: unknown }) => void>>;
  readonly posted: Array<Record<string, unknown>>;
  readonly press: (id: string) => void;
  readonly clickIn: (id: string, dataset: Record<string, string>) => void;
  readonly typeIn: (id: string, value: string) => void;
  readonly push: (data: unknown) => void;
  readonly frame: () => void;
} {
  const { html } = bundledChatPage(over);
  const script = html.split('<script nonce="n0nce">')[1].split('</script>')[0];
  const posted: Array<Record<string, unknown>> = [];
  const rendered = new Map(
    [...html.matchAll(/<[a-z]+[^>]*\bid="([^"]+)"[^>]*>/g)].map((match) => [match[1], match[0]]),
  );
  const listeners: Record<string, Record<string, Array<() => void>>> = {};
  const nodes: Record<string, StubNode> = {};
  const node = (id: string): StubNode => (nodes[id] ??= {
    innerHTML: '', textContent: '', hidden: false, value: '', className: '',
    scrollTop: 0, clientHeight: 0, scrollHeight: 0,
    disabled: / disabled(?=[ >])/.test(rendered.get(id) ?? ''),
    addEventListener(type: string, fn: () => void) { ((listeners[id] ??= {})[type] ??= []).push(fn); },
    focus() { /* the stub is focusable */ },
    getAttribute: () => null,
    setAttribute() { /* the page sets none */ },
    querySelectorAll: () => [],
    // A real element has one, and the page opens the region it pins by adding a class to it.
    classList: stubClassList(),
  });

  const onWindow: Record<string, Array<(event: { data: unknown }) => void>> = {};
  const frames: Array<() => void> = [];
  const frame = (): void => {
    for (const fn of frames.splice(0)) {
      fn();
    }
  };

  assert.doesNotThrow(
    () => new Function('document', 'window', 'acquireVsCodeApi', 'requestAnimationFrame', script)(
      {
        getElementById: (id: string) => (rendered.has(id) ? node(id) : null),
        querySelectorAll: () => [],
        addEventListener() { /* the page listens on window */ },
        body: { style: {} },
      },
      {
        addEventListener(type: string, fn: (event: { data: unknown }) => void) {
          (onWindow[type] ??= []).push(fn);
        },
      },
      // `setState` too: the page hands VS Code its conversation id on load, so a fake without it
      // is a fake the shipped page cannot run against.
      () => ({ postMessage: (message: Record<string, unknown>) => posted.push(message), setState: () => undefined }),
      (fn: () => void) => { frames.push(fn); },
    ),
    'the minified chat page script threw on its first render',
  );
  frame();

  const press = (id: string): void => {
    for (const fire of listeners[id]?.['click'] ?? []) {
      fire();
    }
  };
  /**
   * A press inside a DELEGATED region, delivered the way a real one arrives.
   *
   * <p>The transcript's controls are written into an HTML string and listened for on the region,
   * because a push replaces the whole of it. So the handler never sees the button — it sees whatever
   * was under the pointer and walks up with `closest`. A stub that calls the listener with no event
   * exercises none of that.</p>
   */
  const clickIn = (id: string, dataset: Record<string, string>): void => {
    // `closest` HONOURS THE SELECTOR, because the selector is half of what this is testing. A stub
    // that hands the element back whatever was asked for made this test hollow: the page's selector
    // had not in fact been widened to include the new control, and the assertion passed anyway.
    // Found by breaking it on purpose and watching nothing go red.
    const closest = (selector: string): { dataset: Record<string, string> } | null =>
      // The WHOLE attribute name. `includes('data-cut')` is also true of `[data-cutoff]`, so the
      // stub would have accepted a selector that does not match the button at all — the same
      // hollowness this helper was written to end, one layer down. (CodeRabbit, PR #208.)
      Object.keys(dataset).some((key) => selector.includes(`[data-${key}]`)) ? { dataset } : null;
    for (const fire of listeners[id]?.['click'] ?? []) {
      (fire as (event: unknown) => void)({ target: { closest } });
    }
  };
  /**
   * TYPING, as the page hears it: the value set AND the input listeners fired.
   *
   * <p>Assigning `nodes.say.value` and calling it typing is how a test of the backdrop first passed
   * with the repaint removed — nothing had ever painted the layer, so the assertion that it was
   * empty was true of a thing that had never held anything.</p>
   */
  const typeIn = (id: string, value: string): void => {
    const node = nodes[id] ?? {};
    node['value'] = value;
    for (const fire of listeners[id]?.['input'] ?? []) {
      (fire as (event?: unknown) => void)();
    }
    frame();
  };
  const push = (data: unknown): void => {
    for (const fire of onWindow['message'] ?? []) {
      fire({ data });
    }
    frame();
  };

  return { html, rendered, nodes, listeners, onWindow, posted, press, clickIn, typeIn, push, frame };
}

test('the chat page the bundle produces runs, and its Send button sends exactly one turn', () => {
  // The rounds log has had this since a minifier renamed a binding out from under it — twice. The
  // chat page had only ever been READ here, and story 2 of this plan is about to embed a function
  // by `toString()` into its script, which is precisely the shape that broke there. So the page is
  // run as it SHIPS: bundled, minified, then executed against a stub DOM.
  const { rendered, nodes, onWindow, posted, press, push } = runPage();

  // The button exists in the shipped markup, its listener survived minification, and it reaches the
  // one send. A page whose button was renamed away would attach nothing and post nothing here.
  assert.ok(rendered.has('send'), 'the shipped chat page has no Send button');
  nodes['say']['value'] = 'does the shipped button work';
  press('send');

  const sends = posted.filter((message) => message['command'] === 'send');
  assert.strictEqual(sends.length, 1, 'the shipped Send button did not send exactly one turn');
  assert.strictEqual(sends[0]?.['text'], 'does the shipped button work');
  // AND IT STAYS OPEN. This asserted the opposite until issue #288: the page locked itself the
  // instant it posted, so the next question could not be typed until the answer arrived. The turns
  // are serialised by the host chain and the session refuses to interleave them, so what the page
  // owes the person is a box they can keep using.
  assert.strictEqual(nodes['say']['disabled'], false, 'the shipped page locked the composer after a send');

  // And a real push, which is what exercises the function the page carries as EMBEDDED SOURCE. A
  // free identifier in it — a default parameter, a transpiler helper, a constant it closed over —
  // does not exist in the page's scope and throws a ReferenceError only here, on the shipped
  // bundle, with a state arriving. The gate raised exactly that hazard.
  const scroll = nodes['scroll'];
  assert.ok(scroll, 'the shipped page has no scrolling region');
  scroll['clientHeight'] = 500;
  scroll['scrollHeight'] = 2000;
  scroll['scrollTop'] = 1500;
  assert.ok((onWindow['message'] ?? []).length > 0, 'the shipped page is not listening for host state');
  push({ type: 'state', messagesHtml: '<p>an answer</p>' });

  assert.strictEqual(scroll['scrollTop'], 2000,
    'the shipped page did not follow a reader who was at the bottom — the embedded rule did not run');
});

test('the Settings page bundles without the host, and the shipped page switches a tab on a press', async () => {
  // The Settings page is the catalog page (research/PLAN_one_model_catalog.md; the only one since E5.1 step 5).
  const bundle = bundleOf('catalogPage.ts', 'catalogHtml');

  assert.doesNotMatch(bundle, /require\("vscode"\)/u, 'the Settings page imports the vscode API, which a webview does not have');
  const shim = { exports: {} as Record<string, unknown> };
  new Function('module', 'exports', bundle)(shim, shim.exports);
  const shipped = shim.exports as { catalogHtml?: (state: unknown, nonce: string, place: string) => string };
  assert.equal(typeof shipped.catalogHtml, 'function', 'the bundle exports no Settings page to render');

  // The state the page is drawn from, from the compiled modules: the bundle is under test, not the fixture.
  const { panelState } = await import('./panelPageHarness');
  const { pageTree, selectorsOf } = await import('./pageTree');
  type PageNode = ReturnType<typeof pageTree>;
  const { runPageHtml } = await import('./pageScriptHarness');
  const html = shipped.catalogHtml!(panelState('reviewers'), 'n', 'reviews/gate');
  const tree = pageTree(html);
  const page = runPageHtml(html, selectorsOf(tree, ['[data-tab]', '[data-pane]']));
  const panes = tree.find((node) => node.dataset.pane !== undefined);
  // Shown: the pane and every pane around it — a sub-pane left open under a hidden tab is not on screen.
  const visible = (pane: PageNode): boolean => panes.every((outer) => !outer.hidden || !outer.all().includes(pane)) && !pane.hidden;
  const shown = (): readonly (string | undefined)[] => panes.filter(visible).map((pane) => pane.dataset.pane);

  assert.deepEqual(shown(), ['reviews', 'reviews/gate'], 'the shipped page does not open on the place the host holds');
  page.fire('click', tree.one((node) => node.dataset.tab === 'setup', 'the Setup tab'));
  assert.deepEqual(shown(), ['setup', 'setup/keys']);
  assert.deepEqual(page.posted.filter((m) => m['type'] === 'tab'), [{ type: 'tab', id: 'setup/keys' }],
    'the shipped page switches without telling the host, so the next repaint throws the choice away');
});

/* ------------------------------------------------------------------------------------------------
 * The Logs page's Questions tab (todo/PLAN_question_consultant.md, S4 acceptance 5), as it SHIPS: the
 * modules bundled and minified together, the table drawn by the bundled renderer from a `--log` answer the
 * bundled parser read, the page's own script run over a stub DOM — a press on the tab, a push into it.
 * --------------------------------------------------------------------------------------------- */

/* ------------------------------------------------------------------------------------------------
 * What a PLAN round reviewed, run rather than matched (E2.S3 of
 * todo/PLAN_the_plan_gate_reads_the_committed_plan_E2.md, contract C3).
 *
 * The line is built by `reviewedFromHtml`, embedded in the page by its source text — so only the page as it SHIPS can say
 * whether the minifier left the function standing and whether opening a row draws it. A round with no recorded source draws
 * no `source` element at all: an empty "reviewed from" would be a claim about a round that recorded nothing.
 * --------------------------------------------------------------------------------------------- */

/* ------------------------------------------------------------------------------------------------
 * Who WROTE what a round reviewed, run rather than matched (E5.S6 of
 * research/PLAN_a_round_records_who_wrote_the_code_and_how_much_E5.md).
 *
 * The line is built by `writtenWithHtml`, embedded in the page by its source text, and `detail(row)` adds it to the `asked`
 * expression — so a deleted term there leaves every unit test green and the opened row without the line. Only the page as it
 * SHIPS can say. A round with no snapshot draws no `authors` element at all, and still shows `asked by`.
 * --------------------------------------------------------------------------------------------- */

// ---- the notifications page: the tab "Secret findings" and the row of coder-tool-unknown (v2 epoch 4 E4 s4) ----

test('the minified notifications page still defines the functions it embeds by source text, and its script parses', () => {
  const html = pageOf('');
  const script = html.slice(html.indexOf('<script'), html.lastIndexOf('</script>'));
  const body = script.slice(script.indexOf('>') + 1);

  for (const name of ['compareRows', 'asInstant']) {
    assert.ok(new RegExp(`var ${name}\\s*=\\s*function`).test(body), `${name} is not defined in the page the bundle produces — this is the 0.29.10 defect`);
  }
  assert.doesNotThrow(() => new Function(body), 'the notifications page script is not valid JavaScript');
});
