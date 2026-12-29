# coai 2.0 — release notes

> Released on 2026-11-24 as `coai-mcp` 2.0.0 and VS Code extension 2.0.0 (tags `mcp-v2.0.0` and `extension-v2.0.0`).
> Numbers come from the CI of the integration pull request #1036.

## What changes for you

**The gate never waits for a person ("auto only").** A review round ends with one of four outcomes: `proceed`, `revise`,
`good_enough` or `not_reviewed`. The old "hold" and "call a human" paths are gone. A failure is a notification, not a question.
The AI keeps working. You see the result in the sidebar and in **Show review rounds**.

**Two consultants, two short names.** `cons` is the consultant an AI asks when it is stuck (its tools are `cons` and
`cons_close`). `consask` is the question consultant an AI asks before it asks you. The old names (`consult`, `close_consult`,
`ask_consultants`) still answer as hidden aliases for older clients, and they go away in 2.1. The old settings names (`COAI_CONSULT_*`, `COAI_QCONSULT_*`) are still read
while the new ones (`COAI_CONS_*`, `COAI_CONSASK_*`) are not set.

**The sidebar starts in 2 seconds or less.** The extension is now a thin shell. It does not start at editor start-up. It
loads when you open the sidebar, run a coai command or open a chat. The sidebar draws its own menu (Notifications, Active
gates, Active consultations, Phrases, Bugz) before the older code has loaded, and polls the server only while it is visible.
Measured time from the command to the usable menu on the integration branch: Linux 0.35 to 0.55 s; Windows 1.1 to 2.3 s on a CI runner, one of two runs over 2.0 s (see "Known limits").

**Install is one step.** After the sidebar is ready, the extension runs `coai-mcp --setup-clients`. It finds the AI command
lines on this machine (Claude Code, Codex, agy), writes the `coai` MCP entry for each, and finishes an update that stopped
half way. You can run the same thing by hand: `coai-mcp --install` on a clean machine, `coai-mcp --setup-clients --dry-run`
to look first, `--remove` or `--restore` to undo. A client that cannot be set up is one notification, not a failure of the rest.
It reads what your Claude Code can do before it writes: an older Claude Code (2.1.310 measured) cannot read `claude mcp add-json` from stdin (2.1.330 can), so
for an entry that is only the program path (no environment values, no arguments) the JSON is passed as the argument; any other entry is refused, never put on a
command line, with the sentence "claude <version> cannot read `mcp add-json` from stdin; update Claude Code (claude update)".
A `claude.cmd` or `claude.bat` shim is refused too (cmd.exe would re-parse the argument). Run `claude update`, then reload the window. Every client that is not set up now has its reason in the backup manifest and in the report.

**Roles.** The new `roles` tool (and a SessionStart hook) tells an AI which main AI is set, which models serve each role in
order, which model band fits a task of complexity 0 to 10, and how the work method is set. `review_*`, `cons` and `consask`
accept a `workItem`, and `--plan-report` shows gates, cons, consask and time per work item. `--band-json` answers phrases,
consultations and failures for the sidebar and the Claude mod.

**Conventions are optional.** coai no longer ships or enforces coding conventions. A repository's own rule files are read
for its reviewers; shared conventions come from coai's own copy (see "Shared conventions without pins" below), not from a
mounted submodule.

**Your v1 data is migrated for you.** See "Upgrade notes".

## Removed in 2.0

- Held gates, the `call_human` verdict, the escalation card, its answer flow and its watcher. The "Wait for you" limit.
- The "When the rounds run out" choice (it is always Auto now) and the escalation-wait setting.
- The Commands page and the operator-commands settings; the Security lane tab and its settings (the lane is deferred);
  the prompt picker and the prompts-per-round settings.
- The consultation cadence: its sidebar section, its settings and its orders in review replies.
- Split-plan, split-with-Fable, gate-per, stop-local-when-quiet, deal-plan, deal-code and rotate-prompts settings; the
  question consultant's mode and free-batch settings; the autonomous switch.
- The status-bar item and modal that showed a waiting question.
- The directory watchers, the sidebar snapshot and the old start-up work in the extension.

## Upgrade notes

1. **Restart every client.** Close and start again every Claude Code, Codex and agy session, and reload every VS Code
   window. A client keeps the old `coai-mcp` process until it restarts.
