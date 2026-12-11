// The one list of pages (v2 epoch 4 E4 s1 t2): a page is a definition here, a bundle `dist/pages/<id>.js` built from `pages/<id>.ts` (a row of `scripts/bundle-entries.json`),
// and nothing else. A later story adds its page by adding one line to this list, one row to the bundles and one file under `pages/`.
import type * as vscode from 'vscode';
import type { PageDefinition } from './host';
import { plansPage } from './plansPage';
import { promptsPage } from './promptsPage';

/** The pages of this window. Made when the module first opens a page, never at activation. */
export const pagesFor = (context: vscode.ExtensionContext): readonly PageDefinition[] => [promptsPage(context), plansPage];
