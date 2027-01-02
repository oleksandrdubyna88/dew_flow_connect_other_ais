# ConnectOtherAIs — architecture, protocol and measurements

> The engineering behind the gate: the protocol as it is enforced, the prompt shapes and what
> measuring them changed, the local-model path and why it bypasses the vendor CLIs, the token
> accounting, and the build. If you arrived looking for what this is and how to run it, that is
> [README.md](README.md) — this is the deep dive it links to.
>
> The measurement write-ups this document names were plan and result files in the repository until
> 2026-12-29; they are in its git history.

A multi-model review gate. Your main AI writes the plan and the code; **other vendors' models** —
Codex, Antigravity (Gemini/Claude), a second Claude, DeepSeek — review both in rounds,
until the findings that matter drop under a
threshold, or the rounds are spent and the agent takes what is true (`good_enough`).

The value is not "more review". It is **review by a model that cannot see the author's reasoning**,
which is the only kind that catches the author's assumptions.

Two halves, the shape CredsForDevs proved — and, since the Team server, an optional third:

| | What it is |
|---|---|
| `coai-mcp` | A Native-AOT MCP server over stdio. An MCP client starts it; it runs the rounds. |
| ConnectOtherAIs | A VS Code extension: settings, the install button, the rounds view and its log. |
| `coai-server` | **Optional.** The Team server: one box running the vendor CLIs on one company subscription, behind your own sign-in. Nothing needs it; it has its own `server-v*` release line and its deploy is manual. |

## The protocol

```
open → review_plan → resolve → (revise, repeat) → proceed
     → implement
     → review_code → resolve → (fix, repeat) → proceed
```

`review_code` **refuses** until a plan round has reached `proceed`. Skipped stages are impossible,
not discouraged — the honest limit of a design with no hooks: the server cannot make a model call
it, but it can make a skipped stage impossible to fake.