2. **The migration is automatic.** The first start of `coai-mcp` 2.0 on a data folder runs `--migrate-v2` by itself
   (it runs only from major version 2). It releases sessions that were held, withdraws open escalation cards and moves them
   (and answered ones older than 30 days) to `escalations/archive/`, archives the `qphase/` and `cadence/` folders to
   `migrations/v1-archive/`, and renames settings keys. It is safe to run twice, and a run that was stopped continues where
   it stopped. To look first: `coai-mcp --migrate-v2` (a dry run that creates nothing). To run it by hand: add `--apply`.
   The marker `migrations/v2.done` says it finished.
3. **Removed settings are moved, not deleted.** Every setting 2.0 does not read leaves `settings.json` and is kept in
   `settings.v1-removed.json` in the same data folder. Copy a value back by hand if you ever need it.
4. **Update the server and the extension together.** Old extension with the new `coai-mcp`, and new extension with an old Team server,
   were checked before the release was published (epic E5, "done when"):
   - The old extension 0.89.2 against `coai-mcp` 2.0: no break. Only the removed features answer "not here".
   - The 2.0 client against the deployed Team server 0.16.3, by route and source comparison: the client code is byte-identical,
     and the contract suite passes 72 of 72 on a local server. A live contract run with an authenticated session needs a
     session token and was not done.

   Update everywhere in the same hour anyway.

## Known limits

- **Windows host time.** On a CI runner the editor sometimes needs 1.9 s or more before it even asks for the sidebar. That
  time is the editor's, not coai's, so one slow sample can pass 2000 ms on a slow Windows machine. Five CI runs of three
  samples each were measured on Windows (three had a sample over 2.0 s); this does not prove the margin is safe on every machine.
- **agy on Windows is not measured.** The agy road (hook and setup) is tested on Linux. Its Windows behaviour is not measured yet.
- **A settings edit made outside coai may reach the server late.** The extension copies its settings to the server file only
  after the old code has loaded (when you open a coai surface). A `coai.*` value you edit in VS Code's own settings, in a window
  where you have not opened coai, reaches the server the next time any window opens one. See the "v2 start" measurement, "Joint smoke" under section 5.
- **A round started by hand from the sidebar** was not checked. CI's real-editor job runs its named host scenarios and the cold-start measurements; a real plan → code round passed on the 2.0 RC through the MCP server from Claude Code (2026-11-24, the owner's machine, coai sessions 762657e2).
- **YamlDotNet is not used.** The work-plan files the new work method will read are an epoch 3 task. 2.0 reads none of them.
- **Not in 2.0:** the hub, the shared VM instance, the one-click update everywhere, the AskUserQuestion hook, coder
  delegation, the Claude mod. They are in epochs 2 to 5 of `v2/PLAN.md`.

## Shared conventions without pins (after 2.0)

**coai keeps its own copy of the shared conventions.** The setting "Conventions git URL" (`coai.conventionsSource`, written to
the server as `COAI_CONVENTIONS_SOURCE`) names the source: a git URL (default
`https://github.com/oleksandrdubyna88/dew_flow_conventions`), an absolute folder read as it is, or `off`. coai clones the
latest `main` into its data folder (`conventions/<source key>/CONVENTIONS.md`) when the server starts and at most once an
hour before a review round. There is no pin, no submodule and no version check. A refresh that fails keeps the previous copy
and says how old it is. A URL with a password, a token, a query or a fragment is refused before git runs; a private repository
is reached through git's own credential helper.

**Agents read it once per task.** The MCP tool `conventions` names the copy (`coai-mcp --conventions-path` prints the same path).
The coai snippet carries one line that tells an agent to call it. Nothing is added to every session.

**Reviewers get it once per content revision.** A reviewer that reads files on this machine (claude, codex, agy) gets one line
with the path of a read-only copy frozen for the round. An api row, a local engine and a Team server row get the text. A row
whose prompt cap is too small gets fewer shared files, and the round says which. The round says when the revision changed since
an earlier round. A repository with no rule files of its own keeps its Conventions reviewers when a copy is there.

**The snippet is short (v21) and lives in `AGENTS.md`.** `CLAUDE.md` imports it with the line `@AGENTS.md`. The panel offers
"Update the snippet" for every older block that has both markers. agy: whether agy reads a repository's `AGENTS.md` is not
measured yet.

**A repository that still mounts `.agents/conventions`:** coai no longer reads it. To remove the mount, first check it for
local work (`git -C .agents/conventions status` and unpushed commits) and keep what you want, then run
`git submodule deinit .agents/conventions && git rm .agents/conventions` (no `-f`: it refuses while local changes remain), and
remove the old ENTRY.md lines from `AGENTS.md`. A repository whose gate snippet lived only in the mount shows the snippet as
absent; paste the new one.
