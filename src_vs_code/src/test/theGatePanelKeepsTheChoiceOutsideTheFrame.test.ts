import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { createContext, Script } from 'node:vm';
import { chooseArgs, chooseResult } from '../gateChoose';
import { storedPage } from '../gatePageShown';
import { GATE_FRAME_SANDBOX, gatePanelCsp, gatePanelHtml } from '../gatePanelPage';
import type { GateSession } from '../gateSession';
import { type GateRow, readGates, rowsOf } from '../gatesList';
import { GATE_LANGUAGES, type GateLanguage } from '../gateLanguage';
import type { GateView } from '../gateView';
import { gateWords } from '../gatePanelWords';
import { FakeWindow, builtPage, inlineScripts } from './gateKitWorld';
import { compileScript, mappedBundle } from './mappedScript';
import { DomDocument, type DomElement } from './pageDom';

/**
 * Issue #1174, plan test 7: the gate panel, run. The person's choice is drawn by the panel OUTSIDE the frame that holds the
 * agent's drawing, so nothing in the drawing can press it; nothing is preselected; Send posts exactly the file, its hash, the
 * choice and the note; "Neither" without a note posts nothing; and a message from the frame changes nothing. A miss is a
 * choice the person never made, or a choice recorded for the wrong file. After the choice (issue #1228) the same buttons say what was chosen
 * and none of them can be pressed: right after Send, and when an older listing arrives later.
 */

const ROW: GateRow = {
  fileId: 'abc123.design-1',
  gate: 'design',
  repo: '/work/repo',
  branch: 'feat/gates',
  title: 'Gate files in the sidebar',
  created: '2026-12-29T10:00:00Z',
  state: 'waiting',
  path: '/data/gates/abc123/design-1/gate.html',
  sha256: 'a'.repeat(64),
  pageScriptHash: 'sha256-MWYljXnyutDNg74RHxvsT1B2IRL14t10Y6+SNR16rgw=',
  frameScriptHash: 'sha256-jy8lYdz+RBsW4wBtxkgErO9R7O6SxFiU6U6qdVSDOj8=',
  cards: [
    { id: 'v1', name: 'Two lists', summary: 'One list per gate.', good: ['Clear'], bad: ['Taller'], effort: 'S', risk: 'Low' },
    { id: 'v2', name: 'One list', summary: 'Both gates together.', good: ['Short'], bad: ['Mixed'], effort: 'S', risk: 'Low' },
  ],
  recommended: 'v1',
};

const VIEW: GateView = { texts: 'wide', screens: 'buttons' };

/** The panel page, run: its own script in a context with the VS Code API, the frame's window, and the host's messages. */
class Panel {
  readonly doc: DomDocument;
  readonly win = new FakeWindow();
  readonly posted: unknown[] = [];
  readonly toFrame: unknown[] = [];
  readonly frameWindow = { postMessage: (data: unknown): void => { this.toFrame.push(structuredClone(data)); } };

  constructor(row: GateRow, language: GateLanguage = 'en', page = `gate-${row.gate}.html`, state: { kept?: unknown } = {}, html = gatePanelHtml({ nonce: 'N0nce', row, language, view: VIEW, page: storedPage(row, builtPage(page)) })) {
    const open = /<script nonce="[^"]+">/.exec(html)?.[0] ?? 'no script';
    const start = html.indexOf(open);
    assert.ok(start > 0 && html.indexOf(open, start + 1) < 0, 'the panel runs one script of its own');
    assert.deepEqual(inlineScripts(html), [], 'the gate page is inside the frame, escaped: none of its scripts is the panel\'s');
    const script = html.slice(start + open.length, html.indexOf('</script>', start));
    this.doc = new DomDocument(html);
    Object.assign(this.frame(), { contentWindow: this.frameWindow });
    const context = createContext({
      document: this.doc,
      window: this.win,
      acquireVsCodeApi: () => ({ postMessage: (data: unknown) => { this.posted.push(structuredClone(data)); }, getState: () => state.kept, setState: (kept: unknown) => { state.kept = structuredClone(kept); } }),
    });
    new Script(script).runInContext(context);
  }

  frame(): DomElement { return this.doc.getElementById('gate')!; }

  button(choice: string): DomElement { return this.doc.querySelector(`[data-choice="${choice}"]`)!; }

  get send(): DomElement { return this.doc.getElementById('send')!; }

  get said(): string { return this.doc.getElementById('said')!.textContent; }
}

