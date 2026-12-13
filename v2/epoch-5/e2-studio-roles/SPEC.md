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
