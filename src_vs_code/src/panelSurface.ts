import { escapeHtml } from './escapeHtml';


/**
 * Which webview a section is drawn on, and how a page of sections becomes markup and a paint key.
 *
 * <p>Pure, and generic over the state it renders, so it imports nothing from `panelView.ts`: the section
 * builders live there and are private, and a registry module that needed them would be an import cycle.
 * `panelView.ts` declares its sections as data of this shape; this module owns what is done with them.</p>
 *
 * <p><b>The paint key is the markup itself</b> (F1). It used to be a list of
 * state fields kept beside the markup by hand, and ten fields the page draws were missing from it — so a
 * probe that answered after the first paint changed the state, left the key where it was, and never
 * reached the screen. A key made of what is DRAWN cannot miss a field, because it is not a list. What it
 * leaves out it leaves out on purpose: the live regions, which are patched rather than repainted, and the
 * open/closed state of a section, which only the page itself ever changes.</p>
 */

/**
 * The regions a live message patches in place. Everything else on a page is a control.
 *
 * <p>`qconsults` is **Active questions** (S4): it REPLACED the `questions` region
 * that drew "A review is waiting on you", so a question waiting on the person is drawn once — beside whatever the
 * consultants answered — and stays where that region stood, first and never collapsible.</p>
 *
 * <p>`teamServers` is the one on the Settings page: a CLI that is being updated moves its card every few seconds, and the page around it must stay usable.</p>
 */
export const LIVE_REGION_IDS = ['qconsults', 'designGates', 'architectureGates', 'manualTests', 'notifications', 'teamServers'] as const;
export type LiveRegionId = (typeof LIVE_REGION_IDS)[number];
export type Regions = Readonly<Record<LiveRegionId, string>>;

/** Every region empty — what a paint key is built with, so a live change can never move the key. */
export const BLANK_REGIONS: Regions = { qconsults: '', designGates: '', architectureGates: '', manualTests: '', notifications: '', teamServers: '' };

/**
 * The webviews a section can be drawn on — the list every page-wide test iterates.
 *
 * <p>A test that checks "every control on the panel" by rendering ONE page goes vacuous rather than
 * red the day a section moves to another page, so those tests walk this list instead of naming a page.</p>
 */
export const SURFACE_IDS = ['sidebar', 'settings'] as const;
export type SurfaceId = (typeof SURFACE_IDS)[number];

/** One section of a page: what it is called, where it is drawn, and its body. */
export interface SectionSpec<S> {
  /** Letters only: it is an id fragment (`pane-<id>`, `tab-<id>`) and the `data-section` value the tests scan with `[a-zA-Z]+`. */
  readonly id: string;
  readonly title: string;
  readonly surface: SurfaceId;
  /** Ready HTML at the right of the section's header (`disclosure`). */
  readonly tool?: string;
  /** The body, given the live regions to embed — blank when a key is being built. */
  readonly body: (state: S, live: Regions) => string;
}

/** A live region's wrapper, the element the page's script patches by id. */
export function liveRegion(id: LiveRegionId, live: Regions): string {
  return `<div id="live-${id}">${live[id]}</div>`;
}

/** The sections a surface draws, in declaration order. */
export function sectionsOn<S>(specs: readonly SectionSpec<S>[], surface: SurfaceId): readonly SectionSpec<S>[] {
  return specs.filter((spec) => spec.surface === surface);
}

/** @param tool ready HTML at the right of the header: a control that belongs to the whole section */
export function disclosure(id: string, title: string, open: boolean, body: string, tool = ''): string {
  return `<details class="section sec-${id}" data-section="${id}"${open ? ' open' : ''}>
  <summary>${escapeHtml(title)}${tool}</summary>
${body}
</details>`;
}

/**
 * The sidebar's body: Active questions first, never collapsible, then one disclosure per section.
 *
 * @param open the sections the person has open — drawn, and deliberately NOT part of the key
 */
export function sidebarBody<S>(
  specs: readonly SectionSpec<S>[],
  state: S,
  open: readonly string[],
  live: Regions,
): string {
  return [
    liveRegion('qconsults', live),
    ...sectionsOn(specs, 'sidebar').map((spec) => disclosure(spec.id, spec.title, open.includes(spec.id), spec.body(state, live), spec.tool)),
  ].join('\n');
}

/**
 * What a surface paints on: its body with every live region blank and every section closed.
 *
 * <p>Closed, because only the PAGE opens or closes a section: a toggle arrives here already drawn, so a
 * key that moved with it reloaded the whole webview a few seconds later to show exactly what was on
 * screen — dropping the scroll position and any open dropdown with it (F10). A repaint made for any
 * other reason still draws the sections open that the person opened.</p>
 */
export function sidebarKey<S>(specs: readonly SectionSpec<S>[], state: S): string {
  return sidebarBody(specs, state, [], BLANK_REGIONS);
}
