import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
import { existsSync, readFileSync, readdirSync, rmSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';
import { main } from '../../scripts/bundle.mjs';
import { ROOT } from '../../scripts/bundle-lib.mjs';

/**
 * The bundle step emits the kit's stylesheet ONE time, to `dist/pages/kit.css` (v2 epoch 4 E4 s1 t1, d6), and the page stylesheet beside it.
 * The test runs the real bundle step and reads what it wrote: a path in a list proves nothing about the bytes.
 */

const require = createRequire(import.meta.url);
const kitCss = readFileSync(require.resolve('@oleksandrdubyna88/vscode-webview-kit/components.css'), 'utf8');

test('the bundle step writes the kit stylesheet to dist/pages/kit.css, byte for byte, and nowhere else under dist', async () => {
  rmSync(join(ROOT, 'dist', 'pages', 'kit.css'), { force: true });
  const lines = [];
  const problems = [];
  const code = await main((line) => lines.push(line), (line) => problems.push(line));

  assert.deepEqual(problems, []);
  assert.equal(code, 0);
  assert.equal(readFileSync(join(ROOT, 'dist', 'pages', 'kit.css'), 'utf8'), kitCss);
  assert.ok(lines.some((line) => line.includes('dist/pages/kit.css')), `the step does not say it wrote kit.css: ${lines.join(' | ')}`);
  const copies = readdirSync(join(ROOT, 'dist'), { recursive: true }).filter((one) => String(one).endsWith('components.css') || (String(one).endsWith('kit.css') && !String(one).replaceAll('\\', '/').endsWith('pages/kit.css')));
  assert.deepEqual(copies, [], 'the kit stylesheet is emitted more than once');
});

test('the page stylesheet of the extension is emitted beside it, and the two are the only stylesheets of the pages', async () => {
  await main(() => undefined, () => undefined);

  assert.ok(existsSync(join(ROOT, 'dist', 'pages', 'pages.css')), 'dist/pages/pages.css is missing');
  assert.deepEqual(readdirSync(join(ROOT, 'dist', 'pages')).filter((name) => name.endsWith('.css')).sort(), ['kit.css', 'pages.css']);
});
