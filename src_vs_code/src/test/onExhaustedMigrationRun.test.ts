import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  ON_EXHAUSTED_MIGRATION_KEY as KEY,
  OVERLAY_WITNESS,
  USER_WITNESS,
  USER_WITNESS_WORD,
} from '../onExhaustedMigration';
import {
  activation,
  chooseInOverlay,
  KEY_STRING,
  KEY_X,
  KEY_Y,
  KEY_Z,
  overlayOf,
  SIDE_X,
  world,
  X_BESIDE,
} from './onExhaustedMigrationFakes';

/**
 * One window runs the migration (research/PLAN_auto_never_asks_a_person_E2_S2_spec.md § S2.8.2). The usual fixture, **U**: the
 * user layer `human` with no witness; overlay X (`human`, `vendors` and `rounds` beside it); overlay Y (`continue`), whose
 * side has no registry record; overlay Z (`auto`); a slot that holds a string; `workspaceValue: 'human'` and
 * `workspaceFolderValue: 'continue'`; both keys declared; the per-side switch off. **U0** is U without the two workspace
 * values. No test builds a panel, and no test sleeps: every pause is the `pause` port.
 */

test('T7 EveryLocationIsClearedOnce_AndThePersonIsToldOnce', async () => {
  const of = world();
  const rig = activation(of, 'A');

  assert.equal(await rig.run(), 'migrated');

  const version = rig.ports.version;
  assert.equal(of.settings.layer('onExhausted', 'global'), undefined, 'the user value is gone');
  assert.equal(of.settings.layer(USER_WITNESS, 'global'), USER_WITNESS_WORD, 'and the witness is the one fixed word');
  assert.deepEqual(overlayOf(of.client, KEY_X), { ...X_BESIDE, [OVERLAY_WITNESS]: version }, 'X is cleared, witnessed, and keeps what is beside it');
  assert.deepEqual(overlayOf(of.client, KEY_Y), { [OVERLAY_WITNESS]: version });
  assert.deepEqual(overlayOf(of.client, KEY_Z), { onExhausted: 'auto' }, 'a location that holds auto is not written');
  assert.equal(of.client.value()[KEY_STRING], 'not an overlay', 'a slot that is no record is not written');
  assert.deepEqual(of.client.value()[KEY], { completed: version, by: 'A', told: true });
  assert.equal(rig.tells().length, 1);
  assert.equal(rig.afters(), 1);
  assert.deepEqual(of.settings.updates.map((one) => one.key), [USER_WITNESS, 'onExhausted'], 'two user-layer updates: the witness, then the removal');
});

test('T9 AChoiceMadeAfterwardsIsKept_AlsoWithTheMarkerLost', async () => {
  const of = world(false);
  assert.equal(await activation(of, 'A').run(), 'migrated');
  of.settings.set('onExhausted', 'global', 'human');
  const chooser = chooseInOverlay(of.client, SIDE_X, 'human');
  assert.equal(chooser.get<Record<string, unknown>>(KEY_X)?.['onExhausted'], 'human', 'the choice is stored through the real writer');
  const updates = of.settings.updates.length;

  assert.equal(await activation(of, 'B').run(), 'already', '(a) a new activation does nothing');
  assert.equal(of.settings.layer('onExhausted', 'global'), 'human');
  assert.equal(overlayOf(of.client, KEY_X)['onExhausted'], 'human');

  await of.client.window().update(KEY, undefined);
  assert.equal(of.client.value()[KEY], undefined, '(b) the record is lost, as a stale write leaves it');
  assert.equal(await activation(of, 'C').run(), 'migrated', 'a new activation runs in full');
  assert.equal(of.settings.layer('onExhausted', 'global'), 'human', 'the user layer is kept by its witness alone');
  assert.equal(overlayOf(of.client, KEY_X)['onExhausted'], 'human', 'and X by its own');
  assert.equal(of.settings.updates.length, updates, 'no removal, and no second witness write');
});
