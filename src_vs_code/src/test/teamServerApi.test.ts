import '../../scripts/inRunFolder.cjs';
import * as assert from 'node:assert';
import { test } from 'node:test';
import { response } from './responseFixture';
import {
  createSession,
  fetchClientConfig,
} from '../teamServerApi';

/** A `fetch` that answers what the test says, and records what it was asked. */
function stub(
  answer: (url: string, init: RequestInit) => { status: number; body: string; headers?: Record<string, string> } | Promise<never>,
): typeof fetch & { seen: { url: string; init: RequestInit }[] } {
  const seen: { url: string; init: RequestInit }[] = [];
  const impl = (async (input: unknown, init: RequestInit = {}) => {
    const url = String(input);
    seen.push({ url, init });
    const result = await answer(url, init);

    // The real constructor: `ok` is DERIVED from the status here rather than computed by the stub,
    // which is one fewer thing a fixture can get wrong.
    return response({ status: result.status, body: result.body, headers: result.headers ?? {} });
  }) as typeof fetch & { seen: typeof seen };
  impl.seen = seen;

  return impl;
}

test('a server asking for a Graph scope is refused, and told why', async () => {
  // The plan round's most serious finding: a person adds a server by typing a URL, and without this
  // a hostile one could name any resource and have the extension mint a token for it.
  const result = await fetchClientConfig(
    'https://s',
    stub(() => ({
      status: 200,
      body: JSON.stringify({ microsoftScope: 'https://graph.microsoft.com/Mail.Read', providers: ['microsoft'] }),
    })),
  );

  assert.strictEqual(result.ok, false);
  assert.ok(result.ok === false && result.message.includes('coai.access'));
});

/**
 * The seam that shipped broken in 0.31.1, and the reason this assertion is here rather than one
 * about the body.
 *
 * <p>The extension posted the identity token as `{ token }` in the BODY. The server authorises
 * `/api/session` from the Authorization header ALONE — `Auth.Bearer` reads
 * `Request.Headers.Authorization` and nothing on that server ever reads the body — so every
 * sign-in was answered `401` with an empty body in half a millisecond, without the JWT handler
 * running at all. Observed on `coai.remsoft.dev`: a 2114-byte JSON body, no
 * `JwtBearerHandler` line, `401 0 null 0.6838ms`.</p>
 *
 * <p>Both halves had tests. The server's posts a header and a null body; this file's asserted the
 * token was in the body. Two green suites, contradictory expectations, and nothing crossing
 * between them.</p>
 */
test('the identity token is minted through the Authorization header, which is the only place the server reads it', async () => {
  const fetchImpl = stub(() => ({
    status: 200,
    body: JSON.stringify({ token: 't', expiresUtc: '2026-10-01T00:00:00Z', email: 'a@b.c' }),
  }));

  await createSession('https://s', 'idp-token', fetchImpl);

  // `new Headers(...)` rather than `init.headers as Record<string, string>`: the doctrine's DoD
  // forbids an `as` cast standing in for a real type, and `HeadersInit` is a union of three shapes
  // — a cast to one of them is a promise about `ask`'s internals that would come due silently the
  // day it passes a `Headers` instead. This reads whichever shape it is. (The neighbouring catalog
  // test still casts; left as found rather than rewritten in a hotfix.)
  const sent = fetchImpl.seen[0];
  assert.strictEqual(new Headers(sent?.init.headers).get('Authorization'), 'Bearer idp-token');
  assert.strictEqual(
    sent?.init.body,
    undefined,
    'the server reads no body on this route, and a bearer token in one is a bearer token in a log',
  );
});
