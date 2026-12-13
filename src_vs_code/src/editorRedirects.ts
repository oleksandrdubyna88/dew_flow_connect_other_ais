/**
 * The commands that opened the Review roles and Chat presets tabs (and the Gate commands tab, removed in v2) — tabs deleted by
 * research/PLAN_one_model_catalog.md E5.1 step 4, whose editors are places of the Settings page now. Each command stays for
 * one more release as a REDIRECT to its place, the way T5 keeps the restore command: a keybinding of somebody's own,
 * or a habit, still lands somewhere useful (the plan round's finding 0).
 *
 * <p>Pure: the host hands in how to register a command and how to open the page, so a test runs every row.</p>
 */

/** Each redirected command, and the place of the Settings page that holds its editor (`catalogPlaces.ts`). */
export const EDITOR_PLACES = {
  'coai.editRoles': 'reviews/roles',
  'coai.editChatPresets': 'chat',
  // The Prompts and Commands page and the Plans page are tabs of the Settings page (todo/PLAN_settings_tabs.md, D6): their toolbar buttons are gone, their commands stay.
  'coai.openPromptsPage': 'promptsCommands',
  'coai.showPlans': 'plans',
} as const satisfies Readonly<Record<string, string>>;

/** `coai.openPage` takes the id of a page; each id the old pages module listed is a tab of the Settings page now. */
export const PAGE_IDS = { prompts: 'promptsCommands', plans: 'plans' } as const satisfies Readonly<Record<string, string>>;

/** The command that opens a page by its id. */
export const OPEN_PAGE_COMMAND = 'coai.openPage';

/** The place `coai.openPage` opens for an argument; an id that is not a page is refused with the ids that are. */
export function placeOfPage(id: unknown): string {
  const place = typeof id === 'string' ? PAGE_IDS[id as keyof typeof PAGE_IDS] : undefined;
  if (place !== undefined && Object.hasOwn(PAGE_IDS, String(id))) {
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
