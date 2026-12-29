import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { catalogHtml } from '../catalogPage';
import { type PanelState } from '../panelView';
import { type RoleRow } from '../roles';
import { rowsAfter } from '../rolesEdit';
import { panelState } from './panelPageHarness';
import { bubbled, pageTree, selectorsOf, type PageNode } from './pageTree';
import { runPageHtml } from './pageScriptHarness';

/**
 * E4.3 of research/PLAN_one_model_catalog.md: Roles & prompts on the new page — the Review roles tab's content drawn by the
 * panel, its edits posted as `roles` messages into the one editing core (`rolesHost.ts`), and ONE switch per role:
 * the catalog's `active` and the panel's `roleEnabled` read as one and written as one. Every control a test fires at
 * is taken from the page as drawn (`pageTree.ts`).
 */

function stateWith(rows: readonly RoleRow[] = [], roleEnabled: Readonly<Record<string, boolean>> = {}): PanelState {
  const base = panelState('reviewers');

  return {
    ...base,
    settings: { ...base.settings, roles: rows, roleEnabled: { ...base.settings.roleEnabled, ...roleEnabled } },
    roles: { rows, texts: {}, serverVersion: '', perSide: false, stranded: [] },
  };
}

/** What the page's scripts select at load, so they bind to what the page drew. */
const AT_LOAD = ['[data-setting]', '[data-prompt]', '[data-command]', '[data-tab]', '[data-pane]'];

/** The new page on Roles & prompts, drawn and running. */
function rolesPage(state: PanelState = stateWith()) {
  const html = catalogHtml(state, 'test-nonce', 'reviews/roles');
  const tree = pageTree(html);
  const page = runPageHtml(html, selectorsOf(tree, AT_LOAD), undefined, { value: undefined });

  return { page, pane: tree.one((node) => node.dataset.pane === 'reviews/roles', 'Roles & prompts pane') };
}

/** One role's block, and a control in it. */
function roleBlock(pane: PageNode, id: string): PageNode {
  return pane.one((node) => node.tagName === 'DETAILS' && node.dataset.id === id, `role ${id}`);
}

test('the roles\' controls post `roles` edits — a pick numbered, typing not — and report focus', () => {
  const { page, pane } = rolesPage();
  const block = roleBlock(pane, 'Architecture');
  const name = block.one((node) => node.dataset.field === 'name', 'the name box');
  name.value = 'Architecture, again';
  const active = block.one((node) => node.dataset.field === 'active', 'the switch');
  active.checked = false;
  const prompt = block.one((node) => node.dataset.rolePrompt !== undefined, 'a prompt');
  const text = prompt.one((node) => node.dataset.field === 'text', 'its box');
  text.value = 'What does this break?';
  const addPrompt = block.one((node) => node.dataset.addPrompt !== undefined, 'Add a prompt');

  bubbled(page, 'input', name);
  bubbled(page, 'change', active);
  bubbled(page, 'input', text);
  bubbled(page, 'click', addPrompt);
  bubbled(page, 'focusin', text);

  const roles = page.posted.filter((one) => one['type'] === 'roles');
  assert.deepEqual(roles.map((one) => one['edit']), [
    { type: 'edit', id: 'Architecture', field: 'name', value: 'Architecture, again' },
    { type: 'edit', id: 'Architecture', field: 'active', value: false },
    { type: 'editPrompt', id: 'Architecture', promptId: prompt.dataset.rolePrompt, field: 'text', value: 'What does this break?' },
    { type: 'addPrompt', id: 'Architecture' },
  ]);
  assert.deepEqual(roles.map((one) => one['seq'] !== undefined), [false, true, false, true], 'typing is numbered, or a pick is not');
  const focus = page.posted.filter((one) => one['type'] === 'focus').map(({ id, editing }) => ({ id, editing }));
  assert.deepEqual(focus, [{ id: `roles|Architecture|${prompt.dataset.rolePrompt}|text`, editing: true }]);
});

/** The rows and the panel's switches a bucket is drawn and guarded with. */
interface Switches {
  readonly rows: readonly RoleRow[];
  readonly roleEnabled: Readonly<Record<string, boolean>>;
}

/**
 * One bucket with exactly one role ON by the one rule (`rolesSwitch.switchedOn`) — and the same bucket with another
 * role ON beside it, which is what proves the refusal is about the count and not a switch that never moves.
 */
interface LastOn {
  readonly bucket: string;
  readonly last: string;
  readonly alone: Switches;
  readonly another: Switches;
}

/** A role of the person's own, active in the catalog — the second role of a bucket the shipped roles hold one of. */
function mine(id: string, stage: string): RoleRow {
  return { id, name: id, stage, programmingTask: true, active: true, prompts: [{ id: id.toLowerCase(), label: 'General' }] };
}

/**
 * EVERY bucket a round runs (E5.1b, and the plan round's finding: the guard is tested in each, not only the code bucket
 * the current page guards). In each the other role is active in the CATALOG but switched off by the panel's switch —
 * except the plan stage, whose roles have no second switch, so its other role is off in the catalog.
 */
const LAST_ON: readonly LastOn[] = [
  {
    bucket: 'plan',
    last: 'PlanCritique',
    alone: { rows: [{ ...mine('MyPlan', 'plan'), active: false }], roleEnabled: {} },
    another: { rows: [mine('MyPlan', 'plan')], roleEnabled: {} },
  },
  {
    bucket: 'code',
    last: 'Architecture',
    alone: {
      rows: [{ id: 'SecurityReliability', active: false }, { id: 'UxDxPerformance', active: false }],
      roleEnabled: { Conventions: false },
    },
    another: { rows: [{ id: 'SecurityReliability', active: false }, { id: 'UxDxPerformance', active: false }], roleEnabled: {} },
  },
  { bucket: 'documents', last: 'DocumentSummary', alone: { rows: [], roleEnabled: { DocumentReview: false } }, another: { rows: [], roleEnabled: {} } },
  {
    bucket: 'feature',
    last: 'FeatureReview',
    alone: { rows: [mine('MyFeature', 'feature')], roleEnabled: { MyFeature: false } },
    another: { rows: [mine('MyFeature', 'feature')], roleEnabled: {} },
  },
];

/** What the host's guard does with switching that role off. */
function hostSwitchOff(switches: Switches, id: string): string {
  return rowsAfter(switches.rows, { kind: 'edit', id, field: 'active', value: false }, new Set(), {}, switches.roleEnabled).kind;
}

for (const { bucket, last, alone, another } of LAST_ON) {
  test(`the host refuses to switch off the ${bucket} bucket's last role ON — the twin of the page's disabled switch`, () => {
    assert.equal(hostSwitchOff(alone, last), 'refused', `the host stored ${last} switched off, leaving the ${bucket} stage with no role ON`);
    assert.equal(hostSwitchOff(another, last), 'rows', `the host refused ${last} with another ${bucket} role ON`);
  });
}

// ---------------------------------------------------------------- E5.1b's code round, finding 0

// ---------------------------------------------------------------- E5.1b's code round, finding 1
