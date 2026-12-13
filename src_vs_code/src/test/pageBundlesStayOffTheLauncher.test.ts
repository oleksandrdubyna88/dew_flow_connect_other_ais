import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { existsSync, readFileSync, readdirSync } from 'node:fs';
import { basename, join } from 'node:path';
import { test } from 'node:test';
import { build } from 'esbuild';

/**
 * No page bundle contains the process launcher, its termination, or its `/proc` reader.
 *
 * <p>The launcher imports `node:child_process`; a page (a webview script, or the module that renders one and that a test bundles with `new Function` and no `require`)
 * has none to give it. The first version of the launcher reached pages through `wslNetwork.ts` (`localEngines` -> `wslNetwork` -> `processLauncher`) and was caught only by
 * accident: a module-level `win32.join(...)` kept the module's `node:path` import, and 92 bundled-page tests failed where there is no `require`. The effect was removed, and
 * the REACH stayed, until `wslNetwork.ts` was split (`wslConfig.ts` is the pure half, `wslBanner.ts` reads the banner, `localEngineDiscovery.ts` holds the launcher-using
 * defaults) — so a page needs no lucky absence of a side effect to stay clean.</p>
 *
 * <p>The check is on what esbuild BUNDLES (its metafile \`inputs\`), the same way the tests that run the pages bundle them, not on the textual import graph: a module a
 * bundle imports for a function it never calls is dropped, and one it does call is not. Page modules are found, not listed: every non-test file of \`src\` that holds
 * \`acquireVsCodeApi\`, plus the modules a test bundles whose page script is built elsewhere (\`ALSO_BUNDLED\`; add one when a test starts bundling another), plus every
 * browser bundle of \`scripts/bundle-entries.json\`.</p>
 */

const ROOT = process.cwd();
const SRC = join(ROOT, 'src');

/** What a page must not carry. */
const LAUNCHER = ['src/processLauncher.ts', 'src/processTermination.ts', 'src/processTree.ts'];

/** Modules a test bundles as a page whose own text does not hold `acquireVsCodeApi`. */
const ALSO_BUNDLED = ['roundsBlock', 'roundsDb', 'qconsultLog', 'catalogPage', 'catalogPageScript'];

/** Every `src/*.ts` (not a test) that renders a webview page script. */
function pageModules(): string[] {
  return readdirSync(SRC, { withFileTypes: true })
    .filter((one) => one.isFile() && one.name.endsWith('.ts') && !one.name.endsWith('.d.ts'))
    .filter((one) => readFileSync(join(SRC, one.name), 'utf8').includes('acquireVsCodeApi'))
    .map((one) => basename(one.name, '.ts'));
}

/** The files of the launcher that esbuild bundled for `contents`, by path under the package. */
async function launcherInBundle(contents: string, resolveDir: string): Promise<string[]> {
  const result = await build({
    stdin: { contents, resolveDir, loader: 'ts' },
    bundle: true, write: false, format: 'cjs', platform: 'node', minify: true, metafile: true, logLevel: 'silent',
    absWorkingDir: ROOT,
  });

  return Object.keys(result.metafile.inputs).filter((input) => LAUNCHER.includes(input.replaceAll('\\', '/')));
}

const everything = (module_: string): string => `export * from ${JSON.stringify(join(SRC, module_))};`;

test('no page module of the extension bundles the launcher, its termination or its /proc reader', async () => {
  const modules = [...new Set([...pageModules(), ...ALSO_BUNDLED])].sort();
  assert.ok(modules.length >= 10, `the scan found ${modules.length} page modules: it would pass for ever`);
  for (const module_ of ALSO_BUNDLED) {
    assert.ok(existsSync(join(SRC, `${module_}.ts`)), `${module_}.ts is named in ALSO_BUNDLED and does not exist`);
  }
  const offenders: string[] = [];
  for (const module_ of modules) {
    const reached = await launcherInBundle(everything(module_), SRC);
    if (reached.length > 0) {
      offenders.push(`${module_}: ${reached.join(', ')}`);
    }
  }

  assert.deepEqual(offenders, [], 'a page bundle reaches the process launcher: split the module the page imports so that the half that starts a process is not on its path');
});

test('no browser page bundle of bundle-entries.json bundles the launcher either', async () => {
  const config = JSON.parse(readFileSync(join(ROOT, 'scripts', 'bundle-entries.json'), 'utf8')) as {
    readonly bundles: ReadonlyArray<{ readonly id: string; readonly entry: string; readonly options?: { readonly platform?: string } }>;
  };
  const pages = config.bundles.filter((one) => one.options?.platform === 'browser');
  assert.ok(pages.length > 0, 'bundle-entries.json names no browser bundle: the check would pass for ever');
  for (const page of pages) {
    const reached = await launcherInBundle(`export * from ${JSON.stringify(join(ROOT, page.entry))};`, ROOT);

    assert.deepEqual(reached, [], `the ${page.id} page bundle reaches the process launcher`);
  }
});

test('and the check CAN see the launcher: the launcher itself, a module that imports it, and the Node half of the WSL help are all found', async () => {
  assert.deepEqual((await launcherInBundle(everything('processLauncher'), SRC)).sort(), [...LAUNCHER].sort(),
    'the bundle of the launcher itself does not list the three files: the metafile path or the list is wrong');
  assert.ok((await launcherInBundle(everything('wslNetwork'), SRC)).includes('src/processLauncher.ts'), 'wslNetwork.ts (Node only) stopped reaching the launcher, so the test below proves nothing');
  assert.ok((await launcherInBundle(everything('localEngineDiscovery'), SRC)).includes('src/processLauncher.ts'));
  assert.deepEqual(await launcherInBundle(everything('wslConfig'), SRC), [], 'the pure half of the WSL help reaches the launcher');
  assert.deepEqual(await launcherInBundle(everything('wslBanner'), SRC), [], 'the banner reader reaches the launcher');
  assert.deepEqual(await launcherInBundle(everything('localEngines'), SRC), [], 'the engine catalogue (on every page\'s path) reaches the launcher');
});
