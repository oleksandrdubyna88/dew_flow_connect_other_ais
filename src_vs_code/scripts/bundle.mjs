#!/usr/bin/env node
/**
 * `npm run bundle`: every entry of `bundle-entries.json` as its own CommonJS esbuild bundle (dist/extension.js from
 * shell/entry.ts, dist/modules/<id>.js for each module), then the entry firewall over the result. A bundle that breaks
 * the firewall or its byte budget fails the build, so `vscode:prepublish` cannot package one.
 */
import { build } from 'esbuild';
import { copyFileSync, mkdirSync } from 'node:fs';
import { createRequire } from 'node:module';
import { join } from 'node:path';
import { isMain, optionsFor, readEntries, ROOT } from './bundle-lib.mjs';
import { checkAll } from './entry-firewall.mjs';

/**
 * The two stylesheets every page links, written to `dist/pages/` ONE time each (v2 epoch 4 E4 s1 t1, s1 t2): the kit's own, from the installed package,
 * and the extension's `pages/pages.css`. A page never carries a copy of either, so a page's bundle holds code and nothing else.
 */
export function emitStylesheets(log = console.log) {
  const folder = join(ROOT, 'dist', 'pages');
  mkdirSync(folder, { recursive: true });
  const kit = createRequire(import.meta.url).resolve('@oleksandrdubyna88/vscode-webview-kit/components.css');
  copyFileSync(kit, join(folder, 'kit.css'));
  copyFileSync(join(ROOT, 'pages', 'pages.css'), join(folder, 'pages.css'));
  log('bundle: dist/pages/kit.css (the kit stylesheet), dist/pages/pages.css');
}

export async function main(log = console.log, error = console.error) {
  const config = readEntries();
  const results = await Promise.all(config.bundles.map(async (bundle) => {
    const { metafile } = await build(optionsFor(bundle, { write: true }, config));

    return { bundle, bytes: Object.values(metafile.outputs)[0].bytes };
  }));
  for (const { bundle, bytes } of results) {
    log(`bundle: ${bundle.out} ${bytes} bytes`);
  }
  emitStylesheets(log);
  const problems = await checkAll(config);
  for (const problem of problems) {
    error(`entry-firewall: ${problem}`);
  }

  return problems.length === 0 ? 0 : 1;
}

if (isMain(import.meta.url)) {
  process.exit(await main());
}
