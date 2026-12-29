import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { versionProbeCandidates } from '../cliVersions';

test('on Windows a CLI is looked for under its PATHEXT names too', () => {
  // `codex` on Windows is `codex.cmd`. A bare `spawn('codex')` with no shell finds nothing, and the
  // panel reported "could not be read" for a CLI that answers perfectly from a terminal.
  assert.deepEqual(versionProbeCandidates('codex', 'win32'), ['codex.cmd', 'codex.exe', 'codex']);
  assert.deepEqual(versionProbeCandidates('codex', 'linux'), ['codex']);
});