test('nothing is preselected, Send posts the file, its hash, the choice and the note, and the frame is told it is embedded', () => {
  const panel = new Panel(ROW);

  const choices = panel.doc.querySelectorAll('[data-choice]');
  assert.deepEqual(choices.map((one) => one.getAttribute('data-choice')), ['v1', 'v2', 'neither']);
  assert.ok(choices.every((one) => one.getAttribute('aria-pressed') === 'false'), 'no button is preselected');
  assert.deepEqual(choices.map((one) => one.textContent), ['1 · Two lists', '2 · One list', 'Neither']);
  assert.equal(choices[0]!.getAttribute('title'), 'Variant 1 · Two lists', 'a name that is cut is whole in the tooltip');
  assert.equal(panel.send.disabled, true, 'Send waits for a choice');
  panel.send.click();
  assert.deepEqual(panel.posted, [], 'nothing is sent before a choice');

  const embedded = { coai: 'embedded', titled: true, ...VIEW };
  assert.deepEqual(panel.toFrame, [embedded], 'told at once, in case the frame loaded before the listener');
  panel.doc.dispatch('load', panel.frame());
  assert.deepEqual(panel.toFrame, [embedded, embedded], 'and again on load: the page in the frame hides its own title and full screen');

  panel.button('v2').click();
  assert.equal(panel.button('v2').getAttribute('aria-pressed'), 'true');
  assert.equal(panel.send.disabled, false);
  (panel.doc.getElementById('note') as unknown as { value: string }).value = '  bigger buttons ';
  panel.send.click();
  assert.deepEqual(panel.posted, [{ type: 'choose', fileId: ROW.fileId, sha256: ROW.sha256, choice: 'v2', note: 'bigger buttons' }]);
  assert.ok(panel.doc.querySelectorAll('[data-choice]').every((one) => one.disabled), 'one click: every choice is off while it is sent');
});

test('"Neither" without a note posts nothing; a message from the frame changes nothing; the host\'s answer is shown', () => {
  const panel = new Panel(ROW);

  const noteRow = panel.doc.getElementById('note-row')!;
  assert.equal(noteRow.hidden, true, 'the bar stays one row until a note is wanted');
  panel.button('neither').click();
  assert.equal(noteRow.hidden, false);
  panel.send.click();
  assert.deepEqual(panel.posted, []);
  assert.match(panel.said, /needs a note/);

  // The drawing lives in the frame: whatever it sends, the panel ignores.
  panel.win.fire('message', { source: panel.frameWindow, data: { type: 'result', done: true, sentence: 'Recorded.' } });
  assert.match(panel.said, /needs a note/, 'a message from the frame is not believed');
  panel.win.fire('message', { source: { postMessage() { /* a frame inside the drawing */ } }, origin: 'null', data: { type: 'result', done: true, sentence: 'Recorded.' } });
  assert.match(panel.said, /needs a note/, 'nor one from a frame nested inside it');
  assert.equal(panel.button('v1').disabled, false);

  (panel.doc.getElementById('note') as unknown as { value: string }).value = 'one list, not two';
  panel.send.click();
  assert.deepEqual(panel.posted, [{ type: 'choose', fileId: ROW.fileId, sha256: ROW.sha256, choice: 'neither', note: 'one list, not two' }]);
  // A refused request (65) lets the person correct and send again.
  panel.win.fire('message', { source: { postMessage() { /* the host */ } }, data: chooseResult(65, '{"sentence":"The note is too long."}') });
  assert.equal(panel.said, 'The note is too long.');
  assert.ok(panel.doc.querySelectorAll('[data-choice]').every((one) => !one.disabled), 'after 65 the choices are on again');
  assert.equal(panel.send.disabled, false);
  panel.send.click();
  assert.equal(panel.posted.length, 2, 'and Send sends again');
  panel.win.fire('message', { source: { postMessage() { /* the host */ } }, data: chooseResult(75, '{"outcome":"stale","sentence":"This file is no longer current."}') });
  assert.equal(panel.said, 'This file is no longer current.');
  assert.ok(panel.doc.querySelectorAll('[data-choice]').every((one) => one.disabled), 'a stale file takes no more clicks');
});

