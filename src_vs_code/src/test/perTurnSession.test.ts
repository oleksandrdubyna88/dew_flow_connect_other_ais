import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { CliChatSession, Timers } from '../cliChatSession';
import { ProcessHandle } from '../processLauncher';
import { TurnBudgets } from '../chatSession';
import { codexAdapter } from '../codexAdapter';
import { ChatAdapter } from '../chatAdapter';

/**
 * A conversation held by a vendor that keeps no process.
 *
 * <p>`codex` answers one question per process: the prompt goes in on stdin, the stream is closed,
 * the answer arrives, the process exits. The conversation is not in the pipe — it is in the
 * vendor's own store, and the next turn resumes it by id.</p>
 *
 * <p><b>Which inverts the rule this session was built on.</b> For `agy` and `claude`, a child that
 * exits has taken the conversation with it and the next answer must say so. For `codex`, a child
 * that exits has finished a turn, and saying so under every single answer would be a lie repeated
 * once per question. That inversion is the most likely place for the adapter seam to go wrong,
 * which is why it has a file of its own.</p>
 */

const BUDGETS: TurnBudgets = { startupMs: 30_000, turnMs: 180_000 };

/**
 * Let the queue start the turn.
 *
 * <p>`send` chains onto the previous turn's settlement, so the process is launched a microtask
 * later — the same reason `cliChatSession.test.ts` has a `flush` of its own. A test that pokes the
 * child before that tick is poking a child that does not exist yet.</p>
 */
const flush = (): Promise<void> => new Promise((resolve) => setImmediate(resolve));

/** Timers that never fire: these tests are about what the process says, not about running out. */
const NEVER: Timers = { after: () => () => undefined };

interface FakeTurn {
  readonly handle: ProcessHandle;
  readonly resume: string;
  readonly prompt: string;
  say(line: string): void;
  exit(): void;
  exitWith(code: number): void;
}

/**
 * One process per turn, recorded.
 *
 * <p>The real launcher replays what a child said before anybody subscribed, and so does this: a
 * per-turn child can print its whole answer and exit before the session's next line runs.</p>
 */
function perTurnLauncher(): { start: (resume: string) => ProcessHandle; turns: FakeTurn[] } {
  const turns: FakeTurn[] = [];

  const start = (resume: string): ProcessHandle => {
    let lines: ((line: string) => void)[] = [];
    let exits: ((code: number) => void)[] = [];
    let exitCode = 0;
    const held: string[] = [];
    let opened = false;
    let exited = false;
    const turn: { resume: string; prompt: string } = { resume, prompt: '' };

    const handle: ProcessHandle = {
      pid: 4242,
      // Both, because this launcher drives both shapes: a per-turn child is written to and CLOSED,
      // a persistent one is written a line at a time down a pipe that stays open.
      writeLine: (line: string) => {
        turn.prompt = line;

        return true;
      },
      writeAndEnd: (text: string) => {
        turn.prompt = text;

        return true;
      },
      onStdout: () => () => undefined,
      onLine: (listener) => {
        opened = true;
        lines = [...lines, listener];
        for (const line of held.splice(0, held.length)) {
          listener(line);
        }

        return () => {
          lines = lines.filter((known) => known !== listener);
        };
      },
      onExit: (listener) => {
        if (exited) {
          listener(exitCode);

          return;
        }
        exits = [...exits, (code: number) => listener(code)];
      },
      onError: () => undefined,
      stderrTail: () => '',
      kill: () => undefined,
      terminate: () => Promise.resolve({ clean: true }),
    };

    turns.push({
      handle,
      get resume() {
        return turn.resume;
      },
      get prompt() {
        return turn.prompt;
      },
      say: (line: string) => {
        if (opened) {
          for (const listener of lines) {
            listener(line);
          }
        } else {
          held.push(line);
        }
      },
      exit: () => {
        exited = true;
        for (const fire of exits.splice(0, exits.length)) {
          fire(0);
        }
      },
      exitWith: (code: number) => {
        exited = true;
        exitCode = code;
        for (const fire of exits.splice(0, exits.length)) {
          fire(code);
        }
      },
    });

    return handle;
  };

  return { start, turns };
}

