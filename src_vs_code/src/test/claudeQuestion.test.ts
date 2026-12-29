import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { lastAsked } from '../claudeQuestion';
import {
  WaitingSession,
  waitingIn,
} from '../claudeSessions';

/**
 * Taking the question Claude Code is asking, off its own session file.
 *
 * <p>The fixtures are the shape a real file has, measured against one on this machine rather than
 * imagined: an assistant row whose `message.content` carries a `tool_use` named `AskUserQuestion`,
 * and a later row whose `tool_result` names that `tool_use_id`.</p>
 */

const asks = (id: string, questions: unknown, extra: Record<string, unknown> = {}): string => JSON.stringify({
  type: 'assistant',
  sessionId: 'session-1',
  timestamp: '2026-09-11T18:00:00.000Z',
  message: { content: [{ type: 'tool_use', id, name: 'AskUserQuestion', input: { questions } }] },
  ...extra,
});

/**
 * A question the person INTERRUPTED rather than answered.
 *
 * <p>The shape is off the operator's own session file, beside a real answer in the same
 * conversation: `is_error: true`, and a body saying the tool use was rejected. Claude Code writes it
 * exactly as it writes an answer, and the question stays open in front of the person — widget,
 * Submit button and all.</p>
 */
const interrupted = (id: string): string => JSON.stringify({
  type: 'user',
  message: {
    content: [{
      type: 'tool_result',
      tool_use_id: id,
      is_error: true,
      content: "The user doesn't want to proceed with this tool use. The tool use was rejected"
        + ' (eg. if it was a file edit, the new_string was NOT written to the file).'
        + ' STOP what you are doing and wait for the user to tell you how to proceed.',
    }],
  },
  toolUseResult: 'User rejected tool use',
});

const answers = (id: string): string => JSON.stringify({
  type: 'user',
  message: { content: [{ type: 'tool_result', tool_use_id: id, content: 'the answer' }] },
});

const ONE = [{
  header: 'Scope',
  question: 'How far should this go?',
  multiSelect: false,
  options: [
    { label: 'All of it', description: 'every part in one pass' },
    { label: 'Just the first', description: 'and stop' },
  ],
}];

const session = (file: string, answered: boolean, at = '2026-09-11T18:00:00.000Z', title = ''): WaitingSession => ({
  file,
  asked: { id: file, questions: ONE, answered, sessionId: file, at, names: { latest: title, former: [] } },
});

test('one session waiting is the answer; two is a refusal, never a pick', () => {
  assert.deepStrictEqual(waitingIn([session('a', false)]).kind, 'one');
  // The host cannot see into Claude Code's webview, so it cannot tell which tab is being looked at.
  // A plausible guess here delivers somebody else's question, silently.
  assert.deepStrictEqual(waitingIn([session('a', false), session('b', false)]).kind, 'several');
});

test('ONE waiting session is not handed to a tab that names a different conversation', () => {
  // Probed on the operator's machine with their question on screen: asked for `sampleApp DB запись
  // в c...` and handed `Подключение к sampleApp DB`, because that was the only unanswered question
  // anywhere. The title was consulted only to break a TIE — which is backwards, because a tie is
  // where a wrong pick is at least suspected and a single candidate is where nobody would ever know.
  const other = session('a', false, '2026-09-11T10:00:00.000Z', 'Подключение к sampleApp DB');

  assert.strictEqual(waitingIn([other], 'sampleApp DB запись в c...').kind, 'elsewhere',
    'the only waiting session was handed to a tab showing a different conversation');

  // Its own tab still gets it, shortened title and all.
  assert.strictEqual(waitingIn([other], 'Подключение к sampleApp...').kind, 'one');
  // And with no tab at all, a lone waiting session is still the answer — nothing contradicts it.
  assert.strictEqual(waitingIn([other]).kind, 'one');
});

test('among MANY questions, the one taken is the newest still open — an interruption included', () => {
  // A session holds many questions, and the operator asked which one this takes. The newest still
  // OPEN, never simply the newest: a question can be left open while the conversation goes on
  // around it, and taking the last one reported "already answered" while the first sat on screen.
  // An interrupted question is open, which is the whole of the fix above.
  const TWO = [{ header: 'Colour', question: 'Красный или синий?', multiSelect: false, options: [] }];

  const found = lastAsked([
    asks('a', ONE), answers('a'),          // settled, and long ago
    asks('b', TWO), interrupted('b'),      // interrupted — still in front of the person
    asks('c', ONE), answers('c'),          // settled after it, which used to hide the one above
  ]);

  assert.strictEqual(found.kind, 'asked');
  assert.strictEqual(found.kind === 'asked' ? found.set.id : '', 'b',
    'a settled question asked later hid the one the person is still looking at');
  assert.strictEqual(found.kind === 'asked' ? found.set.answered : true, false);
});