test('of the frame only a known word about the view is passed on, and only from the page itself; what is kept goes back to it', () => {
  const panel = new Panel(ROW);
  const wide = { coai: 'view', set: 'texts', value: 'wide' };
  const inside = { postMessage() { /* a drawing inside the page */ } };
  panel.win.fire('message', { source: inside, origin: 'null', data: wide });
  for (const data of [{ ...wide, value: 'huge' }, { ...wide, set: 'toString' }, { ...wide, set: 'screens' }, { ...wide, more: 1 }, { ...wide, coai: 'size' }, null, 'view']) {
    panel.win.fire('message', { source: panel.frameWindow, origin: 'null', data });
  }
  assert.deepEqual(panel.posted, []);
  panel.win.fire('message', { source: panel.frameWindow, origin: 'null', data: wide });
  assert.deepEqual(panel.posted, [{ type: 'view', set: 'texts', value: 'wide' }]);

  panel.win.fire('message', { source: { postMessage() { /* the host */ } }, data: { type: 'kept', texts: 'narrow', screens: 'list' } });
  assert.deepEqual(panel.toFrame.at(-1), { coai: 'kept', texts: 'narrow', screens: 'list' });
});

/** What a decided panel must be: every button there, none to press, one marked. */
function assertDecided(doc: DomDocument, chosen: string, says: RegExp): void {
  const buttons = doc.querySelectorAll('[data-choice]');
  assert.deepEqual(buttons.map((one) => one.getAttribute('data-choice')), ['v1', 'v2', 'neither'], 'the variants stay on the page');
  assert.ok(buttons.every((one) => one.disabled), 'none of them can be pressed');
  assert.deepEqual(buttons.filter((one) => one.textContent.startsWith('✓ ')).map((one) => one.getAttribute('data-choice')), [chosen]);
  assert.equal(doc.getElementById('send'), null);
  assert.match(doc.getElementById('state')!.textContent, says);
}

test('a decided file shows what was chosen, by whom and the note, and offers nothing to press, the same at both gates', () => {
  for (const gate of ['design', 'architecture'] as const) {
    const chosen = new Panel({ ...ROW, gate, state: 'chosen', chosen: 'v1', by: 'models', note: '<b>short</b>' });
    assertDecided(chosen.doc, 'v1', /^The models$/);
    assert.deepEqual(chosen.toFrame, [{ coai: 'embedded', titled: true, chosen: 'v1', ...VIEW }], 'the page in the frame can open on it');
    chosen.button('v2').click();
    assert.deepEqual(chosen.posted, []);
    const [button, row] = ['add-note', 'note-row'].map((id) => chosen.doc.getElementById(id)!);
    assert.equal(row!.hidden, true);
    button!.click();
    assert.equal(row!.hidden, false);
    assert.equal(row!.textContent, '<b>short</b>', 'the note is text');
    assert.equal(button!.textContent, 'Note ▾');
    button!.click();
    assert.equal(row!.hidden, true);
  }
  assert.equal(new Panel({ ...ROW, state: 'chosen', chosen: 'v1' }).doc.getElementById('add-note'), null, 'no note, no button for one');
  assertDecided(new Panel({ ...ROW, state: 'redraw', chosen: 'neither', by: 'person', note: 'one list' }).doc, 'neither', /^You, new drawings were asked for$/);
  assert.equal(new Panel({ ...ROW, state: 'picking' }).doc.querySelectorAll('[data-choice]').length, 0);
});

test('a page of the one layout has its title in the panel; one drawn by 3.3 has it in itself, keeps its rail, and can be chosen', () => {
  for (const gate of ['design', 'architecture'] as const) {
    const now = new Panel({ ...ROW, gate });
    assert.equal(now.doc.querySelector('h1')!.textContent, ROW.title);
    assert.match(now.doc.querySelector('h1')!.getAttribute('title')!, /repo · feat\/gates$/);
    assert.equal(now.doc.querySelectorAll('.rail').length, 0);

    const old = new Panel({ ...ROW, gate }, 'en', `gate-${gate}-3.3.html`);
    assert.equal(old.doc.querySelector('h1'), null, 'the page in the frame shows its title and cannot hide it');
    assert.equal(old.doc.querySelector('.pill'), null);
    assert.deepEqual(old.toFrame, [{ coai: 'embedded', ...VIEW }], 'so it is not told that the title is shown here');
    const cards = old.doc.querySelectorAll('.rail .card');
    assert.deepEqual(cards.map((one) => one.getAttribute('data-card')), gate === 'design' ? [] : ['v1', 'v2'], 'the page hides its own rail in the panel');
    old.button('v2').click();
    old.send.click();
    assert.deepEqual(old.posted, [{ type: 'choose', fileId: ROW.fileId, sha256: ROW.sha256, choice: 'v2', note: '' }]);
  }
});

