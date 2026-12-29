import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { memoryOf } from '../chatModels';
import { Vendor } from '../vendors';

/**
 * Which models may be asked, and what asking one looks like on a command line.
 *
 * <p>The two halves are tested together because they answer one question between them: this row can
 * be offered, and this is what offering it means. Splitting them would leave the interesting failure
 * — a row that appears in the picker and cannot be launched — with no test that sees both sides.</p>
 */

/**
 * A vendor row, with no `as` in sight.
 *
 * <p>The cast that used to close this function is exactly what `doctrine.md` §3 forbids: a promise
 * to keep a shape by hand, which comes due silently the day `Vendor` gains a required field and
 * every fixture in the suite goes on compiling against a type it no longer satisfies.</p>
 */
function vendor(over: Partial<Vendor> = {}): Vendor {
  return {
    id: 'antigravity',
    runtime: 'antigravity',
    model: 'gemini-3.7-flash-high',
    enabled: true,
    plan: true,
    code: true,
    baseUrl: '',
    executablePath: '',
    pricePerMillionIn: 0,
    pricePerMillionOut: 0,
    ...over,
  };
}

test('the memory rules belong to the MODEL, so switching one replaces them', () => {
  // The defect this pins: a switch replaced the session, the home and the model id, and left
  // `forgetful` describing the model that had just been thrown away. Both directions broke, each in
  // the way that is hardest to see. Local to a Team server: the flag stayed false, so the server —
  // which remembers nothing — was asked turn two with no transcript behind it and answered as if it
  // were turn one, while the three-turn cap never applied at all. Server to local: the flag stayed
  // true, so a CLI that HAS a memory was refused a fourth question and handed the smaller budget
  // meant for a JSON body. One function answers it now, and both callers spread it. (codex.)
  assert.deepStrictEqual(memoryOf(vendor({ runtime: 'remote' })), { forgetful: true, asked: 0 });
  assert.deepStrictEqual(memoryOf(vendor({ runtime: 'claude' })), { forgetful: false, asked: 0 });

  // Zero, and this is the half that is easy to get wrong. `asked` is what the three-turn cap counts,
  // and the cap is about a model that re-sends the conversation every turn — so it counts the turns
  // THIS model was asked, not the turns the tab has held. Carrying the count across a switch would
  // meet a person who chose a server model after four local turns with "this conversation is full"
  // before they had asked it anything.
  assert.strictEqual(memoryOf(vendor({ runtime: 'remote' })).asked, 0);
});
