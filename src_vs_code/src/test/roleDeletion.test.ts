import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  DeletionWorld, RoleDeletions, Tombstone, TombstoneStore,
} from '../roleDeletion';
import { payloadMentionsRole, serverSettingsJson } from '../serverSettingsFile';
import { DEFAULTS } from '../settingsShape';

/**
 * Deleting a role, and what happens when the mirror does not carry it.
 *
 * <p>Every case here is RUN. `RoleDeletions` takes the store, the settings, the clock and the
 * reporter as parameters for exactly that reason: "the host died between step two and step three" is
 * then "call step two, throw the object away, call the sweep" rather than a process nobody kills.</p>
 */

/** A store in memory, which is the whole point of the store being a parameter. */
function kept(): TombstoneStore & {
  readonly held: Map<string, Tombstone>;
  /** Run just before a claim, so a test can be the OTHER window finishing in that instant. */
  beforeClaim?: () => void;
} {
  const held = new Map<string, Tombstone>();
  const claimed = new Set<string>();

  return {
    held,
    put: async (tombstone) => {
      held.set(tombstone.roleId, tombstone);
    },
    read: async (roleId) => held.get(roleId),
    all: async () => [...held.values()],
    drop: async (roleId) => {
      held.delete(roleId);
      claimed.delete(roleId);
    },
    reservedIds: async () => new Set([...held.keys()].map((one) => one.toLowerCase())),
    // The rename, modelled: the nonce is checked INSIDE it, and a second claimant finds it taken.
    claim: async function claim(this: { beforeClaim?: () => void }, roleId, nonce) {
      this.beforeClaim?.();
      if (held.get(roleId)?.nonce !== nonce || claimed.has(roleId)) {
        return false;
      }
      claimed.add(roleId);

      return true;
    },
  };
}

/**
 * The payload a mirror would have carried for these roles, built by the REAL builder.
 *
 * <p>Through `serverSettingsJson` rather than a hand-written string, so the question the coordinator
 * asks of a payload is asked of a payload shaped the way the mirror actually writes one. A stub here
 * would let the two drift, and the drift would be a deletion that finishes against a write that
 * still carried the role.</p>
 */
function payloadFor(ids: readonly string[]): string {
  const rows = ids.map((id) => ({
    id,
    name: id,
    stage: 'code',
    programmingTask: true,
    active: true,
    prompts: [],
  }));

  return serverSettingsJson({ ...DEFAULTS, roles: rows }, []);
}

interface Seen {
  readonly pruned: string[];
  readonly forgotten: string[];
  readonly said: string[];
  /** When the page was told to come back, in ms. `0` is "now". */
  readonly redrawIn: number[];
}

/** A world whose configuration is a set of live role ids, so `gone` is a real question. */
function world(live: Set<string>, at = new Date('2026-09-18T12:00:00Z')): {
  readonly world: DeletionWorld;
  readonly seen: Seen;
  readonly store: ReturnType<typeof kept>;
  clock: Date;
} {
  const store = kept();
  const seen: Seen = { pruned: [], forgotten: [], said: [], redrawIn: [] };
  const holder = { clock: at };

  return {
    store,
    seen,
    get clock() {
      return holder.clock;
    },
    set clock(value: Date) {
      holder.clock = value;
    },
    world: {
      store,
      prune: async (roleId) => {
        seen.pruned.push(roleId);
        live.delete(roleId);
      },
      mentions: payloadMentionsRole,
      forget: async (promptIds) => {
        seen.forgotten.push(...promptIds);
      },
      now: () => holder.clock,
      say: (tombstone, reason) => seen.said.push(`${tombstone.roleId}: ${reason}`),
      changed: (inMs) => seen.redrawIn.push(inMs),
    },
  };
}

const ROLE = { id: 'Role2', name: 'Role 2', promptIds: ['role2-general'] };

test('a mirror that does not carry it leaves the TEXT on disk, and says why', async () => {
  // The defect itself. Asserting only "it reports" passes a build that deletes the text and then
  // complains about it, which is the 2026-09-16 incident with a notification bolted on.
  const live = new Set(['Role2', 'Other']);
  const one = world(live);
  const deletions = new RoleDeletions(one.world, () => 'n1');

  await deletions.begin(ROLE);
  await deletions.settled(false, '', 'another window is writing the settings');

  assert.deepEqual(one.seen.forgotten, [], 'the prose was deleted before the server had lost the role');
  assert.equal(one.store.held.size, 1, 'the tombstone was cleared although nothing finished');
  assert.deepEqual(one.seen.said, ['Role2: another window is writing the settings']);
  assert.equal(one.store.held.get('Role2')?.reason, 'another window is writing the settings');
});

test('a worker whose tombstone was cleared and whose id came back deletes NOTHING', async () => {
  // Idempotence protects a repeated operation on unchanged state. It does not protect a NEW role
  // that reuses an identity.
  //
  // The FIRST version of this test passed with the nonce guard removed, and the round said so: it
  // put the new role back into the live set, so the payload still mentioned it and the coordinator
  // stopped one step earlier, at a check that has nothing to do with nonces. The role is absent
  // from the payload here on purpose, so the only thing that can refuse the deletion is the claim.
  // (codex, the code round, Blocking.)
  const live = new Set(['Role2']);
  const one = world(live);
  const slow = new RoleDeletions(one.world, () => 'n1');

  await slow.begin(ROLE);
  one.seen.forgotten.length = 0;

  // The other window finishes IN THE INSTANT between this worker reading the tombstone and acting
  // on it, and the person creates a role that takes the released id. That instant is the whole
  // defect: a check and a delete are two operations with an await between them.
  one.store.beforeClaim = () => {
    one.store.held.set('Role2', {
      roleId: 'Role2', name: 'A new role', promptIds: ['role2-general'],
      askedAt: '2026-09-18T13:00:00.000Z', nonce: 'LATER', reason: '', failedAt: '',
    });
  };
  await slow.settled(true, payloadFor([]), '');

  assert.deepEqual(one.seen.forgotten, [],
    'a stale worker deleted the text of the role that took the freed id');
  assert.equal(one.store.held.get('Role2')?.nonce, 'LATER',
    'and it dropped the NEW deletion on its way out');
});

test('a write that landed carrying the role does NOT finish the deletion', async () => {
  // The other half of the same lesson, and the one the round called Blocking twice. A mirror can
  // finish writing a payload that still contains the role and only then call back; asking "is the
  // role absent from the settings NOW" answers yes, because `begin` has pruned them in the
  // meantime. Current configuration is not evidence of what was acknowledged.
  const live = new Set(['Role2']);
  const one = world(live);
  const deletions = new RoleDeletions(one.world, () => 'n1');
  const stale = payloadFor(['Role2']);

  await deletions.begin(ROLE);
  await deletions.settled(true, stale, '');

  assert.deepEqual(one.seen.forgotten, [],
    'the text went on the strength of a write that still carried the role');
  assert.equal(one.store.held.size, 1);

  await deletions.settled(true, payloadFor([]), '');

  assert.deepEqual(one.seen.forgotten, ['role2-general'], 'and the write that DID carry it finished nothing');
});
