// The `pages` module (v2 epoch 4 E4 s1 t2; its pages became tabs of the Settings page in research/PLAN_settings_tabs.md): the one lazy module that HEARS the pages built on the UI kit. The Settings page shows them (a tab,
// `dist/pages/<id>.js` read by its webview) and posts what they say; `embedded` gives it the door to their hosts. This module loads when a tab first talks (or when a `coaiPage` editor tab of an older window is
// restored), never at activation, and a page's own bundle is read by the webview, not by the extension host.
// `../../measure` FIRST: this bundle's own copy of the recorder evaluates before anything else here, and that moment is `moduleEval:pages`.
import { mark } from '../../measure';
import * as vscode from 'vscode';
import { PLANS_PAGE_ID, PlansHost } from '../../../src/plansPageHost';
import { PAGE_IDS } from '../../../src/editorRedirects';
import type { EmbeddedDoor, PagesModule } from '../../lazy';
import { PageHost } from './host';
import { bindPlans } from './plansPage';
import { realPlansPorts } from './plansPorts';
import { pagesFor } from './registry';

mark('pagesBody');

let host: PageHost | undefined;
let plans: PlansHost | undefined;

/** The Plans page's host: it hears whether its tab is shown, which a page cannot say for itself (a hidden tab is not running). Made with the page host, once. */
const plansOf = (context: vscode.ExtensionContext): PlansHost => {
  if (plans === undefined) {
    plans = new PlansHost(realPlansPorts(context));
    bindPlans(plans);
  }

  return plans;
};

/** The window's one host, made on first use. */
const hostOf = (context: vscode.ExtensionContext): PageHost => {
  plansOf(context);
  host ??= new PageHost((message, error) => { console.error(`ConnectOtherAIs: ${message}`, error); }, pagesFor(context));

  return host;
};

export const embedded: PagesModule['embedded'] = (context): EmbeddedDoor => ({
  hear: (page, raw, send) => hostOf(context).hear(page, raw, send),
  // Which page is the shown tab (or none): each host that cares is told; today only the Plans host runs anything while its tab is shown.
  shown: (active) => { plansOf(context).shown(active === PLANS_PAGE_ID); },
});

/** The Settings place a restored page tab stands for: the page its state names, or nothing. */
const placeOfState = (state: unknown): string | undefined => {
  const page = (state as { page?: unknown } | null)?.page;

  return typeof page === 'string' && Object.hasOwn(PAGE_IDS, page) ? PAGE_IDS[page] : undefined;
};

/**
 * A `coaiPage` editor tab that an older window left behind: the page is a tab of the Settings page now, so the tab is closed and Settings opens on it — once, for this tab. A tab whose state names no
 * page is only closed.
 */
export const restorePanel: PagesModule['restorePanel'] = (_context, panel, state) => {
  const place = placeOfState(state);
  panel.dispose();
  if (place !== undefined) {
    return vscode.commands.executeCommand('coai.openSettings', place).then(() => undefined);
  }

  return undefined;
};

export const deactivate: PagesModule['deactivate'] = () => undefined;
