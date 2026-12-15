import * as assert from 'node:assert/strict';
import * as vscode from 'vscode';

import { WebviewDriver } from './webviewDriver';
import { activated } from './hostHelpers';

/**
 * TYPING IN THE REAL SETTINGS WEBVIEW (research/PLAN_typing_keeps_the_text.md): the report that started it — text typed into a prompt preset vanishes and
 * returns — played out with real key events in the real page.
 *
 * <p><b>How a webview is reached.</b> The extension-host API cannot press a key in a webview; the editor is Electron, and its remote-debugging port can.
 * The launcher (`scripts/run-host.mjs`, a third launch) starts the editor with `--remote-debugging-port` and names the port in
 * `COAI_HOST_DEBUG_PORT`; `webviewDriver.ts` finds the Settings document through it and presses keys with `Input.dispatchKeyEvent`.</p>
 *
 * <p><b>What it does.</b> One preset is saved. Its box is focused for 31 s (the old hold ended at 30). Then text is typed in pieces with pauses of
 * 400 ms, so that the 300 ms settled write lands between the pieces — the moment the old build repainted with the saved text. The box is read every
 * 100 ms: it must at no time hold less than was typed. After the last piece another preset is changed from outside, which forces a real paint once the
 * typing has stopped, and the box, the saved setting and the focus are checked.</p>
 *
 * <p><b>What it cannot prove.</b> An input method, a paste, another Chromium. It runs only where a real editor can: CI's `extension · a real editor`.</p>
 */

export const TYPING_LAUNCH = 'COAI_HOST_TYPING';
export const DEBUG_PORT = 'COAI_HOST_DEBUG_PORT';

const MAIN = 'host-typing-main';
const OTHER = 'host-typing-other';
const START = 'The prompt.';
const BOX = `div[data-chp-id="${MAIN}"] textarea[data-chp-field="text"]`;
const OTHER_BOX = `div[data-chp-id="${OTHER}"] textarea[data-chp-field="text"]`;
const PIECES = ['First sentence here. ', 'A second one follows. ', 'Then a third, a little longer. ', 'Fourth. ', 'And a fifth sentence to type. ',
  'Sixth. ', 'The seventh is the last but one. ', 'Done.'];

const config = (): vscode.WorkspaceConfiguration => vscode.workspace.getConfiguration('coai');
const wait = (ms: number): Promise<void> => new Promise((wake) => setTimeout(wake, ms));

interface BoxState {
  readonly value: string;
  readonly focused: boolean;
  readonly start: number;
  readonly end: number;
}

/** What the box holds and whether the person is in it, read in the page. */
const readBox = (driver: WebviewDriver, box = BOX): Promise<BoxState | null> => driver.evaluate<BoxState | null>(BOX,
  `(() => { const b = document.querySelector(${JSON.stringify(box)}); return b ? { value: b.value, focused: document.activeElement === b, start: b.selectionStart, end: b.selectionEnd } : null; })()`);

/** The text the saved prompt holds in the user layer. */
function saved(id: string): string | undefined {
  const rows = config().inspect('chatPromptPresets')?.globalValue;
  const row = (Array.isArray(rows) ? rows : []).find((one: unknown) => typeof one === 'object' && one !== null && (one as Record<string, unknown>)['id'] === id);

  return row === undefined ? undefined : String((row as Record<string, unknown>)['text']);
}

async function until(ready: () => Promise<boolean>, what: string, ms: number): Promise<void> {
  const deadline = Date.now() + ms;
  while (!(await ready())) {
    assert.ok(Date.now() < deadline, `${what} (waited ${Math.round(ms / 1000)}s)`);
    await wait(200);
  }
}

/** One piece typed as keys; if the box did not grow, as one insertion — and which road worked is said. */
async function typePiece(driver: WebviewDriver, piece: string, before: string, road: { insert: boolean }): Promise<void> {
  await driver.type(BOX, piece, road.insert);
  const grew = async (): Promise<boolean> => ((await readBox(driver))?.value.length ?? 0) >= before.length + piece.length;
  const deadline = Date.now() + 3000;
  while (!(await grew()) && Date.now() < deadline) {
    await wait(100);
  }
  if (!(await grew()) && !road.insert) {
    road.insert = true;
    await driver.type(BOX, piece, true);
    console.log('  typing: key events reached nothing; the text was inserted instead');
  }
}

