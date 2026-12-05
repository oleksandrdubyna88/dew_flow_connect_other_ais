import * as fs from 'node:fs';
import * as os from 'node:os';
import * as path from 'node:path';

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

function bundledNotifications(): BundledNotifications {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'coai-notices-'));
  const entry = path.join(dir, 'entry.mjs');
  const out = path.join(dir, 'bundle.cjs');
  const src = (file: string): string => JSON.stringify(path.join(process.cwd(), 'src', file));
  fs.writeFileSync(entry, `export { parseNotifications } from ${src('notifications.ts')};\nexport { group, NOTHING_READ } from ${src('notificationsRead.ts')};\nexport { notificationsPageHtml } from ${src('notificationsPage.ts')};\n`);
  // eslint-disable-next-line @typescript-eslint/no-require-imports
  const esbuild = require('esbuild') as { buildSync: (options: Record<string, unknown>) => void };
  esbuild.buildSync({ entryPoints: [entry], outfile: out, bundle: true, format: 'cjs', platform: 'node', minify: true, external: ['vscode'] });
  const shim = { exports: {} as Record<string, unknown> };
  new Function('module', 'exports', fs.readFileSync(out, 'utf8'))(shim, shim.exports);
  fs.rmSync(dir, { recursive: true, force: true });

  return shim.exports as unknown as BundledNotifications;
}

/** The whole page, as the bundle renders a ledger. */
export function pageOf(ledger: string): string {
  const bundle = bundledNotifications();
  const arrivals = bundle.parseNotifications(ledger).map((record, at) => ({ record, at, ledger: 'server' }));
  const rows = bundle.group(arrivals, bundle.NOTHING_READ);

  return bundle.notificationsPageHtml({ rows, dataDir: 'V:/connectOtherAis', older: false, loaded: arrivals.length, generation: 1 }, 'n0nce');
}
