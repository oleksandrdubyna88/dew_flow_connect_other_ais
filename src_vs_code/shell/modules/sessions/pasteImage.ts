import * as vscode from 'vscode';
import { CLIPBOARD_CHARS, CLIPBOARD_MS, clipboardAnswer, clipboardRun, NOT_SUPPORTED, UNREADABLE, type ClipboardAnswer } from '../../../src/clipboardImage';
import type { CredsMcpClient } from '../../../src/credsMcpClient';
import { notify } from '../../../src/notify';
import { pasteImageInto, type PasteDeps, type PasteTerminal } from '../../../src/pasteImage';
import type { SavedRecords } from '../../../src/sessionRecords';
import type { SessionsController } from '../../../src/sessionsController';
import { runShort, type LocalHere, type LocalPort } from '../../../src/sessionsLocal';

/** The editor's half of "Paste image into Claude session" (issue #1187): the active terminal, the clipboard program and the one notice. The order and the checks are `src/pasteImage.ts`. */

/** What it needs of the window of the sessions module. */
export interface PasteWindow {
  readonly client: CredsMcpClient;
  readonly controller: SessionsController;
  readonly records: SavedRecords;
  readonly local: LocalPort;
  readonly here: LocalHere;
}

/** The image on the clipboard of the computer this extension host runs on. */
async function clipboard(here: LocalHere): Promise<ClipboardAnswer> {
  const run = clipboardRun(here.window);
  if (run === undefined) {
    return { kind: 'none', sentence: NOT_SUPPORTED };
  }
  const got = await runShort(run.file, run.args, { input: '', ms: CLIPBOARD_MS, chars: CLIPBOARD_CHARS });

  return got.code === 0 ? clipboardAnswer(got.stdout) : { kind: 'none', sentence: UNREADABLE };
}

const depsOf = (open: PasteWindow): PasteDeps => ({
  active: () => vscode.window.activeTerminal as PasteTerminal | undefined,
  isOpen: (terminal) => vscode.window.terminals.some((one) => one === terminal && one.exitStatus === undefined),
  here: open.here,
  records: () => open.records.list(),
  local: open.local,
  creds: {
    read: async () => {
      open.controller.refresh();
      await open.controller.items();

      return open.controller.readFailure() === undefined;
    },
    sessions: () => open.controller.titledSessions(),
    hosts: () => open.controller.hostChoices(),
    addressOf: (id) => open.controller.hostAddress(id),
    takesImages: () => open.client.takesImages(),
    port: open.client,
  },
  clipboard: () => clipboard(open.here),
});

/** One press at a time: a second one could paste a second image into another terminal while the first still waits for creds. */
let running = false;

const BUSY = 'An image is being sent already. Wait for it, or answer the dialog in creds.';

/** Runs one press and says why nothing was pasted; an image that was pasted is seen in Claude's input. */
export async function pasteImage(open: PasteWindow): Promise<void> {
  if (running) {
    refused(BUSY);

    return;
  }
  running = true;
  try {
    const sentence = await vscode.window.withProgress({ location: vscode.ProgressLocation.Window, title: 'Sending the image to the session…' }, () => pasteImageInto(depsOf(open)));
    if (sentence !== undefined) {
      refused(sentence);
    }
  } finally {
    running = false;
  }
}

/** The one notice of an image that was not pasted. */
function refused(sentence: string): void {
  void notify({ as: 'warning', class: 'refusal', source: 'sessions', code: 'sessions-image-not-pasted', title: 'No image was pasted.', shown: sentence });
}
