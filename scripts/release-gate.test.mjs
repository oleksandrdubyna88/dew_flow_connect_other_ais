// node scripts/run-lib-tests.mjs scripts/release-gate.test.mjs — nothing a release makes visible is published before every suite passed at the tag (#1177).
//
// The gate in release.yml runs only while a release is cut, so this is where it is checked before one is: the six jobs that make
// something visible need `suites`, none of them carries a status function that would run it after `suites` failed or was cancelled,
// `suites` is ci.yml itself with nothing that could skip it, and ci.yml runs FULL when it is called. A line read, not a YAML parse:
// the workflow files are written in one shape (two spaces per level), and the cases below prove the reader sees a gate removed.
import '../src_vs_code/scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';

const REPO = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const read = (name) => readFileSync(join(REPO, '.github', 'workflows', name), 'utf8');

/** The jobs that publish: a release made visible, the Marketplace package, the ghcr :version and :latest tags. */
const PUBLISHERS = ['mcp-release-complete', 'server-release-complete', 'bugs-release-complete', 'extension-marketplace', 'extension-release', 'server-manifest'];
const GATE = 'suites';

/** Each job under `jobs:` with its own lines (job keys at two spaces). */
function jobBlocks(text) {
  const lines = text.split(/\r?\n/);
  const jobs = new Map();
  let current = null;
  for (const line of lines.slice(lines.indexOf('jobs:') + 1)) {
    const key = /^ {2}([A-Za-z0-9_-]+):\s*$/.exec(line);
    if (key) {
      current = key[1];
      jobs.set(current, []);
    } else if (/^\S/.test(line)) {
      break;
    } else if (current !== null) {
      jobs.get(current).push(line);
    }
  }
  return jobs;
}

/** A job's own key (four spaces), a folded `>-` value joined into one line; null when the job has none. */
function jobKey(lines, key) {
  const at = lines.findIndex((line) => line.startsWith(`    ${key}:`));
  if (at < 0) return null;
  const value = lines[at].slice(`    ${key}:`.length).trim();
  if (!['>-', '>', '|', '|-'].includes(value)) return value;
  const folded = [];
  for (const line of lines.slice(at + 1)) {
    if (!line.startsWith('      ')) break;
    folded.push(line.trim());
  }
  return folded.join(' ');
}

/** What is wrong with the release gate in this text of release.yml: an empty list when every publisher waits for every suite. */
function gateFindings(text) {
  const jobs = jobBlocks(text);
  const findings = [];
  const gate = jobs.get(GATE);
  if (gate === undefined) return [`there is no \`${GATE}\` job`];
  if (jobKey(gate, 'uses') !== './.github/workflows/ci.yml') findings.push(`\`${GATE}\` does not call ./.github/workflows/ci.yml`);
  if (jobKey(gate, 'if') !== null) findings.push(`\`${GATE}\` has an if: a skipped gate skips every publisher behind it, and the release says nothing`);
  if (jobKey(gate, 'with') !== null) findings.push(`\`${GATE}\` passes inputs: the call must stay FULL`);
  for (const name of PUBLISHERS) {
    const lines = jobs.get(name);
    if (lines === undefined) {
      findings.push(`no job \`${name}\``);
      continue;
    }
    const needs = (jobKey(lines, 'needs') ?? '').replace(/[[\]\s]/g, '').split(',');
    if (!needs.includes(GATE)) findings.push(`\`${name}\` does not need \`${GATE}\``);
    const condition = jobKey(lines, 'if') ?? '';
    // No status function at all: with none, GitHub's implicit success() holds the job when `${GATE}` failed or was cancelled.
    // Allowing one beside a result check is how `always() || needs.${GATE}.result == 'success'` would get through.
    // Case-insensitive, as GitHub reads function names: `ALWAYS()` is `always()`.
    if (/\b(always|failure|cancelled|success)\s*\(/i.test(condition)) {
      findings.push(`\`${name}\` has a status function in its if: it could run after \`${GATE}\` failed or was cancelled`);
    }
  }
  return findings;
}

test('release.yml: every publishing job waits for every suite at the tag', () => {
  assert.deepEqual(gateFindings(read('release.yml')), []);
});

test('ci.yml can be called, and a call is a FULL run unless the caller asks otherwise', () => {
  const ci = read('ci.yml');
  assert.ok(/\n {2}workflow_call:\n {4}inputs:\n(?: {6}#.*\n)* {6}full:\n(?: {8}.*\n)*? {8}default: true\n/.test(ci), 'ci.yml: no workflow_call input `full` defaulting to true');
  assert.ok(/\n {2}FULL: >-\n {4}\$\{\{ inputs\.full == true\n/.test(ci), 'ci.yml: the FULL expression does not start from `inputs.full == true`');
});

test('the reader sees a gate removed, a status function added, and a gate that can be skipped', () => {
  const text = read('release.yml');
  const without = text.replace('    needs: [server-image-amd64, server-image-arm64, suites]\n', '    needs: [server-image-amd64, server-image-arm64]\n');
  const always = text.replace(
    "    if: startsWith(github.ref, 'refs/tags/mcp-v')\n    # `mcp-sign-attach` too",
    "    if: always() && startsWith(github.ref, 'refs/tags/mcp-v')\n    # `mcp-sign-attach` too",
  );
  const either = text.replace(
    "    if: startsWith(github.ref, 'refs/tags/bugs-v')\n    needs: [bugs-binaries, suites]",
    "    if: always() || needs.suites.result == 'success'\n    needs: [bugs-binaries, suites]",
  );
  const upper = either.replace("always() || needs.suites", "ALWAYS() || needs.suites");
  const skippable = text.replace('  suites:\n    name: suites\n', "  suites:\n    name: suites\n    if: github.event_name == 'push'\n");
  const fast = text.replace('    uses: ./.github/workflows/ci.yml\n', '    uses: ./.github/workflows/ci.yml\n    with:\n      full: false\n');

  for (const [mutated, why] of [[without, 'needs removed'], [always, 'always() added'], [either, 'always() or the result'], [upper, 'ALWAYS() or the result'], [skippable, 'if added'], [fast, 'with added']]) {
    assert.notEqual(mutated, text, `the mutation "${why}" did not apply: the test reads a release.yml it no longer matches`);
  }
  assert.deepEqual(gateFindings(without), ['`server-manifest` does not need `suites`']);
  assert.deepEqual(gateFindings(always), ['`mcp-release-complete` has a status function in its if: it could run after `suites` failed or was cancelled']);
  assert.deepEqual(gateFindings(either), ['`bugs-release-complete` has a status function in its if: it could run after `suites` failed or was cancelled']);
  assert.deepEqual(gateFindings(upper), ['`bugs-release-complete` has a status function in its if: it could run after `suites` failed or was cancelled']);
  assert.deepEqual(gateFindings(skippable), ['`suites` has an if: a skipped gate skips every publisher behind it, and the release says nothing']);
  assert.deepEqual(gateFindings(fast), ['`suites` passes inputs: the call must stay FULL']);
});
