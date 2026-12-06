// The Plans page's definition in the list of pages (v2 epoch 4 E5 s2 t1). The host of the page (`src/plansPageHost.ts`) needs the editor's objects, which only a window has, so the
// list holds this one fixed definition and `index.ts` binds the host to it when the module is first used. A message that arrives before that is a failure the page host reports.
import { PLANS_MESSAGES, PLANS_PAGE_ID, PLANS_TITLE, type PlansHost } from '../../../src/plansPageHost';
import type { PageDefinition } from './host';

let bound: PlansHost | undefined;

/** The window's one Plans host; `index.ts` calls this once, when it makes the page host. */
export function bindPlans(host: PlansHost): void {
  bound = host;
}

export const plansPage: PageDefinition = {
  id: PLANS_PAGE_ID,
  title: PLANS_TITLE,
  messages: PLANS_MESSAGES,
  handle: async (message, send) => {
    if (bound === undefined) {
      throw new Error('the Plans page was opened before its host was made');
    }
    await bound.handle(message, send);
  },
};
