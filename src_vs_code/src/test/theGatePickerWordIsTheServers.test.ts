import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { test } from 'node:test';
import { GATE_PICKER_KEYS, GATE_PICKERS, gatePickerOf } from '../gatePicker';
import { DEFAULTS, envBlock, settingsFrom } from '../settingsShape';

/**
 * Issue #1174, plan test 8 (the extension's half): who chooses at a gate is one word written down twice, so both sides read
 * `shared/gate-picker-vectors.json`. The server's test reads the same file. A miss makes "Let the models pick" write a
 * word the server never reads, and the person waits at every gate without knowing why.
 */
interface Vectors {
  readonly keys: { readonly design: string; readonly architecture: string };
  readonly values: readonly string[];
  readonly default: string;
}

const VECTORS = JSON.parse(readFileSync(resolve(__dirname, '../../..', 'shared/gate-picker-vectors.json'), 'utf8')) as Vectors;

test('the keys, the words and the default are the shared file\'s', () => {
  assert.deepEqual({ ...GATE_PICKER_KEYS }, VECTORS.keys);
  assert.deepEqual([...GATE_PICKERS], VECTORS.values);
  assert.equal(DEFAULTS.designGatePicker, VECTORS.default);
  assert.equal(DEFAULTS.architectureGatePicker, VECTORS.default);
});

for (const gate of ['design', 'architecture'] as const) {
  test(`what the Settings page writes for the ${gate} gate reaches the server under the server's key`, () => {
    const setting = gate === 'design' ? 'designGatePicker' : 'architectureGatePicker';
    for (const word of VECTORS.values) {
      const settings = settingsFrom((name) => (name === setting ? word : undefined));
      const env = envBlock(settings);
      if (word === VECTORS.default) {
        assert.equal(env[VECTORS.keys[gate]], undefined, 'the default writes nothing, as every other setting');
      } else {
        assert.equal(env[VECTORS.keys[gate]], word);
      }
    }
    assert.equal(gatePickerOf('Models'), VECTORS.default, 'a word the server does not know is the default on both sides');
  });
}
