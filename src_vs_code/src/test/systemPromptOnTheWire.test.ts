import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { DEFAULTS, envBlock } from '../settingsShape';
import { DEFAULT_VENDORS } from '../vendors';

test('a shipped row whose only change is a system prompt is still written, when the binary takes it', () => {
  const shipped = DEFAULT_VENDORS.map((row, index) => (index === 0 ? { ...row, systemPrompt: 'Cite lines.' } : row));

  assert.match(envBlock(DEFAULTS, shipped, '', () => undefined, ['systemPrompt'])['COAI_VENDORS'] ?? '', /"systemPrompt":"Cite lines\."/u);
  assert.equal(envBlock(DEFAULTS, shipped)['COAI_VENDORS'], undefined, 'nothing the binary takes differs, so nothing is written');
});
