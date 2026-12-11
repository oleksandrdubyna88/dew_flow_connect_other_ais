import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { promises as fsp } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';
import { type AlsoMemory } from '../consultantAlsoMemory';
import { type PressPorts, pressConsultant, pressFor } from '../consultantManyHost';
import { consultSettingsFrom } from '../consultSettings';
import { type PanelFocus, type PanelState } from '../panelView';
import { settingMessageFrom, settingWrite } from '../settingRoute';
import { DEFAULTS } from '../settingsShape';
import { DEFAULT_VENDORS, type Vendor } from '../vendors';
import { bundleOf } from './bundleOf';
import { type Page, click, lastWrite, panelState, runPanel } from './panelPageHarness';
import { pageTree, type PageNode } from './pageTree';
import { ownedTemp } from './ownedTemp';

/**
 * E2.S3 of todo/PLAN_cons_asks_several_consultants.md, as a person meets it: the Consultant tab as it SHIPS (the page bundled and
 * minified, rendered, its own script run), a press on a control, the host's half acting on what the page posted, and the page drawn
 * again from what was then stored. Nothing here reads the page's source: every assertion is about what the RUN page draws or posts.
 *
 * <p>The host half is the real `pressConsultant` over fake ports (the provider needs `vscode`); the routing between the two is the real
 * `settingMessageFrom` / `settingWrite` / `pressFor`. Each assertion says what it would see if the behaviour it is about were deleted.</p>
 */

const PLACE = 'consultants/consultant';
const row = (id: string, runtime: Vendor['runtime'] = 'codex'): Vendor => ({ ...DEFAULT_VENDORS[0]!, id, runtime, plan: false, code: false, uses: ['consultant'], enabled: false });
/** `codex` is Claude Code's shipped consultant; the three others are rows a person could add. */
const ROWS: readonly Vendor[] = [row('codex'), row('claude', 'claude'), row('codex-2'), row('agy-2', 'antigravity'), row('deep-high')];

type CatalogHtml = (state: unknown, nonce: string, place: string) => string;
const shipped = ((): CatalogHtml => {
  const shim = { exports: {} as Record<string, unknown> };
  new Function('module', 'exports', bundleOf('catalogPage.ts', 'catalogHtml'))(shim, shim.exports);

  return shim.exports['catalogHtml'] as CatalogHtml;
})();

/** The Consultant tab over a stored map: what the host holds, and the page drawn from it. */
class Tab {
  saved = 0;
  memory: AlsoMemory = {};
  health = ownedTemp('coai-many-page-health');

  constructor(public stored: Record<string, unknown>) {}

  ports(): PressPorts {
    return {
      stored: () => this.stored,
      rows: () => ROWS,
      save: (value) => { this.stored = value as Record<string, unknown>; this.saved += 1; return Promise.resolve(); },
      dataDir: () => this.health,
      memory: { read: () => this.memory, write: (next) => { this.memory = next; return Promise.resolve(); } },
    };
  }

  /** The page, drawn from the stored map and run — with the control a repaint is to put the caret back in, when one is named. */
  page(focus?: PanelFocus): Page {
    const consult = consultSettingsFrom((key) => ({ consultants: this.stored, vendors: ROWS } as Record<string, unknown>)[key]);
    const state: PanelState = { ...panelState('consultant', { settings: { ...DEFAULTS, consult } }, focus), catalogRows: ROWS, consultAlsoMemory: this.memory };

    return runPanel(state, { html: shipped(state, 'test-nonce', PLACE) });
  }

  /** What the host does with the last thing the page posted — the setting of a picker, or a command. */
  async host(page: Page): Promise<string> {
    const sent = page.posted.at(-1)!;
    if (sent['type'] === 'command') {
      const press = pressFor(String(sent['command']), sent['id'] as string | undefined);
      assert.ok(press !== undefined, `the host does not know the command ${String(sent['command'])}`);

      return pressConsultant(press, this.ports());
    }
    const write = settingWrite(settingMessageFrom(lastWrite(page) as Parameters<typeof settingMessageFrom>[0]));
    assert.ok(write?.kind === 'caller' && write.key === 'consultantRow', 'the page posted something that is not a consultant pick');

    return pressConsultant({ kind: 'choose', caller: write.caller, position: write.position ?? 0, rowId: String(write.value) }, this.ports());
  }
}

/** One caller's pickers on the page, in place order — the first, the further ones, and the add picker last. */
function pickersOf(page: Page, caller: string) {
  return page.controls.filter((one) => one.dataset['setting'] === 'consultantRow' && one.dataset['caller'] === caller)
    .sort((a, b) => Number(a.dataset['position']) - Number(b.dataset['position']));
}

/** The caller's section of the page as a tree, for what it says. */
function callerNode(page: Page, caller: string): PageNode {
  return pageTree(page.html).one((node) => node.dataset['caller'] === caller && node.className === 'consult-caller', `${caller}'s consultants`);
}

