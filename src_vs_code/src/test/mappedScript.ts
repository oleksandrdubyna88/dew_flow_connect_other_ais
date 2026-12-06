import { mkdirSync, renameSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { compileFunction } from 'node:vm';
import { buildSync } from 'esbuild';

/**
 * Runs a page's bundle so that the coverage tool can attribute what ran to the page's TypeScript (v2 epoch 4 E4 s1, the Sonar new-code coverage).
 *
 * <p>A page test used to run the bundle text through `new Function`: V8 reports such a script with no url, c8 skips a script with no url, and so a page's
 * own source (`pages/*.ts`) arrived at the coverage gate as never run, however many tests ran it. What c8 reads is a script that has a `file:` url, a file at that url
 * and a source map in that file; it then maps the V8 ranges back to the sources. So the bundle a test RUNS is written to a file first (the same esbuild options as the
 * shipped bundle, with the one addition of an inline source map: the code bytes are the shipped ones, which `theMappedBundleIsTheShippedBundle` in
 * `pagesModule.test.ts` checks) and compiled with `vm.compileFunction` under that file's url. `compileFunction` has no textual wrapper, so the offsets V8 reports are
 * the file's own, and it runs in this realm, so the objects a page makes compare equal to the test's.</p>
 *
 * <p>The files go under `dist/test-pages/mapped/`: a folder the build owns, kept out of the package (`.vscodeignore`) and out of git, as `dist/test-pages` is.</p>
 */

/** Where the mapped copies are written, relative to the package root. */
export const MAPPED_FOLDER = join('dist', 'test-pages', 'mapped');

export interface MappedBundle {
  /** The text of the file: the bundle with its source map as the last line. */
  readonly text: string;
  /** The `file:` url the script is compiled under, which is the url V8 reports. */
  readonly url: string;
}

/** Writes a file whole and moves it into place: tests of one batch run in parallel processes and build the same page, and a reader must never meet a file that another process has just truncated. */
export function writeWhole(target: string, text: string): void {
  const partial = `${target}.${process.pid}.partial`;
  writeFileSync(partial, text);
  renameSync(partial, target);
}

/** Builds `entry` with the given esbuild options plus an inline source map, writes it as `dist/test-pages/mapped/<name>.js` and returns its text and url. */
export function mappedBundle(root: string, name: string, entry: string, options: Record<string, unknown>): MappedBundle {
  mkdirSync(join(root, MAPPED_FOLDER), { recursive: true });
  const outfile = join(MAPPED_FOLDER, `${name}.js`);
  const result = buildSync({ ...options, absWorkingDir: root, entryPoints: [entry], outfile, bundle: true, write: false, sourcemap: 'inline', logLevel: 'silent' });
  const file = result.outputFiles?.find((one) => one.path.endsWith('.js'));
  if (file === undefined) {
    throw new Error(`esbuild produced no output for ${entry}`);
  }
  writeWhole(join(root, outfile), file.text);

  return { text: file.text, url: pathToFileURL(join(root, outfile)).href };
}

/** Compiles a script as a function of `params` under `url` (or anonymously when `url` is `undefined`: a defect planted in memory has no file and needs no mapping). */
export function compileScript(script: string, params: readonly string[], url: string | undefined): (...args: unknown[]) => unknown {
  if (url === undefined) {
    return new Function(...params, script) as (...args: unknown[]) => unknown;
  }

  return compileFunction(script, [...params], { filename: url }) as (...args: unknown[]) => unknown;
}
