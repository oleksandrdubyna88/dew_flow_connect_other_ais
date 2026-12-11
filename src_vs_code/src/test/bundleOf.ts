import * as fs from 'node:fs';
import * as path from 'node:path';
import { ownedTemp } from './ownedTemp';
import { ROOT } from './roundsLogPageHarness';

/**
 * Bundles one module the way `npm run bundle` does, and returns the text esbuild produced — the page as it SHIPS, minified, so a
 * test that renders it meets what the webview meets (`bundledPage.test.ts` says why that is not the compiled module).
 */
export function bundleOf(module_: string, exported: string): string {
  const dir = ownedTemp('coai-bundle');
  const entry = path.join(dir, 'entry.mjs');
  const out = path.join(dir, 'bundle.cjs');
  fs.writeFileSync(entry, `export { ${exported} } from ${JSON.stringify(path.join(ROOT, 'src', module_))};\n`);
  // eslint-disable-next-line @typescript-eslint/no-require-imports
  const esbuild = require('esbuild') as { buildSync: (options: Record<string, unknown>) => void };
  esbuild.buildSync({
    entryPoints: [entry], outfile: out, bundle: true, format: 'cjs', platform: 'node', minify: true,
  });
  const bundle = fs.readFileSync(out, 'utf8');
  fs.rmSync(dir, { recursive: true, force: true });

  return bundle;
}
