import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  needsShell,
  shimCommandLine,
} from '../cliVersions';

test('nothing on POSIX gets a shell, whatever it is called', () => {
  // Two reviewers caught this independently, one as Blocking: `/bin/sh` would be handed a path
  // whose metacharacters this file does not filter — `$(whoami)` and backticks mean nothing to
  // cmd.exe and are not in the refusal list, so a `.cmd` on Linux would have been an injection.
  for (const platform of ['linux', 'darwin'] as const) {
    assert.equal(needsShell('/opt/tools/report.cmd', platform), false, platform);
    assert.equal(needsShell('codex$(whoami).cmd', platform), false, platform);
    assert.equal(needsShell('run.bat', platform), false, platform);
  }
});

test('a path a shell must not be given yields no command at all', () => {
  // The executable can be typed into the settings, so this is a real boundary and not a formality.
  assert.equal(shimCommandLine('codex.cmd" & echo PWNED & rem .cmd'), '', 'a quote would close the quoting');
  assert.equal(shimCommandLine('C:\\a%PATH%\\codex.cmd'), '', '% expands INSIDE double quotes');
  assert.equal(shimCommandLine('C:\\a!x!\\codex.cmd'), '', 'so does ! under delayed expansion');
  assert.equal(shimCommandLine('codex.cmd\nnotepad'), '', 'a newline ends the command line');
  assert.equal(
    shimCommandLine('C:\\a&b^(c)\\codex.cmd'),
    '"C:\\a&b^(c)\\codex.cmd" --version',
    'these are literal inside quotes, so a legitimate path with them is not refused',
  );
});
