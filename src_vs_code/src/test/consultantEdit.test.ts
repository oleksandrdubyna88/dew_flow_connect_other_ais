import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { chooseConsultant } from '../consultantEdit';
import { DEFAULT_VENDORS, type Vendor } from '../vendors';

/**
 * E2.S3.T1 of todo/PLAN_cons_asks_several_consultants.md (D14): what the presses of the Cons tab write — choose, add, remove and
 * promote one of a caller's consultants — as pure functions of the stored map, and each refusal. A refused press writes nothing.
 */

const row = (id: string, uses: Vendor['uses'] = ['consultant']): Vendor => ({ ...DEFAULT_VENDORS[0]!, id, runtime: 'codex', plan: false, code: false, uses });
const ROWS: readonly Vendor[] = [...DEFAULT_VENDORS, row('codex-2'), row('agy-2'), row('deep-high'), row('fable'), row('chat-fast', ['chat'])];

/** The one `consultants` value a press writes. */
function valueOf(result: { writes: readonly { key: string; value: unknown }[]; refusal: string }): unknown {
  assert.equal(result.refusal, '', 'the press was refused');
  assert.equal(result.writes.length, 1);
  assert.equal(result.writes[0]!.key, 'consultants');

  return result.writes[0]!.value;
}

test('adding leaves every other caller\'s entry exactly as it was written', () => {
  const stored = { codex: { vendor: 'claude', model: 'opus', also: [{ vendor: 'x' }] }, claude: { vendor: 'codex-2' } };
  const after = valueOf(chooseConsultant(stored, 'claude', 1, 'agy-2', ROWS)) as Record<string, unknown>;

  assert.deepEqual(after['codex'], stored.codex);
});

test('choosing at a further place replaces that entry alone, and a hand-written neighbour survives', () => {
  const stored = { claude: { vendor: 'codex-2', also: [{ vendor: 'mine', runtime: 'codex', model: 'm', baseUrl: 'https://x/v1' }, { vendor: 'agy-2' }] } };
  const after = valueOf(chooseConsultant(stored, 'claude', 2, 'deep-high', ROWS)) as { claude: { also: unknown[] } };

  assert.deepEqual(after.claude.also, [{ vendor: 'mine', runtime: 'codex', model: 'm', baseUrl: 'https://x/v1' }, { vendor: 'deep-high' }]);
});
