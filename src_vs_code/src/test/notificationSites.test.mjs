import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { readFileSync, rmSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';
import {
  INVENTORY,
  SOURCE_EXTENSIONS,
  asText,
  count,
  everySourceFile,
} from '../../scripts/count-notifications.mjs';
import { owned } from '../../scripts/owned.mjs';

/**
 * The published count of places this extension speaks to a person cannot drift.
 *
 * <p><b>Why this test exists, precisely.</b> The notifications plan promises that every message is
 * written down, and quotes a number in three documents. Its first draft published 109 call sites, a
 * class table summing to 113, and "95 events" — which is neither 109 − 16 nor 113 − 16 but the sum
 * of the table's first four rows. Every test was green, because no test knew what the number was.
 * The plan round found it by hand; this makes finding it by hand unnecessary.</p>
 *
 * <p>It runs BEFORE the compile, beside `prepareGate` and `claudeAdapter`, because it needs no
 * build: the script and this test are both ESM and read the source tree directly.</p>
 */

/**
 * The same text, however this checkout spells the end of a line.
 *
 * <p>The guard is about NUMBERS. It went red twice on a file nobody had touched, both times after a
 * rebase: the generator writes LF and git hands the file back with CRLF on Windows, and it then
 * considers the file clean because it normalises on comparison — so `git diff` is empty while a byte
 * comparison fails. A `.gitattributes` pin is in place and is still not enough, because a rebase
 * materialises the file at a step where that pin is not yet in the tree and git never rewrites an
 * already-checked-out file whose normalised content matches.</p>
 *
 * <p>That red is the worst kind. The test whose whole job is to say "a call site was added, moved or
 * removed" said it about content that had not changed, and the lesson a person takes from it is to
 * regenerate the artefact and move on — which is the reflex that makes the guard useless on the day
 * it is right.</p>
 */
function sameLines(text) {
  return text.split(String.fromCharCode(13)).join('');
}

test('the checked-in inventory is what the counter counts today', () => {
  const counted = count();
  const onDisk = readFileSync(INVENTORY, 'utf8');

  assert.equal(
    sameLines(asText(counted)),
    sameLines(onDisk),
    'run `node scripts/count-notifications.mjs --write` — a call site was added, moved or removed',
  );
});

test('the count is internally consistent, which the hand-written one was not', () => {
  const counted = count();
  const byApi = Object.values(counted.byApi).reduce((total, n) => total + n, 0);

  assert.equal(byApi, counted.direct, 'the per-API split must sum to the calls still made directly');
  assert.ok(counted.sites > 0, 'a counter that finds nothing would pass every other assertion here');
});

test('the totals are what a person counting by hand would get', (t) => {
  // The three assertions this replaces restated the definitions: `sites` IS `direct + routed` and
  // `events` IS `sites - modal`, so asserting those equalities could not fail whatever the counter
  // did to the inputs. A shared aggregation error would have sailed through all three. (CodeRabbit.)
  //
  // So the numbers here are written by hand from a fixture small enough to count by eye: two direct
  // calls in one file, three routed calls in another, one of them a modal question.
  const here = owned.ownedDir(t, 'coai-sites');
  try {
    writeFileSync(join(here, 'old.ts'), [
      'void vscode.window.showWarningMessage("one");',
      'void vscode.window.showErrorMessage("two");',
      '',
    ].join('\n'));
    writeFileSync(join(here, 'new.ts'), [
      "void notify({ as: 'warning', class: 'failure', source: 'x', code: 'a-thing-failed' });",
      "void notifyOnce({ as: 'information', class: 'outcome', source: 'x', code: 'a-thing-landed' });",
      "void notifyAndAsk({ as: 'warning', class: 'confirmation', source: 'x', code: 'really', modal: true });",
      '',
    ].join('\n'));

    const counted = count(here);

    assert.equal(counted.direct, 2);
    assert.equal(counted.routed, 3);
    assert.equal(counted.sites, 5);
    assert.equal(counted.modal, 1);
    assert.equal(counted.events, 4);
    assert.equal(counted.byApi.showWarningMessage, 1);
    assert.equal(counted.byApi.showErrorMessage, 1);
    assert.equal(counted.byApi.showInformationMessage, 0);
    assert.deepEqual([...counted.codes].sort(), ['a-thing-failed', 'a-thing-landed', 'really']);
  } finally {
    rmSync(here, { recursive: true, force: true });
  }
});

test('a `code` belongs to a notice, and an object that merely has a `code` property does not', (t) => {
  // Two maps in this tree have a `code` key and nothing to do with notifications: TAB_NAMES in
  // `rolesPage.ts` holds 'Code review', and LANGUAGES in `settingsShape.ts` holds de/en/es/ru/uk.
  // The first pattern collected the one, the shape-constrained second collected the other five -
  // into a list the artefact calls the suppression key space. Anchoring on the `source` that always
  // precedes a notice's `code` tells them apart. (CodeRabbit found the second.)
  const here = owned.ownedDir(t, 'coai-sites');
  try {
    writeFileSync(join(here, 'maps.ts'), [
      "const TAB_NAMES = { plan: 'Plan review', code: 'Code review' };",
      "const LANGUAGES = [{ code: 'en', label: 'English' }, { code: 'uk', label: 'Ukrainian' }];",
      "void notify({ as: 'warning', class: 'failure', source: 'real', code: 'the-only-one' });",
      '',
    ].join('\n'));

    assert.deepEqual([...count(here).codes], ['the-only-one']);
  } finally {
    rmSync(here, { recursive: true, force: true });
  }
});

/**
 * How many places this extension speaks to a person.
 *
 * <p>It started at 109 and is 111.</p>
 *
 * <ul>
 *   <li><b>110</b> — S3 SURFACES something never shown before: the server's own list of settings it
 *       could not understand, which crossed the wire on every probe and was dropped by the parser.
 *       A new message rather than a routed one.</li>
 *   <li><b>111</b> — the rebase onto main, 2026-09-17. Another lane shipped the copy
 *       acknowledgement's catch while this branch was routing, so main arrived carrying a message
 *       that had never been through the funnel. The ratchet went red on the rebase and named the
 *       file, which is the entire purpose of counting: a branch cannot quietly re-open the hole it
 *       is closing, and neither can the branch merging into it.</li>
 * </ul>
 *
 * <p>A new message is the only sanctioned way this number moves up, and each rise is written here
 * with its reason.</p>
 */
// 111 → 115 on 2026-09-17, issue #309: ending a consultation by hand is a flow that did not exist,
// and it speaks four times — no server installed, a consultation swept out of the log, a server too
// old for the mode, and the server's own refusal. Every one of them is a REASON a button a person
// just pressed did nothing, which is the shape this funnel was bought for.
// 115 → 117 on 2026-09-17, story 3 of PLAN_who_holds_a_key: the Users tab speaks twice. It ASKS
// before revoking a contributor key — naming the note and the last-use month rather than the id,
// because hex ids look alike and the action is immediate and final — and it says so when an action
// could not be finished at all. Both are new flows rather than routed ones.
// 117 → 118 on 2026-09-17, story 3's code round: discarding a pending key ASKS first. Discard sits
// one press from Copy and it revokes — the same irreversible act the table's Revoke button already
// confirmed — so the two are confirmed the same way rather than one of them being a rule nobody can
// rely on.
// 118 → 121 on 2026-09-17, story 5 of PLAN_who_holds_a_key: the Bugz section can SEND. It speaks
// three times — the server binary is not installed, the send was refused before anything left (an
// address that must not carry a key, no key, nothing waiting, or a send already running), and what
// the run came to. The last one is the story: uploading used to be a CLI invocation whose result
// nobody in the editor ever saw.
// 121 → 122 on 2026-09-17, story 5's code round: a send that could not be STARTED says so. A spawn
// that fails outright — a binary deleted between the check and the run, a permission — would
// otherwise leave the section exactly as it was, with a button somebody just pressed and nothing
// anywhere saying why nothing happened.
// 122 → 123 on 2026-09-17, stories 6 and 7 of PLAN_the_tail_of_the_command_split: FOLLOWING A
// RENAME now says something. Both of that path's failures were console-only — a conversation that
// could not be refiled, and an `index.refresh()` that threw AFTER records had been refiled. The
// second is the one that earns a place here: the data is then right and the screen is wrong, so the
// picker goes on offering names that have moved and nothing else on screen says so. ONE site, not
// one per conversation: a folder refactor moves many at once, so the counts are gathered and
// `followReport` chooses a single sentence.
// the ± zoom and ± tone controls, and a settings write that fails now says so. Every other page
// 123 stays 123 on 2026-09-17, story 1.1 of PLAN_the_review_page_can_be_read, and the reason is
// worth more than the number. The review panel gained the zoom and tone controls, and a settings
// write that fails now says so - one new place. But helpPanel.ts had the SAME helper privately over
// showWarningMessage, and three reviewers across two providers called the duplication in one round.
// Extracting it into settingWrite.ts made the two sites one, and took that last direct call through
// the funnel: the population is unchanged and the DIRECT count fell from 1 to 0, which is the only
// direction the ratchet below allows.
// 123 → 124 on 2026-09-18, S7 defect 1: the settings mirror says when it could not write. Four
// of its five outcomes were silent — a configuration somebody had just changed simply did not
// reach the server, and no surface anywhere said so, which is the 2026-09-16 incident seen from
// the writing side. ONE new place, not two: `busy` and `not-mirrored` are two CODES from one
// call, because they are one sentence with two readings and the code is what the page groups on.
// 124 → 125 on 2026-09-18, same story, the code round: the mirror also says when the write
// LANDED after it had reported that it had not. Somebody who presses Try again and is told
// nothing cannot tell a retry that worked from one that never fired. It is silent until a
// condition has actually been reported, so an ordinary write adds no traffic at all.
// 125 → 126 on 2026-09-18, S7 defect 2: a role removed here that the server has not been told
// about yet. The deletion keeps its prompts until the mirror has carried the row, and a person
// who is not told that reads a role still being reviewed against as the product ignoring them —
// which is the 2026-09-16 incident exactly. Said once per condition, from the coordinator.
// 126 → 127 on 2026-09-21, story 3.2b: the review-checkout picker says what happened to a checkout
// somebody asked for back. ONE site for every outcome of that flow — removed, forgotten, refused
// because it holds work of theirs, refused because only ignored files are in it, and the reads that
// failed — because they differ in their sentence rather than in their kind, and the subject (the
// checkout's own name) is what makes two checkouts two counters rather than one storm.
// 127 → 130 on 2026-09-23, issue #289: agent mode for a local chat. Three places, because they are three
// kinds: the confirmation asked BEFORE a model is handed the computer (modal), the outcome once the new
// mode is in force, and the refusal when the model or the folder cannot have it.
// 130 → 132 on 2026-09-24, issue #314: the way back from a chat. Two places, because they are two kinds: the
// refusal when the conversation knows nowhere to go (or the tab, session or file will not come
// forward), and the failure when the command itself throws.
// 132 → 138 on 2026-09-24, issue #467: Export config / Import config. Six places, because they are six
// outcomes: exported, not exported; a file refused before anything is asked; the confirmation (modal);
// imported; and an import that failed partway and was put back.
// 138 → 141 on 2026-09-24, issue #467 Epic B: the Edit commands page. Three places, because they are three
// kinds: an edit the rules refuse (switching on a command with no text), the confirmation before a command
// and its text are removed (modal), and a failure of the page itself.
// 141 → 141 on 2026-09-24, issue #487: CoAI: choose on a bug. One place fewer — its refusal when no model can
// answer is the sentence two chat doors already said in two copies, and the third door is where they became
// one — and one more: the failure when putting a bug into a chat throws, which the page cannot catch itself.
// 141 → 140 on 2026-09-25, issue #538: a prompt button adopts text the person wrote as the material under its
// question, so its "the box holds something you wrote — so it was left alone" notice
// (`preset-instruction-left-alone`) can no longer happen and went with the branch that raised it. The model button's own notice of the same kind stays.
// 140 → 141 on 2026-09-26, PLAN_feature_review S3.6: Add a reviewer lists the vault's API keys as `!name`, and
// when it can list none it shows one row saying why; picking that row says the reason where a person reads it
// (`vault-keys-not-listed`). One place, because it is one refusal.
// 141 → 142 on 2026-10-02, PLAN_question_consultant S4: the Question consultant tab refuses a change it cannot
// store — a prompt a row still runs, a title that makes no id, a folder that is a drive root or the data folder —
// and says why (`question-consultant-change-refused`). One place, because every one of them is the same refusal.
// 142 → 143 on 2026-10-03, PLAN_the_consultant_works_on_every_vendor epic 5: the Consultant tab's Check runs one real,
// PAID turn, so it asks first in a modal naming the vendor, the scratch folder and the session it leaves
// (`paid-consultant-check`). One place, because it is one confirmation.
// 143 → 144 on 2026-10-03, the whole-branch review of that plan (P): a landed Check is announced through the funnel
// (`consultant-check-landed`, subject the caller kind) — the page's check lines are rebuilt with every repaint and so
// can never be a live region a screen reader hears. One place, because it is one outcome.
// 144 → 146 on 2026-10-04, PLAN_the_security_tab_reads_at_a_glance epic 3: the Security lane tab's buttons say why a
// press did nothing or less than asked (`security-lane-command` — a pair that moved, a prompt that was not added, a file
// that could not be deleted) and ask before they delete or drop anything (`security-lane-confirm` — Restore default over
// a file holding text, Remove custom prompt). Two places: one refusal, one confirmation.
// 146 → 150 on 2026-10-04, research/PLAN_bugz_keys_per_server.md: a key typed while this side names no Bugz server is
// refused before the box opens (`bugz-key-needs-a-server`); keys saved before they were filed per server are offered once
// per window (`bugz-legacy-keys`, whose one button only OPENS the choice), settled in a modal that names the server
// and what each answer costs (`bugz-settle-old-keys`), and every outcome is said (`bugz-old-keys-settled`).
// 150 → 151 on 2026-10-04, PLAN_one_model_catalog.md E1.1: a model-bearing setting a workspace or folder tried to
// set is no longer applied, and `model-setting-from-workspace` says so once per window, offering to copy it to the
// person's own settings — so a team setup in `.vscode/settings.json` is not lost without a word. One refusal.
// 151 → 155 on 2026-10-04, PLAN_one_model_catalog.md E1.3: the one-time move of consultant and question-consultant
// models into the catalog says what it LEFT (`catalog-migration-left` — a refusal past 64 models, a name that is not
// a model id) and that a run stopped part way (`catalog-migration-failed`); its restore command asks first
// (`catalog-restore-confirm`, modal) and says when there is nothing to restore (`catalog-restore-none`). A move that
// went through says nothing, because nothing the person can see changed.
// 155 → 156 on 2026-10-04, PR #681 (CodeRabbit): a restore stopped part way has its own sentence
// (`catalog-restore-failed`) — the migration's "the next start finishes it" is false for a restore. One failure.
// (E1's three steps renumbered by +4 when PR #683 landed first.)
// 156 → 160 on 2026-10-05, PLAN_one_model_catalog.md E3.2: the Models tab's edits say why one was refused
// (`a-catalog-edit-refused` — a duplicate or an add past 64 models, a use the runtime cannot take, the last model of a
// review stage removed; two sites), that ticking Bugz moved its one ranking model (`bugz-model-moved`), and the add
// picker's Team server line says where to add a server when none is signed in (`no-team-server-to-add-from`).
// 160 → 161 on 2026-10-05, epic 3's code round: the add is refused again AFTER its picker when another window filled
// the catalog meanwhile (`a-catalog-edit-refused`, a third site of the same refusal).
// 161 → 162 on 2026-10-08, PLAN_one_model_catalog.md E5.1 step 2: a Bugz collect with a stranded pick, or none, is
// refused by a sentence naming Models (`no-ranking-model`) instead of running with an empty or stale `--model`.
// 162 → 163 on 2026-10-09, research/PLAN_catalog_migration_waits_for_its_settings.md: a window that will not load the
// updated extension's settings says once that the move waits for a reload (`catalog-migration-waits-for-reload`, a
// warning with Reload Window) — instead of the ERROR an update in place used to show.
// 163 → 164 on 2026-10-10, research/PLAN_paths_per_side.md E5.3: a path of THIS side that is not where the settings say it
// is — a question-consultant folder, a model's CLI, another installation's data folder, the named data folder itself —
// is said at every window start and whenever it goes missing, once per path (`setting-path-missing`, a warning with
// **Open in Settings**), through the new `notifyOnceThen` door. It replaces, for exactly those folders, the generic
// "the server could not understand a setting" toast, which keeps every other sentence — never two toasts for one folder.
// 164 → 166 on 2026-10-11, research/PLAN_paths_per_side.md, E3 as built: a model's per-side CLI path that is gone while a copy
// of it is kept — an older extension's save drops it from every row — is said once per run and per row, as "a previously
// saved value", with **Restore** (`cli-path-value-dropped`, an offer); and a Restore that finds the row changed since the
// offer writes nothing and says why (`cli-path-restore-refused`). Two places, because they are two kinds: an offer and a
// refusal. The restore never runs on its own — a missing value looks the same whoever removed it.
// 166 -> 167 on 2026-10-17 (E6 of research/PLAN_kimi_and_vibe_on_linux.md): the Kimi card's *Clear the stuck Kimi marker* says what its one-shot
// mode answered (`kimi-marker-cleared`, class outcome) — one outcome, routed through `notify`; the press is the only thing that speaks.
// 167 -> 170 on 2026-11-10 (E1.S3 of research/PLAN_the_chat_opens_from_a_terminal_E1.md): the terminal door says three things, each a refusal or a
// failure routed through `notify` — there is no terminal to read (`no-terminal-here`), nothing was selected or the copy failed
// (`nothing-selected-in-terminal`), and the whole command failed (`terminal-door-failed`).
// 170 -> 171 on 2026-11-10 (E1 review): a terminal whose name is not an identity — empty, over 500 units, or holding a control
// character — is refused before its selection is captured (`terminal-name-unusable`), because the chat it would open is saved
// with no source and so has no road back and no protection against a Claude tab taking it.
// 171 -> 174 on 2026-11-11 (E2.S3 of research/PLAN_the_chat_opens_from_a_terminal_E2.md): the road to a terminal's remote Claude session asks the person
// once for each host (`read-remote-session`, a modal confirmation), asks again from the panel's *hosts read over ssh* list
// (`change-remote-host-answer`, a modal with **Forget**), and says that no host has been asked yet (`no-remote-host-asked`, an outcome) —
// all three through `notifyAndAsk` / `notify`.
// 174 -> 177 on 2026-11-11 (E2.S4 of research/PLAN_the_chat_opens_from_a_terminal_E2.md): the two terminal doors say what they found — a refusal when there is no
// question to hand over (`no-question-from-terminal`, one site for both verbs) — and each fails with a fixed sentence and no error text
// (`question-not-taken-from-terminal`, `question-not-added-from-terminal`).
// 177 -> 182 on 2026-11-17 (E3.S2 and E3.S3 of research/PLAN_the_chat_opens_from_a_terminal_E3.md), five sites. S2: go-to pressed in a terminal says there is no
// terminal to go from (`no-terminal-for-goto`, a refusal), and its command fails with the same fixed sentence as go-to's (`conversation-not-opened`). S3: the skip-list
// check of the terminal keys offers **Add** for the person's own user list (`skip-list-hides-terminal-keys`, a `notifyAndAsk`), says once, with no button, that a workspace
// or folder list hides them (`skip-list-hidden-by-workspace`), and says when the write did not take (`skip-list-not-written`).
// 182 -> 183 on 2026-11-17 (E3.S2 review, m3): the offer to start a conversation from a terminal catches a rejection of the terminal door and says it as the
// registered command does (`terminal-door-failed`, one more site, the same code).
// 183 -> 185 on 2026-11-17 (E2.S2 of research/PLAN_auto_never_asks_a_person_E2.md), two sites: the one notification of the reset of When the rounds run out to
// Auto, in its two forms (`on-exhausted-migrated`, an `outcome`), and the warning for a settings file that refused the change (`on-exhausted-not-reset`).
// 185 -> 180 on 2026-11-22 (v2 E3.S2): the commands page and the Security lane tab went, with their five notices
// (`command-edit-refused`, `commands-page-failure`, `remove-command`, `security-lane-command`, `security-lane-confirm`).
// 180 -> 181 on 2026-11-23 (v2 E4, story s5-install-module): the one notification for the AI clients that `coai-mcp --setup-clients` refused or could not set up
// (`clients-not-set-up`, a failure, one for all of them, never a question). The install and update notices moved with the install module and are not new.
// 181 -> 176 on 2026-11-23 (v2 E4, story s6-dead-v1-out), five sites removed (E4) with the escalation watcher and its answer flow: the modal of a waiting review
// (`a-review-is-waiting`), the answer that could not be written (`answer-not-written`), a question already answered elsewhere (`question-already-answered`),
// an id that is not a file name (`question-id-is-not-a-filename`) and "no review is waiting" (`no-question-waiting`). The server has no held gate left to ask.
// 176 -> 177 on 2026-11-24 (E1.S1 of research/PLAN_the_terminal_panel_shows_the_accounts_and_their_usage_E1_S1_spec.md), one site: a "Not this host" or a stop that the refusals
// file did not take (`remote-host-refusal-not-kept`, a warning with the one action Save now). The two sites the first text of the spec added do not exist.
// 177 -> 179 on 2026-11-24 (E1.S4 of research/PLAN_the_terminal_panel_shows_the_accounts_and_their_usage_E1.md), two sites of the accounts list's window: the daily notice of the
// hosts the round allowed by itself (`accounts-hosts-allowed`, one action Open settings) and the first-round notice that the hosts a person allowed are now read every
// 10 minutes (`accounts-read-every-ten-minutes`).
// 179 -> 180 on 2026-11-26 (E2.S1 of research/PLAN_the_terminal_panel_shows_the_accounts_and_their_usage_E2_S1_spec.md), three codes: the per-host question `read-remote-session` goes, the one
// question `read-accounts-permission` (a modal) and the notice of an Allow that the file did not take `accounts-permission-not-kept` (a warning with the action Save now) come.
// 180 -> 179 on 2026-11-26 (E2.S4 of research/PLAN_the_terminal_panel_shows_the_accounts_and_their_usage_E2.md), three codes: the two notices of E1.S4 go (`accounts-hosts-allowed`, `accounts-read-every-ten-minutes`) and
// the one notice of the tab comes (`accounts-can-be-shown`, one action Open).
// 179 -> 184 on 2026-12-03 (epoch 4 E2 s3 t1, the saved sessions commands), five codes of the sessions module: `sessions-command-done`, `sessions-command-refused`, `sessions-no-host-entry`,
// `sessions-no-session-row` and `sessions-reconnect-gave-up`. The words of creds are in the field `shown`, which the ledger does not keep.
// 184 -> 185 on 2026-12-06 (epoch 4 E2, the creds session contract), two codes of the sessions module: `sessions-creds-update` (a creds older than the session road) and `sessions-reconnect-ended`
// (the session terminal ended with a code that no retry mends); one site, since the report of a command was folded into one function.
// 185 -> 186 on 2026-12-12 (epoch 4 E2, owner decision: the saved record in coai storage, option b), one code of the sessions module: `sessions-remove-confirm`, the modal question of
// the remove command (a record is deleted only after the person confirms; it goes through the funnel with `notifyAndAsk`, no direct call).
// 186 -> 190 on 2026-12-12 (epoch 4 E2, the re-review after ledger entry 3.2, findings 2, 4 and 5), three new codes of the sessions module: `sessions-reconnect-stopped` (an attach that no retry mends, one action
// Attach again), `sessions-record-dropped` (a new session whose terminal ended with a failing code is not saved, and why) and `sessions-opened-late` (creds opened a terminal after coai stopped waiting). The
// reconnect notice is now three calls (gave-up, ended, stopped) instead of one call with a ternary, so the count rises by four; every call goes through the funnel.
// 179 -> 180 on 2026-12-13 (E4.S4 of research/PLAN_data_folder_backup.md), one code: the delete of the old data folder refuses while a backup is inside it (`delete-refused-a-backup-is-inside`, a warning, no action);
// the move's last notice (`data-directory-moved`) gains the action Back up to the old drive and stays one site.
// 180 -> 182 on 2026-12-13 (the backup code gate of E4, research/PLAN_data_folder_backup.md), two codes: how a restore that runs detached ended, told once outside the Backup block
// (`restore-finished`, information, and `restore-did-not-finish`, a warning; neither has an action).
// 193 on 2026-12-15: the two lists above were counted on two branches from the same 179 (eleven sites of E2, three of the backup), and the merge has both.
// 193 -> 197 on 2026-12-29 (issue #1141, the sessions follow-ups of the E2 pass), two codes of the sessions module: `sessions-end-confirm` (the modal question of the end of a tmux session) and
// `sessions-remove-kept` (Remove did not end the tmux session, so the record is kept; one action Remove from coai only). Remove now asks one of two modal questions under its old code
// (`sessions-remove-confirm`), and the one summary of resume all is a notice of its own under `sessions-command-done`.
const PLACES_THIS_SPEAKS = 197;

test('E2S4-T9: the one notice of the accounts tab is in the inventory by its code, and the two of E1.S4 are not', () => {
  const { codes } = count();

  assert.ok(codes.includes('accounts-can-be-shown'), 'accounts-can-be-shown is not among the codes the counter reads');
  for (const code of ['accounts-hosts-allowed', 'accounts-read-every-ten-minutes']) {
    assert.ok(!codes.includes(code), `${code} is still among the codes the counter reads`);
  }
});

test('the POPULATION changes only on purpose', () => {
  // Routing must not move it in either direction: the completeness promise is made over this
  // number, so it has to mean the same thing on the day the funnel lands as on the day the last
  // site is routed. An earlier version of the script made `sites` mean "still direct", and the
  // first routed modal quietly moved `events` from 93 to 89 — the population appearing to shrink
  // because the work was going well. Raising this constant is a deliberate act with a reason
  // beside it, which is what made the S3 addition visible instead of silent.
  assert.equal(count().sites, PLACES_THIS_SPEAKS, 'the number of places this extension speaks to a person');
});

/**
 * The ratchet. 109 call sites cannot be routed through the funnel in one commit, and a whitelist
 * with a hundred entries in it is a lie dressed as enforcement. So the number is allowed to FALL
 * and never to rise: a new direct call makes the drift test above red, and lowering this constant
 * is the only sanctioned way to change it.
 */
// 1 -> 0 on 2026-09-17: helpPanel.ts was the last one, and settingWrite.ts routes it.
const MOST_DIRECT_CALLS_ALLOWED = 0;

test('no call site is added outside the funnel — the count only ever falls', () => {
  const counted = count();

  assert.ok(
    counted.direct <= MOST_DIRECT_CALLS_ALLOWED,
    `${counted.direct} direct calls, and the ratchet stands at ${MOST_DIRECT_CALLS_ALLOWED}. `
    + 'A new message goes through notify() — see notify.ts.',
  );
});

test('and the scan still finds a call it is SUPPOSED to find', () => {
  // The companion `testing.md` asks for beside every prohibition: a scan that matches nothing
  // passes for ever. The funnel calls the API on purpose, so if this reaches zero the scan has
  // stopped working rather than the product having stopped showing messages.
  assert.ok(count().inTheFunnel > 0, 'the scan no longer matches the funnel itself');
});

test('the per-file breakdown accounts for every site', () => {
  const counted = count();
  const perFile = Object.values(counted.perFile).reduce((total, n) => total + n, 0);

  assert.equal(perFile, counted.direct, 'the breakdown lists where the REMAINING direct calls are');
  assert.ok(
    Object.keys(counted.perFile).every((path) => !path.includes('/test/')),
    'the tests are not product call sites, and two of them assert on these very names',
  );
});

test('the scan sees every extension the compiler ships, not only .ts', () => {
  // A hole the code round found, and it was not hypothetical: a `.tsx` file calling
  // `window.showWarningMessage` would have left BOTH numbers unchanged — the population and the
  // ratchet — so the completeness promise would have gone on being made while being false. A scan
  // that decides what counts by extension has to know every extension `tsconfig.json` accepts.
  assert.deepEqual([...SOURCE_EXTENSIONS], ['.ts', '.tsx', '.mts', '.cts']);
});

test('a file in one of those extensions is actually picked up, not merely listed in a constant', (t) => {
  // The companion the previous test needs: a list of extensions nothing reads would pass it.
  const here = owned.ownedDir(t, 'coai-sites');
  try {
    writeFileSync(join(here, 'panel.tsx'), 'void vscode.window.showWarningMessage("hi");\n');
    writeFileSync(join(here, 'types.d.ts'), 'declare const x: number;\n');
    writeFileSync(join(here, 'notes.md'), 'vscode.window.showWarningMessage\n');

    const found = everySourceFile(here).map((path) => path.slice(here.length + 1));

    assert.deepEqual(found, ['panel.tsx'], 'the .tsx is source; a declaration file and a doc are not');
  } finally {
    rmSync(here, { recursive: true, force: true });
  }
});

test('the scan counts code and not prose, in both directions', (t) => {
  // Found by making a comment that says `vscode.window.showErrorMessage` while fixing something
  // else: the population went up by one. The scan had always counted the words in docstrings, and
  // this file's subject matter is those very words. It is worse than a nuisance — a comment
  // mentioning `notify(` inflates `routed` and therefore the POPULATION, which is the number the
  // completeness promise is made over.
  const here = owned.ownedDir(t, 'coai-sites');
  try {
    writeFileSync(
      join(here, 'talker.ts'),
      [
        '// A comment naming vscode.window.showErrorMessage and notify( on purpose.',
        '/* And a block one: .showWarningMessage, modal: true */',
        'const url = "https://example.com/a//b"; // a URL, whose // must not eat this line',
        'void vscode.window.showWarningMessage("the one real call");',
        '',
      ].join('\n'),
    );

    const [file] = everySourceFile(here);
    assert.ok(file !== undefined);
    const text = readFileSync(file, 'utf8');

    assert.equal((text.match(/\.showErrorMessage\b/gu) ?? []).length, 1, 'the raw text does hold the prose');
    assert.equal(count(here).byApi.showErrorMessage, 0, 'and the scan does not count it');
    assert.equal(count(here).byApi.showWarningMessage, 1, 'the real call, once');
    assert.equal(count(here).modal, 0, 'a modal named in a comment is not a question anybody was asked');
  } finally {
    rmSync(here, { recursive: true, force: true });
  }
});
