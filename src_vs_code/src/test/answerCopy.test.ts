import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  blockToCopy,
} from '../answerCopy';
import { chatCommandOf } from '../chatMessages';
import { chatMessagesHtml } from '../chatPage';
import { textCopier, type CopyPorts, type Said } from '../copyText';

/**
 * THE SEAM: a control the page drew, pressed, arriving at a clipboard.
 *
 * <p>Everything between is exercised for real — the markup `chatMessagesHtml` produces, the message
 * the page's listener would post from it, the parser that decides whether to obey it, and the
 * decision that resolves the position against the host's own stored markdown. The only things stood
 * in for are the clipboard and the status bar, which is the whole reason the decision lives in a
 * module with no `vscode` in it.</p>
 *
 * <p><b>Why it is not enough to ask `answerBlocks` what block N is.</b> That proves the enumerator
 * and nothing else: the hook could fail to forward, the parser could refuse the message, the write
 * could never happen, and a test built that way would stay green while nothing ever reached the
 * clipboard. Two vendors raised that independently on the plan round, which is what moved this test
 * from the enumerator up to here.</p>
 */

const FENCE = '```';

/** A clipboard and a status bar that only remember what they were handed. */
function ports(): { ports: CopyPorts; wrote: string[]; said: string[] } {
  const wrote: string[] = [];
  const said: string[] = [];
  const nothing: Said = { dispose: () => undefined };

  return {
    wrote,
    said,
    ports: {
      writeText: (text) => {
        wrote.push(text);

        return Promise.resolve();
      },
      say: (message) => {
        said.push(message);

        return nothing;
      },
    },
  };
}

/** Every control the page drew, as the coordinates its listener would post. */
function controls(html: string): { index: number; block: number; sig: string }[] {
  return [...html.matchAll(/data-block="(\d+)" data-at="(\d+)" data-sig="([^"]+)"/g)].map((match) => ({
    block: Number(match[1]),
    index: Number(match[2]),
    sig: String(match[3]),
  }));
}

/** The whole way across: the coordinate the page would post, resolved and written. */
async function press(
  answer: string,
  control: { index: number; block: number; sig: string },
  ports_: CopyPorts,
): Promise<void> {
  // Through the PARSER, exactly as the host receives it — a message it refuses never reaches a
  // clipboard, and that refusal is part of what this asserts.
  const command = chatCommandOf({
    type: 'command', command: 'copyBlock',
    index: control.index, block: control.block, sig: control.sig,
  });
  assert.equal(command.kind, 'copyBlock', 'the parser refused a message the page itself produced');
  assert.ok(command.kind === 'copyBlock');

  // The PARSED fields, never the raw ones. Resolving with what the page sent would let a parser that
  // answered `block: 0` for every message pass this test while the shipped host copied block 0 for
  // every control. (codex, the code round — and it was doing exactly that.)
  assert.deepEqual(
    { index: command.index, block: command.block, sig: command.sig },
    control,
    'the parser changed the coordinate the page posted',
  );
  await textCopier(ports_).copy(() => blockToCopy(answer, command.block, command.sig));
}

test('the control the page rendered for a block copies that block and no other', async () => {
  const answer = [
    'Before.',
    '',
    `${FENCE}ts`,
    'const first = 1;',
    FENCE,
    '',
    '> a quoted line',
    '',
    '- an item:',
    '',
    `  ${FENCE}sh`,
    '  echo nested',
    `  ${FENCE}`,
    '',
    `${FENCE}reply`,
    'Send this onward.',
    FENCE,
  ].join('\n');

  const html = chatMessagesHtml([{ role: 'you', text: 'ask' }, { role: 'model', text: answer }]);
  const drawn = controls(html);

  // Every control belongs to message 1 — the person's message at 0 is not rendered by this path.
  assert.deepEqual(drawn.map((one) => one.index), [1, 1, 1, 1], 'a control names the wrong message');
  assert.deepEqual(drawn.map((one) => one.block), [0, 1, 2, 3], 'the controls are not numbered in order');

  // HAND-WRITTEN, never the same array indexed twice: expectations derived from the thing under test
  // pass under any consistent-but-wrong numbering, which is exactly the defect being guarded.
  const expected = ['const first = 1;', 'a quoted line', 'echo nested', 'Send this onward.'];

  for (let at = 0; at < drawn.length; at += 1) {
    const kit = ports();
     
    await press(answer, drawn[at]!, kit.ports);
    assert.deepEqual(kit.wrote, [expected[at]], `the control for block ${at} copied the wrong text`);
  }
});