const labelsOf = (node: PageNode): readonly string[] => node.find((one) => one.tagName === 'LABEL').map((one) => one.text().replace(/^\?/u, '').trim());
const buttonsOf = (node: PageNode, command: string): readonly (string | undefined)[] => node.find((one) => one.dataset['command'] === command).map((one) => one.dataset['id']);

test('adding a second consultant: the add picker posts its place, the host stores an also behind the shipped pair, and the page draws two pickers', async () => {
  const tab = new Tab({});
  const first = tab.page();

  assert.deepEqual(pickersOf(first, 'claude').map((one) => one.dataset['position']), ['0', '1'], 'a caller on its shipped pair draws its picker and the one that adds');
  assert.deepEqual(pickersOf(first, 'claude')[1]!.options.map((one) => one.value), ['', 'claude', 'codex-2', 'agy-2', 'deep-high'],
    'the add picker offers the prompt and every ticked row but the one already asked (codex)');
  const add = pickersOf(first, 'claude')[1]!;
  add.value = 'agy-2';
  add.fire('change');

  const sent = lastWrite(first);
  // Would see position undefined (so the host replaces the FIRST consultant with agy-2) if the page did not send the place.
  assert.equal(sent['position'], '1', 'the page says which place the pick is for');
  assert.equal(await tab.host(first), '');
  // Would see {claude: {vendor: 'agy-2'}} — the first replaced — if the place were ignored; or nothing if the add were refused.
  assert.deepEqual(tab.stored, { claude: { vendor: 'codex', also: [{ vendor: 'agy-2' }] } });

  const second = tab.page();
  const node = callerNode(second, 'claude');
  assert.deepEqual(labelsOf(node).slice(0, 2), ['Claude Code asks', 'and also asks'], 'the first keeps its label and the further one says it asks too');
  assert.deepEqual(pickersOf(second, 'claude').slice(0, 2).map((one) => one.value), ['', 'agy-2'], 'each picker holds its own consultant');
  assert.deepEqual(buttonsOf(node, 'removeConsultant'), ['claude:0', 'claude:1'], 'with more than one, each can be removed');
  assert.match(node.text(), /answer one cons call at the same time/, 'the line that says what asking several means is drawn once there are several');
  assert.equal(tab.saved, 1, 'one press is one write');
});

test('removing the second consultant returns the caller to one picker and to the stored shape of today', async () => {
  const tab = new Tab({ claude: { vendor: 'codex', also: [{ vendor: 'agy-2' }] } });
  const page = tab.page();

  click(page, 'removeConsultant', 'claude:1');
  assert.equal(await tab.host(page), '');

  // Would see the same two pickers if the Remove link posted nothing or the host ignored it.
  assert.deepEqual(tab.stored, {}, 'the shipped pair alone is stored as nothing, not as an empty also');
  const after = tab.page();
  assert.equal(pickersOf(after, 'claude').filter((one) => !one.id.endsWith('-add')).length, 1, 'one consultant picker is drawn');
  // Would see a Remove link on the only consultant if the link did not depend on there being more than one: a caller always asks one.
  assert.deepEqual(buttonsOf(callerNode(after, 'claude'), 'removeConsultant'), []);
});

test('removing the first makes the second the first: it is drawn as "<caller> asks", its health files are the caller\'s now, and the removed one\'s are gone', async () => {
  const tab = new Tab({ claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }] } });
  tab.health = ownedTemp('coai-many-page');
  const dir = join(tab.health, 'consultations', 'health');
  await fsp.mkdir(dir, { recursive: true });
  await fsp.writeFile(join(dir, 'claude.answer.json'), '{"owner":"codex-2"}', 'utf8');
  await fsp.writeFile(join(dir, 'also-claude-agy-2.answer.json'), '{"owner":"agy-2"}', 'utf8');
  const page = tab.page();

  click(page, 'removeConsultant', 'claude:0');
  assert.equal(await tab.host(page), '');

  assert.deepEqual(tab.stored, { claude: { vendor: 'agy-2' } });
  const after = tab.page();
  const pickers = pickersOf(after, 'claude');
  // Would see 'codex-2' as the first picker's value (the removal dropped the wrong place) or two pickers (nothing removed).
  assert.equal(pickers[0]!.value, 'agy-2', 'the second consultant is the caller\'s first now');
  assert.deepEqual(labelsOf(callerNode(after, 'claude')).slice(0, 1), ['Claude Code asks']);
  // Would still read codex-2's answer if the health files stayed where they were: the page would show the removed consultant's result under agy-2.
  assert.equal(JSON.parse(await fsp.readFile(join(dir, 'claude.answer.json'), 'utf8')).owner, 'agy-2');
  await assert.rejects(fsp.readFile(join(dir, 'also-claude-agy-2.answer.json'), 'utf8'), /ENOENT/);
});

