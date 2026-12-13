# Plan bundle: v2 epoch 5 e2-studio-roles

> Generated for the coai plan gate. It joins the epic's SPEC.md, epic.yaml, every story.yaml and task yaml, and the epoch BUDGET.md (the 50 h limit is the owner's rule of 2026-12-02). The sources are the files next to this one.

## SPEC.md

# Spec — epoch 5, E2 "Studio review roles in jinx_studio (seam first)"

> Status: **plan only, nothing built, 2026-12-13. Not approved.** Plan gate round 1 (2026-12-13): revise; every finding was accepted and is in the text (the last section). Round 2 was not run yet. Not started: hour 0 is the first code of epoch 5, after epoch 4 E2 closes (the owner's decision of 2026-12-12).
> Scope: two repositories. In this one: `src_mcp` (the tool `review_document`, role files of a repository, the round in the answer). In the private repository `jinx_studio`: two commands of the `studio` CLI, one migration, two role files, the measure. No file of `src_vs_code` changes.
> Written by the planner from `v2/`, the code at main `62f7dc2c`, `jinx_studio` at `origin/main` `cc9f88e` and the owner's study `jinx_studio · PLAN_coai_studio_review.md`, read-only.
> Parent plan: [PLAN.md](../../PLAN.md); budget and the owner questions: [BUDGET.md](../BUDGET.md); architecture: [server.md](../../architecture/server.md) §13.
> Stories and tasks: the YAML tree under `stories/` (5 stories, 15 tasks, complexity sum 72, no task above complexity 7).
> Private content: this file names scenes of episode 1 by their number only. No scene text, no frame and no finding text of the Studio is in this repository.

## 0. Goal, and what is there today

Goal (the owner: "work with my jinx studio first"): the Studio asks coai to review **one seam** between two clips, and
the accepted findings appear in the Studio's issue log as issues of a consultant. Two roles are measured before
anything is offered to the flow: a text-only one and a visual one.

What is there today, in `jinx_studio`:

- The issue log `scene_issue` (migration `450_scene_issues.sql`): insert-only, the authors `owner`, `claude`,
  `validator`, `consultant`; the categories include `seam`; `client_key` is unique, so a repeated write is a no-op
  (`SceneIssueStore.Add` answers `(No, Created)`). The CLI `studio issues add` writes with `--by` and `--client-key`.
- The seam check (`SeamChecker`): a pixel number (PSNR) for the last frame of one clip and the first frame of the next.
  It writes no picture. The owner's study says what it misses: a scene of two different places passed with PSNR 33.9.
- The frame cutting of a clip exists (`JobPrepare.FrameScript`), and the seam plan of a splice group
  (`StoryboardService.SeamPlan`).
- No review run table, no dossier, no ingest. The highest migration is 540. The repository has no CI; every piece goes
  through a pull request; its tests run on scratch databases.
- Four seam defects are in the log (issues 1, 2, 13 and 14). Issues 1 and 2 were written by Claude, 13 and 14 by the
  owner.

What is there today, in coai:

- The roles of a document round are a list **of the device**: the bucket of the document stage holds two built-in roles
  and the roles a person defined (`COAI_ROLES`, a prompt file in the data folder). At most 5 are active for each bucket.
  `review_document` has no argument that picks a role: every enabled role of the bucket runs.
- The answer of `review_document` does not name its round. The one-shot `coai-mcp --findings --session --stage --number`
  prints the recorded findings of a round with the resolution of each.

## 1. Decisions that change server.md

1. **The roles of the Studio are files of `jinx_studio`, not built-in roles of coai.** server.md §13 says "Studio roles
   are personas". A built-in role would put the knowledge of one private project into a public product, and a device
   role would make the review depend on the settings of one machine. A role file in the repository under review is
   versioned with the thing it judges. Both consultants chose this (consult `6e16b9d8…`).
2. **A call can name its roles**: `roles: ["repo:StudioSeam"]`. Without the argument nothing changes.
3. **The answer of a document round names its round** (`sessionId`, `stage`, `number`) **and what the round reviewed**
   (`inputs`: the hash of the document, of each sent picture and of each repository role), so the Studio can read the
   findings back after `resolve` and can prove that they belong to the files it holds.
4. **Only accepted findings become issues.** The plan line says "findings written to scene_issue"; the finding that
   the main AI rejected stays in the round record of coai, and the run row of the Studio counts it. Both consultants
   chose this (consult `6c53414b…`): the issue log is the owner's work queue and cannot delete a row.
5. **The measure and the proof write into a scratch copy of the Studio only.** The first write into the real log waits
   for the owner's word (consult `13d2b3d3…`, both). See question 4 of [BUDGET.md](../BUDGET.md).

## A. Roles on request, and a repository role (coai, story 1)

```
review_document(repoPath, branch, purposeText, documentPath, attachments?, roles?: ["repo:StudioSeam"])
```

| Name in `roles` | Meaning |
|---|---|
| `Summary` (a bare id) | a role of this device in the document bucket, built in or defined by the person, switched on or off |
| `repo:StudioSeam` | the file `.coai/roles/StudioSeam.md` of the repository of the session |

Rules, all fail closed (the call is refused before a session is made or changed):

- 1 to 5 names. `[]`, a name twice, a sixth name, an unknown name: refused, with the legal device roles and the place
  of a repository role.
- A bare name is never a repository role, and `repo:` is never a device role. A repository cannot shadow a built-in
  role.
- A repository role file is read under the rules of a document: a regular file inside the repository after every
  link, at most 64 KiB, strict UTF-8, not empty, the id in the pattern of a person-defined role, and the same spelling
  on disk.
- The file is the **role prompt of one reviewer** for each enabled provider. The frame around it (what you have, the
  purpose, the document, the pictures, the output schema) is coai text; the file cannot change it.
- The role is never saved to the settings, never listed by `roles`, never used for another repository or stage.
- The answer and the round record say for each role `device` or `repository`, with the sha256 and the size of a
  repository role. A changed role text between two rounds gives one note.

## B. The dossier (Studio, story 2)

`studio review dossier --seam <scene> [--no-frames]` writes one folder:

```
output/studio/review/seam/<inputs sha>/
  dossier.md      the text: both scenes, the passport fields, the clip ids and frame numbers, the seam check number
  A-last.png      the last allowed frame of the clip before
  B-first.png     the first allowed frame of the clip after
  bundle.json     the subject, the document, both sides, the inputs sha, the content identity
```

Two identities, for two jobs:

| Identity | Made from | Used for |
|---|---|---|
| **inputs sha** (the folder name) | everything the seam is made of, known before a frame is cut: both scene ids and texts, the passport fields, for each side the media id, **the content hash of the clip file** and the frame number, the verdict and the number of the seam check, the continuity row, the switch with or without frames | "is there a dossier for this seam as it is now?" A replaced clip, a changed seam check or a changed continuity row gives another folder |
| **content sha** (in `bundle.json`) | the sha256 of `dossier.md`, and for each label its state: cut, with the sha256 and size of the png, or missing, with the reason | "did this round review exactly these files?" (section C) |

- **No role file is a part of either.** The dossier is about the seam only. The roles are named at the call and coai
  records them with the round. So the dossier (story 2) does not wait for the role files (story 4).
- `bundle.json` holds for **each side** (A-last, B-first) the media id, the content hash of the clip and the frame
  number: always, also for a label whose picture is missing and in a bundle made with `--no-frames`.
- The dossier holds **no issue text, no owner note, no answer sheet**: a reviewer must find a defect, not read it.
- The command reads the database and writes no row. The frames are cut in the CPU container, with no GPU job.
- **A degraded bundle is not final.** A frame that cannot be cut leaves the label missing, with the reason. The next
  run on the same inputs tries each missing label again, and on success writes the frame and a new `bundle.json` (a
  temp file and a rename) with a new content sha. A complete bundle is left alone. A round that reviewed the degraded
  state no longer matches the bundle: its ingest is refused, and the seam is reviewed again with both frames.
- Tests: a replaced clip gives another folder; a cut that fails once and then works completes the same folder.

## C. The ingest (Studio, story 3)

`studio review ingest --bundle <dir> --session <id> --round <n> [--dry-run [--hold <reason>]]`:

1. starts `coai-mcp --findings` with the three round values (an argv, 30 s, 4 MB) and reads the JSON;
2. **proves that the recorded round reviewed this bundle**: the `inputs` of the round must hold the sha256 of
   `dossier.md` as the document, and its sent attachments must be, as a set of label and sha256, the cut labels of
   `bundle.json` (none for a bundle without frames). Any difference, a bundle that changed after the round, a missing
   folder, and a coai-mcp whose answer has no `inputs`, are refused with the difference named. Nothing is written;
3. refuses a round that is not resolved yet;
4. maps each **accepted** finding to an issue (the table below);
5. writes the run row and every issue in **one transaction** of the Studio database: the row of `review_run` with its
   unique round key first, then each issue. A failure at any point leaves no row of this round. Two ingests of the same
   round at the same time end with one run row and each issue once; the second says "already ingested".

| Field of the issue | Rule |
|---|---|
| The scene | **always the scene of `--seam`** (the scene after the join), also when the finding rests on the frame of the clip before |
| The label of a finding | a finding names a label when its title, why or fix holds a label of `bundle.json` as a whole word, without case. One label named: that label. **Both, or none: B-first** |
| The media id and the frame | those of the chosen side in `bundle.json`. They are there also when the bundle has no attachments, so an issue of a text-only round carries the clip and the frame of its side too |
| The author | kind `consultant`, name the providers of the finding; stage `seam` |
| The category | the tag in square brackets at the start of the finding title, when it is a category of the log; else `other` |
| The client key of an issue | 32 hex characters of sha256(session, round, ordinal of the finding) |
| The text | the title, the why and the fix, and one last line with the coai session and round; cut to the limits of the log, control characters removed; never run, never a path |

| Case | Result |
|---|---|
| The same round ingested again | the run row is found; nothing is written; "already ingested" |
| A new round on changed inputs | new values, new issues (a repaired seam can get a new issue) |
| `--dry-run` | the database is opened for reading; prints what would be written |
| `--dry-run --hold <reason>` | the same, and when it passed: the bundle is claimed for a later decision (below) |

**Hold and prune** (s3 t4, built after the run table). `studio review prune` removes a dossier folder when its
`bundle.json` is older than 30 days **and it has no hold**. A hold is the file `hold.json` in the folder: the session,
the round, the content sha, the reason and the date. It is written by a dry run with `--hold`, so it names exactly the
round that waits for the owner. A folder with a hold is never pruned. The real ingest of that round removes the hold;
`studio review hold --release` removes one on purpose; `--list` shows all with their age. A run row does not keep a
folder: the row holds the hashes. The test: a prune after 31 days, then the delayed ingest still works.

## D. The measure (stories 4 and 5)

The design follows consult `f6485b69…` (codex; the agy row timed out). At most **60 reviewer calls**; 42 are planned.

| Part | Role | Cases | Rounds | Calls |
|---|---|---|---|---|
| Text only | `repo:StudioSeamText`, dossier with `--no-frames` | the four seam defects of the log (issues 1, 2, 13, 14) | 1 each | 12 |
| Visual, known seam | `repo:StudioSeam`, dossier and two frames | the join of scene 01b with scene 02 of episode 1 (issue 13) | 2 | 6 |
| Visual, clean pairs | the same | four joins a person found smooth: two that look alike, two with an allowed change | 2 each | 24 |
| Reserve | | a round that did not count, a replaced pair | | 18 |

- **An answer sheet for each defect is written and committed in `jinx_studio` before the first call**: the changed
  thing, before and after, and which paraphrases count. A vendor "names" a defect when a finding states that change.
  "Continuity looks wrong" and a pixel number do not count.
- The private record (every finding) stays in `jinx_studio`. This repository gets **numbers only**
  (`RESULTS_e2_measure.md`): named yes or no for each defect number and vendor, and counts.
- **Which rounds count.** A round of the visual measure counts only when every vendor that was asked answered (no
  failed and no timed out reviewer), every finding is resolved, and the answer shows both intended labels as sent with
  the hashes of the bundle. A round that does not count is repeated from the reserve and is listed with the reason. In
  the text measure a vendor without an answer is "no answer", never "not named".
- **The rule of use has three results:**

| Result | When | What follows |
|---|---|---|
| PASS | the accepted findings name the known seam in **both** counted rounds, and at most one of the four clean pairs gets an accepted false finding of severity major or higher | the visual role is offered for the flow of the Studio (later work builds the screens) |
| FAIL | the counted rounds show the opposite | the role file and the ingest stay; the documents say "measured, not good enough for the flow" |
| INCONCLUSIVE | any of the five cases has fewer than two counted rounds, also when the reserve is spent | nothing is concluded from the rounds that exist; the role is not offered; the report says which case and why, and what a new measure needs |

  All three are results. The epic is done by its doneWhen lines, which ask for the measure.
- One known seam is a small sample. The results make no claim beyond these cases; they say so in their first lines.

## E. Security rules

- **A repository role file is text of the repository in the place of reviewer instructions.** This is the main risk of
  the epic. The defences: the file exists only when a call names it; the frame is coai text; a document reviewer has no
  write tool and no network tool; the answer shows the hash, and a changed file gives a note. The README says: review a
  change of `.coai/roles/` like a change of a test.
- The role file and the dossier are confined like a document (the link tests get the cases).
- The ingest starts `coai-mcp` as an argv with a timeout and an output limit. Nothing a model wrote is run or used as
  a path. The text is cut to the limits of the log.
- The ingest writes only what it can bind: the round must have reviewed the files of this bundle (section C, step 2).
  Findings of another seam, or of an older state of this one, cannot land on this scene.
- One transaction for one round: the log never holds half of a review.
- **Frames leave the machine only to a vendor the owner allowed.** The owner's study says: "The owner must say yes
  per vendor before the first picture round." That is question 3 of [BUDGET.md](../BUDGET.md). Until the answer, no
  frame is sent: stories 1 to 4 need none (the text-only measure sends the text dossier of episode 1, which the owner
  made public material on 2026-11-10 for episodes 1 to 4). Episodes 5 and later and the world bible are never used.
- The real issue log is not written in this epic (decision 5).

## F. Growth and interruption

| Thing | Size | Kept | Removed by |
|---|---|---|---|
| A dossier folder | about 2 MB (two frames at 1280 wide; measured in s2 t2) | 30 days; or as long as a hold names it | `studio review prune` |
| A hold | the folder it keeps, about 2 MB | until the round is ingested or the hold is released | the ingest, or `studio review hold --release`; prune prints the count and the bytes of all holds at each run |
| `review_run` | about 400 bytes for each ingested round; about 3 MB a year at 20 reviews a day | forever, with the database | never (insert-only) |
| Issues of a consultant | one row for each accepted finding | forever | never; the owner closes them |
| The round record in coai, with the new `inputs` | as today, plus about 300 bytes for a round | the session retention | as today |

An interrupted dossier leaves a folder without `bundle.json`, or with a missing label; the next run completes it. An
interrupted ingest wrote nothing (one transaction) and is repeated.

## G. Not in E2

| Thing | Where |
|---|---|
| Studio screens: the chips, the column "reviewed by coai", the button "review this seam" | later, in `jinx_studio`, after the measure |
| The other roles of the owner's study (keyframe, scenario, passport, clip motion) | later, one at a time, each with its measure |
| A gate in the Studio flow that waits for a review | later; first the rule of use must pass |
| A one-shot `coai-mcp --review-document` for a caller that is not an MCP client | later; in this epic the main AI calls the MCP tool |
| The first write into the real issue log | after the owner's word (question 4) |
| Roles on request for `review_plan`, `review_code`, `review_feature` | later, on evidence |

## H. Risks, and what was decided

1. **E2 needs E1.** The visual measure (story 5) cannot start before E1 story 3 works. Stories 1 to 4 do not wait.
   It also needs the owner's yes for frames (question 3). With a yes for fewer than three vendors the measure runs on
   those. With no yes, story 5 task 1 is not run and the visual half of doneWhen line 1 stays open: the epic is then
   not done, and the report says so.
2. **A second repository with no CI.** The Studio half is proven by its own tests on a scratch database and by the
   end-to-end run on a scratch instance. Who merges the pull requests of `jinx_studio` is a line of the owner checklist.
3. **The clean pairs.** A pair that a person calls clean can hold a real defect. Then the pair is replaced and the
   results say so; this is why 18 calls are in reserve.
4. **The measure may say that the visual role is not good enough.** That is a result (section D).
5. **The main checkout of `jinx_studio` is in use** (it holds changed files and the live database). Every agent of this
   epic works in its own worktree and with a scratch instance, and never switches a branch of the main checkout.
6. **`files: []` in the Studio tasks.** The schema lists files of this repository. The Studio tasks name their files in
   the first dod item, with the prefix `jinx_studio ·`. They are run by an agent in a `jinx_studio` worktree, not by
   `start_work` of this repository.

## I. Build order, test plan, Definition of Done

Order: s1 (coai) and s2 → s3 (Studio) run side by side from hour 0. s4 needs s1 and s2. s5 needs s3, s4 and E1 story 3.
The prune is the last task of s3, after the run table and the ingest. The dossier does not read a role file, so s2
does not wait for s4.
The coai half starts from main and merges main again after E1 landed (both epics change `Tools.cs`,
`PanelService.cs` and `ServerJsonContext.cs`).

Tests: red first in both repositories. coai: unit tests, the link tests, one FakeCli test that reads a round back with
`--findings`. Studio: `ReviewDossierTests`, `ReviewIngestTests` with a fake `coai-mcp` (the binding, the mapping, an interrupted
and a doubled ingest), `ReviewRetentionTests` with a clock of the test, on scratch databases. The
end-to-end run (s5 t2) is on a scratch instance of the Studio.

Done: the two doneWhen lines of `epic.yaml`, with `RESULTS_e2_measure.md` and `RESULTS_e2_proof.md`; the security
verify of the four tasks marked `security: true`; the code gate of the coai half; the coai gate of each Studio pull
request by the practice of `jinx_studio · research/coai_gates/README.md`; CI green in this repository; the documents.

## Changes to doneWhen

None. The two lines and the title are those of the stub of `epic.yaml`. Only the line `spec: SPEC.md` was added.
How line 2 is read: "findings" are the accepted findings (decision 4), and "written to scene_issue" is proven on a
scratch instance (decision 5).

## Plan gate round 1 (2026-12-13): the accepted findings, and where each one is

The verdict was revise. The lead accepted every finding (9, given to the planner in seven groups). No doneWhen line
changed.

| Finding | Where |
|---|---|
| 1. The ingest checks that the recorded round reviewed this bundle: an inputs identity is stored with the round and compared; a mismatch is refused before any write | section 1 decision 3, section C step 2; coai s1 t3 (the `inputs` of a round), s3 t2, s3 t3 |
| 2. The content identity of the dossier covers every rendered field: the seam check, the continuity row, the frame bytes, the missing-frame state; a re-run retries failed labels; tests of a replaced clip and of a cut that fails once | section B; s2 t1, s2 t3 |
| 3. The ingest writes all issues and the run row in one transaction with a unique round key; tests of an interruption and of two ingests at once | section C step 5; s3 t1, s3 t2, s3 t3 |
| 4. The visual measure counts only completed, resolved rounds with the intended attachments for every case; else the result is inconclusive, also when the reserve is spent | section D; s5 t1 |
| 5. Pruning keeps a bundle that waits for the owner's decision: a hold recorded at proof time; a test of a prune and a delayed ingest | section C (hold and prune), section F; s3 t4, s5 t2 |
| 6. Build order: the prune moves into s3 after the run table; the inputs sha does not depend on the role files of s4 | section B, section I; s2 t1, s2 t2, s3 t4 |
| 7. The mapping: the scene is the scene of `--seam`; the label rule and the tie-breaker (B-first when both labels appear); the media id and frame when the bundle has no attachments | section C (the table); s2 t1 (`bundle.json` holds both sides always), s3 t2, s3 t3 |

## epic.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: e2-studio-roles
title: "Studio review roles in jinx_studio (seam first)"
half: both
dependsOn:
  - e1-attachments
doneWhen:
  - "text-only seam role measured on the known defects; visual seam role on the known seam plus clean pairs"
  - "findings written to scene_issue as consultant, idempotent"
spec: SPEC.md
```

## stories/s1-roles-on-request/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s1-roles-on-request
title: "coai: a document round runs the roles that the call names, and a role can be a file of the repository under review"
dependsOn: []
```

## stories/s1-roles-on-request/tasks/t1-roles-argument/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-roles-argument
title: "review_document takes roles, a list of 1 to 5 role names; without it the call behaves as today"
kind: code
complexity: 6
dependsOn: []
parallel: false
security: true
files:
  - src_mcp/src/Tools.cs
  - src_mcp/core/Rounds/RequestedRoles.cs
  - src_mcp/src/Server/PanelService.cs
  - src_mcp/tests/ADocumentRoundRunsTheRolesItWasAskedForTests.cs
dod:
  - id: d1
    item: "red first; the tool review_document gets the optional argument roles: a list of names; a name is a role id of this device in the document bucket (built in or defined by the person, switched on or off), or repo:<Id> for a role file of the repository of the session"
  - id: d2
    item: "a call without roles runs the enabled roles of the document bucket and sends the same prompt bytes as before: a test compares them with a recording made before the change, and no role file of a repository is looked for or opened"
  - id: d3
    item: "a call with roles runs exactly the named roles, in the order given, and no other role; the per-device limit of five active roles is not changed and is not counted here: the limit of this argument is 5 names (a named constant)"
  - id: d4
    item: "an empty list, a name twice, more than 5 names, a name that is no role of the bucket, a device role that has no prompt text and a repo: name whose file does not pass the checks of t2 each refuse the call before a session is made or changed; the refusal lists the legal device roles and says where a repository role lives"
  - id: d5
    item: "a bare name never means a repository role and a repo: name never means a device role: a repository cannot shadow a built-in role, and a role of one machine cannot change the review of another"
  - id: d6
    item: "the rounds of one document review use the role list of each call; the answer and the round record name the roles that ran"
```

## stories/s1-roles-on-request/tasks/t2-repository-role-file/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-repository-role-file
title: "A repository role: the file .coai/roles/<Id>.md of the repository under review is the prompt of one reviewer, read under the rules of a document"
kind: code
complexity: 7
dependsOn:
  - t1-roles-argument
parallel: false
security: true
files:
  - src_mcp/src/Server/RepositoryRoles.cs
  - src_mcp/src/Server/Rounds/RosterBuilder.cs
  - src_mcp/src/Server/ServerJsonContext.cs
  - src_mcp/tests/ARepositoryRoleFileTests.cs
  - src_mcp/tests/ALinkCannotCarryTheReaderOutsideTests.cs
dod:
  - id: d1
    item: "red first; repo:<Id> is the file .coai/roles/<Id>.md in the working tree of the repository of the session; the Id has the pattern of a role id that a person defines; the file is resolved by the road of DocumentReader: a regular file inside the repository after every link, at most 64 KiB, strict UTF-8, not empty"
  - id: d2
    item: "a file outside the repository, a link that leaves it, a folder, a device, a FIFO, a file above the limit and a name that differs only in case from the Id on disk each refuse the call; the test of links gets these cases"
  - id: d3
    item: "the text of the file is the role prompt of ONE reviewer for each enabled provider, in the place where the text of a device role goes; the frame of the document reviewer around it (what you have, the purpose, the document, the pictures, the output schema) is coai text and is not changed by the file"
  - id: d4
    item: "the role is never written to the settings, never listed by the roles answer and never used in a round of another repository or of another stage"
  - id: d5
    item: "the answer and the round record mark each role as device or repository, and hold the sha256 and the size of a repository role text; when the text of a repository role differs from the round before, the answer has one note that says so"
  - id: d6
    item: "the reviewers sentence of the answer names a repository role as repo:<Id>, so that a reader never takes it for a built-in check"
```

## stories/s1-roles-on-request/tasks/t3-round-key/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t3-round-key
title: "The answer of a document round names its round and what the round reviewed, so that another program can read the recorded findings back"
kind: code
complexity: 5
dependsOn:
  - t2-repository-role-file
parallel: false
security: false
files:
  - src_mcp/src/Server/ServerJsonContext.cs
  - src_mcp/src/Server/Rounds/RoundEngine.cs
  - src_mcp/core/Rounds/SessionState.cs
  - src_mcp/src/FindingsMode.cs
  - src_mcp/tests/ADocumentRoundNamesItsRoundTests.cs
dod:
  - id: d1
    item: "red first; the answer of review_document has the field round with sessionId, stage and number: the three values that the one-shot mode --findings takes"
  - id: d2
    item: "the round record keeps what the round reviewed, written when the round starts: the sha256 of the document text as it was sent, each attachment with its label, its state and its sha256 (the list of E1 s3 t4, when it is there), and each role with its name, its kind and the sha256 of a repository role; the answer of review_document and the answer of --findings both show it as the field inputs"
  - id: d3
    item: "a caller can so prove that a recorded round reviewed exactly the files it holds; a round recorded before this task has no inputs field, and --findings says so with the field absent, never with empty values"
  - id: d4
    item: "a test runs a document round with FakeCli, resolves it, and reads the findings back with --findings and the three values: the same findings, each with its resolution, its reason and its providers, and the inputs with the hashes of the document and of the role file that the test wrote"
  - id: d5
    item: "the field is absent on a refusal; the answers of the plan, code and feature tools are not changed"
```

## stories/s2-studio-dossier/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s2-studio-dossier
title: "Studio: studio review dossier --seam writes the text dossier and the two frames of one seam into a folder named by a hash of its inputs"
dependsOn: []
```

## stories/s2-studio-dossier/tasks/t1-dossier-command/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-dossier-command
title: "The command studio review dossier --seam <scene>: one dossier.md and one bundle.json for the join of a scene with the scene before it"
kind: code
complexity: 6
dependsOn: []
parallel: false
security: false
files: []
dod:
  - id: d1
    item: "jinx_studio · tools/studio/Studio.Cli/ReviewCommand.cs and Studio.Core/Review/SeamDossier.cs: the command takes a scene id, builds the seam with the code that the seam check uses (StoryboardService.SeamPlan), and writes output/studio/review/seam/<inputs sha>/dossier.md and bundle.json; exit codes 0, 1 refused with the reason, 2 usage, like studio issues"
  - id: d2
    item: "the dossier holds, for both scenes: the four text fields of the scene, the shot passport fields (place, state, anchors, light), the clip id and the frame number of each side, the verdict and the number of the seam check, and the continuity row; it is written in the language of the Studio data and is at most 200 KiB"
  - id: d3
    item: "the dossier does NOT hold the text of an issue of the log, an owner note or an answer sheet: a reviewer must find a defect, not read it"
  - id: d4
    item: "the inputs sha (the folder name) is a sha256 over everything the seam is made of, known before a frame is cut: both scene ids and their texts, the passport fields, for each side the media id, the content hash of the clip file and the frame number, the verdict and the number of the seam check, the continuity row, and the switch with or without frames; a role file is NOT part of it: the dossier is about the seam only, and the roles are named at the call and recorded by coai with the round"
  - id: d5
    item: "the content identity is in bundle.json: the sha256 of dossier.md, and for each label its state, cut with the sha256 and the size of the png, or missing with the reason; the content sha is a sha256 over these; it covers every field that is rendered and the bytes of each frame, and it is what a recorded round is compared with (s3)"
  - id: d6
    item: "a second run on the same inputs: a complete bundle is left alone (the command says so and writes nothing); a bundle with a missing label is NOT final: the run tries each missing label again, and on success writes the frame and a new bundle.json (a temp file and a rename) with the new content sha; no bundle stays degraded only because an earlier run failed"
  - id: d7
    item: "bundle.json names the subject (the scene of --seam and the scene before it), the document path, the inputs sha, the content identity, and for each side (A-last, B-first) the media id, the content hash of the clip and the frame number: always, also for a label whose picture is missing and in a bundle without frames; it names no role"
  - id: d8
    item: "the command opens the Studio database for reading only and writes no row; a test runs it on a scratch world and compares the row counts of every table before and after"
  - id: d9
    item: "a scene with no scene before it in its splice group, and a scene with no current clip, are refused with the reason"
```

## stories/s2-studio-dossier/tasks/t2-seam-frames/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-seam-frames
title: "The two frames of the seam as png files: the last allowed frame of the clip before and the first allowed frame of the clip after"
kind: code
complexity: 5
dependsOn:
  - t1-dossier-command
parallel: false
security: false
files: []
dod:
  - id: d1
    item: "jinx_studio · the frames are cut by the road that exists for a frame of a clip (the ffmpeg line of JobPrepare.FrameScript, in the CPU container, no GPU job) into the dossier folder as A-last.png and B-first.png; they are not registered as pictures of the Studio and no row is written"
  - id: d2
    item: "the frame numbers are the ones the seam check compares (the trims of the mount are applied): a test holds that the dossier and the seam check name the same two numbers"
  - id: d3
    item: "a clip that cannot be read, or a frame that cannot be cut in 120 seconds, leaves the dossier without that picture: bundle.json lists the label with the reason, and the command still ends 0 when the text dossier is written"
  - id: d4
    item: "the switch --no-frames writes the text dossier only (for the text-only role) and cuts nothing; its inputs sha differs from the one with frames, and its bundle.json still names the media id and the frame number of both sides"
  - id: d5
    item: "growth: one folder for each distinct input, two png files of one frame each (measured size in the handoff note, about 2 MB a pair at 1280 wide); the folder is under output/, which the Studio does not commit; folders are removed by studio review prune, which is built in s3 after the run table (s3 t4)"
```

## stories/s2-studio-dossier/tasks/t3-dossier-tests/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t3-dossier-tests
title: "Studio tests of the dossier on a scratch world"
kind: test
complexity: 4
dependsOn:
  - t2-seam-frames
parallel: false
security: false
files: []
dod:
  - id: d1
    item: "jinx_studio · tools/studio/Studio.Tests/ReviewDossierTests.cs, on a scratch world and a scratch database, never on the real data/studio.db: the tests are written first and seen red"
  - id: d2
    item: "the same inputs give the same folder name and the same bytes of dossier.md and bundle.json; a changed scene text gives another folder"
  - id: d3
    item: "a replaced clip (the same media id with other bytes, and a new current clip) gives another folder; a changed verdict of the seam check and a changed continuity row give another folder"
  - id: d4
    item: "a cut that fails once and then works (the fake frame tool fails the first call): the first run leaves the label missing with the reason, the second run adds the frame to the same folder with a new content sha, and a third run writes nothing"
  - id: d5
    item: "the dossier of a seam whose scene has an open issue in the log does not hold the text of that issue"
  - id: d6
    item: "the frame step runs against a fake frame tool in the tests (no ffmpeg, no container); one test that needs the container is skipped when it is not there and says so"
  - id: d7
    item: "dotnet build -m:4 and dotnet test --no-build are green in tools/studio, with the memory cap that the owner set for test runs"
```

## stories/s3-studio-ingest/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s3-studio-ingest
title: "Studio: studio review ingest writes the accepted findings of one recorded round into scene_issue as consultant, once"
dependsOn:
  - s2-studio-dossier
```

## stories/s3-studio-ingest/tasks/t1-review-run-table/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-review-run-table
title: "One new insert-only table review_run: which inputs were reviewed, by which round, with which result"
kind: code
complexity: 5
dependsOn: []
parallel: false
security: false
files: []
dod:
  - id: d1
    item: "jinx_studio · tools/studio/Studio.Db/Migrations/550_review_run.sql (the highest migration today is 540): review_run with id, at, subject, inputs_sha, content_sha, bundle_dir, coai_session, round_no, verdict, providers_json, accepted, rejected, written, client_key UNIQUE and tx_id; STRICT and insert-only by triggers, like scene_issue"
  - id: d2
    item: "the client_key of a run is the round key, made from the coai session and the round number, and it is UNIQUE: one round has one run row, whoever writes first"
  - id: d3
    item: "a store type (ReviewRunStore) adds and reads rows; \"was this input reviewed\" is one query by inputs_sha"
  - id: d4
    item: "growth: one row of about 400 bytes for each ingested round; at 20 reviews a day that is about 3 MB a year; kept forever, with the database"
  - id: d5
    item: "tests on a scratch database: the migration runs on an empty database and on a copy of the schema at 540; an update and a delete of a row are refused"
```

## stories/s3-studio-ingest/tasks/t2-ingest-command/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-ingest-command
title: "The command studio review ingest: read the recorded round from coai, map the accepted findings to issues, write each once"
kind: code
complexity: 7
dependsOn:
  - t1-review-run-table
parallel: false
security: true
files: []
dod:
  - id: d1
    item: "jinx_studio · tools/studio/Studio.Cli/ReviewCommand.cs and Studio.Core/Review/ReviewIngest.cs: studio review ingest --bundle <dir> --session <id> --round <n> [--dry-run] [--coai-mcp <path>] starts coai-mcp --findings with the three round values as an argv (no shell), with a timeout of 30 seconds and a limit of 4 MB of output, and reads its JSON"
  - id: d2
    item: "before anything is written the command proves that the recorded round reviewed THIS bundle: the inputs field of the round (coai s1 t3) must hold the sha256 of dossier.md as the document, and its sent attachments must be, as a set of label and sha256, the cut labels of bundle.json (none for a bundle without frames); any difference, a bundle.json that changed after the round, a missing bundle folder and a coai-mcp whose answer has no inputs field are refused with the difference named, and no row is written"
  - id: d3
    item: "only a finding whose resolution is accepted becomes an issue; a rejected one and one with no resolution are counted in the review_run row and are not written; a round that is not resolved yet is refused with the words to call resolve first"
  - id: d4
    item: "the mapping of a finding to an issue: the scene is ALWAYS the scene of --seam (the scene after the join, from bundle.json), also when the finding rests on the frame of the clip before; the author kind is consultant, the author name the providers of the finding (at most 80 characters), the stage seam; the text is the title, the why and the fix of the finding and one last line with the coai session and round"
  - id: d5
    item: "the label of a finding: a finding names a label when its title, its why or its fix holds a label of bundle.json as a whole word, without case; it names one label: that label; it names both, or none: B-first; the media id and the frame number of the issue are those of the chosen side in bundle.json, which holds them for both sides also when the bundle has no attachments or the picture of that label is missing; so an issue of a text-only round carries the clip and the frame of its side too"
  - id: d6
    item: "one transaction: the run row and every issue of a round are written in ONE write transaction of the Studio database; the run row with its unique round key goes first, then each issue (SceneIssueStore gets a method that adds inside an open write, with the same checks as Add); a failure at any point leaves no row of this round, and a round is so ingested completely or not at all"
  - id: d7
    item: "the category is the tag in square brackets at the start of the finding title when it is one of the categories of the log; every other case is the category other, and the tag stays in the text"
  - id: d8
    item: "the client key of an issue is the first 32 hex characters of sha256 over the coai session, the round number and the ordinal of the finding: a second ingest of the same round finds the run row, writes nothing and says \"already ingested\"; two ingests of the same round at the same time end with one run row and each issue once; a new round on changed inputs has other values and writes new issues"
  - id: d9
    item: "every text from coai is data: it is cut to the limits of the log (5000 characters), control characters are removed, and nothing of it is run or used as a path"
  - id: d10
    item: "--dry-run opens the database for reading only, writes nothing and prints each issue it would add with its client key and if that key is already there; with --hold <reason> a dry run that passed also claims the bundle for a later decision (s3 t4): that is a file in the bundle folder, not a row"
  - id: d11
    item: "an old coai-mcp that does not know the mode (exit 64), a round that is not recorded (exit 69) and a database that cannot be read (exit 74) each end the command with exit 1 and a sentence that names the cause; no issue is written"
```

## stories/s3-studio-ingest/tasks/t3-ingest-tests/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t3-ingest-tests
title: "Studio tests of the ingest with a fake coai-mcp"
kind: test
complexity: 4
dependsOn:
  - t2-ingest-command
parallel: false
security: false
files: []
dod:
  - id: d1
    item: "jinx_studio · tools/studio/Studio.Tests/ReviewIngestTests.cs, red first, on a scratch database; coai-mcp is a small fake program of the test that prints a stored answer"
  - id: d2
    item: "three findings (two accepted, one rejected) give two issues of author kind consultant and one run row with accepted 2, rejected 1, written 2; a second run gives 0 new issues and no new run row"
  - id: d3
    item: "a round with no accepted finding writes the run row and no issue"
  - id: d4
    item: "the binding: a round whose document hash differs from the bundle, a round with one attachment hash that differs, a round that reviewed one frame while the bundle now has two (a retried cut), and an answer with no inputs field are each refused with the difference named, and every table is as it was"
  - id: d5
    item: "the mapping: a finding that names A-last gets the media id and frame of the side before and the scene of --seam; one that names both labels, and one that names none, get B-first; in a bundle without frames a finding gets the media id and frame of B-first from bundle.json"
  - id: d6
    item: "the transaction: a failure injected after the second issue of three leaves no run row and no issue, and the next ingest writes all three; two ingests of the same round started at the same time write one run row and three issues, and one of them says \"already ingested\""
  - id: d7
    item: "a finding with an unknown tag gets the category other; a title of 9000 characters is cut; a text with a control character is written without it"
  - id: d8
    item: "the three exit codes of the fake (64, 69, 74) each end with exit 1 and no row; --dry-run leaves every table as it was"
```

## stories/s3-studio-ingest/tasks/t4-hold-and-prune/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t4-hold-and-prune
title: "studio review prune removes old dossier folders, and never one that waits for a decision of the owner"
kind: code
complexity: 4
dependsOn:
  - t3-ingest-tests
parallel: false
security: false
files: []
dod:
  - id: d1
    item: "jinx_studio · tools/studio/Studio.Cli/ReviewCommand.cs and Studio.Core/Review/ReviewRetention.cs, tests in Studio.Tests/ReviewRetentionTests.cs, red first: studio review prune [--dry-run] removes a dossier folder when it has no hold and its bundle.json is older than 30 days; it prints each folder it removes and each it keeps with the reason"
  - id: d2
    item: "a hold is the retention claim of a bundle that waits: the file hold.json in the bundle folder with the coai session, the round, the content sha, the reason and the date; it is written by studio review ingest --dry-run --hold <reason> when the dry run passed, so the claim names exactly the round that waits; a folder with a hold is never pruned, whatever its age"
  - id: d3
    item: "a real ingest that committed removes the hold of its bundle: the claim is met; studio review hold --list shows every hold with its age, and studio review hold --release <dir> removes one on purpose"
  - id: d4
    item: "a run row does not keep a folder: the row holds the hashes, and the frames can be cut again; so the folders stay bounded"
  - id: d5
    item: "growth: a hold has no end date, so prune prints at each run the count and the bytes of the held folders; about 2 MB for each hold"
  - id: d6
    item: "tests with a clock of the test: a bundle of 31 days with a hold stays after a prune, and the delayed ingest of its recorded round then works and removes the hold; the same bundle without a hold is removed, and the ingest is refused with the words to make the dossier and the review again; --dry-run removes nothing"
```

## stories/s4-seam-roles-text/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s4-seam-roles-text
title: "The two seam roles as files of jinx_studio, and the text-only role measured on the four known seam defects"
dependsOn:
  - s1-roles-on-request
  - s2-studio-dossier
```

## stories/s4-seam-roles-text/tasks/t1-role-files-and-answers/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-role-files-and-answers
title: "The role files StudioSeamText and StudioSeam in jinx_studio, and the answer sheet of each known defect, written before any model is asked"
kind: docs
complexity: 4
dependsOn: []
parallel: false
security: false
files: []
dod:
  - id: d1
    item: "jinx_studio · .coai/roles/StudioSeamText.md (reads the text dossier only) and .coai/roles/StudioSeam.md (reads the dossier and the two frames): each says what to compare (place, side of the building, camera axis, pose, costume, props, light), that a finding starts with one category tag of the log in square brackets, and that a finding names what differs between A and B"
  - id: d2
    item: "StudioSeam.md says: the two frames are of two clips; a finding names the label of each frame it rests on; the number of the seam check is a fact of the dossier and is not a finding by itself"
  - id: d3
    item: "jinx_studio · docs/studio/review/ANSWER_SHEETS_seam.md, private: for each of the four seam defects of the log (issues 1, 2, 13 and 14) the changed thing, before and after, and the paraphrases that count; and the list of the four clean pairs with the reason each one is clean; committed BEFORE the first measured call, and its commit is named in the results"
  - id: d4
    item: "the four clean pairs are joins that a person looked at and found smooth: two that look alike and two with a change that is allowed (a camera move that keeps the place); they are not chosen by the best pixel number alone"
  - id: d5
    item: "no role file and no answer sheet is copied into the coai repository"
```

## stories/s4-seam-roles-text/tasks/t2-text-only-measure/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-text-only-measure
title: "Measure the text-only seam role on the four known seam defects: one round each on claude, agy and codex"
kind: measure
complexity: 3
dependsOn:
  - t1-role-files-and-answers
parallel: false
security: false
files:
  - v2/epoch-5/e2-studio-roles/RESULTS_e2_measure.md
dod:
  - id: d1
    item: "four document rounds, one for each defect, with roles repo:StudioSeamText and the dossier made with --no-frames: 12 reviewer calls; each round is resolved by the main AI and every finding gets its decision"
  - id: d2
    item: "a round with a reviewer that failed or timed out is repeated once from the reserve; a vendor that still has no answer is recorded as \"no answer\", never as \"not named\""
  - id: d3
    item: "a defect is \"named\" by a vendor when one of its findings states the change of the answer sheet; \"continuity looks wrong\" and a pixel number do not count; the judge of this is the sheet, written before"
  - id: d4
    item: "jinx_studio · docs/studio/review/RESULTS_seam_roles.md holds the full record (private): each finding, the vendor, named or not"
  - id: d5
    item: "the results file in this repository holds numbers only: for each defect number and each vendor named yes or no, the count of other findings and how many of them the main AI accepted; no scene text, no finding text and no frame"
  - id: d6
    item: "the file says what a text-only run cannot see, and makes no claim beyond these four cases"
```

## stories/s5-visual-measure-proof/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s5-visual-measure-proof
title: "The visual seam role measured on the known seam and four clean pairs, the whole road proven on a scratch Studio, the documents"
dependsOn:
  - s3-studio-ingest
  - s4-seam-roles-text
```

## stories/s5-visual-measure-proof/tasks/t1-visual-measure/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-visual-measure
title: "Measure the visual seam role: two rounds on the known seam and two rounds on each of four clean pairs"
kind: measure
complexity: 4
dependsOn: []
parallel: false
security: false
files:
  - v2/epoch-5/e2-studio-roles/RESULTS_e2_measure.md
dod:
  - id: d1
    item: "the known seam is the join of scene 01b with scene 02 of episode 1 (issue 13 of the log); with the four clean pairs that is 5 cases, 2 rounds each on 3 vendors: 30 reviewer calls, with roles repo:StudioSeam and the two frames as attachments; each repeat is a new review (newReview) with the same inputs"
  - id: d2
    item: "frames go only to the vendors that the owner allowed for frames (BUDGET.md question 3): the provider rows of the other vendors are switched off, the planned calls shrink with them, and the file names who was asked; with no allowed vendor this task is not run and the epic report says that the visual half of doneWhen line 1 is open"
  - id: d3
    item: "a round COUNTS only when all of this holds: every vendor that was asked answered (no failed and no timed out reviewer), every finding of the round is resolved, and the attachments list of the answer shows both intended labels as sent with the hashes of the bundle; a round that does not count is repeated from the 18 calls of reserve and is listed in the file with the reason"
  - id: d4
    item: "the whole measure of E2 (s4 t2 and this task) makes at most 60 reviewer calls; the file counts the calls for each vendor and the rounds that did not count"
  - id: d5
    item: "for the known seam the file records for each round and vendor: named yes or no by the answer sheet, before the findings were merged and after the main AI resolved them"
  - id: d6
    item: "for each clean pair the file records for each round: the count of accepted findings of severity major or higher; a real defect that a review finds on a \"clean\" pair is recorded, the pair is replaced by another one and the file says so"
  - id: d7
    item: "the rule of use has three results, and the file states one of them: PASS when the accepted findings name the known seam in BOTH counted rounds and at most one of the four clean pairs gets an accepted false finding of severity major or higher; FAIL when the counted rounds show the opposite; INCONCLUSIVE when any of the five cases has fewer than two counted rounds, also when the reserve is spent: then nothing is concluded from the rounds that exist; the visual role is offered for the flow of the Studio only on PASS; FAIL and INCONCLUSIVE are results, not failures of the epic, and the SPEC says what follows from each"
  - id: d8
    item: "the file in this repository holds numbers only; the full record with the findings is in jinx_studio"
```

## stories/s5-visual-measure-proof/tasks/t2-end-to-end/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-end-to-end
title: "The whole road on a scratch Studio instance: dossier, picture round, resolve, ingest, issues as consultant, and a second ingest that writes nothing"
kind: test
complexity: 5
dependsOn:
  - t1-visual-measure
parallel: false
security: true
files:
  - v2/epoch-5/e2-studio-roles/RESULTS_e2_proof.md
dod:
  - id: d1
    item: "on a scratch instance of the Studio (scratch-instance.sh, a copy of the data), never on the real database: studio review dossier --seam for the known seam, review_document with the document, the attachments and roles repo:StudioSeam, resolve, then studio review ingest with the round of the answer"
  - id: d2
    item: "the issue list of the scratch instance shows the accepted findings with author kind consultant, the vendors as the author name, the category, the clip and the frame; the count is the count of accepted findings"
  - id: d3
    item: "the same ingest again writes nothing; --dry-run before the first ingest printed the same issues that were then written; an ingest of that round against the bundle of another seam is refused"
  - id: d4
    item: "a round of the measure on a clean pair that had a false accepted finding is NOT ingested into any real log; the results file lists, with their client keys, the issues that an ingest into the real log would write for the known seam, for the owner to read; the bundle of the known seam in the real output folder is claimed with --hold at this point, so a prune cannot remove what the owner has not decided about, and the file names the hold"
  - id: d5
    item: "the first write into the real issue log is not part of this epic: it happens when the owner said so after reading the results, with the same command and the same recorded round"
  - id: d6
    item: "the results file holds the commands, the counts and the round values; no finding text and no frame"
```

## stories/s5-visual-measure-proof/tasks/t3-docs/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t3-docs
title: "Docs in both repositories: roles on request and repository roles in coai; the review commands and the handoff note in the Studio"
kind: docs
complexity: 3
dependsOn:
  - t2-end-to-end
parallel: false
security: false
files:
  - README.md
  - ARCHITECTURE.md
  - research/module_server.md
  - research/module_tests.md
  - v2/architecture/server.md
dod:
  - id: d1
    item: "README.md of this repository says how a call names roles, what a repository role file is, where it lives, its limits and that it is repository text in the place of reviewer instructions, so a change of such a file is reviewed like a change of a test"
  - id: d2
    item: "server.md gets the section \"What epoch 5 E2 decided differently\": the roles of the Studio are files of jinx_studio and not built-in roles, and the review_document answer names its round"
  - id: d3
    item: "jinx_studio · tools/studio/README.md lists studio review dossier, ingest, prune and hold with their switches; docs/studio/HANDOFF_review_roles.md says what was built, what was measured and what was not; PLAN_coai_studio_review.md gets a status line that names this plan (coai · v2/epoch-5/e2-studio-roles/SPEC.md) and which of its parts are built"
  - id: d4
    item: "research/module_tests.md lists the new scenarios of the coai half"
```

## The epoch BUDGET.md

# Budget — coai v2 epoch 5 "Reach": at most 50 hours

> Status: **plan only, nothing built, 2026-12-13. NOT approved.** Plan gate round 1 (2026-12-13, run by the lead): every
> finding on the four epics was accepted and is in the SPECs and the tasks; section 10 says what that did to the hours.
> Round 2 was not run yet.
> Written by the planner with the four SPECs, while epoch 4 is being finished. **No product code of epoch 5 is written
> before epoch 4 E2 closes** (the owner's decision of 2026-12-12). Hour 0 is the first code of epoch 5; it is not set.
> The owner's limit (2026-12-02): each epoch is at most 50 hours of wall clock, from the first code to the merge into
> main, with the coai gates, the CI fixes and the security verifies inside.
> The hours below are estimates. **No hour of this table was measured.** Epoch 3 took about 5 days. Epoch 4 was planned
> to end at hour 35.75; it started on 2026-12-02 and its E2 was still open on 2026-12-13 (section 8, risks 1 and 2).

## Open questions for the owner (each with the planner's recommendation)

| # | Question | Recommendation | Why, and what the consultants said |
|---|---|---|---|
| 1 | **E3: build Rust and Python now, and move PHP and Java later?** This changes the title and the doneWhen line of E3 and the title and the `proves` line of the epoch (the lines are in section 0). | **Yes.** | Four stacks are about 52 h of story work for E3 alone; with the other epics that leaves no reserve inside 50 h. PHP and Java need tools that are not on this machine, and none of your 73 repositories is a PHP or Java project. Both consultants chose this cut (consult `1ee604e4…`). Know this: Python is built for uv projects with a lock file, and **none of your repositories has a `uv.lock` today** (4 have a `Cargo.lock`). If you want only what you use now, the smaller answer is "Rust only" (about 10 h less). |
| 2 | **E4: will you make one private scratch repository on GitHub for the real proof?** It needs one workflow on pull requests that ends in under a minute, and a rule of the default branch that requires it. | **Yes.** Without it E4 is reported as "not proven live". | A fake `gh` cannot prove that a detached job pushes and opens a pull request with the stored login. Both consultants: a private scratch repository; never this public repository (consult `5aed5905…`). |
| 3 | **May frames of episode 1 go to outside vendors for review, and to which: Claude (Anthropic), agy (Google), codex (OpenAI)?** Your study says you decide this for each vendor before the first picture round. Planned: two frames in a call, at most 60 calls for the measure and 6 for the E1 proof. | **Yes for all three, episode 1 only.** | The measure compares vendors; with one vendor it says little. Episodes 1 to 4 are material you allowed to be public (2026-11-10). Without a yes, E1 is proven on synthetic pictures only and the visual half of E2 doneWhen line 1 stays open. |
| 4 | **When may `studio review ingest` write into the real issue log?** | **Not inside the epoch.** The measure and the proof write into a scratch copy of the Studio. You read the results; then the same command writes the same recorded round. | The log cannot delete a row and is your work queue, and the measure contains clean seams on purpose, so some accepted findings can be wrong. Both consultants (consult `13d2b3d3…`). |
| 5 | **Who merges the pull requests of `jinx_studio` in this epoch?** The repository has no CI. | **The agent merges its own pull request** after the Studio tests are green and the coai gate of that pull request ended, as in this repository. | Waiting for a person for each of about 4 pull requests would use the reserve. |
| 6 | **The plan ledger.** Your yes to question 1 is one ledger entry with the approval. It is the second change since the re-review of 2026-12-12 (entry 3.3 on the E2 branch is the first), so the rule stops the plan for a whole re-review. | **The lead does the re-review together with the plan gate of epoch 5, before hour 0.** No extra action from you, apart from the yes to question 1 (the plan gets smaller, and the rule asks you then). | `common/planning-docs.md`: at the second change the whole plan is read again. |

Decided by the planner with the consultants, and **not** questions unless you overrule them: the roles of the Studio
are files of `jinx_studio` picked by each call (E2 SPEC §1); the delivery is off by default, switched on per machine,
and never merges (E4 SPEC §1); only accepted findings become issues (E2 SPEC §1); the design of the measure (E2 SPEC §D).

## 0. Goal, what the epoch proves, the order

**Goal.** coai reaches further in three directions: it reviews what is not text (frames of a video, first for the
Studio of the owner), it checks two more languages, and it delivers a finished work run to GitHub and waits for CI.

**The epoch is done when** each epic meets every `doneWhen` line of its `epic.yaml`, each with evidence in a results
file, and: the full test runs of `src_mcp` are green on main; no file of `src_vs_code` changed, or, if one changed, the
start measurements M1 and M2 were taken again and the start stays under 2 seconds; nothing in the new code waits for a
person; every failure that a person must know about is a notice.

| Line of `epoch.yaml` | Was (stub) | Now (proposed, needs question 1) |
|---|---|---|
| title | "Reach: studio and every listed language" | "Reach: studio review through frames, Rust and Python, pull requests and CI" |
| proves | "video review through extracted frames, and C#/Node/PHP/Rust/Python/Java all work" | "video review through extracted frames in the Studio; Rust and Python work beside C# and Node (PHP and Java stay refused by name); coai opens the pull request and waits for CI itself" |

With a no to question 1 these two lines and the two lines of E3 go back to the stub text, and E3 is planned again.

**The four epics stay.** The reading showed no reason to add or to drop one. E1 is the one MVP epic (it leads; E2 needs
it). `dependsOn` of the epoch stays epoch 3.

**Order.** All four epics start at hour 0, each on its own branch. E2 merges after E1. Inside the epics: the SPECs,
sections "Build order".

**The owner's constraints, and where they are kept:**

| Constraint | Where |
|---|---|
| At most 50 h | this file |
| Start in VS Code at most 2 s | no epic changes `src_vs_code`. The one place where the extension reads a changed answer (`providers`, E1) is proven with the released parser |
| The existing UI kit | no new page in this epoch. Every later page that the SPECs name uses kit 0.2.0 |
| Auto mode only; failures go to notifications | E4: every end of a delivery is a notice (13 outcomes, a test walks them). E1 and E2: a skipped row and a skipped picture are in the answer. Nothing waits for a person |
| Questions go to a consultant first | seven consultations were made for this plan (section 9); six questions are left for the owner (above) |

## 1. The result

| | Hours |
|---|---|
| The longest lanes (E2 and E4), wall clock | 37.25 |
| The merge tail (four merges into main in a row; the last check of main) | 2.0 |
| **Planned end** | **39.25** |
| Reserve for CI and gates, 20% of 50 | 10.0 |
| End with the whole reserve used | 49.25 |
| Not assigned | 0.75 |
| **The owner's limit** | **50.0** |

Work of all agents together: 121.25 h of story work and 37.5 h of gates, CI and merges, in 4 lanes with at most 7
agents. **The plan fits, with 0.75 h to spare outside the reserve.** Before round 1 of the plan gate it ended at hour
35.25 (section 10). A later round that adds hours needs a cut of section 5, or the option of section 5 for the E4 lane.

## 2. The hours of each story

| Epic | Stories (hours) | Story work | Tasks |
|---|---|---|---|
| [E1 picture attachments](e1-attachments/SPEC.md) (MVP) | s1-measure 3.5 · s2-intake 7.5 · s3-delivery 9.5 · s4-proof 4.5 | 25.0 | 12 |
| [E2 Studio review roles](e2-studio-roles/SPEC.md) | s1-roles-on-request 6.5 · s2-studio-dossier 6 · s3-studio-ingest 8 · s4-seam-roles-text 3 · s5-visual-measure-proof 6.5 | 30.0 | 15 |
| [E3 rust and python](e3-more-adapters/SPEC.md) | s1-measure 3.5 · s2-stack-table 6.25 · s3-boundary 6.5 · s4-rust 7 · s5-python 6.5 · s6-proof 4.25 | 34.0 | 17 |
| [E4 git, PR, CI](e4-git-pr-ci/SPEC.md) | s1-measure 4 · s2-pr-text 5 · s3-push-and-pr 9 · s4-ci-wait 8.5 · s5-notices-proof 5.75 | 32.25 | 14 |
| **Sum** | 20 stories | **121.25** | **58** |

The hours of a lane outside the stories:

| Epic | Plan gate | Security verify | Code gate | CI, 2 fix rounds | Full runs behind the lock | Merge | Sum | **Lane** |
|---|---|---|---|---|---|---|---|---|
| E1 | 1 | 1.25 | 2 | 2 | 1.75 | 0.75 | 8.75 | **33.75** |
| E2 | 1 | 1.25 | 3 (2 here, 1 for the Studio pull requests) | 2 | 1.75 | 1.25 (0.75 here, 0.5 Studio) | 10.25 | **37.25** |
| E3 | 1 | 1.5 | 2 | 2 | 2.25 | 0.75 | 9.5 | **33.5** |
| E4 | 1 | 1.5 | 2 | 2 | 1.75 | 0.75 | 9.0 | **37.25** |
| **Sum** | | | | | | | **37.5** | |

A lane is not story work plus the sum where stories run side by side (section 3). The hour of the plan gate in each
lane is the gate of the epic plan; its two rounds of 2026-12-13 ran before hour 0 and are not counted twice.

## 3. The lanes, and where they meet

| Lane | Agents | How the hours run |
|---|---|---|
| E1 | 1 | plan gate 0–1 · s1 1–4.5 · s2 4.5–12 · s3 12–21.5 · s4 21.5–26 · gates, CI, merge 26–33.75 |
| E2 | 2 (A in this repository, B in `jinx_studio`) | plan gate 0–1 · A: s1 1–7.5, s4 7.5–10.5 · B: s2 1–7, s3 7–15 · **wait for E1 s3 (hour 21.5)** · s5 21.5–28 · gates, CI, merges 28–37.25 |
| E3 | 2 | plan gate 0–1 · A: s1 1–4.5 · B: s2 1–7.25 · s3 7.25–13.75 · A: s4, B: s5 13.75–20.75 · s6 20.75–25 · gates, CI, merge 25–33.5 |
| E4 | 2 for the first stories, then 1 | plan gate 0–1 · A: s1 1–5 · B: s2 1–6 · s3 6–15 · s4 15–23.5 · s5 23.5–29.25 · gates, CI, merge 29.25–37.25 |

- At most 7 agents work at once, in the first 7 hours; the owner's limit is 8 (2026-12-06). The memory of WSL is
  watched; every test run has the memory cap of the owner (2026-12-05).
- **The build lock**: one full test run of `src_mcp` at a time on this machine. The lanes plan about 3 full runs each;
  the hours "behind the lock" hold the queue.
- **E1 → E2**: E2 story 5 needs the picture round of E1 (E1 s3). In the wait (hours 10.5 to 21.5 for agent A, 15 to
  21.5 for agent B) the E2 agents run the code gate of the coai half and the gates of the Studio pull requests; that
  slack is not counted as a gain.
- **Shared files**: E1 and E2 both change `Tools.cs`, `PanelService.cs`, `ServerJsonContext.cs` and `SessionState.cs`
  (two arguments of one tool, and the record of a round). E1 merges first; E2 merges main and solves it. E3 and E4
  share no file with them or with each other, apart from the documents (`README.md`, `ARCHITECTURE.md`, `server.md`),
  which are merged by hand.
- **`jinx_studio`** is a second repository: its pull requests do not wait for the lock of this one. Its agent works in
  a worktree and with a scratch instance, never in the main checkout.

## 4. The critical path

Two paths of the same length, 37.25 h, then the tail:

- `E1 s1 → E1 s2 → E1 s3 → E2 s5 → E2 gates → E2 merge`: one hour lost on E1 before hour 21.5 is one hour lost for
  the epoch.
- the whole E4 lane: one agent after hour 6.

E1 has 3.5 h of float after its story 3, and E3 has 3.75 h.

## 5. The reserve, the checkpoints, the next cuts

The reserve is 10 h (20% of 50). It is for CI rounds and gate rounds beyond the two planned ones, not for new scope.

| Checkpoint | What must be true | If not |
|---|---|---|
| Hour 6 | the three measure stories (story 1 of E1, E3 and E4) have their results files | the lane whose measure failed takes its fallback: codex skipped (E1); "ssh origin refused, https only" or the owner question about the environment (E4); the stack whose boundary is not safe stops (E3) |
| Hour 21.5 | E1 s3 works: a picture round with FakeCli rows | E2 s5 starts later; cut 1 and cut 2 below are taken |
| Hour 29.25 | all story work is done | the cuts below, in order |
| Hour 42 | everything is merged, or the list of what is not | stop: report, and ask the owner before hour 50 |

The next cuts, in this order. None of them changes a `doneWhen` line:

| # | Cut | Saves | What is said then |
|---|---|---|---|
| 1 | E4 s5 t3: the real proof on GitHub | 1.5 h | "not proven live", as the task itself allows |
| 2 | E2 s3 t4: `studio review prune` and the hold | 1.5 h | nothing is pruned in this epoch, so no bundle that waits can be lost; the growth row says "removed by hand" and a todo is written |
| 3 | E1 P5 at 20 MB: the sizes 1 MB and 5 MB stay, and `maxBytes` is then at most 5 MB | 0.5 h | the limit in the README is the tried one |
| 4 | E3 s6 t2: the warm times of the proof (the second runs) | 0.25 h | the results name what was not measured |

**Not a cut: M4 and M5 of the E3 measure** (the cache sizes, the retained total, which repositories are accepted).
They are mandatory: the storage bound of E3 is built from them. Without them s3 t3 of E3 is not done and the epic is
not done (plan gate round 1).

An option that is not a cut: the pure `CiVerdict` of E4 (s4 t1, about 3 h) can be built by the second E4 agent while
story 3 runs, when the lead moves that task before story 3. It shortens the E4 lane by about 3 h and changes no
content. It is not done in this plan, because the findings of round 1 name the tasks by their numbers.

A cut that **needs the owner** (it changes a `doneWhen` line or the meaning of a result): Python out of E3 (about
11 h); one round for each case of the visual measure and not two (the rule of use then has no meaning); the Studio
half of E2 without the ingest. The Studio epics E1 and E2 are cut last ("work with my jinx studio first").

## 6. Cut to fit: what moves later

| Thing | Hours not spent now | Where it goes |
|---|---|---|
| PHP and Java adapters | about 22 | later; first when a repository of that stack exists (question 1) |
| Python without uv; default test selection, lint, audit and coverage for the new stacks | about 10 | later, on evidence |
| The todo "a solution owns only the projects it names" (the budget of epoch 4 moved it to this epic) | about 3 | later; it is a C# topic. It keeps its plan entry |
| Studio screens (chips, column, button), the other Studio roles, a gate in the Studio flow | about 20 | later, in `jinx_studio`, after the measure |
| Pictures on the other review tools and to a Team server; a one-shot review mode | about 8 | later |
| Coverage, audit, lock file drift and change log steps of server.md §11; a delivery that a run starts by itself; other hosts than GitHub; review threads | about 15 | later epoch |
| The first write into the real issue log | — | after the owner read the results (question 4) |

## 7. Before hour 0

The checklist of the owner (each line is a thing only the owner can do or say):

1. Epoch 4 E2 is closed (the decision of 2026-12-12).
2. The answers to the six questions above.
3. For question 2: the scratch repository exists; `gh` on this machine is logged in with the right to push there and
   to re-run a workflow.
4. For question 3: the yes for each vendor, or the no.
5. The agy quota is there (the plan gate of epoch 4 ran with codex only, because it was spent).

The checklist of the lead:

1. The coai plan gate on the four `EPIC_BUNDLE.md` files. Round 1 is done and folded in (section 10); round 2 is next.
2. The whole-plan re-review (question 6) and the ledger entry of the approval in [PLAN.md](../PLAN.md).
3. The row of epoch 5 in the table "Epochs" of PLAN.md, with the yes to question 1.
4. Nothing to install for Rust and Python: cargo 1.99.1 and uv 0.11.26 are on this machine. With a no to question 1:
   php, composer, a JDK, maven and gradle must be installed first, and E3 is planned again.

## 8. Risks

| # | Risk | What the plan does |
|---|---|---|
| 1 | **Waiting for a person uses the wall clock.** Epoch 4 started on 2026-12-02 and its E2 was still open on 2026-12-13, with owner decisions of 2026-12-12 and 2026-12-13 in its ledger entries. The planner did not study how much of that time was waiting. | Every owner input of this epoch is asked **before** hour 0 (section 7). Inside the epoch nothing waits: each missing answer has a written fallback ("not proven live", "not proven on Studio frames") |
| 2 | **The hours are estimates.** None was measured; two earlier epochs took longer than planned. | The checkpoints of section 5; the cuts are listed before they are needed |
| 3 | **E2 hangs on E1 and on a second, private repository without CI.** | Stories 1 to 4 of E2 do not wait; the Studio half is proven by its own tests and a scratch instance |
| 4 | **Codex cannot read a picture as a reviewer.** | It is skipped with a note; the doneWhen line allows it ("if measured") |
| 5 | **The boundary of the check unit is widened** for two toolchains. | Measured first; narrow read-only binds; witness tests; a security judgement of eight lines (E3 SPEC §E). A stack whose bind would open a login file stops |
| 6 | **The real toolchain tests and the real GitHub proof do not run on CI.** | They run on this machine and are quoted in results files; skipped tests are counted in the output |
| 7 | **A push is the first thing coai does that leaves the machine with code.** | Off by default; one branch, one remote, never forced; a secret scan before; no merge (E4 SPEC §C, §F) |
| 8 | **A repository role file is repository text in the place of reviewer instructions.** | Only on a named call; the frame is coai text; the hash is shown; a reviewer has no write tool (E2 SPEC §E) |
| 9 | **The agy quota.** | A vendor without quota is recorded as unmeasured or not asked; the results say so |
| 10 | **The ledger**: this plan is the second change since the last re-review. | Question 6: the re-review is done before hour 0 |
| 11 | **`v2/PLAN.md` is changed on the branch of epoch 4 E2 too.** | This plan adds one new subsection only and touches no line that the E2 branch changes; a trial merge was clean (section 9) |
| 12 | **Private material in a public repository.** | The results files of E1 and E2 in this repository hold numbers, labels and hashes only; scenes are named by number |

## 9. How this plan was made, and what was not checked

- Read: the plan, the architecture, the five SPECs and the budget of epoch 4 as the model, the code at main `62f7dc2c`,
  `jinx_studio` at `cc9f88e` and the owner's study `PLAN_coai_studio_review.md`.
- Four scouts (agent type Explore, model sonnet) searched the code for the four epics; the planner (model Fable 5.2)
  read every fact that a decision rests on in the code itself.
- Seven consultations through `consask`, one question each (codex gpt-6.2-astra and agy gemini-4-carbon-high; in one of
  them the agy row timed out): where the Studio roles live `6e16b9d8…`; the scope of E3 `1ee604e4…`; the delivery
  switch and guards `694c2386…`; which findings become issues `6c53414b…`; the design of the measure `f6485b69…`
  (codex only); the real proof of E4 `5aed5905…`; the first write into the real log `13d2b3d3…`.
- `validate_work` accepts the tree (5 epochs, 24 epics, 92 stories, 311 tasks; the limits hold). It was run with a
  binary built from another branch of this repository on 2026-12-13, because the released binaries do not have the
  mode. One note stays: the word "key" in the task of the `review_run` table (it is the column `client_key`).
- A trial merge of this branch with `origin/feat/v2-ep4-e2` (at `82a80442`) and with `origin/main` (at `62f7dc2c`) was
  clean (`git merge-tree`, nothing written to a branch): the new subsection of PLAN.md lands between "The plan of
  epoch 4" and "Growth surfaces", and the ledger lines of the E2 branch are untouched.
- **Not done:** round 2 of the coai plan gate (the lead runs it); a security verify of the plan; any measurement. No hour is
  measured. The EPIC_BUNDLE.md files were made by a small script of the planner in the shape of the epoch 4 bundles
  (the repository has no generator for them); `v2/_gen/v2-spec.json` was not updated (it was not updated for epoch 4
  either).

## 10. What plan gate round 1 (2026-12-13) did to the hours

The lead ran round 1 on the four epic bundles and accepted every finding: 11 on E1, 9 on E2, 10 on E3, 12 on E4. Each
SPEC lists its findings and where each one is, in its last section. No `doneWhen` line changed.

| Epic | Story work before | After | Change | Tasks | The main cost |
|---|---|---|---|---|---|
| E1 | 21.0 | 25.0 | +4.0 | 12 → 12 | the completeness check of a picture and the open without a gap between check and use; the limits of each vendor and the mixed roster; the refusal of a text-only later round; the sweep on a timer |
| E2 | 25.5 | 30.0 | +4.5 | 14 → 15 | the inputs of a round recorded in coai and compared by the ingest; the two identities of a dossier and the retry of a failed frame; one transaction; the hold and the prune (new task s3 t4) |
| E3 | 30.5 | 34.0 | +3.5 | 17 → 17 | the reverse path dependencies of a Rust workspace; pytest in its group; the uv pins; the witness over the layout of production |
| E4 | 26.0 | 32.25 | +6.25 | 13 → 14 | the recovery from each persisted state (new task s4 t3); the scan of every commit and the push of the exact commit; the coai section of a body; the test seam |
| **Sum** | 103.0 | 121.25 | **+18.25** | 56 → 58 | |

The planned end went from hour 35.25 to hour 39.25 (the E2 lane +4.0 through E1 story 3 and its own story 5; the E4
lane +6.25). The reserve stays 10 hours. Nothing was cut to pay for the findings. One cut of section 5 was changed
(cut 4 no longer touches M4 and M5 of the E3 measure) and one was replaced (the note of E1 s3 t4 is now a rule of the
gate; the prune of E2 is cut together with its hold). 0.75 h is left outside the reserve.
