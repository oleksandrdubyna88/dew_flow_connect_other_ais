import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { test } from 'node:test';

import { pageBundle, pageBundleMapped, pageRow } from './runPage';

/**
 * The page tests run a bundle from a file with a source map so that the coverage tool can attribute what ran to `pages/*.ts` (`mappedScript.ts`). That is only honest if the code of
 * that file IS the code `npm run bundle` ships, and only useful if its map names the page's own sources and the file is where the url says it is. A page whose copy had drifted would
 * be tested in a form nobody ships, and a map that named nothing would report the page as never run.
 */

const MAP_LINE = /\n?\/\/# sourceMappingURL=data:application\/json;base64,([A-Za-z0-9+/=]+)\s*$/u;

for (const id of ['prompts', 'demo']) {
  test(`the mapped copy of the page ${id} holds the shipped code byte for byte, and its source map names the page's own sources`, async () => {
    const shipped = await pageBundle(id);
    const mapped = pageBundleMapped(id);
    const found = MAP_LINE.exec(mapped.text);

    assert.ok(found !== null, 'the mapped copy has no inline source map as its last line');
    assert.equal(mapped.text.replace(MAP_LINE, '').trimEnd(), shipped.trimEnd(), 'the mapped copy is not the bundle that ships');
    assert.equal(readFileSync(fileURLToPath(mapped.url), 'utf8'), mapped.text, 'the file at the url is not the text that is run');

    const map = JSON.parse(Buffer.from(found[1] as string, 'base64').toString('utf8')) as { sources: string[]; mappings: string };
    const entry = pageRow(id).entry;
    assert.ok(map.sources.some((one) => one.endsWith(entry)), `the map does not name ${entry}; it names ${map.sources.slice(0, 5).join(', ')}`);
    assert.ok(map.mappings.length > 0, 'the map maps nothing');
  });
}