test('what is picked and written but not sent is there again when the page is written again, for this very file only', () => {
  const state = {};
  const first = new Panel(ROW, 'en', 'gate-design.html', state);
  first.button('neither').click();
  const written = first.doc.getElementById('note')! as unknown as { value: string };
  written.value = 'one list, not two';
  first.doc.dispatch('input', first.doc.getElementById('note')!);

  const again = new Panel(ROW, 'uk', 'gate-design.html', state);
  assert.equal(again.button('neither').getAttribute('aria-pressed'), 'true');
  again.send.click();
  assert.deepEqual(again.posted, [{ type: 'choose', fileId: ROW.fileId, sha256: ROW.sha256, choice: 'neither', note: 'one list, not two' }]);

  const other = new Panel({ ...ROW, sha256: 'b'.repeat(64) }, 'uk', 'gate-design.html', state);
  assert.equal(other.send.disabled, true, 'a choice for one drawing is never one for another');
  other.send.click();
  assert.deepEqual(other.posted, []);
});

test('the words around a drawing are in the language of the setting, also those the script writes, whatever the file\'s language is', () => {
  for (const language of GATE_LANGUAGES) {
    const words = gateWords(language);
    const panel = new Panel(ROW, language, 'gate-architecture-de.html');
    assert.equal(panel.doc.documentElement!.getAttribute('lang'), language);
    assert.equal(panel.send.textContent, words.send);
    assert.equal(panel.button('neither').textContent, words.neither);
    panel.button('neither').click();
    panel.send.click();
    assert.equal(panel.said, words.needsNote);
    const note = panel.doc.getElementById('add-note')!;
    assert.equal(note.textContent, words.hideNote);
    note.click();
    assert.equal(note.textContent, words.addNote);
    assert.equal(new Set(Object.values(words)).size > 15 && Object.values(words).every((one) => one.trim() !== ''), true);
  }
  assert.match(new Panel({ ...ROW, state: 'chosen', chosen: 'v1', by: 'person', decided: '2026-03-02T12:00:00Z' }, 'es').doc.getElementById('state')!.textContent, /^Usted, 2 mar 2026/);
});

test('the number and the way to the agent are beside the choice, before and after it, and a terminal nobody knows turns the way off', () => {
  const page = (row: GateRow, language: GateLanguage, session?: string): Panel =>
    new Panel(row, language, undefined, undefined, gatePanelHtml({ nonce: 'N0nce', row, language, session, view: VIEW, page: storedPage(row, builtPage(`gate-${row.gate}.html`)) }));
  const buttons = ({ doc }: Panel): DomElement[] => ['number', 'go'].map((id) => doc.getElementById(id)!);

  for (const row of [ROW, { ...ROW, gate: 'architecture' as const }, { ...ROW, state: 'chosen', chosen: 'v1', by: 'person' }]) {
    const panel = page(row, 'en', 'a <b>garden</b>');
    const [number, go] = buttons(panel);
    assert.ok(number!.textContent.includes(row.fileId));
    assert.equal(go!.textContent.trim(), '>_ Go to a <b>garden</b>', 'a name is text, never markup');
    number!.click();
    go!.click();
    assert.deepEqual(panel.posted, [{ type: 'copyNumber' }, { type: 'goToSession' }]);
  }

  const [number, go] = buttons(page(ROW, 'ru'));
  assert.deepEqual([number!.disabled, go!.disabled], [false, true], 'the number can always be copied');
  assert.equal(go!.textContent.trim(), `>_ ${gateWords('ru').noTerminal}`);
  assert.equal(go!.getAttribute('title'), gateWords('ru').noTerminalTip);
});

