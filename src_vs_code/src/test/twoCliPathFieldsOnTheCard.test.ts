import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { catalogHtml } from '../catalogPage';
import { cliPathRefusal, vendorFieldWrite } from '../cliPathSave';
import { type PanelState } from '../panelView';
import { pathForThisSide, type ExecutableSide, type PathFamily } from '../pathFamily';
import { keptPerSide, settingMessageFrom, settingWrite } from '../settingsShape';
import { type SeenSide, type SidesView } from '../sidesSeen';
import { DEFAULT_VENDORS, vendorsFrom, type Vendor } from '../vendors';
import { lastWrite, panelState, runPanel, type Page } from './panelPageHarness';
import { type PageNode, pageTree } from './pageTree';

/**
 * The Models card draws TWO CLI-path fields once both sides are known (research/PLAN_paths_per_side.md E4.1): this side's
 * first, labelled *This side — Windows*, then the other side's in a `fieldset` whose `legend` names it and the day it was
 * last seen, with the caption *Used by the server on that side. This window does not check it.* — editable as text, no
 * Browse. One field otherwise, exactly as before. The other side's box saves through the panel's ONE vendor write with
 * THAT side's family (`vendorFieldWrite` → `savedCliPath`), so the page is saved and RE-RENDERED here: the other box
 * shows what was typed, this side's box is unchanged, and each family resolves what its box shows. A path of this side's
 * OS typed into the other box is refused BESIDE the box. **Restore** sits beside the field while a previously saved value
 * is missing. The page is RUN (`runPanel`) and read back as the tree it drew.
 */

const DAY = 24 * 60 * 60 * 1000;
const NOW = Date.UTC(2026, 9, 11, 12, 0, 0);
const WIN_KEY = 'local|C:/Users/me/AppData/Roaming/Code/User/globalStorage/remsoftdev.connect-other-ais';
const WSL_KEY = 'wsl|Ubuntu|/home/me/.vscode-server/data/User/globalStorage/remsoftdev.connect-other-ais';

function seen(side: string, family: PathFamily, label: string, daysAgo: number): SeenSide {
  return { side, family, label, firstSeen: NOW - 60 * DAY, lastSeen: NOW - daysAgo * DAY };
}

const WINDOWS_HERE = { key: WIN_KEY, family: 'windows' as const, label: 'Windows' };

/** A Windows window that saw a WSL window two days ago — both families known. */
const BOTH_FROM_WINDOWS: SidesView = { here: WINDOWS_HERE, seen: [seen(WIN_KEY, 'windows', 'Windows', 0), seen(WSL_KEY, 'posix', 'WSL: Ubuntu', 2)], mode: 'auto', now: NOW };

const row = (over: Partial<Vendor> = {}): Vendor =>
  vendorsFrom([{ ...DEFAULT_VENDORS[0]!, id: 'codex-a', runtime: 'codex', model: 'gpt-6.1-sol', enabled: true, executablePath: 'C:\\tools\\codex.exe', ...over }])[0]!;

function stateOf(vendors: readonly Vendor[], family: PathFamily, sides: SidesView | undefined, over: Partial<PanelState> = {}): PanelState {
  return { ...panelState('reviewers'), vendors, hostFamily: family, ...(sides === undefined ? {} : { sides }), ...over };
}

function opened(state: PanelState): { readonly page: Page; readonly tree: PageNode } {
  const page = runPanel(state, { html: catalogHtml(state, 'test-nonce', 'models') });

  return { page, tree: pageTree(page.html) };
}

/** Every CLI-path box of a row, in the order the card drew them. */
function boxesOf(tree: PageNode, id: string): readonly PageNode[] {
  return tree.find((node) => node.tagName === 'INPUT' && node.dataset['vendor'] === id && (node.dataset['setting'] ?? '').startsWith('executablePath'));
}

const side = (family: PathFamily): ExecutableSide => ({ family, systemDrive: 'C:', fileAt: () => 'unknown' });

