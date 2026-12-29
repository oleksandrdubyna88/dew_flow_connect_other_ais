import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { chmodSync, readFileSync, rmSync } from 'node:fs';
import { join } from 'node:path';
import { readAccounts } from '../remoteAccountsReply';
import { NOW } from './accountsFrames';
import {
  onPath, JQ, jqTest, Tree, write, tree, claudeFixtures, run, logLines, lines
  ,
} from './accountsRunsHarness';

/**
 * The REAL accounts script, run by a real shell (the harness is `accountsRunsHarness.ts`): as UID 0 — a program another user can write is refused, a vendor program that is writable
 * keeps its warning — and the review of CodeRabbit on PR #1066.
 */
// ───────────────── the UID-0 runs (E3S1-T20 … T26, spec E3.S1 § W8 and § W14): tests of THIS text ─────────────────

/**
 * The prelude that makes a run that is not root stand for UID 0 (spec E3.S1, § W8): `id` prints 0; `stat` answers the real owner and mode with the test's own UID
 * written as 0, answers `0 755` for the folders ABOVE the test's root (a runner's temporary folder is open to all) and for the system tools, and leaves the owner as it
 * is under a folder the test names `other`. The script keeps what `command -v stat` answered, so `command` answers the function's name for `stat`. `relative` makes
 * `command -v` answer a name with no path for those programs. The pinned text is unchanged and is what runs; this prelude is not combined with `hiding`.
 */
function uid0Prelude(t: Tree, relative: readonly string[] = [], claimed: Readonly<Record<string, string>> = {}): string {
  const realStat = onPath('stat');
  assert.ok(realStat !== undefined, 'no stat on this machine');
  assert.ok(/^[A-Za-z0-9._/-]+$/u.test(t.root), `the root ${t.root} holds a character the prelude's patterns cannot carry`);
  const other = join(t.root, 'other');
  const uid = process.getuid?.() ?? 0;

  return `id() { printf '0\\n'; }
stat() {
  if [ "$2" != '%u %a' ]; then ${realStat} "$@"; return; fi
  case $4 in
    ${t.root}|${t.root}/*)
      coai_so=$(${realStat} "$@") || return 1
      coai_ow=\${coai_so%% *}
      coai_md=\${coai_so#* }
      case $4 in
        ${other}|${other}/*) ;;
        *) if [ "$coai_ow" = ${uid} ]; then coai_ow=0; fi ;;
      esac
      printf '%s %s\\n' "$coai_ow" "$coai_md"
      ;;
    *) printf '0 755\\n' ;;
  esac
}
command() {
  [ "$1" = -v ] || return 127
  case $2 in stat|id) printf '%s\\n' "$2"; return 0 ;; esac
  case " ${relative.join(' ')} " in *" $2 "*) printf '%s\\n' "$2"; return 0 ;; esac
${Object.entries(claimed).map(([name, path]) => `  case $2 in ${name}) printf '%s\\n' ${path}; return 0 ;; esac`).join('\n')}
  coai_pre_path=$PATH
  while [ -n "$coai_pre_path" ]; do
    coai_pre_dir=\${coai_pre_path%%:*}
    case $coai_pre_path in *:*) coai_pre_path=\${coai_pre_path#*:} ;; *) coai_pre_path= ;; esac
    if [ -f "$coai_pre_dir/$2" ] && [ -x "$coai_pre_dir/$2" ]; then
      printf '%s\\n' "$coai_pre_dir/$2"
      return 0
    fi
  done
  return 1
}
`;
}

/** A tree that stands for UID 0 with everything closed: the account, the false programs in the home folder. Its `sleep` is the real one: a UID 0 run refuses a shell function there. */
function rootTree(relative: readonly string[] = []): Tree {
  const t = tree({ jq: true });
  claudeFixtures(t);
  t.prelude = uid0Prelude(t, relative);

  return t;
}

// ───────────────── the review of CodeRabbit on PR #1066 ─────────────────

// the cap is the 254 of RFC 5321 (the feature review, 2026-12-01); it was 120

jqTest('E3S1-T24: as UID 0, a tool (jq) writable by others — COAI-BAD unsafe with its path, and NO program of that place records a start', async (shell) => {
  const t = rootTree();
  const copy = join(t.local, 'jq');
  rmSync(copy, { force: true });
  write(copy, readFileSync(JQ as string, 'utf8'), 0o777);
  chmodSync(copy, 0o777);
  const outcome = await run(shell, t, ['no-claude-usage']);
  assert.deepEqual(lines(outcome), ['COAI-ACCOUNTS 1', 'COAI-BAD unsafe', `:path ${copy}`, 'COAI-ACCOUNTS-END']);
  assert.deepEqual(readAccounts(outcome, 'no-claude-usage', NOW), { kind: 'unreadable', why: 'unsafe', path: copy });
  assert.deepEqual(logLines(t), [], 'a program of the place was started');
});
