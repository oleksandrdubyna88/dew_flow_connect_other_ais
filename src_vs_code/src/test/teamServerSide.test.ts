import '../../scripts/inRunFolder.cjs';
import * as assert from 'node:assert';
import { existsSync, rmSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';
import { response } from './responseFixture';
import {
  AuthHost,
  SignedIn,
  StateStore,
  TokenFact,
  reconcile,
  signOut,
  signedInKey,
  tokenFactKey,
  trustedKey,
  writeToken,
} from '../teamServerAuth';
import { TeamServer, tokenFileName } from '../teamServers';
import { ownedTemp } from './ownedTemp';

/**
 * A sign-in belongs to a SIDE of the machine, not to the machine.
 *
 * <p>The token file is per side already — `coaiDataDir()` is a path on whichever extension host is
 * running, so a WSL window and a Windows one hold different files. What was shared was the RECORD,
 * which is how the panel came to say "Signed in" in a distro where no token existed. These tests
 * pin the rule that replaced it, in both of the arrangements the panel offers.</p>
 */

const SERVER: TeamServer = { id: 'remsoft-dev', name: 'RemSoft Dev', url: 'https://coai.example.com/' };
const APPLICATION = 'c0a1b2d3-1111-2222-3333-444455556666';
const GOOD_SCOPE = `api://${APPLICATION}/coai.access`;
const WINDOWS = 'local|C%3A/Users/x/AppData/Roaming/Code';
const WSL = 'wsl|Ubuntu-24.04|/home/x/.vscode-server';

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

/** A server that answers with a session for whichever account the identity provider handed over. */
function serverSaying(email: string): typeof fetch {
  return (async (input: unknown) => {
    const url = String(input);
    const body = url.endsWith('/api/client-config')
      ? JSON.stringify({ microsoftScope: GOOD_SCOPE, providers: ['microsoft'] })
      : JSON.stringify({ token: `token-for-${email}`, expiresUtc: '2027-01-01T00:00:00Z', email });

    return response({ status: 200, body: body });
  }) as typeof fetch;
}

function host(dir: string, state: StateStore, extra: Partial<AuthHost> = {}): AuthHost {
  return {
    dataDir: dir,
    state,
    fetchImpl: serverSaying('a@b.c'),
    getSession: async () => 'idp-token',
    confirmApplication: async () => true,
    say: () => undefined,
    ...extra,
  };
}

function temp(): string {
  return ownedTemp('coai-side');
}

// ---------------------------------------------------------------------------------------------
// The rule, as a table
// ---------------------------------------------------------------------------------------------

const INTENT: SignedIn = { email: 'a@b.c', expiresUtc: '2027-01-01T00:00:00Z' };
const NOW = Date.parse('2026-09-06T12:00:00Z');

// ---------------------------------------------------------------------------------------------
// What the rule does when it runs
// ---------------------------------------------------------------------------------------------

test('the WSL window signs ITSELF in from the shared record, without a prompt', async () => {
  const dir = temp();
  try {
    const state = store({
      [signedInKey(SERVER.id)]: INTENT,
      [trustedKey(SERVER.id)]: APPLICATION,
    });
    const asked: boolean[] = [];
    const done = await reconcile(SERVER, host(dir, state, {
      side: WSL,
      getSession: async (_scope, interactive) => {
        asked.push(interactive);

        return 'idp-token';
      },
    }), NOW);

    assert.deepStrictEqual(asked, [false], 'nobody may be prompted for this');
    assert.strictEqual(done.problem, '');
    assert.ok(done.changed);
    assert.ok(existsSync(join(dir, 'servers', tokenFileName(SERVER.url))), 'this side has a token now');
    assert.ok(state.all[tokenFactKey(SERVER.id, WSL)] !== undefined, 'and a record of whose it is');
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

test('a silent mint that comes back as the WRONG account writes nothing', async () => {
  // A machine signed in to a personal and a work Microsoft account hands back whichever is active
  // on this side. Minting that one would put somebody else's identity on the company's server.
  const dir = temp();
  try {
    const state = store({
      [signedInKey(SERVER.id)]: INTENT,
      [trustedKey(SERVER.id)]: APPLICATION,
    });
    const ended: string[] = [];
    const impl = (async (input: unknown, init: RequestInit = {}) => {
      const url = String(input);
      if ((init.method ?? 'GET') === 'DELETE') {
        ended.push(url);

        return response({ status: 204 });
      }

      return response({
        status: 200,
        body: url.endsWith('/api/client-config')
          ? JSON.stringify({ microsoftScope: GOOD_SCOPE, providers: ['microsoft'] })
          : JSON.stringify({
            token: 'personal-token',
            expiresUtc: '2027-01-01T00:00:00Z',
            email: 'personal@example.com',
          }),
      });
    }) as typeof fetch;

    const done = await reconcile(SERVER, host(dir, state, { side: WSL, fetchImpl: impl }), NOW);

    assert.ok(done.problem.includes('personal@example.com'), done.problem);
    assert.ok(done.problem.includes('a@b.c'), 'it names the account that was expected');
    assert.strictEqual(ended.length, 1, 'the session it created is ended again');
    assert.ok(!existsSync(join(dir, 'servers', tokenFileName(SERVER.url))), 'and no token is written');
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

test('signing out on one side takes the other side with it', async () => {
  const dirWindows = temp();
  const dirWsl = temp();
  try {
    const shared = store({
      [signedInKey(SERVER.id)]: INTENT,
      [trustedKey(SERVER.id)]: APPLICATION,
      [tokenFactKey(SERVER.id, WINDOWS)]: { ...INTENT, mintedAtMs: 1_000 } satisfies TokenFact,
      [tokenFactKey(SERVER.id, WSL)]: { ...INTENT, mintedAtMs: 1_000 } satisfies TokenFact,
    });
    await writeToken(dirWindows, SERVER.url, 'windows-token');
    await writeToken(dirWsl, SERVER.url, 'wsl-token');

    // Windows signs out. It can delete its own token and end its own session; the WSL distro is a
    // filesystem it cannot touch, so all it leaves is the stamp.
    await signOut(SERVER, host(dirWindows, shared, { side: WINDOWS }), 'windows-token');
    assert.ok(!existsSync(join(dirWindows, 'servers', tokenFileName(SERVER.url))));
    assert.ok(existsSync(join(dirWsl, 'servers', tokenFileName(SERVER.url))), 'still there, for now');

    // The WSL window refreshes.
    const done = await reconcile(SERVER, host(dirWsl, shared, { side: WSL }), NOW);

    assert.ok(done.changed, 'the WSL side must act on a sign-out it did not press');
    assert.ok(
      !existsSync(join(dirWsl, 'servers', tokenFileName(SERVER.url))),
      'a sign-out that left a usable token in the distro is the defect this closes',
    );
    assert.strictEqual(shared.all[tokenFactKey(SERVER.id, WSL)], undefined);
  } finally {
    rmSync(dirWindows, { recursive: true, force: true });
    rmSync(dirWsl, { recursive: true, force: true });
  }
});

// ---------------------------------------------------------------------------------------------
// What the CODE round found — one test each
// ---------------------------------------------------------------------------------------------

test('a stale token is ENDED on the server before a new one is asked for', async () => {
  // Minting over it would leave the other account's session running on the server, reachable by
  // whoever still holds that token. Ending it first is the difference between `replace` and `mint`.
  const dir = temp();
  try {
    const state = store({
      [signedInKey(SERVER.id)]: INTENT,
      [trustedKey(SERVER.id)]: APPLICATION,
      [tokenFactKey(SERVER.id, WINDOWS)]: {
        email: 'someone.else@b.c', expiresUtc: '2027-01-01T00:00:00Z', mintedAtMs: 1_000,
      } satisfies TokenFact,
    });
    await writeToken(dir, SERVER.url, 'the-other-account-token');

    const ended: string[] = [];
    const impl = (async (input: unknown, init: RequestInit = {}) => {
      if ((init.method ?? 'GET') === 'DELETE') {
        ended.push(String(input));

        return response({ status: 204 });
      }

      return (await (serverSaying('a@b.c') as (i: unknown, o: unknown) => Promise<Response>)(input, init));
    }) as typeof fetch;

    const done = await reconcile(SERVER, host(dir, state, { side: WINDOWS, fetchImpl: impl }), NOW);

    assert.strictEqual(done.problem, '');
    assert.strictEqual(ended.length, 1, 'the account that is being replaced is signed out first');
    assert.strictEqual(
      (state.all[tokenFactKey(SERVER.id, WINDOWS)] as TokenFact).email,
      'a@b.c',
      'and the side ends up on the intended account',
    );
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});
