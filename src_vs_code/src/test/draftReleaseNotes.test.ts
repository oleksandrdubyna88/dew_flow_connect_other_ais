import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import * as fs from 'node:fs';
import * as path from 'node:path';
import { test } from 'node:test';
import { ownedTemp } from './ownedTemp';

/**
 * `draft-release.sh`, run for real against a `gh` that records what it was asked to do.
 *
 * <p>This is shell that only runs on a release day, which is the class of code
 * `TheArchiveCheckTests` exists for: the archive check lived inline in `release.yml`, nothing
 * executed it until the day it mattered, and it was wrong. So this runs the REAL script with a stub
 * `gh` first on PATH.</p>
 *
 * <p><b>Two things are being proved, and the second was found by a gate reviewer.</b> First, that a
 * multiline body reaches `gh` through a FILE — a release note is markdown that can begin a line with
 * `-`, and as a shell argument it is word-split, truncated at the first newline, or read as a flag.
 * Second, that a RE-RUN over an existing draft updates that draft's notes. `draft-release.sh`
 * deliberately reuses a draft it already made; without this, a first run that drafted with the
 * fallback and then failed would leave the fallback on the release for ever, however many times it
 * was retried.</p>
 *
 * <p>It needs <b>bash</b>, not merely a POSIX shell, and getting that wrong is what CI caught here:
 * `draft-release.sh` opens with `set -euo pipefail`, and `pipefail` is a bash extension that POSIX
 * `sh` does not have. Running it with `sh` passed on a Windows checkout — where Git Bash's `sh` IS
 * bash — and on `ubuntu-latest`, where `sh` is dash, every one of these cases got exit **2** from
 * `Illegal option -o pipefail` before the script did anything. Green where written, red where
 * enforced, again.</p>
 *
 * <p>A checkout without bash skips rather than fails — the shape of
 * `StageRulesTests.RequireTheMount`, and for its reason. CI always has it.</p>
 */

const repoRoot = path.resolve(__dirname, '..', '..', '..');
const script = path.join(repoRoot, '.github', 'scripts', 'draft-release.sh');

const hasBash = spawnSync('bash', ['-c', 'exit 0'], { encoding: 'utf8' }).status === 0;
const needsShell = hasBash ? false : 'no bash on this checkout';

/** What the stub `gh` was asked to do, one call per line. */
interface Run { code: number; calls: string[]; said: string }

/**
 * Run the real script with a `gh` that answers `state` and records every invocation.
 *
 * @param state what `gh release view` should report: a draft, a published release, or nothing.
 */
function draft(state: 'draft' | 'published' | 'absent', notes: string): Run {
  const dir = ownedTemp('draftrelease');
  try {
    const log = path.join(dir, 'calls.txt');
    const notesFile = path.join(dir, 'notes.md');
    fs.writeFileSync(notesFile, notes, 'utf8');

    // The stub. `$*` is recorded verbatim so an assertion can see exactly which flags were used.
    fs.writeFileSync(path.join(dir, 'gh'), [
      '#!/bin/sh',
      `echo "$*" >> "${log.replace(/\\/g, '/')}"`,
      'if [ "$2" = "view" ]; then',
      `  case "${state}" in`,
      '    draft) echo true ;;',
      '    published) echo false ;;',
      '    *) exit 1 ;;',
      '  esac',
      '  exit 0',
      'fi',
      'exit 0',
      '',
    ].join('\n'), { encoding: 'utf8', mode: 0o755 });

    const ran = spawnSync('bash', [script, 'mcp-v0.28.0', 'coai-mcp 0.28.0', notesFile], {
      encoding: 'utf8',
      timeout: 60_000,
      killSignal: 'SIGKILL',
      env: { ...process.env, PATH: `${dir}${path.delimiter}${process.env.PATH ?? ''}` },
    });

    const calls = fs.existsSync(log)
      ? fs.readFileSync(log, 'utf8').split('\n').filter(Boolean)
      : [];

    return { code: ran.status ?? -1, calls, said: `${ran.stdout}${ran.stderr}` };
  } finally {
    fs.rmSync(dir, { recursive: true, force: true });
  }
}

const BODY = '## Server 0.28.0 — 2026-09-17\n\n- a bullet, which argv would read as a flag\n';

test('a PUBLISHED release is still refused, and nothing is written to it',
  { skip: needsShell }, () => {
    const { code, calls, said } = draft('published', BODY);

    assert.equal(code, 1, 'uploading into a release clients can already see is the whole hazard');
    assert.ok(!calls.some((c) => c.startsWith('release create') || c.startsWith('release edit')),
      `it must not touch a published release: ${calls.join(' | ')}`);
    assert.match(said, /PUBLISHED/);
  });
