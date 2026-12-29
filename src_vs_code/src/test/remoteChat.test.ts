import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  CHAT_KIND,
  CHAT_ROLE,
  requestBody,
} from '../remoteAsk';
import { RemoteChatSession, RemoteTransport } from '../remoteChatSession';
import { ServerResult } from '../teamServerApi';
import { remoteChatFor, transportFor } from '../chatRemote';
import { Timers } from '../cliChatSession';
import { TurnBudgets } from '../chatSession';
import { Vendor } from '../vendors';

/**
 * A conversation held by a server that holds no conversation.
 *
 * <p>The wire is the one `coai-mcp --ask-remote` has spoken since the Team server existed, and these
 * tests pin the shapes rather than describe them — a second dialect of one protocol is how two
 * halves become green about opposite things, which this repository has paid for once.</p>
 */

const BUDGETS: TurnBudgets = { startupMs: 30_000, turnMs: 60_000 };

/** Timers that fire at once: these tests are about what the server says, not about waiting. */
const AT_ONCE: Timers = {
  after: (_ms, run) => {
    const handle = setTimeout(run, 0);

    return () => clearTimeout(handle);
  },
};

const answered = (text: string): unknown => ({ status: 'done', answer: text, tokensIn: 10, tokensOut: 3 });

const vendor = { vendor: 'claude', model: 'claude-opus-5' };

test('a chat turn carries NO review role, which is what tells it from a review', () => {
  // Measured against the live server: `Chat` is refused outright — "'Chat' is not a review role" —
  // and an empty one is accepted. The server is right to refuse it: a role carries a prompt, a
  // threshold and a round budget, and a chat has none of those. A usage row with no role is a
  // conversation, because every review has one.
  const body = requestBody('claude', 'claude-opus-5', 'explain this', 60);

  assert.strictEqual(body['role'], CHAT_ROLE);
  assert.strictEqual(CHAT_ROLE, '', 'a chat is being sent as a review role again');
  // And it says what it IS, rather than letting an absence say it. The follow-up plan makes `kind`
  // part of the contract with `review` as the default, so a client sending neither is read as a
  // review — and the day the server requires a role for one, every chat sending a blank role and no
  // kind stops working with a message about roles. Sending it now is what makes this client the old
  // client that KEEPS working, and it costs nothing: measured against the live server on 2026-09-09,
  // a body carrying `kind` was accepted in 56 ms, exactly as one without it. (codex, the code round.)
  assert.strictEqual(body['kind'], CHAT_KIND);
  assert.strictEqual(CHAT_KIND, 'chat');
  assert.strictEqual(body['vendor'], 'claude');
  assert.strictEqual(body['model'], 'claude-opus-5');
  assert.strictEqual(body['prompt'], 'explain this');
  assert.strictEqual(body['timeoutSeconds'], 60);
});

test('the wire carries the vendor the SERVER knows, and the status the server actually sent', async () => {
  // Two things one seam answers. The vendor: a row saved before `remoteVendor` existed is called
  // `<server>-<vendor>`, and sending that id produces a 400 reading "not a vendor here" — a defect
  // this repository shipped in three releases. The status: a success arm reporting a literal 200 is
  // a fact invented at the one place the real one was in hand, and the poll loop decides on exactly
  // that field. (codex and gemini, the code round.)
  const routes: string[] = [];
  const bodies: unknown[] = [];
  const asked = async <T>(
    _url: string,
    route: string,
    attempt: { body?: unknown } = {},
  ): Promise<ServerResult<T>> => {
    routes.push(route);
    if (attempt.body !== undefined) {
      bodies.push(attempt.body);

      return { ok: true, status: 202, contract: 1, value: { id: 'review-9' } as T };
    }

    return { ok: true, status: 203, contract: 1, value: { status: 'done', answer: 'yes' } as T };
  };

  const legacy: Vendor = {
    id: 'remsoftdev-codex',
    runtime: 'remote',
    model: 'gpt-5-codex',
    enabled: true,
    plan: true,
    code: true,
    baseUrl: 'https://coai.remsoft.dev',
    executablePath: '',
    pricePerMillionIn: 0,
    pricePerMillionOut: 0,
  };
  const server = { id: 'remsoftdev', name: 'RemSoft Dev', url: 'https://coai.remsoft.dev' };

  const session = remoteChatFor(legacy, server, 'a-token', asked);
  assert.ok(session !== undefined, 'a signed-in row got no session');
  assert.deepStrictEqual(await session.send('explain this'), { ok: true, answer: 'yes' });

  assert.strictEqual(
    (bodies[0] as Record<string, unknown>)['vendor'],
    'codex',
    'the row id went to the server as a vendor name',
  );
  assert.deepStrictEqual(routes, ['api/reviews', 'api/reviews/review-9?wait=8']);

  // A transport that reports what it was told. 202 and 203 are not shapes this server sends today —
  // they are here because a literal would have swallowed either.
  const transport = transportFor('https://coai.remsoft.dev', 'a-token', asked);
  assert.strictEqual((await transport.submit({ a: 1 })).status, 202);
  assert.strictEqual((await transport.poll('review-9', 8)).status, 203);
});

test('the person retrying a failed turn carries the SAME key, which is the whole point', async () => {
  // A key minted per `send` is a key minted per ATTEMPT, and the attempt this exists for is the
  // second one. The POST arrives, the job is accepted, its answer is lost; the person presses send
  // again on the same question — and with a fresh key the server has no way to know it is the same
  // question and makes a second paid job. (codex, the code round, twice.)
  const submitted: Record<string, unknown>[] = [];
  let refuse = true;
  const transport: RemoteTransport = {
    submit: async (body) => {
      submitted.push(body);
      const failing = refuse;
      refuse = false;

      return failing
        ? { body: undefined, failure: 'the connection went away', status: 0 }
        : { body: { id: 'review-1' }, failure: '', status: 202 };
    },
    poll: async () => ({ body: answered('at last'), failure: '', status: 200 }),
    cancel: async () => undefined,
  };
  let minted = 0;
  const session = new RemoteChatSession(
    transport, vendor, BUDGETS, AT_ONCE, Date.now, () => `turn-${(minted += 1)}`,
  );

  const failed = await session.send('explain this');
  assert.ok(!failed.ok, 'the first attempt was supposed to fail');
  const answeredTurn = await session.send('explain this');
  assert.ok(answeredTurn.ok);

  assert.strictEqual(submitted.length, 2);
  assert.strictEqual(
    submitted[1]?.['idempotencyKey'],
    submitted[0]?.['idempotencyKey'],
    'the retry minted a new key, so the server would have made a second paid job',
  );
  assert.strictEqual(minted, 1, 'only the first attempt needed a key');
});
