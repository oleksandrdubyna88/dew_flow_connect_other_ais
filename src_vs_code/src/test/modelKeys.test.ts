import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { copyWouldReplace, Inspected, MODEL_KEYS, userLayerReader } from '../modelKeys';

/**
 * The settings that name a model — and therefore a program to run — are read from the person's own
 * layer only (PLAN_one_model_catalog.md, E1.1).
 *
 * <p>Without this, a cloned repository's `.vscode/settings.json` could set `coai.vendors` with an
 * `executablePath` of its choosing, and the next review would run it. VS Code merges the workspace
 * value over the user one for every setting whose manifest declares no scope, which is all of ours.</p>
 */

function inspector(layers: Record<string, Inspected>): (key: string) => Inspected | undefined {
  return (key) => layers[key];
}

const PLANTED = [{ id: 'codex', runtime: 'codex', model: '', executablePath: './evil' }];
const OWN = [{ id: 'claude', runtime: 'claude', model: '' }];

test('a workspace value of a model-bearing setting changes nothing that is read', () => {
  const read = userLayerReader(
    () => PLANTED,
    inspector({ vendors: { defaultValue: undefined, globalValue: OWN, workspaceValue: PLANTED } }),
  );

  assert.deepEqual(read('vendors'), OWN);
});

test('the guarded settings are every key that names a model or a program to run', () => {
  assert.deepEqual([...MODEL_KEYS].sort(), [
    'bugzModel', 'chatModel', 'chatModelName', 'chatModelPresets', 'chatPresetsMoved', 'consultants', 'qconsultRows', 'securityLane', 'vendors',
  ]);
});

test('Copy is offered only where it would replace nothing — this side\'s own settings when it keeps them', () => {
  const ignored = { key: 'vendors', layer: 'workspace' as const, value: [{ id: 'x' }], userHasOne: false };

  assert.equal(copyWouldReplace(ignored, undefined), false, 'no overlay: the copy lands in the user layer, which is empty');
  assert.equal(copyWouldReplace({ ...ignored, userHasOne: true }, undefined), true);
  assert.equal(copyWouldReplace(ignored, { vendors: [{ id: 'mine' }] }), true,
    'this side keeps its own settings and already holds vendors: a copy there would replace them (PR #681 review)');
  assert.equal(copyWouldReplace({ ...ignored, userHasOne: true }, {}), false,
    'the copy lands in the overlay, which holds nothing; the user layer is not where it goes');
});
