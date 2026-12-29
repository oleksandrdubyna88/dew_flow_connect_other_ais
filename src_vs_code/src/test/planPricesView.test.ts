import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { planPricesHtml } from '../planPricesView';
import type { TeamServerState } from '../teamServerView';

/**
 * Where a plan price is typed (story 6.2 of research/PLAN_every_round_is_counted.md): Setup › Team servers, once per vendor
 * account the server serves — one box and one Save price button each (every action a panel button). A refused price is
 * said AT ITS CARD, with what was typed kept in the box, and nothing is stored.
 */

function server(id: string, email: string, vendors: readonly string[]): TeamServerState {
  return {
    server: { id, name: `Server ${id}`, url: `https://${id}.example.com` },
    email,
    problem: '',
    stale: false,
    catalog: {
      serverVersion: '0.12.0', isAdmin: false, error: '',
      vendors: vendors.map((vendor) => ({ id: vendor, runtime: vendor, models: [], slots: { total: 1, ready: 1, coolingDown: 0, needsSignIn: 0 } })),
    },
  };
}

test('every word from a server is escaped', () => {
  const html = planPricesHtml([server('acme', 'me@example.com', ['<b>x</b>'])], {}, undefined);

  assert.doesNotMatch(html, /<b>x<\/b>/);
});
