import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { before, test } from 'node:test';

import { TeamPush, teamTabPush } from '../teamServerTab';
import { TeamServerState } from '../teamServerView';
import { NO_SELECTION, TeamSelection, withShown } from '../teamTabSelection';
import { Usage } from '../teamServerApi';
import { UsageCell } from '../teamUsageCache';
import { BundledLog, bundledLogModule, DomPage, runningDomPage } from './roundsLogPageHarness';

/**
 * The Team server tab, RUN on the shipped page (todo/PLAN_team_usage_by_person.md, story 1.4).
 *
 * <p>Bundled and minified as it ships, executed over a document built from its own markup (`pageDom.ts`), and fed
 * pushes the host's real renderer built (`teamTabPush`). So what is asserted is what an admin would see — a tab that
 * is there or is not, cards a search hides, a card that stays open — and never a substring of the page's source.</p>
 */

let bundle: BundledLog;
before(() => { bundle = bundledLogModule(); });

const palette = (vendor: string): string => (vendor === 'codex' ? 'var(--codex)' : 'var(--other)');

function server(id: string, name: string, admin = true): TeamServerState {
  return {
    server: { id, name, url: `https://${id}.example.com` },
    email: 'admin@example.com',
    problem: '',
    stale: false,
    catalog: { serverVersion: '0.10.0', isAdmin: admin, vendors: [], error: '' },
  };
}

/** A company answer shaped like today's (0.10.0) server's: no models, no daily. */
function company(people: NonNullable<Usage['people']>): Usage {
  return {
    window: 'week',
    vendors: [
      { vendor: 'codex', runs: 7, failed: 1, tokensIn: 7000, tokensOut: 700, seconds: 70 },
      { vendor: 'gemini', runs: 2, failed: 0, tokensIn: 200, tokensOut: 20, seconds: 9 },
    ],
    people,
    unreadableLines: 0,
  };
}

const ALICE = { email: 'alice@example.com', vendors: [{ vendor: 'codex', runs: 2, failed: 0, tokensIn: 5000, tokensOut: 500, seconds: 20 }] };

function push(
  states: readonly TeamServerState[],
  usage: Usage | undefined,
  selection: TeamSelection = withShown(NO_SELECTION, true),
): TeamPush {
  const cell: UsageCell | undefined = usage === undefined ? undefined : { usage, problem: '', answeredAt: Date.UTC(2026, 9, 9, 10, 0) };

  return teamTabPush({ states, selection, cell: () => cell, asking: () => false, palette, people: () => undefined, peopleAsking: () => false, price: () => undefined, now: 0 });
}

function send(page: DomPage, team: TeamPush): void {
  page.message({ type: 'team', ...team });
}

test('a hostile email renders as text, never as markup', () => {
  const page = runningDomPage(bundle);
  // Quoted, so that — unescaped — the page's reader WOULD make an element of it, and the test could see one.
  const hostile = { ...ALICE, email: '<img src="x" onerror="alert(1)">@example.com' };

  send(page, push([server('acme', '<b>Acme</b>')], company([hostile])));

  assert.equal(page.element('team-people').querySelectorAll('img').length, 0, 'an email from the server became an element');
  assert.ok(page.element('team-people').textContent.includes(hostile.email), 'the email is not shown as the text it is');
  assert.equal(page.element('team-server').querySelectorAll('b').length, 0, 'a server name became markup');
});

// ---------- epic 3: the same page against a NEW server's body (models, daily, the people listing) ----------

// ---------- story 5.2 of research/PLAN_every_round_is_counted.md: the server's own round counts ----------

// ---------- story 6.2 of research/PLAN_every_round_is_counted.md: the vendor's own gauge ----------
