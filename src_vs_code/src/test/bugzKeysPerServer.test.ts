import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  adminKey,
  adoptLegacyKeys,
  adminCredentialsFor,
  contributorCredentialsFor,
  keyName,
  legacyKeysHeld,
  Secrets,
  setAdminKey,
  setContributorKey,
} from '../bugsAdminKey';

/**
 * A Bugz key is filed under the server that issued it (research/PLAN_bugz_keys_per_server.md).
 *
 * <p>`coai.bugzServer` is a per-side setting, and the keys were stored under two fixed names — so with two sides
 * naming two servers, the one admin key was sent to whichever server a side named, and the host that received a key
 * it never issued could replay it against the one that did. The old keys are never filed automatically: nothing proves
 * which server issued them, and filing one under the wrong server is the replay itself (plan round, session
 * d5cdb1b2). The person adopts them for a server, or discards them.</p>
 */

class Store implements Secrets {
  readonly held = new Map<string, string>();

  get(key: string): Thenable<string | undefined> {
    return Promise.resolve(this.held.get(key));
  }

  store(key: string, value: string): Thenable<void> {
    this.held.set(key, value);

    return Promise.resolve();
  }

  delete(key: string): Thenable<void> {
    this.held.delete(key);

    return Promise.resolve();
  }
}

const PROD = 'https://bugs.example.com';
const STAGING = 'https://staging.example.com';

test('the credentials for a request carry the key of the very server the request goes to, of the right kind', async () => {
  const store = new Store();
  await setAdminKey(store, PROD, 'prod-admin');
  await setContributorKey(store, PROD, 'prod-contributor');

  assert.deepEqual(await adminCredentialsFor(store, PROD), { server: PROD, key: 'prod-admin' });
  assert.deepEqual(await adminCredentialsFor(store, STAGING), { server: STAGING, key: '' });
  assert.deepEqual(await contributorCredentialsFor(store, PROD), { server: PROD, key: 'prod-contributor' });
});

test('the names keys are filed under are pinned, so a change to the normaliser cannot orphan a stored key', () => {
  assert.equal(keyName('admin', PROD), 'coai.bugs.adminKey:https://bugs.example.com');
  assert.equal(keyName('contributor', 'HTTPS://Bugs.Example.com:443/'), 'coai.bugs.contributorKey:https://bugs.example.com');
  assert.equal(keyName('admin', 'https://bugs.example.com:8443/api/'), 'coai.bugs.adminKey:https://bugs.example.com:8443/api');
  assert.equal(keyName('admin', '   '), '');
  assert.doesNotThrow(() => keyName('admin', 'not a url at all'));
});

test('old fixed-name keys are held aside, read for no server at all', async () => {
  const store = new Store();
  store.held.set('coai.bugs.adminKey', 'old-admin');

  assert.equal(await legacyKeysHeld(store), true);
  assert.equal(await adminKey(store, PROD), '', 'never filed by guessing which server issued them');
});

test('a read-back that is not the value written is no proof, and the old key stays', async () => {
  const store = new Store();
  store.held.set('coai.bugs.adminKey', 'old-admin');
  // A store that keeps SOMETHING under the new name, but not what was written: a racing writer, a lossy keychain.
  const garbling: Secrets = { get: (k) => store.get(k), store: (k) => store.store(k, 'something-else'), delete: (k) => store.delete(k) };

  assert.equal(await adoptLegacyKeys(garbling, PROD), 'not-kept');
  assert.equal(store.held.get('coai.bugs.adminKey'), 'old-admin');
});
