import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { test } from 'node:test';
import { GATE_LANGUAGE_KEY, GATE_LANGUAGES, gateLanguageOf } from '../gateLanguage';
import { DEFAULTS, envBlock, settingsFrom } from '../settingsShape';

/**
 * Issue #1248, the extension's half: the language of the gate texts is one word written down twice, so both sides read
 * `shared/gate-language-vectors.json`. A miss is a page in English around texts in Ukrainian, with nothing that says why.
 */
interface Vectors {
  readonly key: string;
  readonly values: readonly string[];
  readonly default: string;
  readonly read: Readonly<Record<string, string>>;
}

const VECTORS = JSON.parse(readFileSync(resolve(__dirname, '../../..', 'shared/gate-language-vectors.json'), 'utf8')) as Vectors;

test('the key, the codes, the default and how a value is read are the shared file\'s', () => {
  assert.equal(GATE_LANGUAGE_KEY, VECTORS.key);
  assert.deepEqual([...GATE_LANGUAGES], VECTORS.values);
  assert.equal(DEFAULTS.gateLanguage, VECTORS.default);
  for (const [value, code] of Object.entries(VECTORS.read)) {
    assert.equal(gateLanguageOf(value), code, `"${value}"`);
  }
  assert.equal(gateLanguageOf(undefined), VECTORS.default);
});

test('what the Settings page writes reaches the server under its key, and the default writes nothing', () => {
  for (const code of VECTORS.values) {
    const env = envBlock(settingsFrom((name) => (name === 'gateLanguage' ? code : undefined)));
    assert.equal(env[VECTORS.key], code === VECTORS.default ? undefined : code);
  }
});
