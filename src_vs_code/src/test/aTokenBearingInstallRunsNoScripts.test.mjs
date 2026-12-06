import '../../scripts/inRunFolder.cjs';
import * as fs from 'node:fs';
import * as path from 'node:path';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';

/**
 * A step that hands the job's token to npm (NODE_AUTH_TOKEN, for the kit package on GitHub Packages) runs NO dependency lifecycle script: its
 * install is `npm ci --ignore-scripts` and nothing else (SonarCloud githubactions:S6505). A lifecycle script is where a compromised package
 * runs its code, and the release job's token may write the release. The scripts the package does need run in a later step with no token
 * (`npm rebuild`). Read from every workflow file, step by step — a list of the steps would not notice a new one.
 */

const here = path.dirname(fileURLToPath(import.meta.url));
const workflows = path.join(here, '..', '..', '..', '.github', 'workflows');

/** The steps of a workflow: each from a `- ` line at a step's indent to the next one at the same indent, with its first line number. */
export function stepsOf(text) {
  const lines = text.split('\n');
  const steps = [];
  let current;
  for (const [index, line] of lines.entries()) {
    const start = /^(\s+)- (name|uses|run|id|if|working-directory|env|shell|with|timeout-minutes|continue-on-error):/.exec(line);
    if (start !== null) {
      current = { indent: start[1].length, line: index + 1, text: [line] };
      steps.push(current);
    } else if (current !== undefined && (line.trim() === '' || line.search(/\S/) > current.indent)) {
      current.text.push(line);
    } else {
      current = undefined;
    }
  }

  return steps.map((step) => ({ line: step.line, text: step.text.join('\n') }));
}

/** The commands a step runs: its `run:` value, one line or a block, without comment lines. */
export function commandsOf(stepText) {
  const lines = stepText.split('\n');
  const at = lines.findIndex((line) => /^\s*(- )?run:/.test(line));
  if (at < 0) {
    return [];
  }
  const inline = lines[at].replace(/^\s*(- )?run:\s*/, '');
  if (inline !== '|' && inline !== '>' && inline !== '') {
    return [inline.trim()];
  }
  const indent = (lines[at + 1] ?? '').search(/\S/);
  const block = [];
  for (const line of lines.slice(at + 1)) {
    if (line.trim() !== '' && (indent <= 0 || line.search(/\S/) < indent)) {
      break;
    }
    block.push(line.trim());
  }

  return block.filter((line) => line !== '' && !line.startsWith('#'));
}

/** The token-bearing steps of every workflow that run anything other than a script-free install. */
export function findings(files) {
  const found = [];
  let seen = 0;
  for (const [name, text] of files) {
    for (const step of stepsOf(text)) {
      if (!/^\s+NODE_AUTH_TOKEN:/m.test(step.text)) {
        continue;
      }
      seen += 1;
      for (const command of commandsOf(step.text)) {
        if (!/^npm ci --ignore-scripts(\s+--prefix\s+\S+)?$/.test(command)) {
          found.push(`${name}:${step.line}: ${command}`);
        }
      }
    }
  }

  return { found, seen };
}

const real = () => fs.readdirSync(workflows).filter((file) => file.endsWith('.yml')).map((file) => [file, fs.readFileSync(path.join(workflows, file), 'utf8')]);

test('every step that carries NODE_AUTH_TOKEN runs npm ci --ignore-scripts and nothing else', () => {
  const { found, seen } = findings(real());

  assert.deepEqual(found, [], 'these steps run a lifecycle script, or another command, with the token in the environment');
  assert.ok(seen >= 6, `the scan saw ${seen} token-bearing steps; the workflows have at least six (ci, sonarcloud, release)`);
});

test('the release job installs with the token and no scripts, then runs the scripts without the token', () => {
  const release = stepsOf(fs.readFileSync(path.join(workflows, 'release.yml'), 'utf8'));
  const install = release.findIndex((step) => /NODE_AUTH_TOKEN:/.test(step.text) && commandsOf(step.text).includes('npm ci --ignore-scripts'));

  assert.ok(install >= 0, 'release.yml has the token-bearing install');
  const next = release[install + 1];
  assert.deepEqual(commandsOf(next.text), ['npm rebuild']);
  assert.doesNotMatch(next.text, /NODE_AUTH_TOKEN|secrets\./, 'the step that runs the install scripts has no token');
});

test('the scan finds a token-bearing step that runs scripts, and one that runs a second command', () => {
  const planted = `jobs:
  extension:
    steps:
      - name: Install
        run: npm ci
        env:
          NODE_AUTH_TOKEN: \${{ secrets.GITHUB_TOKEN }}
      - name: Two things
        run: |
          npm ci --ignore-scripts
          npm run compile
        env:
          NODE_AUTH_TOKEN: \${{ secrets.GITHUB_TOKEN }}
      - name: Fine
        run: npm ci --ignore-scripts
        env:
          NODE_AUTH_TOKEN: \${{ secrets.GITHUB_TOKEN }}
      - name: No token
        run: npm ci
`;
  const { found, seen } = findings([['planted.yml', planted]]);

  assert.equal(seen, 3);
  assert.deepEqual(found, ['planted.yml:4: npm ci', 'planted.yml:8: npm run compile']);
});
