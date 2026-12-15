/**
 * Where the Settings page can open (research/PLAN_one_model_catalog.md, E3.1; D11): tabs, their sub-tabs, and a place
 * for every id the old page answered to.
 *
 * <p>A PLACE is `tab` or `tab/sub` — the one string the host holds and the page's script opens, so a deep link names a
 * sub-tab too (the mockup's hash named the tab alone). Pure: the host holds it, the page draws from it, tests read it.</p>
 */

/** One sub-tab: its id within its tab, and what the strip says. */
export interface CatalogSub {
  readonly id: string;
  readonly label: string;
}

/** One tab of the Settings page, and its sub-tabs — none for a tab that is one page. */
export interface CatalogTab {
  readonly id: string;
  readonly label: string;
  readonly subs: readonly CatalogSub[];
  /**
   * The id of an EMBEDDED page this tab shows (`pages/<module>.ts`, bundled to `dist/pages/<module>.js`): the pane is an empty root, and the page's script is loaded and mounted
   * when the tab is first shown, never with the Settings page (research/PLAN_settings_tabs.md, D1). A tab with a module has no sub-tabs.
   */
  readonly module?: string;
}

/** The tabs, in the order the redesign gave them (research/PLAN_one_model_catalog.md, E3). */
export const CATALOG_TABS: readonly CatalogTab[] = [
  { id: 'models', label: 'Models', subs: [] },
  {
    id: 'reviews',
    label: 'Reviews',
    subs: [
      { id: 'stages', label: 'Stages' },
      { id: 'roles', label: 'Roles & prompts' },
      { id: 'gate', label: 'The gate' },
      { id: 'limits', label: 'Limits' },
    ],
  },
  { id: 'consultants', label: 'Cons & consask', subs: [{ id: 'consultant', label: 'Cons' }, { id: 'qconsult', label: 'Consask' }] },
  { id: 'chat', label: 'Chat', subs: [] },
  {
    id: 'setup',
    label: 'Setup',
    subs: [
      { id: 'keys', label: 'Vendor keys' },
      { id: 'team', label: 'Team servers' },
      { id: 'mcp', label: 'MCP server' },
      { id: 'side', label: 'This side' },
    ],
  },
  { id: 'promptsCommands', label: 'Prompts & Commands', subs: [], module: 'prompts' },
  { id: 'plans', label: 'Plans', subs: [], module: 'plans' },
];

/**
 * Every id the old Settings page answered to, and the place that holds it now (D11). `catalogPlaces.test.ts` holds the
 * ids literally — the old page's sections, which it once read them from, go in E5.1 — so an id dropped from here is a
 * red test, not a deep link that opens the first tab.
 */
export const OLD_TAB_PLACES: Readonly<Record<string, string>> = {
  reviewers: 'models',
  chat: 'chat',
  consultant: 'consultants/consultant',
  questionconsultant: 'consultants/qconsult',
  securityLane: 'reviews/stages',
  prompts: 'reviews/stages',
  gate: 'reviews/gate',
  limits: 'reviews/limits',
  keys: 'setup/keys',
  teamServers: 'setup/team',
  side: 'setup/side',
  server: 'setup/mcp',
};

/** The page a place shows (the `module` of its tab), or nothing: `plans` shows the page `plans`; `reviews/gate` shows none. */
export function moduleOfPlace(place: string): string | undefined {
  return CATALOG_TABS.find((tab) => tab.id === place.split('/')[0])?.module;
}

/**
 * How a place is named in a sentence — `Consultants › Question consultant`, `Models` — from the one list that names the
 * tabs, so a notice and the strip cannot call one place two things. An unknown place is named as it was given.
 */
export function placeLabel(place: string): string {
  const [tabId, subId] = place.split('/');
  const tab = CATALOG_TABS.find((one) => one.id === tabId);
  const sub = tab?.subs.find((one) => one.id === subId);
  if (tab === undefined) {
    return place;
  }

  return sub === undefined ? tab.label : `${tab.label} › ${sub.label}`;
}

/** A place as the page opens it: a tab with sub-tabs always names one (its first, when only the tab was named). */
function canonical(requested: string): string {
  const [tabId, subId] = requested.split('/');
  const tab = CATALOG_TABS.find((one) => one.id === tabId);

  return tab === undefined ? '' : placeIn(tab, subId);
}

/** A place within one tab: the tab alone when it has no sub-tabs, else one of its sub-tabs — '' for anything else. */
function placeIn(tab: CatalogTab, subId: string | undefined): string {
  if (tab.subs.length === 0) {
    return subId === undefined ? tab.id : '';
  }

  return subPlace(tab, subId ?? tab.subs[0]!.id);
}

function subPlace(tab: CatalogTab, subId: string): string {
  return tab.subs.some((sub) => sub.id === subId) ? `${tab.id}/${subId}` : '';
}

/**
 * The place to hold after a request — the page pressed a tab, or `coai.openSettings` was run with an argument: an old
 * id is taken to its new place, a place or a bare tab is taken as it is, and ANYTHING else leaves the held place as it
 * was (the command is reachable from the palette and `executeCommand`, so its argument can be anything at all).
 */
export function placeOf(requested: unknown, held: string): string {
  return askedPlace(requested) || canonical(held) || 'models';
}

/** What a request names — an old id taken to its new place — or '' for anything that names no place. */
function askedPlace(requested: unknown): string {
  return typeof requested === 'string' ? canonical(OLD_TAB_PLACES[requested] ?? requested) : '';
}
