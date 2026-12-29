import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { consultationsHtml } from '../roundsLog';
import { EMPTY_LOG, parseLog } from '../roundsDb';
import type { DbLog } from '../roundsDb';
import type { PriceLookup } from '../usage';
import type { Vendor } from '../vendors';

/**
 * The table as the PRODUCT builds it, with nothing that knows a price.
 *
 * <p>A helper rather than three bare arguments at every call: what these cases are about is the
 * rows, and the rates only matter to the two that say so below.</p>
 */
const priced = (log: DbLog, vendors: readonly Vendor[] = [], listed: PriceLookup = () => undefined): string =>
  consultationsHtml(log, vendors, listed);

/**
 * What the Rounds log says of a consultation (the sidebar no longer lists running consultations: issue #1174 replaced
 * that section with the gate files; the mod band shows them).
 */

test('a consultation the server wrote with NO price draws a dash, not a page that stops updating', () => {
  // THE SHAPE ON THE WIRE, not the one the type declares. The server writes `--log` through
  // `ServerJsonContext`, whose `WhenWritingNull` OMITS a null `CostUsd` — so a consultation nobody
  // priced (a local model, a subscription CLI) arrives with no `costUsd` key at all, and `undefined`
  // slipped past `costUsd !== null` into `toFixed`. That throw sat in `refreshRoundsLog` before the
  // push, so from the first unpriced consultation on, the date switch and *What it keeps missing*
  // stopped answering. Every case above builds the row by hand with `costUsd: null`, which is why
  // none of them saw it. (2026-09-23, 64 TypeErrors in one day's extension-host log.)
  const wire = JSON.stringify({
    rounds: [], blindSpots: [], defended: [], totals: {},
    consultations: [{
      id: 'abc', callerKind: 'claude', repoPath: 'D:/repo', branch: 'main', vendor: 'local',
      model: 'qwen3', turns: 1, status: 'closed', reason: '', outcome: '', outcomeBy: '',
      startedUtc: '2026-09-23T09:00:00.000Z', endedUtc: '2026-09-23T09:01:00.000Z', seconds: 60,
      tokensIn: 1_200, tokensOut: 300, problem: 'p', advice: 'a', alert: '',
      kind: 'stuck', plan: '', epics: '',
    }],
  });
  const log = parseLog(wire, true);
  // Drawn FIRST, because the throw is the symptom; the field check below is the cause.
  const html = priced(log);

  assert.match(html, /<td class="num cost">—<\/td>/, 'an unpriced consultation shows the dash');
  assert.equal(log.consultations[0]?.costUsd, null, 'an absent price is no price, the same as null');
});

// ---------------------------------------------------------------------------------------------
// What a consultation was FOR (epic 4 story 4.3)
// ---------------------------------------------------------------------------------------------

const asked = {
  id: 'abc', callerKind: 'claude', repoPath: 'D:/rsd/repo', branch: 'main', vendor: 'codex',
  model: '', turns: 1, status: 'closed', reason: '', startedUtc: '2026-09-25T09:00:00.000Z',
  endedUtc: '', seconds: 1, tokensIn: 1, tokensOut: 1, costUsd: null, outcome: 'solved',
  problem: 'p', advice: 'a', alert: '', kind: 'stuck', plan: '', epics: '',
};

// PR #556 (CodeRabbit): the test above sends an UNKNOWN kind, which returns before the epics are ever
// formatted — so it could not see an unescaped epics value. Through a kind this build formats:
test('the epics a known kind formats come off a disk and are escaped', () => {
  for (const kind of ['cadence', 'risk']) {
    // No `/` in the payload: the risk formatter splits the epics on it, and a closing tag would be cut.
    const html = priced({ ...EMPTY_LOG, consultations: [{ ...asked, kind, epics: '<img src=x onerror=alert(1)>', plan: 'todo/<i>x.md' }] });

    assert.ok(!html.includes('<img src=x'), `${kind}: the epics reached the table unescaped`);
    assert.ok(html.includes('&lt;img src=x onerror=alert(1)&gt;'), `${kind}: the epics are not shown at all`);
    assert.ok(!html.includes('<i>x.md'), `${kind}: the plan reached the table unescaped`);
  }
});
