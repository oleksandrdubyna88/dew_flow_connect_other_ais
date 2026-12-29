import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import {
  PENDING_ISSUANCE,
  Secrets,
  holdIssuance,
  pendingIssuance,
} from '../bugsAdminKey';

/**
 * Where the admin key lives, and where a key nobody has copied waits.
 *
 * <p>The pending issuance is the plan round's blocking finding made into a mechanism: a webview
 * cannot veto its own disposal, so the guarantee cannot live in a modal. These tests are about the
 * property that replaces it — the key survives whatever happens to the window, and leaves only by an
 * explicit copy or an explicit discard.</p>
 */

/** The three members of `vscode.SecretStorage`, over a map. */
class Store implements Secrets {
  private readonly held = new Map<string, string>();

  /** Every write, in order — so a test can see WHEN something was stored, not only that it was. */
  readonly writes: string[] = [];

  get(key: string): Thenable<string | undefined> {
    return Promise.resolve(this.held.get(key));
  }

  store(key: string, value: string): Thenable<void> {
    this.held.set(key, value);
    this.writes.push(`store ${key}`);

    return Promise.resolve();
  }

  delete(key: string): Thenable<void> {
    this.held.delete(key);
    this.writes.push(`delete ${key}`);

    return Promise.resolve();
  }

  /** What is in the box, for an assertion about storage itself. */
  raw(key: string): string | undefined {
    return this.held.get(key);
  }
}

const issued = {
  id: 'aaaa1111',
  key: 'the-key-itself',
  note: 'the tuesday workshop',
  createdUtc: '2026-09-17T10:00:00.0000000Z',
  // The server that ISSUED it. Carried so a discard can never be sent to one that did not.
  server: 'https://bugs.example',
};

/** The whole point: it is written, and it is still there afterwards. */
test('a pending issuance survives being stored and read back', async () => {
  const store = new Store();

  await holdIssuance(store, issued);

  assert.deepEqual(await pendingIssuance(store), issued);
  assert.ok(store.raw(PENDING_ISSUANCE)?.includes('the-key-itself'));
});