/** Types the pieces with pauses, reading the box every 100 ms; the box may never hold less than was typed. */
async function typeAcross(driver: WebviewDriver): Promise<string> {
  const road = { insert: false };
  const timeline: string[] = [];
  let typed = START;
  for (const piece of PIECES) {
    const before = typed;
    typed += piece;
    await typePiece(driver, piece, before, road);
    for (let sample = 0; sample < 4; sample += 1) {
      await wait(100);
      const now = await readBox(driver);
      timeline.push(`${now?.value.length ?? 'no box'}/${typed.length}${now?.focused === true ? '' : ' unfocused'}`);
      assert.ok(now !== null && now.value === typed,
        `the box did not hold what was typed. Expected ${JSON.stringify(typed)}, the page shows ${JSON.stringify(now?.value)} (focused: ${String(now?.focused)}). Samples so far: ${timeline.join(', ')}`);
    }
  }
  console.log(`  typing: ${PIECES.length} pieces, road ${road.insert ? 'insertText' : 'key events'}, samples ${timeline.join(' ')}`);

  return typed;
}

export async function typingInTheRealSettingsPage(): Promise<void> {
  const port = Number(process.env[DEBUG_PORT]);
  assert.ok(Number.isInteger(port) && port > 0, `${DEBUG_PORT} names no port: the launcher did not start the editor with a debugging port`);
  const extension = vscode.extensions.getExtension('remsoftdev.connect-other-ais');
  assert.ok(extension !== undefined, 'the extension under test is not installed in this host');
  await activated(extension);
  const before = config().inspect('chatPromptPresets')?.globalValue;
  const driver = await WebviewDriver.open(port);
  try {
    await config().update('chatPromptPresets', [{ id: MAIN, name: 'Typing', text: START, main: true }, { id: OTHER, name: 'Other', text: 'Another.' }], vscode.ConfigurationTarget.Global);
    await vscode.commands.executeCommand('coai.openSettings', 'chat');
    await until(async () => (await readBoxSafely(driver)) !== null, `the Settings page never drew the box of the preset (${BOX})`, 120_000);

    await driver.evaluate(BOX, `(() => { const b = document.querySelector(${JSON.stringify(BOX)}); b.focus(); b.setSelectionRange(b.value.length, b.value.length); return true; })()`);
    const focused = await readBox(driver);
    console.log(`  focus: in the box ${String(focused?.focused)}`);
    assert.equal(focused?.focused, true, 'the box could not be focused in the page');
    await wait(31_000);
    const after = await readBox(driver);
    assert.equal(after?.focused, true, 'after 31 s of focus nobody typed in, the box is no longer the focused control: a repaint took the focus and did not give it back');

    const typed = await typeAcross(driver);
    await finish(driver, typed);
  } finally {
    driver.close();
    await config().update('chatPromptPresets', before, vscode.ConfigurationTarget.Global);
  }
}

/** The box, or null while the page is not there (a document being drawn answers nothing). */
async function readBoxSafely(driver: WebviewDriver): Promise<BoxState | null> {
  try {
    return await readBox(driver);
  } catch {
    return null;
  }
}

/** Typing has stopped: an outside edit forces a paint, and then the box, the setting and the focus must be right. */
async function finish(driver: WebviewDriver, typed: string): Promise<void> {
  await until(async () => saved(MAIN) === typed, `the saved prompt never became what was typed (it holds ${JSON.stringify(saved(MAIN))})`, 15_000);
  const rows = config().inspect('chatPromptPresets')?.globalValue;
  assert.ok(Array.isArray(rows), 'the presets setting vanished');
  await config().update('chatPromptPresets', rows.map((row: Record<string, unknown>) => (row['id'] === OTHER ? { ...row, text: 'Changed from outside.' } : row)), vscode.ConfigurationTarget.Global);

  await until(async () => (await readBoxSafely(driver)) !== null
    && (await driver.evaluate<string>(BOX, `document.querySelector(${JSON.stringify(OTHER_BOX)}).value`).catch(() => '')) === 'Changed from outside.',
  'the outside edit never appeared in the page after the typing stopped', 30_000);
  const end = await readBox(driver);
  assert.equal(end?.value, typed, 'the paint after the typing put other text in the box');
  assert.equal(saved(MAIN), typed, 'the saved prompt is not what was typed');
  assert.equal(end?.focused, true, 'after the paint the person is no longer in the box they were typing in');
  assert.deepEqual([end?.start, end?.end], [typed.length, typed.length], 'after the paint the caret is not where it was');
}