test('typing into the other side\'s box saves ONLY that side\'s value; re-rendered, it shows what was typed, this side\'s box is unchanged, and each side resolves what its box shows', () => {
  const before = row({ executablePath: 'C:\\tools\\codex.exe' });
  const { page } = opened(stateOf([before], 'windows', BOTH_FROM_WINDOWS));
  const theirs = page.controls.find((one) => one.dataset['setting'] === 'executablePath.posix' && one.dataset['vendor'] === 'codex-a');
  assert.ok(theirs !== undefined, 'the page draws no WSL / Linux box to type into');
  theirs.value = '/home/me/.local/bin/codex';
  theirs.fire('change');

  // The host's write, as the panel routes it: the one vendor write, with this window's family.
  const write = settingWrite(settingMessageFrom(lastWrite(page)));
  assert.ok(write?.kind === 'vendor', 'the box posted no vendor write');
  assert.equal(cliPathRefusal(write.key, write.value, 'windows'), '', 'a WSL path typed into the WSL box was refused');
  const after = vendorsFrom([{ ...before, ...vendorFieldWrite(before, write.key, write.value, 'windows') }])[0]!;
  assert.equal(after.executablePath, 'C:\\tools\\codex.exe', 'the other side\'s save touched the legacy value an older reader on this side runs');
  assert.equal(after.executablePathBySide?.mirrored, before.executablePathBySide?.mirrored ?? 'C:\\tools\\codex.exe');

  const [mine, again] = boxesOf(opened(stateOf([after], 'windows', BOTH_FROM_WINDOWS)).tree, 'codex-a') as [PageNode, PageNode];
  assert.equal(again.value, '/home/me/.local/bin/codex', 're-rendered, the WSL box lost what was typed');
  assert.equal(mine.value, 'C:\\tools\\codex.exe', 're-rendered, this side\'s box changed');
  assert.equal(pathForThisSide(after, side('posix')).path, again.value, 'the WSL side does not run what its box shows');
  assert.equal(pathForThisSide(after, side('windows')).path, mine.value, 'the Windows side does not run what its box shows');
});

test('the host refuses the other side\'s box while this side keeps its own settings, whatever was typed; this side\'s box and shared settings are not touched', () => {
  const refuse = cliPathRefusal;
  const refused = /^'\/home\/me\/\.local\/bin\/codex' was not saved — this side keeps its own settings; set the other side's value from a window on that side\.$/u;

  assert.match(refuse('executablePath.posix', '/home/me/.local/bin/codex', 'windows', true), refused,
    'a WSL path typed into the WSL / Linux box of a Windows window that keeps its own settings would be saved into this side\'s own settings');
  assert.match(refuse('executablePath.windows', 'C:\\tools\\codex.exe', 'posix', true), /^'C:\\tools\\codex\.exe' was not saved — this side keeps its own settings/u, 'the mirror, from a WSL window');
  assert.match(refuse('executablePath.posix', '  ', 'windows', true), /^Clearing the box was not saved — this side keeps its own settings/u, 'clearing the other side\'s box is a write too');
  assert.equal(refuse('executablePath', 'C:\\tools\\codex.exe', 'windows', true), '', 'this side\'s own box was refused');
  assert.equal(refuse('model', 'gpt', 'windows', true), '', 'a field that is no CLI path was refused');
  assert.equal(refuse('executablePath.posix', '/home/me/.local/bin/codex', 'windows', false), '', 'shared settings refuse a WSL path in the WSL box');

  // What the provider hands in — `writesTheOverlay(config, 'vendors')` — by the switch.
  assert.equal(keptPerSide(true, 'vendors'), true, 'with coai.perSideSettings on, vendors is not called this side\'s own');
  assert.equal(keptPerSide(false, 'vendors'), false, 'with coai.perSideSettings off, vendors is called this side\'s own');
});
