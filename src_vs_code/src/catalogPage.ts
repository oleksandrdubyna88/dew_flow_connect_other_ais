import { IDLE } from './busySnapshot';
import { CATALOG_CSS } from './catalogCss';
import { catalogScript } from './catalogPageScript';
import { CATALOG_TABS, type CatalogTab } from './catalogPlaces';
import { placeBody } from './catalogSections';
import { CONFIRM_DIALOG } from './catalogShell';
import { modelsTabHtml } from './modelsTab';
import { liveRegions, pageDocument, type PanelState } from './panelView';
import { BLANK_REGIONS, liveRegion } from './panelSurface';
import { type PathFinding, missingAt } from './pathFindings';
import { settingsTextCss } from './settingsPage';
import { type TabMark, tabStrip } from './tabStrip';
import { TEAM_MANAGE_CSS } from './teamManageView';
import { textControlsHtml, textOf } from './textControls';

/**
 * The Settings page (E3) — painted in the ONE Settings slot, the only page there since
 * E5.1 step 5 removed the page it replaced and the preview switch between them. It is drawn into the panel's document
 * (`pageDocument`: its policy, its writes, its commands, its busy marks and focus restore) with its own body, sheet and
 * script.
 *
 * <p>The body is drawn PLACE-NEUTRAL — every pane hidden, no tab chosen — and the place the host holds reaches the page
 * only as a script literal: the body is the paint key, and a place drawn into it would reload the page after every
 * press (D6).</p>
 */

/** The top strip: `ctab-<id>` controls `cpane-<id>`. */
const TOP_STRIP = { tab: 'ctab-', panel: 'cpane-', label: 'Settings', strip: 'catalog', roving: true } as const;

/** One tab's sub-strip: a sub-tab's key is its whole place, so the page's one click handler tells the two apart. */
function subStrip(tab: CatalogTab, findings: readonly PathFinding[]): string {
  const names = { tab: `ctab-${tab.id}-`, panel: `cpane-${tab.id}-`, label: tab.label, strip: `catalog-${tab.id}`, roving: true };

  return tabStrip(tab.subs.map((sub) => ({ key: `${tab.id}/${sub.id}`, slug: sub.id, label: sub.label, ...markFor(`${tab.id}/${sub.id}`, findings) })), '', names);
}

/**
 * The count badge a tab carries for the MISSING paths under its place (the "paths per side" plan E5.5) — nothing for
 * none, so a page with no finding is the page it always was. The top tab counts every sub-place under it.
 */
function markFor(place: string, findings: readonly PathFinding[]): { readonly mark?: TabMark } {
  const count = missingAt(findings, place);

  return count === 0 ? {} : { mark: { count, label: `${count} missing ${count === 1 ? 'folder or path' : 'folders or paths'}` } };
}

/** A place's content, in a readable column (E4.1). */
function placeContent(place: string, state: PanelState): string {
  return `<div class="moved">\n${placeBody(place, state)}\n</div>`;
}

function subPanes(tab: CatalogTab, state: PanelState): string {
  return tab.subs.map((sub) => `<div id="cpane-${tab.id}-${sub.id}" class="subpane" role="tabpanel" aria-labelledby="ctab-${tab.id}-${sub.id}"`
    + ` tabindex="0" data-pane="${tab.id}/${sub.id}" hidden>${placeContent(`${tab.id}/${sub.id}`, state)}</div>`).join('\n');
}

/** What a tab holds: Models is built here; every other place draws its builder (`catalogSections.ts`). */
function paneBody(tab: CatalogTab, state: PanelState): string {
  if (tab.module !== undefined) {
    return embeddedRoot(tab.module);
  }

  return tab.id === 'models' ? modelsTabHtml(state) : placesBody(tab, state);
}

/** An embedded page: an empty root until the tab is first shown, then the page's own script fills it (`embeddedPageScript.ts`). Nothing of the page is in this markup, which is the paint key.*/
const embeddedRoot = (module: string): string => `<div class="embedded" data-module="${module}"></div>`;

function placesBody(tab: CatalogTab, state: PanelState): string {
  return tab.subs.length === 0 ? placeContent(tab.id, state) : `${subStrip(tab, state.pathFindings ?? [])}\n${subPanes(tab, state)}`;
}

function pane(tab: CatalogTab, state: PanelState): string {
  return `<section id="cpane-${tab.id}" class="pane sec-${tab.id}" role="tabpanel" aria-labelledby="ctab-${tab.id}" tabindex="0"`
    + ` data-pane="${tab.id}" hidden>\n${paneBody(tab, state)}\n</section>`;
}

/** The page's body — and its paint key: no held place, no header, nothing that moves by the host's push. */
export function catalogBody(state: PanelState): string {
  const tabs = CATALOG_TABS.map((tab) => ({ key: tab.id, label: tab.label, ...markFor(tab.id, state.pathFindings ?? []) }));

  return ['<main class="settings catalog">', tabStrip(tabs, '', TOP_STRIP), ...CATALOG_TABS.map((tab) => pane(tab, state)), '</main>'].join('\n');
}

const baseOf = (embedded: EmbeddedSource | undefined): string => embedded?.base ?? '';
const policyOf = (embedded: EmbeddedSource | undefined): { readonly cspSource?: string } => (embedded === undefined ? {} : { cspSource: embedded.cspSource });

/** Where the embedded pages' files come from: the address of `dist/pages` in the webview, and the webview's `cspSource`. */
export interface EmbeddedSource {
  readonly base: string;
  readonly cspSource: string;
}

/** The key leaves the live region of this page blank; the document is drawn with what the region holds now. */
const filled = (body: string, state: PanelState): string => body.replace(liveRegion('teamServers', BLANK_REGIONS), () => liveRegion('teamServers', liveRegions(state)));

/** What the slot paints on. */
export function catalogKey(state: PanelState): string {
  return catalogBody(state);
}

/** The header: the page's name and the text controls — outside the paint key. */
function catalogHead(state: PanelState): string {
  const { size, tone } = textOf(state);

  return `<header class="settingsHead"><h1>Settings</h1>${textControlsHtml(size, tone)}</header>`;
}

/**
 * The page's whole document.
 *
 * @param place the place the host holds (`catalogPlaces.ts`); it reaches the script, never the markup
 * @param body the body when the caller has already built it (it is the paint key) — built here otherwise
 * @param embedded where the embedded pages' files are served from (`dist/pages` as a webview address) and the webview's `cspSource`; without it a module tab says it has no files to load
 */
export function catalogHtml(state: PanelState, nonce: string, place: string, body = catalogBody(state), embedded?: EmbeddedSource): string {
  const { size, tone } = textOf(state);

  return pageDocument(`${catalogHead(state)}\n${filled(body, state)}\n${CONFIRM_DIALOG}`, nonce, state.focus, {
    css: CATALOG_CSS + TEAM_MANAGE_CSS + settingsTextCss(size, tone),
    script: catalogScript(place, baseOf(embedded)),
    ...policyOf(embedded),
  }, state.busy ?? IDLE);
}
