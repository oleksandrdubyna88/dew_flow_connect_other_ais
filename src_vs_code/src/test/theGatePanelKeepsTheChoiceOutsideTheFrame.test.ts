import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { createContext, Script } from 'node:vm';
import { chooseArgs, chooseResult, GATE_FRAME_SANDBOX, gatePanelCsp, gatePanelHtml } from '../gatePanelPage';
import { type GateRow, readGates, rowsOf } from '../gatesList';
import { FakeWindow, builtPage, inlineScripts } from './gateKitWorld';
import { DomDocument, type DomElement } from './pageDom';

/**
 * Issue #1174, plan test 7: the gate panel, run. The person's choice is drawn by the panel OUTSIDE the frame that holds the
 * agent's drawing, so nothing in the drawing can press it; nothing is preselected; Send posts exactly the file, its hash, the
 * choice and the note; "Neither" without a note posts nothing; and a message from the frame changes nothing. A miss is a
 * choice the person never made, or a choice recorded for the wrong file.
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

/** The panel page, run: its own script in a context with the VS Code API, the frame's window, and the host's messages. */
class Panel {
  readonly doc: DomDocument;
  readonly win = new FakeWindow();
  readonly posted: unknown[] = [];
  readonly toFrame: unknown[] = [];
  readonly frameWindow = { postMessage: (data: unknown): void => { this.toFrame.push(structuredClone(data)); } };

  constructor(row: GateRow) {
    const html = gatePanelHtml({ nonce: 'N0nce', row, gateHtml: builtPage(row.gate === 'design' ? 'gate-design.html' : 'gate-architecture.html') });
    const open = '<script nonce="N0nce">';
    const start = html.indexOf(open);
    assert.ok(start > 0 && html.indexOf(open, start + 1) < 0, 'the panel runs one script of its own');
    assert.deepEqual(inlineScripts(html), [], 'the gate page is inside the frame, escaped: none of its scripts is the panel\'s');
    const script = html.slice(start + open.length, html.indexOf('</script>', start));
    this.doc = new DomDocument(html);
    Object.assign(this.frame(), { contentWindow: this.frameWindow });
    const context = createContext({
      document: this.doc,
      window: this.win,
      acquireVsCodeApi: () => ({ postMessage: (data: unknown) => { this.posted.push(structuredClone(data)); } }),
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
  assert.equal(panel.send.disabled, true, 'Send waits for a choice');
  panel.send.click();
  assert.deepEqual(panel.posted, [], 'nothing is sent before a choice');

  assert.deepEqual(panel.toFrame, [{ coai: 'embedded' }], 'told at once, in case the frame loaded before the listener');
  panel.doc.dispatch('load', panel.frame());
  assert.deepEqual(panel.toFrame, [{ coai: 'embedded' }, { coai: 'embedded' }], 'and again on load: the page in the frame hides its own rail and full screen');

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

  panel.button('neither').click();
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

test('a file that is not waiting draws its state and no buttons; the architecture panel draws the cards beside the frame', () => {
  const chosen = new Panel({ ...ROW, state: 'chosen', chosen: 'v1', by: 'models' });
  assert.equal(chosen.doc.querySelectorAll('[data-choice]').length, 0);
  assert.match(chosen.doc.getElementById('state')!.textContent, /Chosen: Variant 1 \(models\)/);

  const architecture = new Panel({ ...ROW, gate: 'architecture' });
  const cards = architecture.doc.querySelectorAll('.rail .card');
  assert.deepEqual(cards.map((one) => one.getAttribute('data-card')), ['v1', 'v2']);
  assert.match(cards[0]!.textContent, /Recommended/);
  assert.equal(architecture.doc.querySelectorAll('.rail [data-choice]').length, 3, 'the choice is in the rail, outside the frame');
});

test('the panel\'s CSP and the frame\'s sandbox: only its own nonce and the two kit hashes stored for this file run', () => {
  const html = gatePanelHtml({ nonce: 'N0nce', row: ROW, gateHtml: '<p>x</p>' });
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
  assert.deepEqual(chooseResult(0, '{"outcome":"recorded","sentence":"Recorded: v2."}'), { type: 'result', done: true, sentence: 'Recorded: v2.' });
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