test('opened again in another language the panel says the same file in other words; right after Send it shows the recorded choice, and an older listing takes nothing back', async () => {
  const bundle = mappedBundle(process.cwd(), 'gatePanel', 'src/gatePanel.ts', { format: 'cjs', platform: 'node', external: ['vscode'] });
  const shim = { exports: {} as Record<string, unknown> };
  const webview = { html: '', heard: (_message: unknown): void => undefined, onDidReceiveMessage: (hear: (message: unknown) => void) => { webview.heard = hear; }, postMessage: () => Promise.resolve(true) };
  const vscode = { ViewColumn: { Active: -1 }, workspace: { onDidChangeConfiguration: () => ({ dispose() { /* nothing is heard here */ } }) }, window: { createWebviewPanel: () => ({ webview, reveal() { /* shown */ }, onDidDispose() { /* never closed here */ } }) } };
  const real = require;
  compileScript(bundle.text, ['module', 'exports', 'require'], bundle.url)(shim, shim.exports, (name: string) => (name === 'vscode' ? vscode : real(name) as unknown));
  const panels = shim.exports as unknown as typeof import('../gatePanel');

  // A server's file: its listing is not read again after the choice, so the last one still says "waiting".
  const row: GateRow = { ...ROW, side: { key: 'server:one', label: 'one' } };
  let language: GateLanguage = 'en';
  let answered = (): void => undefined;
  let recorded = true;
  const went: string[] = [];
  let session: GateSession | undefined = { name: 'garden', way: () => ({ why: 'not asked here' }) };
  const host = (): import('../gatePanel').GatePanelHost => ({
    executable: () => '', latest: () => row, onChoice: () => { answered(); }, language: () => language,
    view: () => VIEW, keepView: () => assert.fail('no view is kept here'),
    session: () => session, copyNumber: (id) => { went.push(id); }, goTo: (id, to) => { went.push(`${id} ${to.name}`); },
    others: { page: (of) => Promise.resolve(storedPage(of, builtPage('gate-design.html'))), choose: async (asked) => {
      // Opened again in another language while the choice is being recorded: a new page would offer Send again.
      const sent = webview.html;
      language = 'es';
      await panels.openGatePanel(asked, host());
      language = 'en';
      assert.ok(webview.html === sent, 'nothing is drawn while a choice is being recorded');
      return { type: 'result', done: true, sentence: 'Said.', ...(recorded ? { recorded: true } : {}) };
    } },
  });
  // A file that still waits, opened again after the setting changed: other words, the same drawing, and the same file and hash,
  // under which the page finds what was picked and written but not sent.
  const run = (): Panel => new Panel(row, 'en', undefined, undefined, webview.html);
  const shown = (): (string | null)[] => {
    const { doc } = run();
    return [doc.body!.getAttribute('data-file'), doc.body!.getAttribute('data-sha'), doc.getElementById('gate')!.getAttribute('srcdoc')];
  };
  await panels.openGatePanel(row, host());
  // The number and the way to the agent: the page says only what was pressed, and the button leads to the session it was drawn for.
  session = { ...session, name: 'another' };
  for (const type of ['copyNumber', 'goToSession']) {
    webview.heard({ type, fileId: 'another-file', session: 'another' });
  }
  assert.deepEqual(went, [row.fileId, `${row.fileId} garden`]);
  session = undefined;
  const before = shown();
  assert.ok(before.every(Boolean));
  language = 'de';
  await panels.openGatePanel(row, host());
  assert.equal(run().send.textContent, gateWords('de').send);
  assert.deepEqual(shown(), before);
  language = 'en';

  const chosen = new Promise<void>((resolve) => {
    answered = resolve;
    void panels.openGatePanel(row, host()).then(() => { webview.heard({ type: 'choose', fileId: row.fileId, sha256: row.sha256, choice: 'v2', note: 'bigger' }); });
  });
  await chosen;
  const says = /^You, \d+ \w+ \d{4}, \d\d:\d\d$/;
  assertDecided(new DomDocument(webview.html), 'v2', says);
  panels.refreshGatePanels([row], 'server:one');
  panels.refreshGatePanels([], 'server:one');
  assertDecided(new DomDocument(webview.html), 'v2', says);
  panels.refreshGatePanels([{ ...row, state: 'chosen', chosen: 'v2', by: 'person', note: 'bigger', decided: '2026-01-02T12:00:00Z' }], 'server:one');
  assert.match(webview.html, /You, 2 Jan 2026/, 'the time is the one its side recorded');

  // Another language counts when the file is opened again: a listing alone draws nothing, so a note being typed stays.
  language = 'uk';
  panels.refreshGatePanels([{ ...row, state: 'chosen', chosen: 'v2', by: 'person', note: 'bigger', decided: '2026-01-02T12:00:00Z' }], 'server:one');
  assert.equal(run().button('neither').textContent, gateWords('en').neither);
  await panels.openGatePanel({ ...row, state: 'chosen', chosen: 'v2', by: 'person', note: 'bigger', decided: '2026-01-02T12:00:00Z' }, host());
  assert.equal(run().button('neither').textContent, gateWords('uk').neither);

  // The file was chosen elsewhere: the page says so and is off, and another language does not offer Send again.
  const late: GateRow = { ...row, fileId: 'abc123.design-2' };
  recorded = false;
  await panels.openGatePanel(late, host());
  const refused = new Promise<void>((resolve) => { answered = resolve; });
  webview.heard({ type: 'choose', fileId: late.fileId, sha256: late.sha256, choice: 'v1', note: '' });
  await refused;
  const page = webview.html;
  language = 'de';
  await panels.openGatePanel(late, host());
  assert.ok(webview.html === page, 'nor after an answer that ended it');
});

