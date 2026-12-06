import * as fs from 'node:fs';
import * as path from 'node:path';

import { compileScript, MAPPED_FOLDER, mappedBundle, writeWhole } from './mappedScript';

/**
 * The notifications page module as it ships: bundled and MINIFIED the way `npm run bundle` does, then run through its exported names. Shared by the tab tests and the bundle test, so both look at
 * the page the minifier produced and not at the one the compiler did.
 */

export interface BundledNotifications {
  readonly parseNotifications: (text: string) => unknown[];
  readonly group: (arrivals: readonly unknown[], read: unknown) => readonly unknown[];
  readonly NOTHING_READ: unknown;
  readonly notificationsPageHtml: (state: unknown, nonce: string) => string;
}

let bundled: BundledNotifications | undefined;

/** Built once for the process: the bundle is the same for every ledger, and `mappedScript.ts` writes it where the coverage tool can map it back to `src/*.ts`. */
function bundledNotifications(): BundledNotifications {
  if (bundled !== undefined) {
    return bundled;
  }
  const root = process.cwd();
  const src = (file: string): string => JSON.stringify(path.join(root, 'src', file));
  fs.mkdirSync(path.join(root, MAPPED_FOLDER), { recursive: true });
  const entry = path.join(MAPPED_FOLDER, 'notifications-entry.mjs');
  writeWhole(path.join(root, entry), `export { parseNotifications } from ${src('notifications.ts')};\nexport { group, NOTHING_READ } from ${src('notificationsRead.ts')};\nexport { notificationsPageHtml } from ${src('notificationsPage.ts')};\n`);
  const bundle = mappedBundle(root, 'notifications', entry, { format: 'cjs', platform: 'node', minify: true, external: ['vscode'] });
  const shim = { exports: {} as Record<string, unknown> };
  compileScript(bundle.text, ['module', 'exports'], bundle.url)(shim, shim.exports);
  bundled = shim.exports as unknown as BundledNotifications;

  return bundled;
}

/** The whole page, as the bundle renders a ledger. */
export function pageOf(ledger: string): string {
  const bundle = bundledNotifications();
  const arrivals = bundle.parseNotifications(ledger).map((record, at) => ({ record, at, ledger: 'server' }));
  const rows = bundle.group(arrivals, bundle.NOTHING_READ);

  return bundle.notificationsPageHtml({ rows, dataDir: 'V:/connectOtherAis', older: false, loaded: arrivals.length, generation: 1 }, 'n0nce');
}
