import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { launchesChart } from '../teamChart';
import { DailyUsage } from '../teamServerApi';
import { pageTree } from './pageTree';

/**
 * The 30-day launches-per-day chart (story 3.3), read as the markup it IS — parsed, never matched as a substring:
 * bars to scale that add up to each day's launches, an axis that says what it counts, the days as the server wrote them,
 * a legend that names every vendor, and a text alternative a screen reader can use.
 */

const palette = (vendor: string): string => `var(--vc-${vendor})`;

test('a hostile vendor name or day string from the server is text', () => {
  const data: DailyUsage = { fromUtc: '', toUtc: '', days: [{ day: '<b>x</b>', vendors: [{ vendor: '<img src="y">', runs: 1 }] }] };
  const tree = pageTree(launchesChart(data, palette));

  assert.equal(tree.find((node) => node.tagName === 'IMG' || node.tagName === 'B').length, 0);
});