test('the panel\'s CSP and the frame\'s sandbox: only its own nonce and the two kit hashes stored for this file run', () => {
  const html = gatePanelHtml({ nonce: 'N0nce', row: ROW, page: storedPage(ROW, '<p>x</p>'), language: 'en', view: VIEW });
  const doc = new DomDocument(html);

  assert.equal(doc.querySelector('meta[http-equiv="Content-Security-Policy"]')!.getAttribute('content'), gatePanelCsp('N0nce', ROW));
  assert.equal(gatePanelCsp('N0nce', ROW),
    `default-src 'none'; script-src 'nonce-N0nce' '${ROW.pageScriptHash}' '${ROW.frameScriptHash}'; style-src 'unsafe-inline'; img-src data:;`);
  assert.equal(doc.getElementById('gate')!.getAttribute('sandbox'), GATE_FRAME_SANDBOX);
  assert.equal(GATE_FRAME_SANDBOX, 'allow-scripts');
  assert.ok(!html.includes('<p>x</p>'), 'the gate page reaches the panel only as the frame\'s escaped srcdoc');
});

test('a click goes to --gate-choose with the note in a file, and every exit code is a sentence', () => {
  assert.deepEqual(chooseArgs(ROW, 'v2', '/tmp/n/note.txt'),
    ['--gate-choose', '--file', ROW.fileId, '--sha256', ROW.sha256, '--choice', 'v2', '--note-file', '/tmp/n/note.txt']);
  assert.deepEqual(chooseResult(0, '{"outcome":"recorded","sentence":"Recorded: v2."}'), { type: 'result', done: true, sentence: 'Recorded: v2.', recorded: true });
  assert.equal(chooseResult(65, '').done, false, 'a refused request can be sent again');
  assert.match(chooseResult(64, '').sentence, /Update coai-mcp/);
  assert.equal(chooseResult(-1, '').done, false);
});

// The two kit hashes go into the panel's CSP as they are listed: a row whose hash is not exactly a SHA-256 source
// expression is dropped, so nothing the data folder holds can widen what runs.
for (const [what, field, value] of [
  ['a quote and unsafe-inline in the page hash', 'pageScriptHash', "sha256-x' 'unsafe-inline"],
  ['a host source in the frame hash', 'frameScriptHash', 'https://example.com'],
  ['a file hash that is not hex', 'sha256', `${'a'.repeat(63)}"`],
] as const) {
  test(`a listed row with ${what} is not offered`, () => {
    const listed = (row: GateRow): string => JSON.stringify({ files: [row] });
    assert.equal(rowsOf(readGates(0, listed(ROW))).length, 1, 'the sound row is listed');
    assert.deepEqual(readGates(0, listed({ ...ROW, [field]: value })), { kind: 'rows', rows: [] });
  });
}
