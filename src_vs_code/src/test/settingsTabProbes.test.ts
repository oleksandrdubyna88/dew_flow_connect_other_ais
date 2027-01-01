import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { BACKUP_PLACE } from '../backupProbe';
import { placeMoveNeedsRender } from '../settingsTabProbes';

const HEALTH = 'consultants/consultant';
const PLAIN = 'setup/keys';

test('a move onto or off a place that reads something asks for a render, the Backup block like the consultants\' health', () => {
  for (const place of [BACKUP_PLACE, HEALTH]) {
    assert.equal(placeMoveNeedsRender(PLAIN, place), true, `onto ${place}`);
    assert.equal(placeMoveNeedsRender(place, PLAIN), true, `off ${place}`);
  }
  assert.equal(placeMoveNeedsRender(HEALTH, BACKUP_PLACE), true, 'from one to the other');
});

test('a move that changes nothing that is read asks for none', () => {
  assert.equal(placeMoveNeedsRender(PLAIN, 'setup/side'), false);
  assert.equal(placeMoveNeedsRender(BACKUP_PLACE, BACKUP_PLACE), false);
  assert.equal(placeMoveNeedsRender(HEALTH, 'models'), false, 'both show the health');
});