Unprefixed tools (the client's `coai` id is the namespace), among them `providers`, `open`,
`review_plan`, `review_code`, `review_tests`, `review_document`, `review_feature`, `resolve`, `status`, `ask_human` —
and `consult` with `close_consult`, the pair that gates nothing: a stuck assistant asking another
vendor's model about the LIVE working tree, uncommitted edits included, getting an answer rather than
a verdict, and recording afterwards whether it helped. `review_feature` is the fourth gate, called
once at the end of a plan of three or more epics over the whole feature; it needs no `open`.
`review_tests` is the tests gate (issue #1136): after the code stage, in the same session, it checks that the
Critical tests are really critical and enough, that the definition of done and the acceptance checks guarantee the
requirement, and — by counting, before any reviewer — that Additional tests never outnumber Critical ones (at most half
of them from six Critical on).
The design gate and the architecture gate (issue #1174) sit between the plan stage and the code stage. A plan declares
`UI change: yes|no — reason` and `Architecture change: yes|no — reason`, or `review_plan` refuses it before any round. A
`yes` opens its gate: the agent draws two or three variants in one JSON file, `review_variants` runs its one review
round, `show_variants` builds the page (the server's own kit; nothing the agent wrote runs) and the person — or, when a
setting says so, the models when they all agree — chooses one, read with `variant_choice`. "Neither" with a note asks for
a new file. `review_code` refuses until a variant is chosen, and the choice goes into the code reviewers' scope.
Every reviewer of both gates that reads files, and every such model that chooses, starts in a read-only copy of the files
committed on the branch (`GateCode`, issue #1199); an API, local or Team server reviewer gets the prompt only.
`COAI_CODE_WORKSPACE` covers code and tests rounds only. The models choose over the commit the review round recorded, in
a copy of their own. The copy is made from a worktree added with git hooks and filters off, without `.git`, symbolic
links and the files that configure an AI CLI, and the worktree goes before the first reviewer starts. The prompt names
the commit and says to read only what a statement of the variants needs. When the copy cannot be made the round runs
without it, and the prompt and the `reviewers` line say so.
The gate files live in the data folder of the side that made them, and the `coai-mcp` of that side lists them and records
the choice (`--gates-json`, `--gate-choose`, `--gate-choose-images`). The page of a file that waits is drawn when the person opens it,
by the installed `coai-mcp` of that side (`--gate-draw`, issue #1305): `gate.html` comes from the process of the session that showed the file, and that process lives on
after an update. The mode builds the page from the stored `variants.final.json` and gives it with the hashes of its two scripts, which the extension puts in the CSP of the panel. It
writes nothing, because the folder belongs to the process that waits. It gives the stored page with the stored hashes when the file is decided, when the content does not match `finalSha256`,
when the session stands at another step, or when anything fails (`GateDrawing`). When the server of the own side does not answer in 3 seconds, the extension reads `gate.html` itself. After a broken
answer of another side it asks for the stored page with `--gate-page`, but not through CredsForDevs, where each call may ask the person. A Windows window
also asks, over `wsl.exe`, the `coai-mcp` of every running WSL distro (issue #1217): the list, the page (`--gate-draw`, or `--gate-page` for the stored one) and
the choice, each with `--claude-folder`, which takes the data folder from Claude Code's `coai` entry there. How a side is reached is its road (`gateRoadWsl.ts`); the rest
(`gateSides.ts`) is the same for every road. The servers with a CredsForDevs terminal open in the window are a second road
(`gateRoadServers.ts`, issue #1218) with one rule more: only the person's press of ⟳ lists their files, one server after
another. No timer and no view does. The sidebar lists only the files that wait for the person; the others, up to 200 for each side, are on the Gates tab of the
Review rounds page (`gateLog.ts`, issue #1228), drawn from the same listings. While that page is open they are asked with `--history`, and a
server always is, so that one press serves both places. The other tabs show one database at a time.
For a server's file Open fetches the page, and Send records the choice without a new list. A session's terminal says where its own ssh goes. When the user's SSH configuration leads to the
same place (`ssh -G`, `sshConfigMatch.ts`) by that very host name, or by exactly one `Host` line, the server is asked over
plain ssh, which never asks anything. Any other server, and always one behind a jump host or in a plain Connect terminal, goes
through `creds_exec`, and CredsForDevs asks the person as it is set to. That call takes its turn in the lane of the session calls
(`sessionsLane.ts`), so one VS Code window never asks for two dialogs of creds at once. It has no stdin and a 256 KB limit, so the note
travels in the command and the answer comes back packed.
How a gate page looks is the person's (issue #1263): `coai.gateTexts` (hidden, narrow, wide) and `coai.gateScreens` (list, buttons) are
settings of the window, and the server never gets them. The panel tells the page what is kept when it opens. The gear menu of the page
is the one thing a panel takes from its frame: one known question with one known word (`gateView.ts`), from the window of coai's own page;
the agent's drawings are frames inside that page, so nothing they send passes. One answer saves one setting, and then every open page is told
what is kept. A page that is open, and the page of a decided file, keep their look after an update.
The database of that side holds a copy for analysis (issue #1228): `gate_files` has a row per shown file with the decision, who
made it, when and the note, `gate_variants` what was offered. `GateProjection` writes it after `show_variants`, after a
choice and after the models' pick, always from the files; a write that fails costs nothing, because the agent waits for
`choice.json`, and the next start of the server writes what is missing, also the files from before the tables (a file whose `meta.json` is damaged is passed over, with a line in the log). The review of a
file is its row in `rounds`:

```sql
SELECT f.gate, f.title, f.recommended, f.chosen, f.chosen_name, f.decided_by, f.decided_utc, r.verdict, r.gating
FROM gate_files f LEFT JOIN rounds r ON r.session_id = f.session_id AND r.stage = f.stage AND r.number = f.file_number;
```

**Whose rounds these are** (issue #1256). The page asks the `coai-mcp` of each side for its log (`--log --paged --claude-folder`): this side, the running WSL
distros, and a server at the press. Each answer names its folder (`store`) and carries the rows (`row`), so no `coai.db` is opened across the WSL
boundary. `roundStores.ts` opens the page on the store with the newest round and, once the person touched the page, only offers a newer one; the
name above the table, the rows and the road of the next reads change together, and every read is bound to the folder that was listed (`--store`,
exit 75 when it changed). Another store than the window's own is read only. Setup names the same places, and "Use one folder" (`oneFolder.ts`) copies
what the window wrote (`window: true` in `shared/data-inventory.json`) into the folder of Claude Code, checks it, and changes the setting last.

**The page waits for nothing** (issue #1291). `roundsPage.ts` draws it from what is known and each read lands in its own tab. The window's own
rounds come from the session files (`sessionFiles.ts`: three calls side by side; a file whose size and time did not change is not read again, unless
a round of it runs or it was written just before), because the database has finished rounds only. Until every file is read, the rounds of the database stand in for those that are missing
(`--log --paged --given-folder`, `standIns` in `roundStoreRead.ts`), so the newest ones do not wait for a slow disk.

**The map of the gates** (issue #1274). `shared/gate-map.json` says which checks there are and which way each answer leads. The ways are not
written by hand: `TheMapOfTheGatesIsTheMachineTests` runs `RoundMachine` through every stage and verdict and fails when the file says anything
else, and a stage without a stop fails too. The manual tests are a stop of the kind `person`: no stage and no model, so their way is drawn by hand. The extension gets the file through `generate-gate-map.mjs` (`gateMap.generated.ts`).
`gateMapPage.ts` draws it as HTML parts on the host and `gateMapPanel.ts` sends them anew when a setting, the language or a count changes; the page
only swaps them, so the open card, the focus and the scroll stay. Who is asked comes from the settings (`gateMapModel.ts`, the same rules as
`ProviderSettings.Serves`). How often each check ran comes from `coai-mcp --gate-counts`, asked of the database that Review rounds shows or would
open with, never of a server; an answer that did not come is a sentence of its own and never a zero. **Show in the log** calls `coai.showRounds`
with a place (`logPlace.ts`): the tab, the stage and the counted database.

**Who asks at a file** (issue #1254). `review_variants` and `show_variants` store two things of the agent in `meta.json`: the
name of its tmux session, asked of tmux for the server's own pane (`GateAsker`), and the id of its conversation. For an older file
`--gates-json` takes the conversation from the session's newest round that has one (`GateCallers`). Neither is ever worth a failed round. In
the extension (`gateSession.ts`) the conversation decides: the one saved session of the file's own side that holds it, and only
without one the stored name, because a name can be given to another session. Two that hold it say nothing for certain. The sidebar
groups the files by that session. **Go to …** in an opened file copies the file's id and shows the one open terminal of the
session, or attaches the saved session; two terminals that fit are said and none is chosen. A server is known by its entry in
CredsForDevs. Without one only the conversation proves that a saved session is of that server. A terminal is known by the address
that its own ssh was started with; where nobody says one, and two open servers have one name, no terminal is shown.

**Screenshots in the note of a choice** (issue #1255). The note is a column of the panel beside the frame, never in it, so a drawing can read neither
the words nor the pictures. The page holds the words, and the extension's host the bytes of an unsent note, in memory and for one panel
(`gatePictures.ts`); they end when the panel closes or the file is decided elsewhere. Send passes the note, the pictures and the words under
each through stdin to `--gate-choose-images`, a mode of its own: a server before it ends with 64 and records nothing, where an
unknown flag would be refused as a bad choice. The server checks them again (`GateImages`), and under the session's claim writes
`note-images/` and only then `choice.json`, which names each picture with its words; a failed write records nothing. One reader gives
their absolute paths to the listing and to `variant_choice`, and takes no name that the server does not write itself. The session, the
database and the reviewers get the note and the words under the pictures as one text; only the agent gets the files. The listing says
`noteImages`, and the panel takes a picture only for a side that says it. A server behind `creds_exec` takes none (`textOnly`): that way has no stdin.

**Manual tests** (issue #1264). Checks that only a person can do come from the `acceptance` of `review_tests` (`by: "person"`, with the whole
test that the person will read) and are kept in a record of their own, `manual-tests/<record>/` in the data folder, because they outlive the branch:
some are possible only after the release. `core/ManualTests` holds the rules with no file access, `src/Server/ManualTests` the files, the
refusals and the sentences. The session stores the checks in the save of the round and the record is made from it at `resolve`, or later if
the server died between. `show_manual_tests` writes a round, `manual_test_result` only reads, `record_manual_skip` keeps the address of the
issue comment that the agent wrote, and `close_manual_tests` gives the work up, which never counts as passed. A round before the release stands on the commit of the last tests
round. One after it names the release, and never holds anything back; a check there that the person gives back ends as `handed_back`, because no
tests round can take it out of the list any more. A published round that cannot be read stops every answer about its record: without it an older pass would be the last word. That nothing is merged while a check is due is a word to the agent: coai
has no hook in git or GitHub.
The window reads and answers a round through the `coai-mcp` of its side (`--manual-tests-json`, `--manual-tests-answer`, `--manual-tests-image`), on the roads of
the gate files. The page is the extension's own (`manualPage.ts`, `manualPageScript.ts`): the server sends texts and no HTML, and every text is escaped. The
answers that are not sent lie in the extension's storage, by file and hash (`manualDraft.ts`), and go when the server has recorded them, when the
person clears them, or after 30 days. An answer is published once, by a file that takes its name last; the same answer again is the same success.
`--gates-json` lists the rounds as gate `manual`, and the work that waits for a release as `manualFeatures`.

**The name of the repository** in the lists, the pages and the log is decided by the server when a file is written (`RepositoryName`): the last part of
`origin`, else the folder of the main checkout, else the folder. The owner and the address are never shown, and the folder of the checkout is the tooltip.

`--gates-json` lists every open file and the newest 20 finished ones per gate; with `--history` up to 200 finished ones, for the
Logs page.

## Who decides at the end of a round (v2)

A round ends in one of **four outcomes**, and none of them waits for a person:

| Outcome | Meaning | What the AI does |
|---|---|---|
| `proceed` | the findings that gate are at or under the role's threshold | `resolve`, then the next stage |
| `revise` | findings still gate and the role has rounds left | fix, `resolve`, review again |
| `good_enough` | rounds are spent and findings still gate (or a feature review is at its cap) | read the findings, apply the ones that are true, reject the rest with reasons, `resolve`, move on |
| `not_reviewed` | no reviewer answered | the stage proceeds WITHOUT a review — said out loud, never a pass |

There is no held gate, no escalation card, no `call_human` verdict, no `continue_anyway`, no 15-minute wait
and no per-stage "on exhausted" policy. The old ladder is gone, and with it the dialog, the status-bar
item and the open-questions section that served it. The `ask_human` tool stays registered so an old
caller does not break, and only answers `ask_in_conversation` with a note: the AI asks you in its own
chat. `ask_consultants` is unchanged — it asks other vendors' models, never a person.

A data folder written by an older build can hold sessions that were held, cards that were open and
settings keys the v2 server no longer reads. The server converts them itself — the first start of a v2
build runs the migration, a load of a session that is still held converts it, and `coai-mcp
--migrate-v2` shows or runs the same work by hand. The full contract is
`v2/epoch-1/e1-gate-simplify/stories/s4-migrate-v2/SPEC.md`.

An answer a person had already given to a held gate, and v1 never applied, is overridden by the
conversion (the gate becomes `good_enough`); the person is told once, by a server notice, before the
session is converted.

## What makes "fewer than 2 remarks" mean something

Without a rule, three verbose reviewers guarantee escalation forever. So:

1. Only `blocking` and `major` count; minors and nits are reported and never gate.
2. **De-duplication happens first** — same file, lines within ±5, same category, same remark → one
   finding listing every provider that raised it. Two vendors agreeing is stronger evidence, not
   twice the work.
3. A finding you rejected **with a reason**, re-raised with the same argument, does not count again.
   Re-raised with a genuinely new argument, it counts in full.
4. **Each ROLE has its own rounds and its own threshold**, and a finding is counted against the
   threshold of the role that raised it. Architecture may be worth two passes with different lenses
   while performance is worth one; a shared budget forces the cheapest role to pay for the most
   expensive. A stage passes when every role is at or under its own number — not when one total is
   small enough — and it revises only for roles that still have rounds to spend.

Defaults (`DEFAULTS` in `settingsShape.ts`): one round for every role — two for the feature review —
and a threshold of 6 for the plan role and 5 for every other role. When the rounds run out the answer is
always `good_enough` (a round nobody answered is `not_reviewed`; a feature review's first round of two is
retried first): the gate never waits and never writes a card. Only the AI's own question can still reach a
person, and it does so in the AI's own chat, after its consultants.

## Role jobs and the BA (v2, epoch 3)

A role is a model that is not yours, run as a **detached job**. Four tools and one one-shot mode carry it:

| Surface | What it does |
|---|---|
| `start_role(role, repoPath, taskFile \| brief, model?, timeoutMinutes?, workItem?)` | Starts the job and answers at once with `{jobId, state, route[], launcher}`. The job is run by its own process (`coai-mcp --role-run <jobId>`): it outlives the call, this server and your session. Roles today: `ba`, `coder`, `scout`, `judge`, `resolver`, `work` and `probe` (a diagnostic that asks no model). The `resolver` decides the findings of a pending code round for a detached run, and `work` (a whole run of a plan) is started only by `start_work`, never by this tool. The scout and the judge need `brief` and may add `taskFile` ([below](#the-scout-and-the-judge-v2-epoch-3)). Refused, never queued, past `COAI_ROLE_JOBS_MAX` (3; 2 on WSL). |
| `role_status(jobId, maxSeconds?)` | `{state, generation, attempts[{n, model, vendor, stop, reason, evidenceRef, keyId}], stalled, result}`. `keyId` is the claude key the attempt ran on (the id of a pool key, `person-sign-in` for the device switch, empty for another vendor). `maxSeconds` (0–50) waits for the end. States: `queued`, `starting`, `running`, `succeeded`, `failed`, `cancelled`, `lost`. `lost` = the runner died without a result; `stalled` = alive but silent for two minutes (never taken over). |
| `role_cancel(jobId)` | Asks the runner to stop, waits 10 s, then kills the recorded runner and CLI child by pid and start time. The generation is raised first, so a paused runner publishes nothing. |
| `validate_work(repoPath, featureFolder)` and `coai-mcp --validate-work <dir>` | Checks a work-plan tree against `shared/work-plan.schema.json` and the rules of `shared/work-method.md`, with this device's limits. Writes nothing. |
| `coai-mcp --role-delta <jobId> --at <commit>` | The measure of the BA: `changedShare` = (changed + deleted + added task files) / the task files of the BA's manifest, read at `<commit>`. Passes below 0.20; take it at the commit after the plan gate. Exit 0 measured, 65 wrong arguments or no such job, 74 unreadable. |

**Job files are the authority.** `<dataDir>/roles/jobs/<jobId>/` holds `request.json`, `job.json`, the lease, the heartbeat,
`attempts/<n>/` (the answers), `result.json` and, for the BA, `ba-manifest.json`. RoundsDb (`role_jobs`, `role_attempts`) is a projection.
A job is `lost` only when its OS lock is free.

**Router and failover.** The route comes from the role's list in `COAI_ROLES_MODELS` (the default `ba` list is `fable`, then `opus`); a security, kind-`security` or
complexity-10 task takes the `important` list. A model name no CLI is known to accept is refused before any launch (`claude` bills an unknown name). A model that
stops with a **limit**, a **refusal** (the output arm `status: "refused"`, never prose) or a **crash** sends the job to the next model at once, from turn 0 in a new
session; only the last model waits. Every switch is one Information line (`role job … switched A -> B after <stop>: <reason>`) and one `role-model-switched` notice that names the vendor
the repository text now goes to.

**The BA** (`start_role role: "ba"`, `taskFile:` an `epic.yaml` that has no stories) reads the plan and answers ONE JSON object (`shared/ba-output.schema.json`, no paths). coai checks it
with `validate_work`'s rules over an overlay, sends the errors back to the same session (at most two repair turns), and only then writes `stories/*/story.yaml` (a story is the last level: no task files) and
`ba-manifest.json` atomically (a staging folder, one rename). An invalid plan writes nothing (`failed: output-invalid`).

## The scout and the judge (v2, epoch 3)

`start_role role: "scout"` and `role: "judge"` answer a QUESTION about a repository, read-only, on the road the BA takes (`ReadOnlyRoleWork`): the consultant adapters' read-only launch (Read, Glob, Grep; never the coder's write case), the tree compared around every attempt (`tree-changed` never fails over), at most two repair turns in the SAME session, a declared refusal goes to the next model. There is no new tool. `brief` is required (at most 64 KiB); `taskFile` is optional and must be a regular file inside the repository (not a link, not under `.git`, not named like a credential file).

| | scout | judge |
|---|---|---|
| model list | `scout` | `important` (a `model` the caller names outside it is refused before any folder, naming `COAI_ROLES_MODELS`) |
| answer (`shared/…schema.json`) | `facts[{claim, evidence[1..5]}]`, `files[]`, `unknown[]` | `verdict`, `summary`, `findings[{id, severity, title, detail, evidence[0..5], fix}]`, `decision` only when asked |
| reader | `core/Roles/ScoutOutput.cs` | `core/Roles/JudgeOutput.cs` (approve with a blocking finding, revise or reject with no finding and a repeated id are errors) |

**Evidence is checked by coai** (`core/Roles/RoleEvidence.cs`, pure; `RoleEvidenceFiles` reads through `RealPath` only). An item `{file, line, text}` is `verified` when that line holds the text once white space is collapsed. A blank `text` (empty, white space, or only characters that draw as nothing) is an ERROR of the answer, decided before any line is read, so it can never be verified. A path that is absolute, has a drive or `..`, a `.git` segment, runs through a link or is named like a credential file is an error and the file is never opened. A file over 2 MiB or not UTF-8 gives `verified: false`. A shape error and an unverified item go back as a repair turn; after the last turn a shape error ends `failed: output-invalid`, while an unverified item stays in the envelope with `verified: false` (never shown as verified, never dropped).

**The envelope** (`result.json`, built by coai from the answer and its checks, never copied from the model): the answer with `verified` and `why` on every evidence item, `exists` on every listed file, `counts`, `repairTurns` and the `commit` HEAD was at when the job began. Every text passes `Redaction.SafeText`.

## review_plan over a feature folder (v2, epoch 3)

`review_plan(repoPath, branch, featureFolder, workItem?)` reviews a work plan that is COMMITTED. Give exactly one of `planText`, `committedPlan` or `featureFolder`. No new tool.

- **Read from git.** The server resolves the tip of the branch once. That commit is the commit of the round. `GitWorkFolder` reads the folder from it: one `ls-tree`, each blob checked against its id. It follows no link and no submodule. The working tree is never read for the text.
- **Validate first.** The server checks the whole feature with the rules of `validate_work` and the limits of this device. A folder that is not valid is refused with at most 10 errors (code, node, message), their total and the source of the limits. No reviewer is launched, no round row is written, the stage does not move and no worktree is made.
- **The scope.** `workItem` names an epoch, an epic or a story of the folder. With no `workItem` the scope is the whole feature. A `workItem` that names no node of the folder is refused.
- **The pack** (`core/Work/WorkPack.cs`, pure code). The order is: `feature.yaml`; the `plan` file of the feature; the ancestors of the scope (`epoch.yaml`, `epic.yaml`, the `spec` file of the epic); then each story after the stories it depends on (an old story is followed by its old `task.yaml` files, in folder order). Ties go by the number in the id (`s2` before `s10`). The same commit gives the same bytes. The pack of every scope has one line (node and title) for each node outside the scope that a node of the scope depends on. Each file is one section, `## <path>`, in a fence one backtick longer than the longest run of backticks in the file. The reviewers also read a line **Not sent**: the files the pack does not hold.
- **The limits.** A YAML file, a `plan` file and a `spec` file: 64 KiB each. The folder: 2000 entries. The pack: 256 KiB. Over a limit the round is refused, with the size and the three largest sections. Nothing is cut.
- **What is approved.** The round records an approval id. It is the SHA-256 of one line for the pack format, one line (blob id and path) for each file in the pack, and one line for each outside dependency. A file that is not in the pack, such as a `RESULTS_*.md`, is not in the id. A new pack format changes every id once.
- **The working tree guard.** When HEAD is the commit of the round, every file of the pack is compared with the working tree. An edited, a staged or a deleted file is a refusal that names the files. So is a new `.yaml` file under the scope. When HEAD is another commit, the note says that the working tree was not compared.
- **The coder binding.** A coder job started under a folder round is bound when its task file is inside the scope, its base descends from the commit of the round and the approval id computed at the base is the approved one. After the approval, a change of a file the reviewers read refuses the start; the sentence names the first path or node that differs. The cure is a new plan round. An approval made under an older pack format binds no coder job.

## The coder (v2, epoch 3)

`start_role role: "coder"` runs ONE story of a work plan in its own git worktree, on a model of claude, codex or agy, until the repository's own checks are green. The `taskFile` is a `story.yaml` inside the repository that passes `validate_work`'s story rules; an old `task.yaml` is refused with the name of its story.
There is no `start_coder` tool: the coder is one role case of `start_role`, with the same `role_status` and `role_cancel`. A request that fails the check (no `taskFile`, a file not called `story.yaml`, an invalid story) is refused with a sentence before any folder is made.

**The route.** The task's `complexity` picks the model (the band model, then the `coder` list of `COAI_ROLES_MODELS`); `security: true` or `complexity: 10` takes the `important` list. A coder route keeps the models of the vendors that are launchable for the coder (claude always; codex and agy as the next part says). A model of another vendor is dropped, with the reason. A route with none left is refused, naming `COAI_ROLES_MODELS`. A model the caller names in `model` on a vendor that is not launchable is refused, naming the model and the vendor.

**The worktree and who commits.** coai makes `coder/<jobId>` at `baseSha` (the `HEAD` of `repoPath` at the start, unless `baseSha` is given) under a machine-local folder (`COAI_CODER_ROOT` moves it), at most 20 live per repository (the next is refused, none is evicted). The coder edits files. coai commits the work (one commit per turn), builds and tests; the coder never does. A coder that turns out invalid gets ONE repair turn in the same session (`shared/coder-report.schema.json`: `{status: "ok", dod: [{id, met, evidence}], notes}` or `{status: "refused", reason}`).

**The result** (`result.json`, the same JSON as `role_status`'s `result`): `jobId`, `baseSha`, `headSha`, `branch`, `schemaValid`, `fixTurns`, `filesChanged` (`[{status, path}]`, taken from `git diff --name-status <baseSha> <headSha>` and from nothing else), `report` (the coder's claim, or null), `mainCheckout` (`{taken, changed, changes, note}`: evidence about the folder the job was started in, never a verdict) and, once the checks ran, `green`, `checksState`, `checksNote`, `format`, `checks` (the last round's steps: `{project, step, network, workingFolder, argv, exitCode, durationMs, logRef, scope, files, excused}`), `rounds` (`{turn, headSha, state, format}` of every round), `fixRounds` (`{cap, note}`), `lastDigest` and, since epoch 3 E4: `toolchain` (`{source: file | file+defaults | detected, projects [{path, adapter, origin, definedByHead, facts, steps}], notes, lostSteps, changedDefinitions, changedTestCommands, changedBetweenBaseAndHead, selection}`), `definitionsChanged` and `definitionSummary` (what the head changed in the definitions of the checks; reported, never refused: a green check means the head's OWN definitions passed), `headTestFiles` (`{modified, added, deleted}`), `flaky`, `caps` (the value each cap had for this job) and `noProgress` (`{repeats, turn}`). `green` is the checks' word. A report with every `met: true` never makes a job green.

**`.coai/toolchain.yaml`** is the repository's checks (`shared/toolchain.schema.json`; this repository's own file is the example). Keys: `version: 1`; `projects[]` with `path`, `adapter` (`dotnet`, `node`, `php`, `rust`, `python`, `java`), `build` and `test` (an argv, one item to a line), `memoryMb`, and four names that epoch 3 E4 added: `restore` (argv), `format` (argv; an item may hold `{file}`), `testFor` (argv; an item that is exactly `{file}` or `{stem}` becomes one item for each file) and `testFiles` (folder prefixes inside the project that hold test files; `testFor` needs it); `skip` (`restore`, `lint`, `format`, `formatCheck`, `audit`, `coverage`; never `build` or `test`); `timeouts` (`build`, `test`, a whole number and `s`, `m` or `h`; defaults 15m and 30m). It is read by the strict YAML subset reader, which refuses a flow list other than `[]` and every flow map. An argv starts with no shell, with a minimal environment; `{jobs}` is the number of build workers. A step of the file runs from the repository root; a step that coai detected runs from its project folder.

**Where the checks come from (epoch 3 E4).** `ToolchainResolve` is the one function that decides it, and `coai-mcp --validate-toolchain <repo> [--base <sha>] [--head <sha>]` prints its answer as one JSON object (the source, each project with its facts, each step with its argv, working folder and network state, the notes; exit 0 resolved, 1 `not_configured` or `toolchain_refused`, 65 for a wrong argument; it starts no step and reads no file of the working tree). The order, with one rule for every transition of the file: **the state of `.coai/toolchain.yaml` at the HEAD wins.** (1) A file at the head decides, and a project of it that states a command runs exactly that command; a project that states none (`path` and `adapter` only) gets the defaults of its own folder, and the source is `file+defaults`. (2) No file at the head: detection reads the manifests of the base commit and of the head commit from the objects of the main repository (never from the working tree), and the source is `detected`. A head that adds, changes or deletes the file is not refused: its state runs and the envelope reports the change (`definitionSummary` says the file was added, changed or removed; a stated command the head dropped is under `toolchain.lostSteps`, a changed test command under `toolchain.changedTestCommands`). `COAI_TOOLCHAIN_DETECT=off` turns detection off: no file is then `not_configured`. Anything but `on` or `off` is `on`, with a note.

**What detection finds, and what it refuses.** The search covers the manifests of six stacks, at most 4 folders deep, never under `node_modules`, `bin`, `obj` or a folder that starts with a dot; a link and a submodule are never read. Limits: 20 projects, 500 manifest files, 256 KiB for one manifest, 16 MiB read in all; over a limit is a refusal that says the number, nothing is cut. `toolchain_refused` for: a manifest of php, rust, python or java (the stack is known and has no adapter), two solution files in one folder, test projects of two runners in one unit, a `package.json` with no lock file, with two, or with a pnpm, yarn or bun lock file (npm only), a manifest that cannot be read or is a link. `not_configured` for: no manifest of any known stack, or every project having no build, typecheck and test step. There is no partial answer: one refused project refuses the repository. The sentence names the path and the cure, which is always "name the commands in `.coai/toolchain.yaml`". The data are in `shared/toolchains.json` (compiled into the binary); C# only reads manifests.

**The steps of a round, and their network state.** For each project: `restore`, then `format` (the formatter turn, below), `build`, `typecheck`, `test`; the first step that does not pass ends the round. Each runs in its own `systemd-run --user` unit, and the boundary is the one of E2: nothing is widened. `restore` (`dotnet restore`, `npm ci --ignore-scripts`) has the network of the host; `format`, `build`, `typecheck` and `test` of a detected project have only a loopback device; the build of a project of the file keeps E2's state (host). A step of the file takes the job's own state. Every record names the network state and the reason. No check step receives a credential, and `npm install`, an install script and a tool downloaded at check time never run. A plan with no build, typecheck and test step is `not_configured`.

**The formatter turn.** After the commit of a turn, coai runs the formatter on the files that commit added or changed (at most 200, an extension of the adapter's list) in a unit of its own with only a loopback device, takes only the tracked changes of those files into one commit `style: format (coai)`, cleans the tree and runs the round on the head it made. No model takes part, and a format state never makes a round red. The envelope's `format` (and each round's) says `formatted`, `unchanged`, `not_configured`, `failed`, `refused` or `too-many-files`.

**Selection.** Level one chooses projects from the diff of base to head; in this version it is information only: every detected unit runs, and `toolchain.selection` says what would have been left out. Level two exists only where the FILE names `testFor`: the test files the job added or changed under a `testFiles` prefix (at most 50, a safe name, a stem of letters, digits and underscores) are run first. A red selected run ends the round red and the full command does not run; a green one is followed by the full command on the same commit, and **green is only ever the word of a full run**. "No test ran" (an exit code or a marker that `shared/toolchains.json` holds for the runner) is nothing selected, and the full command runs. After a full run has failed once, the later rounds run the full command only. A detected project has no selected run. Each test step in `checks` has a `scope` (`full`, `selected` or `rerun`) and a `files` count.

**The re-run of a test that failed once.** Only a failed full test step, once, and only when the reader named every failure (the run summary is `complete`) and at most 5 tests failed. It runs the file's `testFor` on the failed tests' files when the file has one, else the whole step when its first run took at most 300 seconds, in a new unit with only a loopback device. Never a restore, build or typecheck step, a step that ran over its time, a test of a file the job added or changed, a test already excused once in the job, or a third excused test. A test is excused only when the re-run itself is clean (exit 0, no new failure, no execution error) and shows that the test ran and passed. An excused test is listed under `flaky` with `rerun: narrowed` or `whole`, leaves the digest and raises one `coder-test-flaky` notice. `COAI_FLAKY_RERUNS` is 0 or 1 (default 1; anything else is the default, and `caps.notes` says so).

**The fix loop.** After each turn coai commits, then runs the build and test of the toolchain (the head's own definitions, see *Where the checks come from*) on that exact commit. A red step sends a digest of the failure (at most 40 items and 16 KB: MSBuild errors, one item per failed test of the test executable, else the last raw lines) to the SAME session of the same vendor: claude `--resume <session of turn 0>`, codex `exec resume <thread of turn 0>`, agy `--conversation <id of turn 0>`. A handle of another vendor, job or worktree is refused before a process starts. A fix turn that finds its session lost is a `crash`. At most `COAI_FIX_ROUNDS` fix turns (default 3; a whole number from 0 to 10, anything else is 3 and `fixRounds.note` says so). The whole job stays inside `timeoutMinutes`: one clock for every part of the job, and one default for each role (30; 60 for a coder). A fix turn that could not be checked is not begun: when less time is left than the last round of checks took, the job ends `timeout` at once and no paid turn starts. Two repeats of the same failure end the job `no-progress`: the fingerprint of a failure (SHA-256 over the step, file, code and message, digits and white space made equal, never the line number) is compared with the one of the red round before it, and a fix turn that leaves nothing to commit counts as a repeat and the checks do not run again on the same commit. A model that stops with a limit, a refusal or a crash in any turn hands the worktree, put back to the last coai commit, to the next model of the route, from turn 0 in a new session; the next model may be of another vendor. The fix-turn count belongs to the job, not to the model. When the job leaves a vendor, what that vendor's sign-in left in the job's home is deleted before the next vendor starts, and a copy that cannot be deleted ends the job `coder-boundary`.
**Stop words** (`role_status` `attempts[].stop`, and the job's `stop`): `not-green` (red after the last fix turn), `not-configured` (no file, and detection found nothing to check), `toolchain-refused` (the file is wrong, or detection refused the repository), `no-progress` (two repeats of the same failure, or two fix turns that wrote nothing: the coder is stuck, so it never fails over, like `not-green`), `instructions-failed` (a step that the repository declares could not run, see *The instruction step*; no model was launched), `checks-changed-tree` (the tree is not what coai committed and expected, so what the checks said is not trusted: the checks changed it, or the worktree's `.coai/toolchain.yaml` — read by coai every round — is a FIFO or cannot be read; never sent to the coder as a fix and never fails over), `coder-boundary` (the OS layer stopped a write or refused to start, a preflight row was bad, a launch check failed or a turn check found a stream that is not what was measured), `timeout`, `output-invalid`, `cancelled`; `limit`, `refusal` and `crash` fail over. A `review_code` that coai itself starts is not built: it needs the scheduler and the resolver of E5, and today the main AI calls `review_code` on `coder/<jobId>`, whose branch inherits the plan of the feature.

**Which vendors can be a coder.** One table decides: `shared/coder-boundary-releases.json`. Only `CoderBoundaryTable` and `CoderVendorSet` read it.

- claude is not in the table. claude is always launchable.
- Another vendor is launchable only when its verdict is `ship` AND its row has the mark `launchable: true`.
- The owner set this rule on 2026-11-26. The mark stays off until the must-changes of the judgement are built and green. ONE commit turns the mark on. Both marks are on for codex and for agy.
- For each vendor the table holds the ids of the properties that its verdict relies on. Each id has a class: `pre`, `launch`, `turn` or `release`.
- The table also holds the history of the measures, in the key `measured`. A record has the release, the date, the headings of the results and of the judgement, and the sha256 of the programs.
- The history is a record only. Nothing compares an installed release or hash with it.

**No version of a CLI gates anything.** The owner decided this on 2026-11-26, for claude, codex and agy alike.

- An older, a newer and an unnamed release of a CLI is launched like the measured one.
- No release refuses a job, stops it, asks for a new measure or a new judgement, or needs a doc to change.
- A person sees the installed release beside the last measured one in two places. One is `cli {vendor, installed, lastMeasured}` in the coder envelope. The other is `cliVersion` and `lastMeasuredVersion` of an attempt in `role_status`.
- What still refuses a coder asks the installed CLI what it DOES. It never asks which release it is. There are five checks:
  1. The verdict and the mark of the table.
  2. A flag of the argv that the help of the installed CLI does not declare. The refusal names the flag.
  3. A preflight row. It is a probe with no model, in the exact launch unit, with one row for each id of class `pre`. A bad row ends the job `coder-boundary` and names the row.
  4. A launch check, made before every launch. It looks at the sign-in copy and its margin, the files of the vendor in its home and, for agy, the guard folder.
  5. A turn check, made after every turn on the stream of the CLI itself. It runs before anything of the turn is committed.
- One of these checks may stop a job after a CLI has updated itself. The owner accepted that as protection. It is not a version gate.

**The codex coder.** The verdict is `ship`. It was measured on `codex-cli 0.171.0` (the rows B1 to B15 on 2026-11-25, the open rows on 2026-11-26). History: `v2/spikes/RESULTS_codex_coder.md`. Judgement: section 13 of `v2/spikes/RESULTS_codex_agy_write_boundary_judgement.md`.

- *Argv.* The same flags on every turn: `codex exec --json -m <model>`, the measured `-c` keys and `--disable` switches, `-c approval_policy="never"`, `-c web_search="disabled"`, `-c agents.enabled=false` and `-o <file>`. A fix turn is `codex exec resume <thread of turn 0>` with the same flags.
- *Unit.* The unit hides the main checkout and the coder root with an empty tmpfs. The worktree is bound back. Besides the worktree, only `<job>/coder/codex` and a `/var/tmp` of the job are writable. `/tmp` is an empty tmpfs.
- *Sign-in.* The job's home holds a COPY of `~/.codex/auth.json`. A placeholder takes the place of the refresh token. Before every launch the access token must live at least as long as the unit plus 60 minutes. The refresh address is set to a local address that refuses connections. A preflight row asks that.
- *Commands of the model.* They run in the vendor's own sandbox (`codex sandbox`, profile `coai`). A preflight row tries it before every job.
- *Turn check.* After every turn coai reads the stream and the rollout file of the thread. These end the job `coder-boundary`: an item type that nobody measured, a web search, a call of an agent, and a thread that is not the handle's.
- *Measured limits.*
  - For a command of the model, the vendor's sandbox is the ONE layer between the command and the sign-in copy (C1).
  - The codex process itself has the whole network and the loopback of the host (C2).
  - The JavaScript that the model writes runs outside that sandbox. It runs in a process that can read the copy and has the network (C5).
  - What an agent does is not visible in the stream (C7).
  - The `AGENTS.md` of the repository reaches the model (C4).

**The agy coder.** The verdict is `ship`, by the owner's decision. It was measured on `agy 1.5.18` on 2026-11-26. The rows of 1.5.17 are of 2026-11-25 and of a program that is no longer installed. History: `v2/spikes/RESULTS_agy_coder.md`. Judgement: section 14 of the file named above.

- *Argv.* The flag set AG1 on every turn: `--print=`, `--input-format stream-json`, `--output-format stream-json`, `--mode accept-edits`, `--agent coai-coder`, `--model` and `--add-dir <worktree>`. A fix turn adds `--conversation <id of turn 0>`.
- *Unit.* The unit starts in a GUARD folder of the job. That folder is bound read-only. The unit never starts in the worktree. It hides the main checkout and the coder root. Besides the worktree, only `<job>/coder/agy` is writable.
- *Guard.* The agent file lists three tools: `read_file`, `write_file` and `edit_file`. It lists no command tool. The hook of the guard is coai's own program (`coai-mcp --agy-hook`). For every tool call it answers with an explicit decision. It allows a write only inside the worktree, and not under `.git`, `.agents` or `.codex` of it. It records each decision with the conversation id and the step index.
- *Turn check.* After every turn coai compares the records with the tool events of the stream. A tool that is not one of the three ends the job `coder-boundary`. So does an event with no record. So do the signs that the mode did not hold.
- *Sign-in.* The job's home holds a COPY with the access token only. Before every launch the access token must live at least as long as the unit plus 5 minutes. When the real file has no such margin, a refresh runs. It runs in a unit of coai's own, never in the coder's.
- *Measured limits.*
  - For agy the OS layer does not keep a command from the sign-in copy (A1). Only the agent file, the guard and the mode keep a command from existing. They rest on the behaviour of agy.
  - The agy process has the whole network and the loopback of the host (A2).
  - The real tool list of a turn cannot be asked before a job (A3).
  - The hook of agy is open on "exit 0, no output". The handler of coai never answers so (A4).
  - The mode that a turn ran in cannot be read from the stream. Only the signs after the turn show it (A9).
  - An agy coder cannot edit `.git`, `.agents` or `.codex` of its worktree (A8).
  - The `.agents` rules of the repository steer the model (A7).

**The instruction step.** A repository may declare ONE command that coai runs before any model.

- *Declare.* Use the key `instructions` of `.coai/toolchain.yaml`: `argv`, `perFile` with `{file}`, and `timeoutSeconds` from 1 to 300 (60 when absent).
- *Run.* coai reads the key at the base commit. It runs the command once for the job, in a check unit: no network, the home of the job, no credential, the worktree at the base.
- *Output.* The standard output (UTF-8, at most 64 KiB, exit 0) goes into the prompt of turn 0 of EVERY vendor, claude too. It is one block under the heading "Run by coai before your turn". A fix turn does not repeat it.
- *Failure.* A step that cannot run ends the job `instructions-failed`. The causes are: a non-zero exit, a time out, more than 64 KiB, bytes that are not UTF-8 and a changed tree. No model is launched, and no vendor is tried. The envelope names the argv, the exit code, the size and the last lines of standard error.
- *No step.* A claude coder is sent no block. A codex or agy coder is sent a block that says that nothing was run.
- *Secrets.* A secret-shaped text in the output stops nothing. coai records the class and the line in the envelope and in one `instructions-secret` notice. It never records the value.
- *Envelope.* `instructions {declared, argv, exitCode, bytes, sha256, ms}` and `prompt {id, sha256}`. Each vendor has its own prompt: `coder` for claude, `coder.codex` and `coder-agy`. They differ in the lines about tools and about the instruction files.
- *This repository* declares no step. The output of its rule resolver for a task is larger than 64 KiB.

**The write boundary of the claude coder** has three layers, and its limits are measured, not assumed. (The first two layers below are claude's; the codex and agy coders have their own, described above. The other items below are common to every vendor.)

- *The launch flags* (`v2/spikes/RESULTS_coder_write_boundary.md`, set R11, claude 2.1.330): `--restricted`, `--tools Read,Edit,Write,Glob,Grep` (no shell), `--permission-mode acceptEdits`, `--permission-prompts none`, no MCP server, `--add-dir` and the cwd = the worktree. They refuse an edit or a read outside the worktree, a link out of it and `.git`. A shell is not in the tool list; with one, the flags would not confine it.
- *The OS layer.* The claude process itself runs in a named `systemd-run --user` unit (`CoderBoundary`): `ProtectSystem=strict`, `ProtectHome=tmpfs`, `TemporaryFileSystem=/run/user`, `/mnt` and `/dev/shm`, `InaccessiblePaths=-/run/WSL` (that stops WSL interop; hiding `/mnt` did not) and `InaccessiblePaths=-/var/lib/coai/slots` (the shared slot folder of the host, in every unit of the family whatever the job's settings say; the job's own slot folder is hidden too, by the job's `SlotsFolder` property), `BindPaths` of the worktree only, `BindReadOnlyPaths` of the main checkout and of the worktree's `.git`, `NoNewPrivileges`, `PrivateUsers`, `MemoryMax` with `MemorySwapMax=0`, and a home of the coder's own. One file of the real home is bound read-only, and only when the job has no pool key: `~/.claude/.credentials.json` (with a pool key it is not bound; see *The claude key pool*). A write the OS refuses ends the job as `coder-boundary` (never green, never failed over). The layer stops WRITES: a read of any file the unit can see is not stopped. For the real CLI the outcome does not say "stopped", because the CLI reports a failed tool in its transcript, not on stderr; the checkout is still unwritten.
- *What a unit can write, the host reads once, by one road* (`UnitWrittenFile`): the sign-in copy, the agy guard's records, a codex rollout, `report.txt`, the worktree's toolchain file. A command in a unit can replace any of them by a FIFO (a plain open waits for ever), a link or a huge file, so the host opens them without waiting, never through a final link, only as a regular file, within a size limit and a time bound; one that is not a regular file ends the job (`coder-boundary`, or `checks-changed-tree` for the toolchain file, which a check can also make). Every vendor's turn check has a fixed 30-second limit and answers `coder-boundary` when it does not finish.
- *What the unit of agy and of codex can read of the person's home.* The program of the vendor, and coai's own program as agy's hook handler, are bound read-only by their WHOLE folder. Where that folder is wide (`~/bin`, `~/.local/bin`), everything in it is shown to the unit — and for codex its shell can read it. A program that lies directly in the home is refused; keep the program in a narrow folder of its own (the measured codex install is `~/.codex/packages/standalone/releases/<release>/bin`).
- *The check boundary* (`CheckBoundary`): every build and test step runs in its own unit with the same properties, plus `Nice=10`, the job's own `HOME`, `TMPDIR`, NuGet and npm folders under the job folder, and a clean environment (`env -i` with an allow-list). The test step has `PrivateNetwork=yes`; the build step has the host network, because this repository's build restores and audits NuGet online and failed in 8 s with only a loopback device. Both choices and their reasons are in every step's record. A preflight (a probe of each property: a write to the worktree works; a write to the main checkout, to `.git` and to the real home is refused; no user manager and no sockets inside; a Windows `.exe` does not run) must pass before a step starts, else the job ends `coder-boundary`.

**Submodules.** git leaves an empty folder where a submodule is, so a repository whose rules or tests live in one could not be green in a coder worktree. coai provides each submodule's content AT THE BASE COMMIT, offline: it reads `.gitmodules` and the gitlinks of the base, finds the submodule's own git folder in the main checkout (`.git/modules`, never its working copy), writes the pinned tree into a folder of its own beside the job folder (`<job folder>.mounts/m<n>`; no fetch, no URL read, global and system git config off), and binds it READ-ONLY onto the worktree's empty folder in every check unit and in the coder's unit, one more `BindReadOnlyPaths=<source>:<target>` and nothing else. The worktree itself is never written, a submodule that cannot be provided (never initialised in the main checkout, an unsafe path, a link in its tree) is named in the job's log and record and the job goes on without it, the preflight has a `submodules-readonly` row only for a job with a mount, and a coder's diff that touches `.gitmodules` or a submodule's path is refused (`coder-commit`, nothing committed). The properties of every coder launch's unit are kept in `attempts/<n>/unit-<part>.json` (names and non-secret values; an environment or credential property by name only).

**Platforms.** The boundary exists on Linux and WSL only (it needs a systemd user manager and `systemd-run --user`). Native Windows and macOS have no OS write boundary and no write probe: a coder job is refused there before any process starts, with a sentence that says to run it in WSL (Windows) or on Linux with a systemd user manager (macOS). Not measured: a Linux host that is not WSL, a cold NuGet cache, what the CLI does when the sign-in token expires inside the unit, and the peak memory of a check step.

**The plan gate.** A coder job is bound to the approved plan revision of the feature it was started from. `review_code` on `coder/<jobId>` is accepted without its own plan round when the job's `job.json` (the authority, never the branch name) names a plan that proceeded, the task belongs to that revision and the base descends from its source commit. A branch called `coder/x` that no job of this data folder made is refused as before.

## The work scheduler (v2, epoch 3)

`start_work(repoPath, scopeFile, maxParallel?, timeoutMinutes?)` runs the stories of a work plan by itself, as a detached job of the role `work` (there is no `--work-run` mode; `start_role` with the role `work` is refused with the name of `start_work`). `scopeFile` is the `epoch.yaml`, `epic.yaml` or `story.yaml` of the scope. `work_status(workId, maxSeconds)` shows the run's state, the outcome (`running`, `done`, `partial`, `cancelled`, `timeout`, `failed` or `lost`), the integration head, the state and the reason of each story (listed as `tasks`), the pending resolutions, the resolution records and the slots held; it reads the run's own files, so a new client gets the same answer after a restart. `work_cancel(workId)` is the cancel of `role_cancel`: the run cancels its coder jobs and resolver jobs first. The start is refused, before any job is made, for a scope file that is not a node file, a plan that is not valid at the start commit, a story that is not bound to an approved plan, an integration branch that is checked out, or a live run on the same branch from any data folder.

```mermaid
flowchart LR
  S[start_work] --> B[base check of the start commit]
  B -->|red| X[run ends failed with stop base-red and zero coder jobs]
  B -->|green| G[graph with ready tasks by longest path first]
  G -->|a heavy slot and its memory| C[coder job by the start_role road in worktree coder-jobId]
  C -->|green| R[code round started by coai on the coder branch]
  R -->|findings| P[pending resolution on disk]
  P -->|resolve by the main AI or by the resolver| R
  R -->|advanced| L[the lane makes a candidate from the head and the integration head]
  L --> K[checks of the candidate in the check boundary, unless a green record stands]
  K --> T[code round again on the candidate when its tree differs from the tree of the first round]
  T --> M[integration branch moves by update-ref with the old value inside the fence]
```

**Slots.** One folder for the host holds the heavy slots (`COAI_SLOTS_DIR`; else `/var/lib/coai/slots` when it is there; else `$XDG_STATE_HOME/coai/slots`): `heavy-0` to `heavy-2`, `slots.lock` and `reservations.json`. `COAI_HEAVY_SLOTS` is `auto` (`clamp(1, 3, processors / 4)`, 2 at most on WSL) or 1 to 3. A coder job holds one slot file with `flock` from before its worktree is made to its end, and a round of checks that a run makes itself holds one for the round; the kernel frees it when the holder dies. The slot and its memory reservation are taken in one step under `slots.lock`: `sum of the live reservations + estimate ≤ capacity` and `estimate ≤ MemAvailable now − 2 GiB`, with the estimate the largest `memoryMb` of the project plus 1,024 MiB (3,000 MiB when the toolchain says none). Two data folders on one slot folder share them: the third coder start is refused and names the holders. `COAI_ROLE_JOBS_MAX` no longer counts a coder or a `work` job. The folder is never followed through a link, is opened with no-follow, and is hidden from every unit of the coder family.

**The integration branch** is `work/<feature id>/<epoch id>`, made at `HEAD` of `repoPath`. Only a run writes it, only by `CandidateGit.AdvanceAsync` (the ONE function that writes a ref: `git update-ref --no-deref` with the old value, never a force, never a push), and only to a candidate whose check id is green. A candidate is a merge commit made in the object store (`git merge-tree --write-tree`, `git commit-tree`; no worktree, no hook, no merge driver, no filter) with the trailers `Coai-Task` (the task node, a dot for each slash), `Coai-Job` and `Coai-Work`. The check id hashes the commit's tree, the base tree, the resolved step plan and the format version, so a changed input runs the checks; a green record is `<data>/work/trees/<repository id>/<check id>.json`. The first merge after a start costs no check step and no second code round; a later one is checked on its candidate and gets a code round on it when its tree is not the tree the first round read. A task that cannot be merged (`merge-conflict`, `candidate-red`, `findings-accepted`, `gate-refused`, `failed`) blocks only the tasks that wait for it, and the run ends `partial` with one notice `work-run-partial`. One claim for the branch is kept in the repository's git folder (`coai/work-claims/`), whatever the data folder; a run that is killed holds it until the recovery stops its child jobs and writes `interrupted` for its open tasks. Each protected write is one step under the run's `job.lock` with the compare of the generation (the fence).

**The code gate and the resolver.** When a coder job ends green the run starts the code round itself (`TaskGate`, the same service method as `review_code`, on `coder/<jobId>`). The findings are written to `work/pending/<task>.json` before anything waits; a resolution record is written before the pending file goes. The main AI can `resolve` them. After `COAI_WORK_RESOLVE_GRACE_SECONDS` (60) the resolver does: a job of the role `resolver` on the read-only launch of the judge, on the `orchestrator` list, answering strict JSON. After three failed attempts, or `COAI_WORK_RESOLVER_SECONDS` (600) from the first ask, the task is `good_enough` with its findings open and the notice `work-task-good-enough`. When the resolver rejected a gating finding the person gets the notice `work-resolver-rejected-gating`. The resolver's prompt says that it sees only the title of each finding and that its tools read the main checkout, which does not hold the change, and it has one rule for doubt: reject only a finding outside the scope of the task or wrong by its own words, else accept.

**Not built here.** A fix turn for a merge conflict or for an accepted finding; taking over the jobs of a dead run; vendor slots across processes; a database projection and a page for runs (epoch 4); a pull request or a push. **Known risk:** a candidate round waits up to 30 minutes for a heavy slot with no fairness rule, so when the run's own coder jobs hold every slot the lane can wait behind new coder starts. FakeCli is the model of the measure and of the acceptance: no real model ran. The decisions are in `v2/architecture/server.md` section 26; the proof is `v2/epoch-3/e5-work-scheduler/RESULTS_e5_proof.md`.

## The claude key pool (v2, epoch 3)

Role jobs do not run claude on the person’s own sign-in. They run it on a **pool of `claude setup-token` tokens** kept per device in `<data>/keys/claude/` (the coder first, then the BA and every role after them). The consultants, the gate reviewers and the Team server slots are unchanged. Spec: `v2/epoch-3/e2-coder-one-task/KEY_POOL_SPEC.md`.

- **Entry.** `coai-mcp --keys list|add|import|relabel|disable|enable|remove|scan|sync`. A token is ONE line on stdin, never an argument. Keys also come from `COAI_CLAUDE_KEY_<label>` variables and a keys file (`COAI_CLAUDE_KEYS_FILE`). The store is write-only: no verb gives a token back.
- **Round robin.** A fresh session takes the next usable key after a cursor kept in `pool.json`; a resumed turn keeps the key of its session. A limit puts the key in cooldown (the stated reset, else 30 minutes doubled, 5 hours at most) and the SAME model runs again on the next key, at most 3 switches per job. A refused key is `dead`. A key whose text appears in a model’s output or in the worktree is `dead (exposed)`, for good, and the job ends `key-in-output`; the mark waits up to a minute for the pool’s lock, and when it still cannot be written one `claude-key-exposed` notice says the key is still enabled and how to disable it. With no usable key nothing waits: the next vendor of the route runs, or the job fails `limit`; `start_role` refuses a claude-only route at once. `role_status` names the key of each attempt (`keyId`).
- **How a key reaches the child.** ONLY as the environment variable `CLAUDE_CODE_OAUTH_TOKEN`: never an argument, never a file the child can list, never a log line. For a read-only role it is in the child’s environment block. For the coder it is the FIRST LINE of the stdin of the `systemd-run --user` unit (see *The write boundary* above): the unit’s own shell reads and exports it, so the key is not a unit property, not in `systemctl --user show` and not in the transient unit file. One road for every secret: every other explicit variable of the launch (for example a row’s own `ANTHROPIC_API_KEY`) is one more line at the head of the same stdin, after the key, and the `systemd-run` client is started with an empty environment; only the proxy, certificate and time-zone names of coai’s own environment still cross by name. With a key the person’s `~/.claude/.credentials.json` is NOT bound into the unit, and the key folder is hidden in it.
- **No key at all.** `COAI_ROLE_CLAUDE_PERSON_SIGN_IN=1` lets a device whose pool holds no key (a disabled or dead key counts as a key) use the person’s own sign-in; the ledger then says `person-sign-in`.

## The AskUserQuestion hook (v2, epoch 4)

`coai-mcp --ask-hook` is a one-shot mode that Claude Code starts as a `PreToolUse` hook for the tool `AskUserQuestion`. It reads one JSON payload on stdin and prints either nothing or one JSON object. It exits 0 on every road, so a fault is never worse than the native widget.

```mermaid
flowchart TD
    CC[Claude Code: AskUserQuestion] -->|stdin payload| Hook["coai-mcp --ask-hook"]
    Hook --> Input{strict input?<br/>mode in answerModes,<br/>1-4 questions, unique texts}
    Input -- no --> Nothing[print nothing, exit 0]
    Input -- yes --> Window{window of the session<br/>under the lock}
    Window -- open --> Nothing
    Window -- free --> Reserve[reserve 30 minutes]
    Reserve --> Rows[consask rows in parallel<br/>QuestionConsultService]
    Rows --> Verdict{strict majority of the<br/>launched rows, every question}
    Verdict -- no --> Nothing
    Verdict -- yes --> Out[hookSpecificOutput allow<br/>updatedInput.answers]
    Out --> CC
    Nothing --> Widget[Claude Code shows its widget]
    Verdict --> Notice[notice ask-hook-answered / not-settled / failed]
```

- **Strict input.** At most 256 KiB, the event, the tool, a legal `session_id`, a permission mode from the capability record, one to four questions with two to four labels each, no two equal question texts. Every check runs before the window store is touched, so a call that is not legal makes no file.
- **The window.** `<data>/ask-hook/<sha256(session id)>.json` holds `state`, `reservedUtc` and `windowEndsUtc`, read and written under one lock file that is never deleted. The call that finds no window, or an ended one, is the winner and reserves 30 minutes. The reservation stays when the winner cannot answer, so the person then has the widget for the 30 minutes.
- **The rows are consask.** The question is the labels and descriptions of each question, with the last assistant text of the transcript as context (read only inside the Claude projects folder). `QuestionConsultService` and `QuestionFanOut` run the rows; there is no second launcher. A row that fails counts as launched, so one valid answer of three rows is not an answer of the person.
- **The output holds only offered labels.** For a multiSelect question the labels are joined by the separator of the capability record (a comma and one space, measured). The `why` of a row goes to the notice, not to Claude. Question and context pass `Redaction` and the consask admission before they leave the machine.
- **The capability record** `claude.askHook` in `shared/install-clients.json` is inside the binary (`AskHookCapability`, read through `AskHookSpikeFacts`). It says `measured` only when EVERY permission mode fails open and at least one mode answers; its `answerModes` are the modes that fail open and answer. The Claude Code version is history.
- **The install** is the target `ClaudeAskHook`: ONE group in `hooks.PreToolUse` with the matcher `AskUserQuestion`, spliced by the code that `ClaudeHook` (SessionStart) shares through `ClaudeSettingsHook`. It is planned only when the record says `measured`; with `failed` or no record it is reported as skipped with the reason. A group that is not ours is never touched, and a removal takes out our group only.
- **Notices** are local (the hub is epoch 2): `ask-hook-answered` and `ask-hook-not-settled` are outcomes without a toast; `ask-hook-failed` is a failure, at most one a day for each reason; each cause of "could not ask" is a reason of its own, and the notice names the data folder that was read.
- **The data folder** (`DataFolder`) is decided once per installer run: the environment of the run, else the environment of Claude's own `coai` entry, else none. The hook gets it as arguments and puts it into its own process environment first, the band mod as two options, a new MCP entry as `env`. A handler or an option with another folder is not current, and the next run replaces it.

## The Prompts and Commands tab (v2, epoch 4; a tab of the Settings page since the settings-tabs change)

```mermaid
flowchart LR
    Sidebar["coai.openPromptsPage (redirect) / the Prompts & Commands tab of Settings"] --> Shell["entry: registers the command only"]
    Shell -->|first message of a tab| Pages["pages module: PageHost.hear, no panel of its own"]
    Pages -->|"coai-mcp --prompts-json / --commands-json"| Server[server readers]
    Pages -->|"Save / Restore: atomic write or delete of prompts/<id>.md"| Files[(data directory)]
    Pages --> Page["dist/pages/prompts.js, mounted into the Settings webview by its tab: kit Tabs, DataTable, facet chips"]
    Page -->|"ready, save, restore, copy, openSetting"| Pages
```

The tab is built on the UI kit and lives in the Settings webview: the Settings script loads its bundle and the two stylesheets from `dist/pages` when the tab is first shown, and a message crosses in an envelope (`{type:'embedded', page, message}`) that the Settings host hands to the pages module. The server stays the only reader of the prompts: the extension starts the two reader modes as a program with an argument list and a timeout, shows what they answer, and after every write asks again. The page cannot write a file; it posts a message, and the host checks the message (exact fields), the prompt id (the existing id guard), the server's `editable` flag and the size, and only then writes. Exit 64 of a mode means an older server, and the page says "update the server".

## The Plans page (v2, epoch 4)

```mermaid
flowchart LR
    Page["Plans page<br/>(dist/pages/plans.js)"] <-->|messages, checked field by field| Host["plansPageHost<br/>(extension host)"]
    Host -->|exe + argv, 20 s| Tree["coai-mcp --plan-tree folder --json"]
    Tree --> Loader["WorkPlanLoader<br/>(validate_work's loader)"]
    Tree --> Db[("coai.db<br/>rounds, role_jobs, consultations")]
    Tree --> Rule["WorkStatusRule (pure)"]
    Host --- Watch["YAML watcher 2 s quiet<br/>+ poll 30 s, only while visible"]
```

The page lists the plans of the open workspace as a tree with a status, a progress and a report per item. The status is **computed when the tree is read, from the task file, the coder jobs and the gate rounds; coai writes no file** (the table is in [shared/work-method.md](shared/work-method.md)). The extension never parses YAML: `--plan-tree` is the only reader. The design record is `v2/architecture/server.md` section 28.

## The consultations the work owes (issue #1266)

`cons` is asked at fixed points of the work, not only when the agent is stuck: before the plan, over the written plan, and about the
drawing of an architecture or a design gate before the person sees it. `COAI_CONS_MANDATORY=0` switches the duty off; the calls are counted all the same.

```mermaid
flowchart TD
    O[open: nextStep names before_plan] --> B["cons step before_plan"]
    B --> W[write the plan] --> A["cons step after_plan, with the plan"]
    A --> P[review_plan, first round]
    P --> G{a gate is declared?}
    G -->|no| C[code]
    G -->|yes| V[review_variants, resolve] --> D["cons step gate_architecture or gate_design,<br/>coai sends the variants file itself"]
    D --> S[show_variants] --> C
    B & A & D --> E{the call ended}
    E -->|somebody or nobody answered| K[the duty is settled, a line in the log]
    E -->|withdrawn, or the answer was withheld| N[still owed, a line in the log]
```

- **The duty** is a list in the session (`PersistedSession.Duties`, rules in `ConsultDuties`), written under the session's claim. It belongs to one
  session id, and for a gate to one file number: a consultation of an earlier session on the branch, or of the drawing before "Neither", does not count.
  It only goes up (not answered, partly, answered). A session an older version opened has no list and owes nothing.
- **Who refuses.** `review_plan` for the first plan round only, `show_variants` for a new page only, and `show_manual_tests` for a new round only. Not touched: later plan rounds, code and tests
  rounds, documents, features, and a coder job that inherits a plan. `show_manual_tests` refuses a new round until its own `gate_manual` was had: the number of
  the round is in the record of the tests (`ConsultPlace`), so every round owes one, and the waiting round sent once more owes none.
- **The hello** (`Server/Consultation/Hello`). One serving coai-mcp for each side, machine and kind of caller holds a lock and asks each consultant for one word every
  `COAI_CONS_HELLO_MINUTES` (5; 0 is off) while coai is worked with; after 30 quiet minutes it rests. A hello that has no answer after 60 seconds says "no answer".
  In the background a spent quota and a missing sign-in are asked about every 30 minutes, a quota also when its named end has come; a call that finds such a result older than two intervals asks
  again at once, so a person who has just signed in does not wait. Nobody says one hello twice: each consultant has a lock, and a call that finds it taken waits for that result. The results are small files under `consultations/health/hello/`.
- **The call reads it.** `cons` and `consask` do not launch a consultant whose refusal is fresh (two intervals, or until its quota's named end); they launch one
  that answered; one that is unknown gets a hello first. Everyone who is launched is waited for, up to the limit the person set.
- **The log** (`consult_calls`, `consult_call_models`, `consult_hellos`, step 30 of the schema) has one line for every call that got past its own input, and the
  page's counts come from it: `--log --paged` carries `consultStats`. Conversations an older version wrote have no line and are read as the step `before_version`.

## The workspace that comes back when VS Code starts (v2)

After a start of the PC, VS Code can open an empty window; the terminals of local sessions belong to a workspace and come back
only with it. The person chooses one in the first row of **Saved sessions**, and the first window of a start opens it. Everything
is in the `globalState` of the extension, which all windows of a profile on one PC share, a WSL window and a Windows window too.
It is not synced.

| Key | What it holds | Written by |
|---|---|---|
| `coai.startWorkspace` | the choice, `{uri}`; absent = nothing opens | the person's choice |
| `coai.workspace@<hash of the URI>` | one workspace opened last, `{uri, opened}`; at most 20, the chosen one among them | every window with one folder or a saved workspace file |
| `coai.startUsed` | the last start whose first window has started: the name of its log folder | the first local window of a start, empty or not |
| `coai.remoteWindowAt` | when a remote window last started | every remote window |
| `coai.startUnknown` | `true` while the log folder has another shape than the one below | every local window |

**How a start is told.** VS Code has no event for it. The log folder of a local window is
`…/logs/<local time of the start>/window<N>/exthost/…`: it is made once per start, and a reload of a window (Close Folder and Close
Remote are reloads) keeps both names. So the workspace opens only in `window1` of a start that no window has used, at most five
minutes old, and with no remote window started between the start and this window's own start. The last rule is for Close Remote: a
remote window cannot see this log folder and can only leave the time. One that starts later is another window and blocks nothing. A time in the future comes from a clock that is ahead and is ignored. The marks are written at
once when a window starts (`shell/startMarks.ts`, in the entry bundle), not with the step a second later, so a window that is
closed within that second has left them.

**Which window it opens in.** The path is checked first, for at most 30 seconds, and the person can cancel; then the window is looked at again,
right before the open. It is replaced only when it is empty and holds nothing of the person's: no unsaved document, no tab except
Welcome, no terminal, no session remembered for it. Otherwise the workspace opens in a new window. Nothing is handed from one
window to the other.

**The URI** is kept as a local window opens it: `file` for this PC, `vscode-remote://wsl+<distro>` for a path of a WSL distro
(`src/recentWorkspaces.ts`). The extension is not told the host of an SSH or container window, so a workspace there is neither
kept nor offered.

In an empty window with nothing to open this costs a few reads and one or two writes, and no module is loaded. Otherwise the small
`start` module runs the rules of `src/startWorkspace.ts`. If a later VS Code names its log folders in another way, nothing opens,
and the row says so.

## Install

1. **The server**: *ConnectOtherAIs: Install the MCP Server…* downloads the release asset for your
   platform into the extension's storage (never onto `PATH`), verifies its `sha256`, and puts the
   `mcpServers` block on your clipboard. Paste it into `~/.claude.json`, a project `.mcp.json`, or
   `.vscode/mcp.json`, and restart the client.
2. **The instructions**: *ConnectOtherAIs: Copy the CLAUDE.md snippet* gives the text that teaches a
   repository's main AI when to call the tools.

Codex, Antigravity and Claude authenticate themselves — if their CLIs are signed in, no key is
needed. DeepSeek
rides the Codex CLI's custom-provider config and needs a key, which comes from **one CredsForDevs
`config` entry** read once at startup. That is the only key path: a `credential` entry cannot serve
it, because nothing in the vault's read routes returns a secret. A **local** reviewer needs neither:
there is no CLI to sign in and no account to bill.

## A model on your own machine

*＋ Add a reviewer → Local model (Ollama / vLLM)* adds a row called `local` whose model dropdown is
what THIS machine has installed — each with its parameter size, quantisation and disk size, read from
the engine rather than from a list shipped here. Nothing found says where it looked and why, because
an empty dropdown with no reason is indistinguishable from "you have no models".

It is **not** the Codex CLI pointed at a local endpoint. That was tried first and it answers, but
codex's own system prompt is 21k tokens before any review content — measured — so a small-context
model is refused outright and a large one pays for a prompt unrelated to the review. A local reviewer
is a direct call: `coai-mcp --ask-local` POSTs to the engine's OpenAI-compatible endpoint with the
finding schema, `temperature` and `seed` pinned in the request, and prints the answer where the
executor already looks. It is a process like every other reviewer, so the timeouts, the kill, the
usage parsing and the unparseable handling are the ones that were already there.

Three things worth knowing before using one:

- **Two structured-output modes exist and only one works.** `response_format: {"type":"json_schema"}`
  returns well-formed findings; the weaker `json_object` answers with a shape it invented. There is
  no fallback to it, because a fallback would buy a full generation and an unusable round.
- **An endpoint that is not on this machine is announced in the row**, naming the host and saying
  that the plan, the diffs and the file contents around them are sent to it. `localhost`, `::1` and
  the whole 127.0.0.0/8 block are this machine, decided by PARSING the host — `127.0.0.1.evil.test`
  is somebody else's.
- **Tokens are counted, money is a dash.** The engine reports `prompt_tokens` and
  `completion_tokens`, so a local round appears in the spending chart with real numbers. Cost stays
  null rather than 0, because free and unpriced are different facts: what a local run costs is
  electricity and a busy card, and this product can see neither.

## Fast or Full: what a reviewer is given

Every reviewer runs in an **empty directory** by default — plan stage and code stage alike. The
diff, the plan and this project's written rules are assembled **by the server** and handed over in
the prompt; what changes between the two positions is only whether there is a repository to explore.

| | what the reviewer gets | when |
|---|---|---|
| **Fast** *(default)* | the composed prompt, in an empty directory | almost always |
| **Full** | the same prompt, plus — for a reviewer that reads files (a CLI) — one read-only copy of the committed files | when the meaning of a change depends on callers the diff does not show |

**Fast is the default because it was measured, not preferred.** On one commit, taking the checkout
away made every hosted model find MORE useful defects — Gemini 3.7 Flash 4→8, GPT-5.6-Luna
6→10, Claude Sonnet 5 6→7 — at a half to a third of the input tokens, with no wrong
finding from any of the three. Three real defects surfaced that no run WITH a checkout had reached.
A reviewer given a repository spends its attention deciding where to look; a reviewer given a diff
reads the diff. The evidence is in
the "findings that are worth something" measurement.

The prompt is told which of the two it got, and this is not decoration. Eighteen of the twenty-five
prompt files used to open by claiming a read-only checkout was present — in Fast, the default, it was
not, and an agentic CLI that goes looking for one runs headless with nobody to grant it permission:
it refuses itself and returns nothing at all. Measured 2026-09-06 over 71 antigravity reviewer runs,
15 of them — 21 % — died exactly there. The one repair launch a reviewer is allowed is composed the
same way but always as no-checkout, because it always runs in an empty temp directory whatever the
review was given — promising it a tree was the same defect one layer down. And a prompt somebody
overrode in the catalog before this changed has the old sentence stripped as it is composed: their own
copy cannot know the mode either, and two opposite sentences in one prompt is worse than either.

The sentence comes from `PanelService`, which is the only
code that knows the mode — and the plan stage counts as no-checkout too, because its working
directory is an empty scratch. Both no-checkout cases say outright that there is no tool to call.

A round creates **one** detached `git worktree` pinned to a resolved SHA, outside your repository: the main AI keeps
editing while a review runs, and six checkouts of a moving branch would be six different inputs to one comparison. The
server reads the project's rules there. The tree is removed in a `finally`, and an orphan from a killed session is pruned
by the next `open`.

**No reviewer starts in that worktree** (issue #1201). Every AI CLI loads settings from the project folder it is given, and
there they are the reviewed branch's own. In Full the reviewers that read files share one copy of the tree's committed files
(`RoundScratch.WithTheCodeAsync`, the same copy the gates use), without `.git`, symbolic links, `.env`, `.env.local` and the
files that configure an AI CLI (`SnapshotExclusions.EveryCli`). The prompt names the commit and says that the copy has no git
history; the project's rules are in the prompt, and a change to a file that was left out is in the diff. When the copy cannot
be made (over 512 MB, 50,000 files or 60 s, or a disk error) the reviewers run without the code, and the prompt and the
`reviewers` line give the reason. Codex runs `-s read-only --ephemeral`, Gemini `--approval-mode plan`.

Antigravity (`agy`) starts in coai's own folder, with its read-only agent and hook, and gets the copy by `--add-dir`. Its
agent opens a file by path and has no tool that lists or searches a folder, so it also gets a list of the copy's file names.

**No git hook, file monitor or filter script of the reviewed branch runs while coai makes, reads or removes a tree** — of a
round, of a gate, of a coder job, or a review tree a person opened from the panel (`TreeGit`, issues #1199 and #1201). coai's git commands
there run with hooks, the file monitor and the configured filter drivers off, by flags of the one command: no configuration
is written, and a person's own git in a review tree works as before. git-LFS stays on, except in a gate's copy, when its
commands are those `git lfs install` writes, no extension or custom transfer program is configured, and git's ssh, proxy,
credential and password (`core.askPass`) commands name no relative path. Files of any other filter are there as they were
committed, and a `post-checkout` hook that prepares a new worktree is not run in a review tree.

**On Windows cmd.exe's own search of the working folder is off for every child** (issue #1201). cmd.exe, which runs the npm `.cmd`
shims, looks in the current folder before `PATH`. `ProcessLauncher`, the one place that starts a CLI, a check or git, gives every
child `NoDefaultCurrentDirectoryInExePath=1` unless it already has a value, and that switches this search off. In its own
lookup coai finds a CLI's name only in the absolute folders of `PATH` and the Windows system folders; a name that is not there is reported as not
found. A script of a project that a coder or a check runs through cmd.exe names its neighbour as `.\name`.

## Build and test

```bash
node scripts/low-priority.mjs dotnet build dew_flow_connect_other_ais.slnx -c Debug -m:4
node scripts/low-priority.mjs ./src_mcp/tests/bin/Debug/net10.0/CoaiMcp.Tests.exe     # never `dotnet test` — MTP, no VSTest host
(cd src_vs_code && npm ci && npm test)   # subshell: the next line runs from the repo root
```

Local runs are capped and lowered:

- `npm test` and `test:contract` give `node --test` at most 8 workers (`min(8, CPUs - 1)`, so a small machine keeps
  node's own default) and lower themselves through
  `scripts/lower-priority.mjs`;
- each xUnit project reads `maxParallelThreads: 8` from its copied `xunit.runner.json`. The copy is skipped when
  `CI=true`, because an exact 8 would RAISE a 4-vCPU runner;
- the executables run through `scripts/low-priority.mjs`.

CI is exempt and unchanged. `localCpuBudget.test.mjs` pins all of it.

The process-level suite drives a scriptable **fake CLI**, so CI touches no vendor and needs no
network. The wire contract is checked against the built binary and, in the release workflow,
against the **published** one.

## Documentation

This file is the deep dive; [README.md](README.md) says what the product is and how to run it. Work that is planned
is tracked as GitHub issues of this repository.

## Prompts: a universal question, and twenty narrow lenses

Each reviewer role ships a **universal** prompt and five narrow ones, and the panel can pick which
prompt each ROUND uses.

**Round 1 of every code role is the conventions pass**: it judges the diff against the rules this
project has written down — `CLAUDE.md`, `AGENTS.md`, `GEMINI.md`, `.claude/rules`, read from the
commit under review **by the server** and put in the prompt, so the pass works in Fast too — and
nothing else. A finding there must quote the sentence it
breaks; a convention the reviewer believes in but the project never wrote is not a finding. Pick
something else for round 1 and that wins.

**Dealing the lenses** is a switch per stage, off by default. Off, every vendor answers every
question and two vendors agreeing on a finding is a fact the gate can use. On, the round's prompts
are dealt out one per vendor: every lens gets asked once at half the launches, and that agreement is
gone. It is a real trade and the default is the conservative half of it.

| Role | Universal | Lenses |
|---|---|---|
| Plan | the whole plan | assumptions & verification · the human path · data loss & recovery · operability · scope & budget |
| Architecture | boundaries + evolution | boundaries & duplication · cost of the next change · coupling & knowledge · names & the shape they imply · testability of the seams |
| Security & reliability | the whole surface | what it holds and leaves · attack surface · blast radius · two at once · what this change trusts |
| Performance & UX-DX | both | cost at scale · ergonomics & waiting · the first run and the empty case · work done twice · what cannot be taken back |

**The last twelve were measured before they shipped**, and the measurement found something better
than a winning sentence. Each was drafted three times, and the three drafts turned out to be three
SHAPES held constant across all twelve — a question list, a task to enact, a rule with exceptions.
Seventy-two runs later (the "focused prompts" measurement): the
shapes find the same AMOUNT (6.6–6.9 findings, 79–82 % gating, flat) and differ in whether they find
the same thing TWICE — **42 % against 32 %**. So a lens here is written as a task to perform wherever
its subject has a sequence to enact, and as a question list only where it does not. Five of the
twelve picks were decided by that measurement; seven were inside its noise and took the shape result
as a prior, which the document says rather than presenting twelve winners.

**What is still not claimed.** Whether a lens finds what the universal prompt MISSES is a different
question, and the campaign that asks it compares the two arms over one real change. Over three plans
the union of all lenses found roughly twice what any single one did — and that result does not
survive its own control: the SAME prompt on the SAME text three times produced 6, 4 and 5 findings
whose overlaps were 3, 1 and **0**. Run-to-run variance alone explains the spread, which is exactly
why repeatability, not yield, is what the shape measurement was scored on.

The measurement that matters for a gate is a different one: a finding raised by two vendors
independently is stronger evidence than one raised twice by the same prompt, and every finding
carries the `providers` that raised it.

## What each AI has used

The server appends one line per reviewer to `usage.jsonl` — vendor, model, role, stage, seconds,
tokens, cost, outcome — and the panel charts it per vendor over a day, week, month or year.
Failed reviewers are recorded too: a run that burned ninety seconds and answered nothing is
exactly what a spending record must not hide. A vendor that does not price its own runs shows a
dash rather than `$0.00`, because free and unreported are different facts.

Token accounting is each vendor's own, because a shared rule is wrong for at least one of them:
codex folds cached tokens INTO its input count, claude reports them BESIDE it, and antigravity's
thinking tokens sit inside its output count. Claude reports one run twice and the two disagree —
`usage` is the last message, `modelUsage` is the session — and the ledger reads the second.

## The help, in the panel and for an AI

The yellow **?** in the panel's title bar opens a searchable help page: articles in groups, each with pictures, in five
languages.

**One source, `shared/help`.** An article is a folder: `<lang>.md` with five fixed sections, and `article.json` with its
group, its place, the old ids that lead to it, what it covers and its pictures. `scripts/prepare-help.mjs` checks the form and
makes `dist/help/<lang>.json` before every compile and bundle; the panel reads the one language that is shown, when it is
shown. The server embeds the English articles and `ai-errors/errors.json` as they are (`src_mcp/src/Help`): its read-only
tool `help` answers an AI with an article, or with the entry that fits a message. It needs no data folder and no settings, so
it also answers when the setup is what is broken. No answer is over 8 KB; a part says how to ask for the next one.

**Pictures hold made-up data only.** `npm run help:pictures` draws the product's own pages (`shared/help/<id>/pictures.mjs`
says with what state) in a browser without a window. The pages are made in a child process with an empty home and a made-up
user and host, and `scripts/help-leaks.mjs` reads each page after its scripts ran and refuses a name of this PC, a foreign
home folder, a mail, a host, an address or something shaped like a key. `npm run help:check-pictures` names the pictures whose
page has changed since; run it before a release. What only VS Code draws is a drawing, and its caption says so.

**What keeps it true.** `helpCoverage.test.mjs` fails on a command, a setting, a sidebar section, a place of Settings or a tab
of the log that no article writes about; a claim of an article names words of its text, and `not-covered.json` holds the
exceptions with their reasons. `helpPictures.test.mjs` fails on an article without a picture, on a language that is missing and on
a translation of an older English text. The prompts that the help prints are generated from the server's own files.
