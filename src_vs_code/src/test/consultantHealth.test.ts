import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import {
  CANARY_READINGS,
  canaryWording,
} from '../consultantHealth';

test('only a refusal the CLI recorded against the canary is called observed confinement', () => {
  for (const reading of CANARY_READINGS) {
    const said = canaryWording(reading);
    assert.equal(/observed confinement/u.test(said), reading === 'denied-by-cli',
      `"${reading}" is worded as if it proved more, or less, than it does: ${said}`);
  }
  assert.match(canaryWording('read'), /LEAK/u);
});