test('a full caller draws no add picker, and has one again after a removal', async () => {
  const tab = new Tab({ claude: { vendor: 'codex', also: [{ vendor: 'agy-2' }, { vendor: 'deep-high' }] } });
  const full = tab.page();

  // Would see an add picker (a fourth consultant offered) if the three-model ceiling were not drawn.
  assert.deepEqual(pickersOf(full, 'claude').map((one) => one.dataset['position']), ['0', '1', '2']);

  click(full, 'removeConsultant', 'claude:2');
  await tab.host(full);

  assert.deepEqual(pickersOf(tab.page(), 'claude').map((one) => one.dataset['position']), ['0', '1', '2'], 'two consultants and the picker that adds the third');
  assert.equal(pickersOf(tab.page(), 'claude')[2]!.id.endsWith('-add'), true);
});

test('each picker says what is wrong with ITS pick: a stranded further pick, the caller\'s own vendor, and ticked rows not yet asked', () => {
  const tab = new Tab({ claude: { vendor: 'codex-2', also: [{ vendor: 'gone-row' }] }, gemini: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }] } });
  const strandedPage = tab.page();
  const fields = (page: Page, caller: string): readonly PageNode[] => callerNode(page, caller).find((one) => one.className === 'field consult-pick');

  // Would see the note under the FIRST picker (or none) if notes were drawn once per caller instead of per picker.
  assert.doesNotMatch(fields(strandedPage, 'claude')[0]!.text(), /no longer on Models/);
  assert.match(fields(strandedPage, 'claude')[1]!.text(), /gone-row is no longer on Models\. This caller keeps asking for it until you pick another\./);
  // Antigravity is Gemini CLI's own vendor: the word belongs under the picker that holds it, not under codex-2's.
  assert.match(fields(strandedPage, 'gemini')[1]!.text(), /same vendor as the caller/);
  assert.doesNotMatch(fields(strandedPage, 'gemini')[0]!.text(), /same vendor as the caller/);

  const pair = new Tab({ codex: { vendor: 'claude', also: [{ vendor: 'codex-2' }] } }).page();
  const hints = callerNode(pair, 'codex').find((one) => one.className.includes('unpicked')).map((one) => one.text()).join(' ');
  // Would name codex-2 as a ticked row that is not asked, if the note ignored the models already added.
  assert.doesNotMatch(hints, /codex-2/);
});

test('an older window took the also away: the note offers the models back, nothing is restored until the press, and the press puts them back', async () => {
  const tab = new Tab({ claude: { vendor: 'codex-2' } });
  tab.memory = { claude: { first: 'codex-2', also: [{ vendor: 'agy-2' }] } };
  const page = tab.page();

  // Would see no note (and no way back) if the memory were not read, and a note on every caller if it were not per caller.
  assert.match(callerNode(page, 'claude').text(), /agy-2.*gone from the setting/);
  assert.deepEqual(buttonsOf(callerNode(page, 'claude'), 'restoreAlso'), ['claude']);
  assert.deepEqual(buttonsOf(callerNode(page, 'codex'), 'restoreAlso'), []);
  assert.equal(tab.saved, 0, 'seeing the note writes nothing');
  assert.deepEqual(tab.stored, { claude: { vendor: 'codex-2' } }, 'nothing is restored without the press');

  click(page, 'restoreAlso', 'claude');
  assert.equal(await tab.host(page), '');

  assert.deepEqual(tab.stored, { claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }] } });
  assert.doesNotMatch(callerNode(tab.page(), 'claude').text(), /gone from the setting/, 'the note goes once they are back');
});

test('a caller whose first consultant was changed here is not told an older window removed anything', () => {
  const tab = new Tab({ claude: { vendor: 'deep-high' } });
  tab.memory = { claude: { first: 'codex-2', also: [{ vendor: 'agy-2' }] } };

  // Would see the note if the guard compared only the also and not the first consultant it was written beside.
  assert.doesNotMatch(callerNode(tab.page(), 'claude').text(), /gone from the setting/);
});

test('a repaint puts the caret back in the picker that was being edited, not in its namesake: the pickers of one caller share a setting and a caller', () => {
  const tab = new Tab({ claude: { vendor: 'codex', also: [{ vendor: 'agy-2' }] } });
  const [first, second] = pickersOf(tab.page({ id: 'consultantRow|||claude|1', start: 0, end: 0 }), 'claude');

  // Would see the FIRST picker focused (the page names a control by setting, caller and role alone) if the place were not part of the name,
  // and nobody focused if the name the page gives a picker were one the host's whitelist for a focus id refuses.
  assert.equal(second!.focused, true, 'the picker being edited is the one refocused');
  assert.equal(first!.focused, false, 'a namesake picker of the same caller took the focus');
  const [firstAgain, secondAgain] = pickersOf(tab.page({ id: 'consultantRow|||claude|0', start: 0, end: 0 }), 'claude');
  assert.equal(firstAgain!.focused, true, 'the first picker is a place too');
  assert.equal(secondAgain!.focused, false);
});
