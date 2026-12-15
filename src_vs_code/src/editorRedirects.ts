/**
 * The commands that opened the Review roles and Chat presets tabs (and the Gate commands tab, removed in v2) — tabs deleted by
 * research/PLAN_one_model_catalog.md E5.1 step 4, whose editors are places of the Settings page now. Each command stays for
 * one more release as a REDIRECT to its place, the way T5 keeps the restore command: a keybinding of somebody's own,
 * or a habit, still lands somewhere useful (the plan round's finding 0).
 *
 * <p>Pure: the host hands in how to register a command and how to open the page, so a test runs every row.</p>
 */
import { CATALOG_TABS } from './catalogPlaces';

/**
 * `coai.openPage` takes the id of a page; each page is a tab of the Settings page now, so the ids are DERIVED from the one list of tabs (`catalogPlaces.ts`): every tab that names a `module` maps that module to the
 * tab's place. A new embedded tab is a new row there and nothing here.
 */
export const PAGE_IDS: Readonly<Record<string, string>> = Object.fromEntries(CATALOG_TABS.flatMap((tab) => (tab.module === undefined ? [] : [[tab.module, tab.id] as const])));

/** Each redirected command, and the place of the Settings page that holds its editor (`catalogPlaces.ts`). */
export const EDITOR_PLACES: Readonly<Record<string, string>> = {
  'coai.editRoles': 'reviews/roles',
  'coai.editChatPresets': 'chat',
  // The Prompts and Commands page and the Plans page are tabs of the Settings page (research/PLAN_settings_tabs.md, D6): their toolbar buttons are gone, their commands stay.
  'coai.openPromptsPage': placeOfPage('prompts'),
  'coai.showPlans': placeOfPage('plans'),
};

/** The command that opens a page by its id. */
export const OPEN_PAGE_COMMAND = 'coai.openPage';

/** The place `coai.openPage` opens for an argument; an id that is not a page is refused with the ids that are. */
export function placeOfPage(id: unknown): string {
  const place = typeof id === 'string' && Object.hasOwn(PAGE_IDS, id) ? PAGE_IDS[id] : undefined;
  if (place !== undefined) {
    return place;
  }

  throw new Error(`ConnectOtherAIs: ${namedPage(id)} is not a page of this extension; legal pages: ${Object.keys(PAGE_IDS).join(', ')}`);
}

const namedPage = (id: unknown): string => (typeof id === 'string' && id !== '' ? `"${id.slice(0, 40)}"` : 'no page id');

/**
 * Registers the redirects.
 *
 * @param register the host's `registerCommand`, handed each command and what it runs
 * @param openSettingsAt opens the one Settings tab of this window at a place, or brings it back there
 * @returns what each registration returned (the host's disposables)
 */
export function editorRedirects<T>(register: (command: string, run: (...args: unknown[]) => void) => T, openSettingsAt: (place: string) => void): readonly T[] {
  return [
    ...Object.entries(EDITOR_PLACES).map(([command, place]) => register(command, () => { openSettingsAt(place); })),
    register(OPEN_PAGE_COMMAND, (id) => { openSettingsAt(placeOfPage(id)); }),
  ];
}
