import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { FEATURES } from '../binaryFeatures';
import { consultantsManyNote } from '../consultantsWire';
import { consultSettingsFrom } from '../consultSettings';
import { envBlock, settingsFrom } from '../settingsShape';
import { vendorsFrom } from '../vendors';

/**
 * E2.S2 of todo/PLAN_cons_asks_several_consultants.md (D3): `COAI_CONSULTANTS` keeps its shape, a caller's entry gains `also`, and
 * `also` crosses only to a binary that lists `consultantsMany`. An older binary skips an unknown member without a word (measured,
 * E1.S1.T5), so a person who chose two models would believe two were asked while one was.
 */

const ROWS = [
  { id: 'codex', runtime: 'codex', model: 'gpt-x', enabled: true },
  { id: 'codex-2', runtime: 'codex', model: 'gpt-y', enabled: false, uses: ['consultant'] },
  { id: 'agy-2', runtime: 'antigravity', model: 'gemini-z', enabled: false, uses: ['consultant'] },
  { id: 'deep-high', runtime: 'codex', model: 'deep', enabled: false, uses: ['consultant'] },
];
const MANY = [FEATURES.consultantRow, FEATURES.consultantsMany];

function wire(consultants: unknown, features: readonly string[]): string | undefined {
  const stored: Record<string, unknown> = { vendors: ROWS, consultants };
  const read = (key: string): unknown => stored[key];

  return envBlock(settingsFrom(read), vendorsFrom(read('vendors')), '0.60.0', undefined, features)['COAI_CONSULTANTS'];
}

const parsed = (text: string | undefined): Record<string, Record<string, unknown>> => JSON.parse(text ?? '{}') as Record<string, Record<string, unknown>>;

test('one consultant crosses byte for byte as it always did, to a binary that lists consultantsMany and to one that does not', () => {
  const golden = '{"claude":{"vendor":"mistral","model":"large","runtime":"codex","baseUrl":"https://m.example/v1","executablePath":""}}';
  const one = { claude: { vendor: 'mistral', runtime: 'codex', model: 'large', baseUrl: 'https://m.example/v1', executablePath: '' } };

  assert.equal(wire(one, []), golden);
  assert.equal(wire(one, MANY), golden, 'the new feature changes nothing for a person with one consultant');
  assert.equal(wire({ claude: { vendor: 'mistral', runtime: 'codex', model: 'large', baseUrl: 'https://m.example/v1', also: [] } }, MANY), golden,
    'an empty also is one consultant too');
});

test('also is written, in the DTO\'s place after the entry, to a binary that lists consultantsMany', () => {
  const entry = parsed(wire({ claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }, { vendor: 'deep-high' }] } }, MANY))['claude']!;

  assert.deepEqual(Object.keys(entry), ['vendor', 'model', 'runtime', 'baseUrl', 'executablePath', 'row', 'also'], 'also is the DTO\'s last member');
  const also = entry['also'] as Record<string, unknown>[];
  assert.deepEqual(also.map((one) => (one['row'] as { id: string }).id), ['agy-2', 'deep-high'], 'each further consultant carries its own row, in order');
  assert.deepEqual(Object.keys(also[0]!), ['vendor', 'model', 'runtime', 'baseUrl', 'executablePath', 'row'], 'an also entry has the entry\'s shape and no also of its own');
  assert.equal(also[0]!['runtime'], 'antigravity', 'it is the RESOLVED consultant, as the first is');
});

test('an older binary gets the first consultant alone — no also member, to be skipped in silence', () => {
  const entry = parsed(wire({ claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }] } }, [FEATURES.consultantRow]))['claude']!;

  assert.equal('also' in entry, false);
  assert.equal((entry['row'] as { id: string }).id, 'codex-2');
});

test('a caller whose first consultant is the shipped pair crosses for an also — and for an older binary not at all', () => {
  const stored = { claude: { vendor: 'codex', also: [{ vendor: 'agy-2' }] } };

  assert.deepEqual(Object.keys(parsed(wire(stored, MANY))), ['claude'], 'the also is a difference the server has to hear');
  assert.equal(wire(stored, [FEATURES.consultantRow]), undefined, 'an older binary asks the shipped pair with no key, so the key is not written');
  assert.equal(wire(stored, []), undefined);
});

test('a caller that differs by its first consultant travels to every binary, with its also only to a new one', () => {
  const stored = { claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }] }, codex: { vendor: 'deep-high' } };

  assert.deepEqual(Object.keys(parsed(wire(stored, MANY))).sort(), ['claude', 'codex']);
  assert.deepEqual(Object.keys(parsed(wire(stored, []))).sort(), ['claude', 'codex']);
  assert.equal('also' in parsed(wire(stored, []))['codex']!, false);
});

test('an unavailable further consultant crosses raw, with no runtime, so the server refuses it by name and asks the others', () => {
  const entry = parsed(wire({ claude: { vendor: 'codex-2', also: [{ vendor: 'no-such-row' }] } }, MANY))['claude']!;
  const also = entry['also'] as Record<string, unknown>[];

  assert.deepEqual(also, [{ vendor: 'no-such-row', model: '' }]);
});

test('the note for an older binary says it asks only the first model, and only when it matters', () => {
  const many = consultSettingsFrom((key) => ({ consultants: { claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }] }, codex: { vendor: 'x', also: [{ vendor: 'y' }] } } } as Record<string, unknown>)[key]);
  const one = consultSettingsFrom((key) => ({ consultants: { claude: { vendor: 'codex-2' } } } as Record<string, unknown>)[key]);

  assert.match(consultantsManyNote(many, [FEATURES.consultantRow]),
    /the installed coai-mcp asks only the first model for Claude Code and Codex/i);
  assert.equal(consultantsManyNote(many, MANY), '', 'a binary that lists the feature asks them all');
  assert.equal(consultantsManyNote(many, undefined), '', 'a cold start is not an older binary (the answer has not settled)');
  assert.equal(consultantsManyNote(one, [FEATURES.consultantRow]), '', 'one consultant per caller: nothing is held back');
  assert.equal(consultantsManyNote(many, []), consultantsManyNote(many, [FEATURES.consultantRow]), 'an answer with no features is an older binary too');
});
