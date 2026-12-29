import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { ModelPrice } from '../modelPrices';
import { idleList, joinPeople, personCard, PeopleView } from '../teamPeople';
import { PersonListing, PersonUsage } from '../teamServerApi';
import { pageTree } from './pageTree';

/**
 * The people of the Team server tab (story 3.1): spending joined with who is signed in — case-insensitively, every
 * spender kept, the signed-in who spent nothing listed apart — and "last seen" at the server's one-hour resolution.
 */

const NOW = Date.UTC(2026, 9, 10, 12, 0);
const HOUR = 3_600_000;
const SOL: ModelPrice = { inPerMillion: 2, outPerMillion: 10, source: 'openrouter' };
const view: PeopleView = { serverId: 'acme', price: (model) => (model === 'gpt-5.6-sol' ? SOL : undefined), palette: () => 'var(--c)', now: NOW };

function spender(email: string, runs = 1): PersonUsage {
  return {
    email,
    vendors: [{
      vendor: 'codex', runs, failed: 0, tokensIn: 1_000_000, tokensOut: 100_000, seconds: 1,
      models: [{ model: 'gpt-5.6-sol', runs, failed: 0, tokensIn: 1_000_000, tokensOut: 100_000 }],
    }],
  };
}

function listing(email: string, displayName: string, hoursAgo: number): PersonListing {
  return { email, displayName, lastUsedUtc: new Date(NOW - hoursAgo * HOUR).toISOString() };
}

test('a hostile display name is text, on the card and in the idle list', () => {
  const evil = '<img src="x" onerror="alert(1)">';
  const [card] = joinPeople([spender('alice@example.com')], [listing('alice@example.com', evil, 1)]).cards;
  const html = personCard(card!, view) + idleList('acme', [listing('bob@example.com', evil, 1)], NOW);
  const tree = pageTree(html);

  assert.equal(tree.find((node) => node.tagName === 'IMG').length, 0, 'a display name from the identity provider became an element');
  assert.ok(tree.text().includes(evil));
});
