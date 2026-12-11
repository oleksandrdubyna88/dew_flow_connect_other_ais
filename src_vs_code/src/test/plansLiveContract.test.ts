import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { existsSync, readdirSync, rmSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';

import { PlansHost, type Entry, type PlansPorts, type Tracked } from '../plansPageHost';
import { runPlanTree } from '../plansServerRun';
import { ownedTemp } from './ownedTemp';
import type { DomElement } from './pageDom';
import { runPage } from './runPage';

/**
 * The Plans page end to end against the REAL `coai-mcp` this checkout built (coai plan gate on E5, 2026-12-06): the built binary runs `--plan-tree` on the fixture plan
 * `src_mcp/tests/fixtures/plan-status/plan` through the real launcher (`runPlanTree`), its real output goes through `PlansHost` as the host sends it, and the shipped page bundle
 * (`dist/pages/plans.js`) draws it. The recorded answers of `plansPage.test.ts` prove the page on fixed text; this proves that the three halves agree on the text the binary prints today.
 *
 * <p>It finds the binary where the other live contract tests do (`consultantsLiveContract.test.ts`, `bugzLiveContract.test.ts`): the Debug build of `src_mcp/src`. It skips when the binary
 * is not built, for their reason: an unbuilt server is an ordinary state of a checkout. The data folder is an empty owned one, so no event of the machine is in the answer.</p>
 */

function server(): string {
  const exe = process.platform === 'win32' ? 'coai-mcp.exe' : 'coai-mcp';

  return join(process.cwd(), '..', 'src_mcp', 'src', 'bin', 'Debug', 'net10.0', exe);
}

const built = existsSync(server());
const FIXTURES = join(process.cwd(), '..', 'src_mcp', 'tests', 'fixtures', 'plan-status');
const PLAN = join(FIXTURES, 'plan');

/** The ports of the host with the real disk, the real launcher and the built binary; no timer fires and git ignores nothing. */
function livePorts(data: string, said: Record<string, unknown>[]): PlansPorts {
  const none = { dispose: () => undefined };

  return {
    roots: () => [FIXTURES],
    list: async (folder) => readdirSync(folder, { withFileTypes: true }).map((one): Entry => ({ name: one.name, directory: one.isDirectory() })),
    ignored: async () => new Set<string>(),
    executable: server,
    run: (executable, args, ms) => runPlanTree(executable, args, ms, { COAI_DATA_DIR: data }),
    kept: () => [],
    keep: async () => undefined,
    chooseFolder: async () => undefined,
    watch: () => none,
    every: () => none,
    after: () => none,
    log: (message, error) => { said.push({ type: 'log', message, error: String(error) }); },
  };
}

const rowsOf = (rows: DomElement[]): DomElement[] => rows.filter((row) => row.getAttribute('data-kit-row') !== null);
const cell = (row: DomElement, at: number): string => row.querySelectorAll('td')[at]?.textContent ?? '';

test('the built coai-mcp --plan-tree on the fixture plan, through the real launcher and PlansHost, is drawn by the shipped page with the statuses of the rule', { skip: built ? false : 'the server is not built', timeout: 60_000 }, async () => {
  const data = ownedTemp('plans-live-data');
  rmSync(data, { recursive: true, force: true });
  const said: Record<string, unknown>[] = [];
  const panel: Tracked = { visible: true, onDidChangeViewState: () => ({ dispose: () => undefined }), onDidDispose: () => ({ dispose: () => undefined }) };
  const host = new PlansHost(livePorts(data, said));
  host.track(panel);

  await host.handle({ type: 'ready' }, (message) => { said.push(message as Record<string, unknown>); });

  const plans = said.find((one) => one['type'] === 'plans');
  const tree = said.find((one) => one['type'] === 'tree');
  assert.ok(plans !== undefined, 'the host listed no plan');
  assert.deepEqual((plans['plans'] as { path: string }[]).map((one) => one.path), [PLAN], 'the host did not find the fixture plan');
  assert.ok(tree !== undefined, `the host sent no tree: ${JSON.stringify(said.filter((one) => one['type'] !== 'plans'))}`);
  assert.equal(existsSync(data), false, 'the reader made the data folder');

  const page = await runPage('plans');
  page.deliver(plans);
  page.deliver(tree);

  const rows = rowsOf(page.all('tr'));
  const titles = rows.map((row) => row.querySelectorAll('button').find((one) => (one.getAttribute('data-coai-key') ?? '').startsWith('item:'))?.textContent ?? '');
  assert.deepEqual(titles, ['A plan whose status follows the rule', 'Foundation', 'Core', 'First', 'Green by a coder job, gated', 'No event at all', 'Second', 'Declared done, never gated'],
    'the first epoch that is not done is open with everything under it');
  const byTitle = new Map(rows.map((row, at) => [titles[at], row]));
  assert.match(cell(byTitle.get('Declared done, never gated') as DomElement, 1), /in progress$/u, 'a task that declares done and has no gate is in progress');
  assert.match(cell(byTitle.get('No event at all') as DomElement, 1), /open$/u);
  assert.equal(cell(byTitle.get('Foundation') as DomElement, 2), '0 of 3', 'the progress of the epoch is the counts of its tasks');

  page.click(page.one('button[data-coai-key="item:src_mcp/tests/fixtures/plan-status/plan/epoch-1/e1-core/stories/s2-second/tasks/t2-declared"]'));
  assert.match(page.one('.coai-report').textContent, /Status: in progress, declared done, not gated/);
  assert.equal(page.one('.coai-plans__stale').hidden, true, 'a good answer is marked stale');
});