const started = (id: string): string => JSON.stringify({ type: 'thread.started', thread_id: id });
const answered = (said: string): string =>
  JSON.stringify({ type: 'item.completed', item: { id: 'item_0', type: 'agent_message', text: said } });

/**
 * The other shape difference, and the one no unit test would have found.
 *
 * <p>`agy` prints `init` the moment it starts. `claude` prints NOTHING until a turn arrives — given
 * an empty stdin it exits without a word. Both speak NDJSON down a pipe and differ only in who
 * speaks first, so a session that waits for readiness before sending anything waits out its whole
 * startup budget against `claude` and then reports a CLI that never started, for a CLI that was
 * working perfectly and had not been spoken to. Measured by the live check; pinned here.
 */

const SILENT_UNTIL_ASKED: ChatAdapter = {
  shape: 'persistent',
  announces: false,
  cumulative: false,
  argv: () => [],
  encode: (turn) => turn,
  classify: (line) => (line.length > 0 ? { kind: 'answer', text: line } : { kind: 'nothing' }),
};

test('a vendor that announces nothing is asked at once, not waited out', async () => {
  // The timers here NEVER fire, so a session that waited for a ready event would never resolve —
  // which is exactly what a sixty-second startup budget looked like against the real CLI.
  const launcher = perTurnLauncher();
  const session = new CliChatSession(launcher.start, BUDGETS, NEVER, SILENT_UNTIL_ASKED);

  const turn = session.send('go');
  await flush();
  launcher.turns[0]!.say('the answer, with no init before it');

  assert.deepStrictEqual(await turn, { ok: true, answer: 'the answer, with no init before it' });
});

test('a thread that WAS named survives a failed turn, and the next one resumes it', async () => {
  const launcher = perTurnLauncher();
  const session = new CliChatSession(launcher.start, BUDGETS, NEVER, codexAdapter);

  const first = session.send('first');
  await flush();
  launcher.turns[0]!.say(started('thread-1'));
  launcher.turns[0]!.say(JSON.stringify({ type: 'turn.failed', message: 'the model gave up' }));
  launcher.turns[0]!.exit();
  assert.ok(!(await first).ok);

  const second = session.send('second');
  await flush();
  launcher.turns[1]!.say(answered('carrying on'));
  launcher.turns[1]!.exit();

  const result = await second;
  assert.ok(result.ok);
  assert.strictEqual(result.contextLost, undefined, 'a thread that was still there was called lost');
  assert.strictEqual(launcher.turns[1]!.resume, 'thread-1');
});

test('a thread that cannot be resumed is dropped, rather than failing every turn after it', async () => {
  // A stored session can go: the vendor prunes it, a machine is re-imaged, a version changes its
  // format. Retrying the same dead id forever turns one bad turn into a conversation that can never
  // answer again. One turn is lost, the thread with it, and the next question starts a new one and
  // says so. (gemini, the code round.)
  const launcher = perTurnLauncher();
  const session = new CliChatSession(launcher.start, BUDGETS, NEVER, codexAdapter);

  const first = session.send('first');
  await flush();
  launcher.turns[0]!.say(started('thread-1'));
  launcher.turns[0]!.say(answered('one'));
  launcher.turns[0]!.exit();
  await first;

  // The resume fails: no thread, no answer, a non-zero exit — the shape of a session that is gone.
  const second = session.send('second');
  await flush();
  assert.strictEqual(launcher.turns[1]!.resume, 'thread-1', 'it did not even try to resume');
  launcher.turns[1]!.exitWith(1);
  assert.ok(!(await second).ok);

  const third = session.send('third');
  await flush();
  assert.strictEqual(launcher.turns[2]!.resume, '', 'it tried the dead thread again');
  launcher.turns[2]!.say(started('thread-2'));
  launcher.turns[2]!.say(answered('a fresh start'));
  launcher.turns[2]!.exit();

  const result = await third;
  assert.ok(result.ok);
  assert.strictEqual(result.contextLost, true, 'the new conversation did not say it was new');
});
