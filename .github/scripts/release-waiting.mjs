#!/usr/bin/env node
// release-waiting.mjs — does at least one merged change wait for a release? (issue #1185)
//
//   node .github/scripts/release-waiting.mjs [--repo <dir>]
//
// Exit 0  a decision: one line per release line, then `waiting: true|false`. Under Actions it also writes
//         `waiting=true|false` to $GITHUB_OUTPUT and the same lines to $GITHUB_STEP_SUMMARY.
// Exit 2  the configuration or git could not be read. A check that cannot look must not say "nothing waits".
//
// WHY (owner 2026-12-29): pull requests run no test suites (#1178), releases are cut in batches of about five, and
// `daily-full.yml` runs every suite once a day when this says a change waits. A line WAITS when any commit since its
// tag touches its package — any commit type, because a `test:` or `chore:` commit changes what the suites check too —
// or when the line has no tag or no manifest version yet. Every doubt answers "waits": an extra full run costs runner
// minutes, a wrong "nothing waits" turns the daily run off with a green check.

import { execFileSync } from 'node:child_process';
import * as fs from 'node:fs';
import * as path from 'node:path';
import { fileURLToPath } from 'node:url';
import { resolved } from './lib/resolved.mjs';

/** How long one git question may take: a local read, so a minute is already a hang. */
const GIT_TIMEOUT_MS = 60_000;

function git(repo, args) {
  return execFileSync(resolved('git'), args,
    { cwd: repo, encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe'], timeout: GIT_TIMEOUT_MS, killSignal: 'SIGKILL' }).trim();
}

/** One release line: its sentence and whether it waits. Any git failure throws; the caller exits 2. */
function lineOf(repo, packagePath, component, version) {
  if (typeof version !== 'string') {
    return { waits: true, said: `${component}: no version in the manifest yet — waits for its first release.` };
  }
  const tag = `${component}-v${version}`;
  if (git(repo, ['tag', '--list', tag]).length === 0) {
    return { waits: true, said: `${tag}: not cut yet — counts as waiting.` };
  }
  const count = Number(git(repo, ['rev-list', '--count', `refs/tags/${tag}..HEAD`, '--', `${packagePath}/`]));
  if (!Number.isInteger(count)) {
    throw new TypeError(`git did not answer a count for ${tag}`);
  }

  return { waits: count > 0, said: `${tag}: ${count} commit(s) under ${packagePath}/ since the tag.` };
}

function main(argv) {
  // Nothing, or exactly `--repo <dir>`: anything else would quietly count the current directory instead.
  if (!(argv.length === 0 || (argv.length === 2 && argv[0] === '--repo' && !argv[1].startsWith('-')))) {
    console.error('usage: release-waiting.mjs [--repo <dir>]');
    return 2;
  }
  const repo = path.resolve(argv.length === 2 ? argv[1] : process.cwd());
  let lines;
  try {
    const config = JSON.parse(fs.readFileSync(path.join(repo, 'release-please-config.json'), 'utf8'));
    const manifest = JSON.parse(fs.readFileSync(path.join(repo, '.release-please-manifest.json'), 'utf8'));
    lines = Object.entries(config.packages ?? {}).map(([packagePath, pkg]) => {
      if (typeof pkg.component !== 'string') {
        throw new TypeError(`${packagePath} has no component in the config`);
      }
      return lineOf(repo, packagePath, pkg.component, manifest[packagePath]);
    });
  } catch (error) {
    console.error(`release-waiting: could not read what waits — the configuration or git: ${error.message}`);
    return 2;
  }
  if (lines.length === 0) {
    console.error('release-waiting: the config declares no packages, so there is nothing to count.');
    return 2;
  }
  const waiting = lines.some((line) => line.waits);
  const said = [...lines.map((line) => line.said), `waiting: ${waiting}`];
  console.log(said.join('\n'));
  if (process.env.GITHUB_OUTPUT) {
    fs.appendFileSync(process.env.GITHUB_OUTPUT, `waiting=${waiting}\n`);
  }
  if (process.env.GITHUB_STEP_SUMMARY) {
    fs.appendFileSync(process.env.GITHUB_STEP_SUMMARY, `${said.map((line) => `- ${line}`).join('\n')}\n`);
  }

  return 0;
}

const self = fileURLToPath(import.meta.url);
if (process.argv[1] && path.resolve(process.argv[1]) === self) {
  process.exit(main(process.argv.slice(2)));
}
