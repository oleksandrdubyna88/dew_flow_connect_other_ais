import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';

import { buildFlagsRefusal } from '../../../.claude/hooks/build-flags.mjs';

/**
 * What an agent session of this repository gets by itself: its instructions, imported by `CLAUDE.md`, and one hook,
 * the build guard. Nothing else would notice either of them going missing — a session without the instructions behaves
 * like one that has them and ignores them.
 */

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../../..');
const read = (file) => fs.readFileSync(path.join(root, file), 'utf8');

test('CLAUDE.md imports the instructions of this repository, and every file it imports exists', () => {
  const imported = [...read('CLAUDE.md').matchAll(/^@(\S+)\s*$/gmu)].map((match) => match[1]);

  assert.deepEqual(imported, [
    'AGENTS.md',
    '.agents/PROJECT.md',
    '.agents/rules/common/review-gate.md',
    '.agents/rules/common/vendor-routing.md',
  ]);
  for (const file of imported) assert.ok(fs.existsSync(path.join(root, file)), `${file} is imported and missing`);
});

test('the only hook is the build guard, wired in exec form to a file that exists', () => {
  const { hooks } = JSON.parse(read('.claude/settings.json'));
  const wired = Object.entries(hooks).flatMap(([event, entries]) => entries.flatMap((entry) => entry.hooks.map((hook) => ({ event, matcher: entry.matcher, command: hook.command, args: hook.args }))));

  assert.deepEqual(wired, [{ event: 'PreToolUse', matcher: 'Bash|PowerShell', command: 'node', args: ['${CLAUDE_PROJECT_DIR}/.claude/hooks/build-flags.mjs'] }]);
  assert.ok(fs.existsSync(path.join(root, '.claude/hooks/build-flags.mjs')));
});

test('a build that does not bound its workers is refused with the rule and the command to type instead', () => {
  const refusal = buildFlagsRefusal('dotnet build app.slnx');

  assert.match(refusal, /^A \.NET build must bound its MSBuild workers with the -m flag/u);
  assert.match(refusal, /dotnet build -m:4 app\.slnx/u);
  assert.equal(buildFlagsRefusal('dotnet build app.slnx -m:4'), '');
  assert.equal(buildFlagsRefusal('grep -n "dotnet build" README.md'), '', 'a command that only names a build builds nothing');
});
