import { backupBlockShowing } from './backupProbe';
import { placeOf } from './catalogPlaces';
import { consultantTabShowing } from './consultantHealthWatcher';

/**
 * Which place of the Settings page is open (`catalogPlaces.ts`), and what a move to another one sets off.
 *
 * <p>Held HERE rather than on the page, because a repaint replaces the whole document; a module variable, not a setting,
 * so closing and reopening the tab in this window keeps it and nothing on disk needs validating. Empty means the first
 * tab.</p>
 *
 * <p>One place, since E5.1 step 5 of the "one model catalog" plan removed the old page and the preview switch that
 * chose between the two: an old tab id (`coai.openSettings('gate')`, a keybinding, a notification's link) is taken to its
 * place by `placeOf` through `OLD_TAB_PLACES`.</p>
 *
 * <p>Free of `vscode`, so a test runs the whole move.</p>
 */
let held = '';

/** The place the page should show — always one that exists. */
export function heldSettingsTab(): string {
  return placeOf(held, '');
}

/** A place was chosen, on the page or by the command's argument; anything unknown changes nothing. */
export function chooseSettingsTab(requested: unknown): string {
  held = placeOf(requested, held);

  return held;
}

/** What a move needs of the page it happens on. */
export interface PlaceMovePorts {
  /** Whether the Settings page is the visible editor tab now. */
  readonly visible: () => boolean;
  /** Tells the page which place is held. */
  readonly show: (place: string) => void;
  readonly render: () => void;
}

/**
 * Chooses a place on the open page: the page is told, and a render is asked for when the move changes what is READ.
 *
 * <p>The consultants' health and the Backup block are read only while their place shows, and a render is what starts and
 * pauses each. A move that changes neither asks for none, because a render runs CLI and network probes. A page hidden
 * behind another editor tab asks for none either: showing it again renders (`PanelProvider.attachSettings`).</p>
 *
 * <p>The one road for a press on the page and for a command that names a place: the Backup block was once missing from a
 * condition that only the first of them had.</p>
 */
export function moveSettingsTo(requested: unknown, ports: PlaceMovePorts): void {
  const before = heldSettingsTab();
  const shown = chooseSettingsTab(requested);
  ports.show(shown);
  if (ports.visible() && readsDiffer(before, shown)) {
    ports.render();
  }
}

/** Every rule that says "this is read while that place shows". */
const READ_WHILE_SHOWING: readonly ((settingsVisible: boolean, heldTab: string) => boolean)[] = [consultantTabShowing, backupBlockShowing];

function readsDiffer(before: string, shown: string): boolean {
  return READ_WHILE_SHOWING.some((showing) => showing(true, before) !== showing(true, shown));
}
