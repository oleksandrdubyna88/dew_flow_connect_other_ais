import '../../scripts/inRunFolder.cjs';
import * as assert from 'node:assert';
import { readFileSync, rmSync, statSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';
import { response } from './responseFixture';
import {
  AuthHost,
  SignedIn,
  StateStore,
  reconcile,
  signIn,
  signOut,
  signedInKey,
  trustedKey,
  writeToken,
} from '../teamServerAuth';
import { TeamServer, tokenFileName } from '../teamServers';
import { ownedTemp } from './ownedTemp';

const SERVER: TeamServer = { id: 'remsoft-dev', name: 'RemSoft Dev', url: 'https://coai.example.com/' };

function store(seed: Record<string, unknown> = {}): StateStore & { readonly all: Record<string, unknown> } {
  const all: Record<string, unknown> = { ...seed };

  return {
    all,
    get<T>(key: string): T | undefined {
      return all[key] as T | undefined;
    },
    async update(key: string, value: unknown): Promise<void> {
      if (value === undefined) {
        delete all[key];
      } else {
        all[key] = value;
      }
    },
  };
}

const GOOD_SCOPE = 'api://c0a1b2d3-1111-2222-3333-444455556666/coai.access';

/** A server that says the right things: an acceptable scope, then a session. */
function serverThatWorks(): typeof fetch & { seen: string[] } {
  const seen: string[] = [];
  const impl = (async (input: unknown, init: RequestInit = {}) => {
    const url = String(input);
    seen.push(`${init.method ?? 'GET'} ${url}`);
    const body = url.endsWith('/api/client-config')
      ? JSON.stringify({ microsoftScope: GOOD_SCOPE, providers: ['microsoft'] })
      : JSON.stringify({ token: 'server-token', expiresUtc: '2027-01-01T00:00:00Z', email: 'a@b.c' });

    return response({ status: 200, body: body });
  }) as typeof fetch & { seen: string[] };
  impl.seen = seen;

  return impl;
}

function host(
  dataDir: string,
  state: StateStore,
  said: string[] = [],
  fetchImpl: typeof fetch = serverThatWorks(),
): AuthHost {
  return {
    dataDir,
    state,
    fetchImpl,
    getSession: async () => 'idp-token',
    confirmApplication: async () => true,
    say: (m) => said.push(m),
  };
}

test('a token lands exactly where the MCP shim will look for it', async () => {
  const dir = ownedTemp('coai-auth');
  try {
    await writeToken(dir, SERVER.url, 'the-token');

    // The path both sides derive independently. `shared/team-server-url-vectors.json` is what keeps
    // them agreeing; this asserts the writer actually uses it.
    const path = join(dir, 'servers', tokenFileName(SERVER.url));
    assert.strictEqual(readFileSync(path, 'utf8'), 'the-token');
    assert.strictEqual(tokenFileName(SERVER.url), '0ac377feb52b33a9.token');
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

test('the token file is readable by its owner and nobody else', async (t) => {
  if (process.platform === 'win32') {
    // The Unix mode API does not apply; the profile directory is already ACL-protected.
    t.skip('POSIX modes only');

    return;
  }

  const dir = ownedTemp('coai-auth');
  try {
    await writeToken(dir, SERVER.url, 'first');
    // Written TWICE on purpose: `mode` on writeFile only applies when the file is created, so a
    // token replacing an older one would otherwise keep whatever mode that one had.
    await writeToken(dir, SERVER.url, 'second');

    const mode = statSync(join(dir, 'servers', tokenFileName(SERVER.url))).mode & 0o777;
    assert.strictEqual(mode, 0o600, `a bearer token any local user can read is a login they can take`);
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

test('refusing the application mints nothing at all', async () => {
  const dir = ownedTemp('coai-auth');
  try {
    let minted = 0;
    const refusing: AuthHost = {
      ...host(dir, store()),
      confirmApplication: async () => false,
      getSession: async () => {
        minted += 1;

        return 'idp-token';
      },
    };

    const result = await signIn(SERVER, refusing);

    assert.strictEqual(result.ok, false);
    assert.strictEqual(minted, 0, 'a refused application must never reach the identity provider');
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

test('a renewal for an application nobody approved is REFUSED, not minted silently', async () => {
  // The hole this closes: the confirmation was guarded on `interactive`, so a background renewal
  // skipped it entirely. A server that changed its advertised scope would have had a Microsoft
  // token minted for the new application and posted to it, with nobody ever seeing it. Caught on
  // the code round.
  const dir = ownedTemp('coai-auth');
  try {
    const state = store({
      [signedInKey(SERVER.id)]: { email: 'a@b.c', expiresUtc: '2026-09-06T13:00:00Z' } satisfies SignedIn,
      // Approved a DIFFERENT application than the server now advertises.
      [trustedKey(SERVER.id)]: '00000000-0000-0000-0000-000000000000',
    });
    let minted = 0;
    const spy: AuthHost = {
      ...host(dir, state),
      getSession: async () => {
        minted += 1;

        return 'idp-token';
      },
    };

    const done = await reconcile(SERVER, spy, Date.parse('2026-09-06T12:00:00Z'));

    assert.ok(done.problem.length > 0, 'a refusal is a sentence the row can show');
    assert.strictEqual(minted, 0, 'nothing may be minted for an application nobody has seen');
    assert.ok(done.problem.includes('different Microsoft application'));
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

test('a bearer token cannot travel over plain http, whatever the call', async () => {
  // The check used to live only in the client-config call, so a server URL edited to plain http
  // after signing in would have had the catalog and usage calls carry the token in the clear. Two
  // reviewers found it; it now lives on the one road in.
  const dir = ownedTemp('coai-auth');
  try {
    let sent = 0;
    const counting = (async () => {
      sent += 1;

      return response({ status: 200, body: '{}' });
    }) as typeof fetch;
    const insecure = { ...SERVER, url: 'http://coai.example.com' };

    const result = await signOut(insecure, host(dir, store(), [], counting), 'a-token');

    assert.strictEqual(sent, 0, 'nothing may be sent to a plain-http host');
    assert.ok(result.ok === false || result.ok === true, 'and it must not throw');
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});
