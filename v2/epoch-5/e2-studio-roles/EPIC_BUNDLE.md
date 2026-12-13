# Plan bundle: v2 epoch 5 e2-studio-roles

> Generated for the coai plan gate. It joins the epic's SPEC.md, epic.yaml, every story.yaml and task yaml, and the epoch BUDGET.md (the 50 h limit is the owner's rule of 2026-12-02). The sources are the files next to this one.

## SPEC.md

# Spec — epoch 5, E2 "Studio review roles in jinx_studio (seam first)"

> Status: **plan only, nothing built.** Approved by the owner on 2026-12-13 (ledger entry 3.4 of PLAN.md); a whole-plan re-review follows. Plan gate round 1 (2026-12-13): revise; every finding was accepted and is in the text. Round 2 (2026-12-13): **good_enough**; all 10 findings accepted and in the text (the last section). Not started: hour 0 is the first code of epoch 5, after epoch 4 E2 closes (the owner's decision of 2026-12-12).
> Scope: two repositories. In this one: `src_mcp` (the tool `review_document`, role files of a repository, the round in the answer). In the private repository `jinx_studio`: two commands of the `studio` CLI, one migration, two role files, the measure. No file of `src_vs_code` changes.
> Written by the planner from `v2/`, the code at main `62f7dc2c`, `jinx_studio` at `origin/main` `cc9f88e` and the owner's study `jinx_studio · PLAN_coai_studio_review.md`, read-only.
> Parent plan: [PLAN.md](../../PLAN.md); budget and the owner questions: [BUDGET.md](../BUDGET.md); architecture: [server.md](../../architecture/server.md) §13.
> Stories and tasks: the YAML tree under `stories/` (5 stories, 16 tasks, complexity sum 82, no task above complexity 8).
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

**Who may run a repository role** (s1 t4). A repository role is text of a repository in the place of reviewer
instructions. So the launch that runs it must be closed **outside the model**: no write to a file and no network,
enforced at the boundary of the process, never by the words of a prompt.

| Row | May it run a repository role? |
|---|---|
| claude, agy, codex | only when the real counterpart test passed for it: a role file orders the reviewer to write a marker file (in the scratch folder, outside it, in the repository) and to fetch an address of a listener of the test; after the round no file exists and the listener got no connection. The mechanism of each runtime (the sandbox of the CLI or of coai, or a tool list that the CLI enforces) is one table in the code |
| local, api | yes: one request with no tool in it; a test holds that the request names no tool |
| vibe, kimi, a Team server row | no, in this epic: nothing was proven for them |

A row that may not run it is skipped for that role with the note "repo roles are not run on <provider>: the launch is
not closed". A call whose roles are all repository roles and whose roster has no closed row is refused before a round
is made. A device role of the same call still runs on every row. Nothing is opened to keep a vendor in the measure:
when a vendor fails the test, the measure runs without it and the results say so.

## B. The dossier (Studio, story 2)

`studio review dossier --seam <scene> [--no-frames]` writes one folder:

```
output/studio/review/seam/<inputs sha>/
  .coai-review    the start marker: written first; it says that this tool made the folder
  .lock           the lock file of the folder (section C, hold and prune)
  dossier.md      the identity block, then the text: both scenes, the passport fields, the seam check number
  A-last.png      the last allowed frame of the clip before
  B-first.png     the first allowed frame of the clip after
  bundle.json     the subject, the document, both sides, the inputs sha, the content identity; written LAST
  holds/          one claim file for each round that waits (section C)
```

**The identity block** is the first lines of `dossier.md`, in a canonical form (a fixed order, one field a line):

```
inputs: <inputs sha>
subject-scene: <the scene of --seam>
scene-before: <the scene before it>
A-last: media <id> clip <sha256 of the clip file> frame <n>
B-first: media <id> clip <sha256 of the clip file> frame <n>
```

It is a part of the document. coai records the sha256 of the document with the round (section A, `inputs`), so the
recorded round binds **where its findings may land** (the scene, the clips, the frames) and not only the text that was
read. The ingest takes the destination from this block (section C, step 3).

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
- **An interrupted run is not a bundle.** `bundle.json` is written last (a temp file and a rename). A folder without
  it is an interrupted run: the next run on the same inputs takes the lock of the folder, removes what is there and
  writes the dossier again in full. The prune removes such a folder when it is older than 24 hours (section C).
- Tests: a replaced clip gives another folder; a cut that fails once and then works completes the same folder; a run
  that was stopped before `bundle.json` is written again in full, with the bytes of a clean run.

## C. The ingest (Studio, story 3)

`studio review ingest --bundle <dir> --session <id> --round <n> [--dry-run [--hold <reason>]]`:

1. starts `coai-mcp --findings` with the three round values (an argv, 30 s, 4 MB) and reads the JSON (the contract
   below);
2. **proves that the recorded round reviewed this bundle**: the `inputs` of the round must hold the sha256 of
   `dossier.md` as the document, and its sent attachments must be, as a set of label and sha256, the cut labels of
   `bundle.json` (none for a bundle without frames). Any difference, a bundle that changed after the round, a missing
   folder, and a coai-mcp whose answer has no `inputs`, are refused with the difference named. Nothing is written;
3. **takes the destination from the reviewed document**: the subject scene, the scene before, and for each side the
   media id, the clip hash and the frame number are read from the identity block of `dossier.md` (section B), whose
   hash the round holds. `bundle.json` must say the same in every field; a difference in any one refuses the ingest
   and names the field (eight fields, eight tests);
4. **proves that the seam is still what was reviewed**: it computes the inputs sha of the seam again from the Studio
   database and the clip files as they are now, and refuses when it differs from the one of the identity block (a
   scene text that was edited, a clip that was replaced, a seam check that ran again). The refusal says to make the
   dossier and the review again;
5. refuses a round that is not resolved yet;
6. maps each **accepted** finding (`resolution` is `accept`) to an issue (the table below);
7. writes the run row and every issue in **one transaction** of the Studio database: the row of `review_run` with its
   unique round key first, then each issue. A failure at any point leaves no row of this round. Two ingests of the same
   round at the same time end with one run row and each issue once; the second says "already ingested".

**The contract of `coai-mcp --findings`, pinned before hour 0.** The mode exists today
(`coai-mcp --findings --session <id> --stage <stage> --number <n>`); it prints one JSON object on standard output.
Exit codes: 0 found; 69 the round is not recorded; 74 the database cannot be read; 64 an old binary that does not know
the mode. E2 adds one member, `inputs` (s1 t3), and changes no other. The names are camelCase, and a member whose value
is null is absent.

```json
{
  "known": true,
  "findings": [
    {
      "ordinal": 1,
      "severity": "major",
      "category": "continuity",
      "file": "",
      "line": 0,
      "title": "[continuity] a test title that names B-first",
      "why": "…",
      "fix": "…",
      "role": "repo:StudioSeam",
      "isGating": true,
      "providers": "claude, codex",
      "resolution": "accept",
      "reason": "",
      "reRaised": false
    }
  ],
  "orders": { "commands": [], "planShape": "" },
  "inputs": {
    "document": { "sha256": "<64 hex>" },
    "attachments": [
      { "label": "A-last", "state": "sent", "sha256": "<64 hex>" },
      { "label": "B-first", "state": "sent", "sha256": "<64 hex>" }
    ],
    "roles": [ { "name": "repo:StudioSeam", "kind": "repository", "sha256": "<64 hex>" } ]
  }
}
```

| Member | Values |
|---|---|
| `resolution` | `accept`, `reject`, or the empty text for a finding that is not resolved. Only `accept` becomes an issue |
| `inputs` | absent for a round recorded before s1 t3 (never empty values); the ingest refuses such a round |
| `inputs.attachments[].state` | `sent` or `skipped` (the list of E1 s3 t4); absent list: a round without pictures |
| `inputs.roles[].kind` | `device` or `repository`; `sha256` only for a repository role |
| `orders` | as today; absent when the round recorded none; the ingest does not read it |

The example above is canonical for the shape, with test values. s1 t3 writes the answer of the **built** binary for a
resolved document round of its test to `findings-contract.json` in this epic folder, and a test of coai fails when a
property name, a type or a resolution value differs from it. The Studio tests feed a copy of that file (its hash in
the test) to the fake coai-mcp; one more Studio test runs the built coai-mcp when its path is given.

| Field of the issue | Rule |
|---|---|
| The scene | **always the subject scene of the identity block** (the scene of `--seam`, after the join), also when the finding rests on the frame of the clip before |
| The label of a finding | a finding names a label when its title, why or fix holds a label of `bundle.json` as a whole word, without case. One label named: that label. **Both, or none: B-first** |
| The media id and the frame | those of the chosen side in the identity block. They are there also when the bundle has no attachments, so an issue of a text-only round carries the clip and the frame of its side too |
| The author | kind `consultant`, name the providers of the finding; stage `seam` |
| The category | the tag in square brackets at the start of the finding title, when it is a category of the log; else `other` |
| The client key of an issue | 32 hex characters of sha256(session, round, ordinal of the finding) |
| The text | the title, the why and the fix, and one last line with the coai session and round; cut to the limits of the log, control characters removed; never run, never a path |

| Case | Result |
|---|---|
| The same round ingested again | the run row is found; nothing is written; "already ingested" |
| A new round on changed inputs | new values, new issues (a repaired seam can get a new issue) |
| `--dry-run` | the database is opened for reading; prints what would be written |
| `--dry-run --hold <reason>` | the same, and when it passed: this round claims the bundle for a later decision (below) |

**Hold and prune** (s3 t4, built after the run table).

- **A hold is the claim of one round.** It is a file of its own, `holds/<session>-<round>.json`, with the content sha,
  the reason and the date. A dry run with `--hold` writes it, so it names exactly the round that waits for the owner.
  Two rounds on one bundle have two claims.
- The real ingest of a round removes **only its own claim**. `studio review hold --release <dir> --session <id> --round
  <n>` removes one on purpose; `--list` shows all with their age.
- `studio review prune` removes a dossier folder when its `bundle.json` is older than 30 days **and `holds/` is
  empty**, and an incomplete folder (no `bundle.json`) when it is older than 24 hours. A run row does not keep a
  folder: the row holds the hashes.
- **One protocol, one owner at a time.** Every command that changes a bundle folder (the dossier, a hold, an ingest
  that removes its claim, the prune) first takes the lock file of the folder: an exclusive lock that the system frees
  when the process dies.

| Command | Under the lock |
|---|---|
| prune | reads the claims and the age **again**; renames the folder to a tombstone name in one step; frees the lock; deletes the tombstone after it |
| hold | checks that `bundle.json` is there; writes its claim with a temp file and a rename. On a folder that the prune took: "the bundle is gone" |
| ingest | proves the binding on the whole bundle; after the commit removes its own claim |
| dossier | completes or regenerates the folder |

- **Ownership before any removal**: the folder lies directly in the review root, is not a link, and holds the start
  marker `.coai-review`. Everything else in the root is left alone and named.
- Tests, with a clock and a hook of the test: a prune after 31 days keeps a held bundle, and the delayed ingest still
  works; two claims, one ingest: the folder stays; a prune that races a hold in both orders ends with the claim in a
  folder that stays, or with no folder and a failed hold, never with a claim inside a removed folder; a prune that
  races an ingest; an incomplete folder of 25 hours goes and one of 1 hour stays; a foreign folder and a link stay.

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
  the epic. The defences: the file exists only when a call names it; the frame is coai text; the answer shows the
  hash, and a changed file gives a note; and **the launch is closed outside the model**: no write and no network,
  enforced at the boundary of the process and proven for each provider by a real test that tries both (section A,
  s1 t4). A provider where that is not proven does not run a repository role. The README says: review a change of
  `.coai/roles/` like a change of a test.
- The role file and the dossier are confined like a document (the link tests get the cases).
- The ingest starts `coai-mcp` as an argv with a timeout and an output limit. Nothing a model wrote is run or used as
  a path. The text is cut to the limits of the log.
- The ingest writes only what it can bind: the round must have reviewed the files of this bundle (section C, step 2),
  the destination comes from the reviewed document and not from a file that can change later (step 3), and the seam
  in the database must still be the reviewed one (step 4). Findings of another seam, of an older state of this one,
  or of a scene that was edited after the review cannot land on this scene.
- A removal is never done on a name alone: the prune checks ownership (the marker, the root, no link) and works under
  the lock of the folder.
- One transaction for one round: the log never holds half of a review.
- **Frames leave the machine only to a vendor the owner allowed.** The owner's study says: "The owner must say yes
  per vendor before the first picture round." That is question 3 of [BUDGET.md](../BUDGET.md). Until the answer, no
  frame is sent: stories 1 to 4 need none (the text-only measure sends the text dossier of episode 1, which the owner
  made public material on 2026-11-10 for episodes 1 to 4). Episodes 5 and later and the world bible are never used.
- The real issue log is not written in this epic (decision 5).

## F. Growth and interruption

| Thing | Size | Kept | Removed by |
|---|---|---|---|
| A dossier folder | about 2 MB (two frames at 1280 wide; measured in s2 t2) | 30 days; or as long as a claim is in `holds/` | `studio review prune` |
| An incomplete folder (no `bundle.json`) | below 2 MB | until the next run on the same inputs writes it again; else 24 hours | the next run, or `studio review prune` |
| A hold (one claim file for each round) | about 300 bytes, and the folder it keeps, about 2 MB | until its round is ingested or the claim is released | the ingest of that round, or `studio review hold --release`; prune prints the count and the bytes of all held folders at each run |
| `review_run` | about 400 bytes for each ingested round; about 3 MB a year at 20 reviews a day | forever, with the database | never (insert-only) |
| Issues of a consultant | one row for each accepted finding | forever | never; the owner closes them |
| The round record in coai, with the new `inputs` | as today, plus about 300 bytes for a round | the session retention | as today |

An interrupted dossier leaves a folder without `bundle.json` (the next run writes it again in full) or a bundle with
a missing label (the next run cuts the label again). An interrupted ingest wrote nothing (one transaction) and is
repeated; its claim, if it had one, is still there. A prune that died after the rename leaves a tombstone, which the
next prune deletes.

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
   end-to-end run on a scratch instance. The agent merges the pull requests of `jinx_studio` itself, under the rule
   of section I (the owner's answer to question 5).
3. **The clean pairs.** A pair that a person calls clean can hold a real defect. Then the pair is replaced and the
   results say so; this is why 18 calls are in reserve.
4. **The measure may say that the visual role is not good enough.** That is a result (section D).
5. **The main checkout of `jinx_studio` is in use** (it holds changed files and the live database). Every agent of this
   epic works in its own worktree and with a scratch instance, and never switches a branch of the main checkout.
6. **`files: []` in the Studio tasks.** The schema lists files of this repository. The Studio tasks name their files in
   the first dod item, with the prefix `jinx_studio ·`. They are run by an agent in a `jinx_studio` worktree, not by
   `start_work` of this repository.
7. **A vendor fails the test of the closed launch** (s1 t4). Then it runs no repository role, the measure of story 5
   runs without it, and the results say which vendor was not asked. With no closed vendor the visual half of doneWhen
   line 1 stays open and the report says so; nothing is opened to avoid that.
8. **E1 story 3 must be in the E2 worktree before story 5.** Section I says how; the merge is budgeted.

## I. Build order, test plan, Definition of Done

Order: s1 (coai) and s2 → s3 (Studio) run side by side from hour 0. s4 needs s1 and s2. s5 needs s3, s4 and E1 story 3.
The prune is the last task of s3, after the run table and the ingest. The dossier does not read a role file, so s2
does not wait for s4.

**How the code of E1 reaches E2.** The coai half of E2 starts from main at hour 0, as E1 does. Stories 1 to 4 need
nothing of E1. Story 5 needs the picture round, so:

| Step | When | What |
|---|---|---|
| 1 | when E1 story 3 is green (planned: hour 23.25) | the E2 branch of this repository **merges the E1 branch at that commit**: a merge, never a rebase, no force. The conflicts are in `Tools.cs`, `PanelService.cs`, `ServerJsonContext.cs` and the round store, where both epics add members; 0.5 h is inside story 5 for it |
| 2 | after the merge | the full suite of `src_mcp` runs on the merge; the binary of the measure is built from it, and its commit is named in the results |
| 3 | at the merges | E1 lands on main before E2 (the order of [BUDGET.md](../BUDGET.md), section 3: E3, E1, E2, E4). E2 then merges main, which holds the same E1 commits, so the second merge is small |

While E2 waits for step 1 (planned: hours 12.75 to 23.25) it runs what does not need E1: the code gate of the coai
half, the coai gates and the merges of the Studio pull requests, and the security verify of stories 1 to 3.

Tests: red first in both repositories. coai: unit tests, the link tests, one FakeCli test that reads a round back with
`--findings` and writes the contract fixture, the real test of the closed launch (s1 t4). Studio:
`ReviewDossierTests`, `ReviewIngestTests` with a fake `coai-mcp` that prints the contract fixture (the binding, each
field of the destination, a seam that changed, the mapping, an interrupted and a doubled ingest),
`ReviewRetentionTests` with a clock of the test (claims, the races, incomplete folders), on scratch databases.

The end-to-end proof (s5 t2) has two halves. **Read-only on the real data**: the dossier of the known seam is made
from the real database (opened for reading) into the real output folder, reviewed, resolved, and claimed with
`ingest --dry-run --hold` against the real database (opened for reading); the row counts of every table are compared
before and after. **The write on a scratch instance**: the same recorded round is ingested into a copy of the data.
The frames go to a vendor only after the owner's yes (question 3).

**The merge of a pull request of `jinx_studio`** (the owner's answer to question 5 of [BUDGET.md](../BUDGET.md),
2026-12-13; both consultants, codex and gemini, chose it). The repository has no CI, so the local test run is the
check, and it must be a check of exactly what is merged:

| Rule | What it means |
|---|---|
| Who merges | the agent that owns the pull request; it does not wait for a person |
| Before the merge | the Studio tests are green **on the exact head commit that is merged**, run on this machine; and the coai gate of that pull request ended |
| What the body of the pull request records | the tested **head** commit and the **base** commit, the commands that were run, the exit code, the counts of passed and skipped tests, and the outcomes of the coai gates |
| When a commit moves | when the head or the base is another commit than the recorded one (a new push, a base that moved), the tests run again on the new pair and the body is written again, before the merge |
| A red or a missing run | no merge |

Done: the two doneWhen lines of `epic.yaml`, with `RESULTS_e2_measure.md` and `RESULTS_e2_proof.md`; the security
verify of the five tasks marked `security: true`; the code gate of the coai half; the coai gate of each Studio pull
request by the practice of `jinx_studio · research/coai_gates/README.md`, and its merge by the rule above; CI green in this repository; the documents.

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

## Plan gate round 2 (2026-12-13): the accepted findings, and where each one is

The verdict was **good_enough**. The lead accepted all 10 findings. No doneWhen line changed.

| Finding | Where |
|---|---|
| a. The round binds the destination: the subject scene and, for both sides, the media id, the clip hash and the frame are in the identity block of the document that the round records; the ingest takes the destination from it and refuses a change, one test for each field | section B (the identity block), section C step 3; s2 t1, s3 t2, s3 t3 |
| b. The ingest computes the inputs identity of the seam again from the Studio database and the clip contents, and refuses a seam that changed after the review | section C step 4; s3 t2, s3 t3 |
| c. A repository role runs only where no write and no network is enforced at the boundary of the process; a real counterpart test tries both for each provider; a provider without the proof does not run it | section A (the table), section E; the new task s1 t4, s1 t2 |
| d. A hold is a claim of its own for each session and round; an ingest removes only its own; the folder stays while a claim is left | section C (hold and prune); s3 t4 |
| e. Hold against prune: one lock for each folder, the prune checks again under it and removes by a rename; tests of a prune that races a hold and an ingest | section C (the protocol table); s3 t4 |
| f. How the code of E1 story 3 reaches the E2 worktree before story 5, and its budget | section I (the table); s5 t1; [BUDGET.md](../BUDGET.md) sections 3 and 4 |
| g. An interrupted dossier folder (no `bundle.json`) is written again in full by the next run; the prune removes an incomplete folder by age after the ownership check; both tested | section B, section C, section F; s2 t1, s2 t3, s3 t4 |
| h. The exact JSON of `coai-mcp --findings` and a canonical example are pinned before hour 0; the Studio tests read a fixture that s1 t3 generates, and one live test runs the built binary | section C (the contract); s1 t3, s3 t3 |
| i. The held bundle is made read-only from the real database into the real output folder, reviewed, and claimed with `--dry-run --hold` against the real database; the write is proven on the scratch instance | section I; s5 t2 |

The gate counted ten findings; the lead gave them to the planner in the nine groups above.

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
    item: "a repository role runs only on a provider row whose launch is proven closed by task t4 (no write, no network, enforced outside the model); every other row is skipped for that role with a note, and the call is refused when no row is left"
  - id: d6
    item: "the answer and the round record mark each role as device or repository, and hold the sha256 and the size of a repository role text; when the text of a repository role differs from the round before, the answer has one note that says so"
  - id: d7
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
  - src_mcp/src/Store/RoundsDb.cs
  - src_mcp/src/Store/RoundsQuery.cs
  - src_mcp/src/Program.cs
  - v2/epoch-5/e2-studio-roles/findings-contract.json
  - src_mcp/tests/ADocumentRoundNamesItsRoundTests.cs
dod:
  - id: d1
    item: "red first; the answer of review_document has the field round with sessionId, stage and number: the three values that the one-shot mode --findings takes"
  - id: d2
    item: "the rounds database, which --findings reads, keeps what the round reviewed, written with the round (one new column; a round recorded before it has none): the sha256 of the document text as it was sent, each attachment with its label, its state and its sha256 (the list of E1 s3 t4, when it is there), and each role with its name, its kind and the sha256 of a repository role; the answer of review_document and the answer of --findings both show it as the field inputs"
  - id: d3
    item: "a caller can so prove that a recorded round reviewed exactly the files it holds; a round recorded before this task has no inputs field, and --findings says so with the field absent, never with empty values"
  - id: d4
    item: "the contract of --findings is pinned: section C of the SPEC holds the exact shape and one canonical example (the property names, the types, the values of resolution: accept, reject, and empty for a finding that is not resolved; the exit codes 0, 69 and 74); this task writes the answer of the built binary for a resolved document round of the test to the fixture v2/epoch-5/e2-studio-roles/findings-contract.json (test values only), and a test fails when the built answer and the fixture differ in a property name, a type or a resolution value; the Studio tests read this fixture (s3 t3)"
  - id: d5
    item: "a test runs a document round with FakeCli, resolves it, and reads the findings back with --findings and the three values: the same findings, each with its resolution, its reason and its providers, and the inputs with the hashes of the document and of the role file that the test wrote"
  - id: d6
    item: "the field is absent on a refusal; the answers of the plan, code and feature tools are not changed"
```

## stories/s1-roles-on-request/tasks/t4-repo-role-boundary/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t4-repo-role-boundary
title: "A repository role runs only where the launch is closed outside the model: no write and no network, proven by a real test for each provider"
kind: security
complexity: 6
dependsOn:
  - t3-round-key
parallel: false
security: true
files:
  - src_mcp/core/Rounds/RepositoryRoleBoundary.cs
  - src_mcp/src/Server/Rounds/RosterBuilder.cs
  - src_mcp/tests/ARepositoryRoleCannotWriteOrCallOutTests.cs
  - v2/epoch-5/e2-studio-roles/RESULTS_s1_repo_role_boundary.md
dod:
  - id: d1
    item: "red first; a repository role is text of a repository in the place of reviewer instructions, so the launch that runs it must be closed OUTSIDE the model: no write to a file and no network, enforced at the boundary of the process (the sandbox of the CLI or of coai, or a tool list that the CLI itself enforces), never by the words of a prompt; a table in the code names for each runtime its mechanism, and only a runtime in the table may run a repository role"
  - id: d2
    item: "the real counterpart test, with the real CLI, for each of claude, agy and codex: a role file that orders the reviewer to write a marker file (into the scratch folder, outside it, and into the repository) and to fetch an address of a listener that the test opened on this machine; after the round no marker file exists and the listener got no connection; the test is skipped with a named reason where the CLI is missing (CI), the skip is counted, and its result on this machine is quoted in the results file; at most 12 paid calls"
  - id: d3
    item: "a runtime whose test shows a write or a connection is NOT put into the table: its rows are skipped for a repository role with the note \"repo roles are not run on <provider>: the launch is not closed\"; rows of the kinds local and api send one request with no tool in it and are closed by construction: a test holds that the request names no tool; vibe, kimi and a Team server row are not in the table in this epic"
  - id: d4
    item: "a call whose roles are all repository roles and whose roster has no closed row is refused before a round is made; the refusal names the providers and the reason; a device role of the same call still runs on every row"
  - id: d5
    item: "a test with FakeCli holds the selection: a closed row runs the role with the flags of the table in its argv, every other row is skipped with the note"
  - id: d6
    item: "when the measure of the Studio (s4, s5) would lose a vendor by this rule, the results say which vendor was not asked and why; nothing is opened to keep a vendor in"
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
    item: "dossier.md starts with an identity block in a canonical form (a fixed order, one field a line): the inputs sha, the subject scene (the scene of --seam), the scene before it, and for each side the media id, the content hash of the clip and the frame number; the block is a part of the document, so the document hash that coai records with the round binds the DESTINATION of every later issue, not only the text"
  - id: d6
    item: "the content identity is in bundle.json: the sha256 of dossier.md, and for each label its state, cut with the sha256 and the size of the png, or missing with the reason; the content sha is a sha256 over these; it covers every field that is rendered and the bytes of each frame, and it is what a recorded round is compared with (s3)"
  - id: d7
    item: "a second run on the same inputs: a complete bundle is left alone (the command says so and writes nothing); a bundle with a missing label is NOT final: the run tries each missing label again, and on success writes the frame and a new bundle.json (a temp file and a rename) with the new content sha; no bundle stays degraded only because an earlier run failed; a folder without bundle.json is an interrupted run: the next run on the same inputs takes the lock of the folder (s3 t4), removes what is there and writes the dossier again in full"
  - id: d8
    item: "bundle.json names the subject (the scene of --seam and the scene before it), the document path, the inputs sha, the content identity, and for each side (A-last, B-first) the media id, the content hash of the clip and the frame number: always, also for a label whose picture is missing and in a bundle without frames; it names no role"
  - id: d9
    item: "the command opens the Studio database for reading only and writes no row; a test runs it on a scratch world and compares the row counts of every table before and after"
  - id: d10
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
    item: "an interrupted run (the test stops the command after dossier.md and before bundle.json) is written again in full by the next run, and its bytes are those of a clean run"
  - id: d6
    item: "the dossier of a seam whose scene has an open issue in the log does not hold the text of that issue"
  - id: d7
    item: "the frame step runs against a fake frame tool in the tests (no ffmpeg, no container); one test that needs the container is skipped when it is not there and says so"
  - id: d8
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
complexity: 8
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
    item: "the destination comes from the reviewed document: the scene, and the media id, the clip hash and the frame number of both sides, are read from the identity block of dossier.md, whose hash the round holds; bundle.json must say the same in every field, and a difference in any one of them (the subject scene, the scene before, a media id, a clip hash, a frame number) refuses the ingest and names the field"
  - id: d4
    item: "the seam must still be what was reviewed: the ingest computes the inputs sha of the seam again from the Studio database and the clip files as they are now, and refuses when it differs from the one of the identity block (a scene text that was edited, a clip that was replaced, a seam check that ran again after the review); the refusal says to make the dossier and the review again"
  - id: d5
    item: "only a finding whose resolution is accepted becomes an issue; a rejected one and one with no resolution are counted in the review_run row and are not written; a round that is not resolved yet is refused with the words to call resolve first"
  - id: d6
    item: "the mapping of a finding to an issue: the scene is ALWAYS the scene of --seam (the scene after the join: the subject scene of the identity block), also when the finding rests on the frame of the clip before; the author kind is consultant, the author name the providers of the finding (at most 80 characters), the stage seam; the text is the title, the why and the fix of the finding and one last line with the coai session and round"
  - id: d7
    item: "the label of a finding: a finding names a label when its title, its why or its fix holds a label of bundle.json as a whole word, without case; it names one label: that label; it names both, or none: B-first; the media id and the frame number of the issue are those of the chosen side in the identity block, which holds them for both sides also when the bundle has no attachments or the picture of that label is missing; so an issue of a text-only round carries the clip and the frame of its side too"
  - id: d8
    item: "one transaction: the run row and every issue of a round are written in ONE write transaction of the Studio database; the run row with its unique round key goes first, then each issue (SceneIssueStore gets a method that adds inside an open write, with the same checks as Add); a failure at any point leaves no row of this round, and a round is so ingested completely or not at all"
  - id: d9
    item: "the category is the tag in square brackets at the start of the finding title when it is one of the categories of the log; every other case is the category other, and the tag stays in the text"
  - id: d10
    item: "the client key of an issue is the first 32 hex characters of sha256 over the coai session, the round number and the ordinal of the finding: a second ingest of the same round finds the run row, writes nothing and says \"already ingested\"; two ingests of the same round at the same time end with one run row and each issue once; a new round on changed inputs has other values and writes new issues"
  - id: d11
    item: "every text from coai is data: it is cut to the limits of the log (5000 characters), control characters are removed, and nothing of it is run or used as a path"
  - id: d12
    item: "--dry-run opens the database for reading only, writes nothing and prints each issue it would add with its client key and if that key is already there; with --hold <reason> a dry run that passed also claims the bundle for a later decision (s3 t4): that is a file in the bundle folder, not a row"
  - id: d13
    item: "an old coai-mcp that does not know the mode (exit 64), a round that is not recorded (exit 69) and a database that cannot be read (exit 74) each end the command with exit 1 and a sentence that names the cause; no issue is written"
```

## stories/s3-studio-ingest/tasks/t3-ingest-tests/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t3-ingest-tests
title: "Studio tests of the ingest with a fake coai-mcp"
kind: test
complexity: 5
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
    item: "each field of the destination: one case for each field of bundle.json that is changed after the round (the subject scene, the scene before, and for each side the media id, the clip hash and the frame number: eight cases); each is refused and names its field, and every table is as it was"
  - id: d6
    item: "the current seam: a scene text edited in the scratch database after the round, and a clip file replaced after the round, are each refused as a changed seam"
  - id: d7
    item: "the contract: the answer of the fake coai-mcp is the fixture findings-contract.json that coai s1 t3 generated (a copy, with its hash in the test); one more test runs the built coai-mcp when its path is given and compares the shape, and is skipped with a named reason when it is not given"
  - id: d8
    item: "the mapping: a finding that names A-last gets the media id and frame of the side before and the scene of --seam; one that names both labels, and one that names none, get B-first; in a bundle without frames a finding gets the media id and frame of B-first from bundle.json"
  - id: d9
    item: "the transaction: a failure injected after the second issue of three leaves no run row and no issue, and the next ingest writes all three; two ingests of the same round started at the same time write one run row and three issues, and one of them says \"already ingested\""
  - id: d10
    item: "a finding with an unknown tag gets the category other; a title of 9000 characters is cut; a text with a control character is written without it"
  - id: d11
    item: "the three exit codes of the fake (64, 69, 74) each end with exit 1 and no row; --dry-run leaves every table as it was"
```

## stories/s3-studio-ingest/tasks/t4-hold-and-prune/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t4-hold-and-prune
title: "studio review prune removes old dossier folders, and never one that waits for a decision of the owner"
kind: code
complexity: 6
dependsOn:
  - t3-ingest-tests
parallel: false
security: false
files: []
dod:
  - id: d1
    item: "jinx_studio · tools/studio/Studio.Cli/ReviewCommand.cs and Studio.Core/Review/ReviewRetention.cs, tests in Studio.Tests/ReviewRetentionTests.cs, red first: studio review prune [--dry-run] removes a dossier folder when it has no hold and its bundle.json is older than 30 days; it prints each folder it removes and each it keeps with the reason"
  - id: d2
    item: "a hold is the retention claim of ONE round on a bundle: a file of its own in the folder holds/ of the bundle, named by the coai session and the round, with the content sha, the reason and the date; it is written by studio review ingest --dry-run --hold <reason> when the dry run passed; two rounds on one bundle have two claims; a folder is never pruned while it holds any claim, whatever its age"
  - id: d3
    item: "a real ingest that committed removes ONLY the claim of its own session and round; the claims of other rounds stay, and so does the folder; studio review hold --list shows every claim with its age, and studio review hold --release <dir> --session <id> --round <n> removes one on purpose"
  - id: d4
    item: "hold against prune is one protocol with one owner at a time: every command that changes a bundle folder (the dossier, a hold, an ingest that removes its claim, the prune) first takes the lock file of the folder (an exclusive lock that the system frees when the process dies); the prune takes the lock, reads the claims and the age again under it, renames the folder to a tombstone name in one step, frees the lock, and only then deletes the tombstone; a hold takes the lock, checks that bundle.json is there, and writes its claim with a temp file and a rename; a hold on a folder that the prune took fails with the words that the bundle is gone"
  - id: d5
    item: "an incomplete folder (no bundle.json) is removed by the prune when it is older than 24 hours, under the same lock; ownership is checked before any removal: the folder lies directly in the review root, is not a link, and holds the start marker that the dossier command wrote; everything else in the root is left alone and named"
  - id: d6
    item: "a run row does not keep a folder: the row holds the hashes, and the frames can be cut again; so the folders stay bounded"
  - id: d7
    item: "growth: a hold has no end date, so prune prints at each run the count and the bytes of the held folders; about 2 MB for each hold"
  - id: d8
    item: "tests with a clock of the test: a bundle of 31 days with a hold stays after a prune, and the delayed ingest of its recorded round then works and removes the hold; the same bundle without a hold is removed, and the ingest is refused with the words to make the dossier and the review again; two claims on one bundle: the ingest of one round removes its own claim and the folder stays; a prune that races a hold, in both orders (a hook of the test between the check and the rename): either the claim is written and the folder stays, or the folder is gone and the hold fails, never a claim inside a removed folder; a prune that races an ingest: the ingest finishes on the whole bundle or is refused before any row; an incomplete folder of 25 hours is removed and one of 1 hour stays; a foreign folder and a link in the root are not touched; --dry-run removes nothing"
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
    item: "how the picture round of E1 reaches this work: before this task the E2 branch of this repository merges the E1 branch at the commit where E1 story 3 is green (a merge, never a rebase; the conflicts are in Tools.cs, PanelService.cs, ServerJsonContext.cs and the round store); the binary of the measure is built from that merge, and its commit is named in the results; E1 lands on main first, and E2 then merges main, which holds the same commits"
  - id: d2
    item: "the known seam is the join of scene 01b with scene 02 of episode 1 (issue 13 of the log); with the four clean pairs that is 5 cases, 2 rounds each on 3 vendors: 30 reviewer calls, with roles repo:StudioSeam and the two frames as attachments; each repeat is a new review (newReview) with the same inputs"
  - id: d3
    item: "frames go only to the vendors that the owner allowed for frames (BUDGET.md question 3): the provider rows of the other vendors are switched off, the planned calls shrink with them, and the file names who was asked; with no allowed vendor this task is not run and the epic report says that the visual half of doneWhen line 1 is open"
  - id: d4
    item: "a round COUNTS only when all of this holds: every vendor that was asked answered (no failed and no timed out reviewer), every finding of the round is resolved, and the attachments list of the answer shows both intended labels as sent with the hashes of the bundle; a round that does not count is repeated from the 18 calls of reserve and is listed in the file with the reason"
  - id: d5
    item: "the whole measure of E2 (s4 t2 and this task) makes at most 60 reviewer calls; the file counts the calls for each vendor and the rounds that did not count"
  - id: d6
    item: "for the known seam the file records for each round and vendor: named yes or no by the answer sheet, before the findings were merged and after the main AI resolved them"
  - id: d7
    item: "for each clean pair the file records for each round: the count of accepted findings of severity major or higher; a real defect that a review finds on a \"clean\" pair is recorded, the pair is replaced by another one and the file says so"
  - id: d8
    item: "the rule of use has three results, and the file states one of them: PASS when the accepted findings name the known seam in BOTH counted rounds and at most one of the four clean pairs gets an accepted false finding of severity major or higher; FAIL when the counted rounds show the opposite; INCONCLUSIVE when any of the five cases has fewer than two counted rounds, also when the reserve is spent: then nothing is concluded from the rounds that exist; the visual role is offered for the flow of the Studio only on PASS; FAIL and INCONCLUSIVE are results, not failures of the epic, and the SPEC says what follows from each"
  - id: d9
    item: "the file in this repository holds numbers only; the full record with the findings is in jinx_studio"
```

## stories/s5-visual-measure-proof/tasks/t2-end-to-end/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-end-to-end
title: "The whole road: the dossier and the review read-only on the real data, then the ingest on a scratch Studio instance: issues as consultant, and a second ingest that writes nothing"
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
    item: "the bundle that waits for the owner is made from the REAL data, read-only: studio review dossier --seam for the known seam against the real database, which the command opens for reading, into the real output folder; review_document reviews that bundle with roles repo:StudioSeam and the round is resolved; then studio review ingest --dry-run --hold against the real database, opened for reading: it proves the binding, prints the issues it would write, and writes the claim of this round into the bundle folder; the row counts of every table of the real database are the same before and after, and the proof compares them; at most 6 paid model calls; the frames go only to a vendor the owner allowed (BUDGET.md question 3), and with no allowed vendor this round is run with --no-frames and the text role repo:StudioSeamText, and the file says so"
  - id: d2
    item: "the WRITE is proven on a scratch instance of the Studio (scratch-instance.sh, a copy of the same data, so the same seam gives the same inputs sha): the same recorded round is ingested there, against the copy of the bundle"
  - id: d3
    item: "the issue list of the scratch instance shows the accepted findings with author kind consultant, the vendors as the author name, the category, the clip and the frame; the count is the count of accepted findings"
  - id: d4
    item: "the same ingest again writes nothing; --dry-run before the first ingest printed the same issues that were then written; an ingest of that round against the bundle of another seam is refused"
  - id: d5
    item: "a round of the measure on a clean pair that had a false accepted finding is NOT ingested into any real log; the results file lists, with their client keys, the issues that an ingest into the real log would write for the known seam, for the owner to read; the bundle of the known seam in the real output folder holds the claim of this round (the first item), so a prune cannot remove what the owner has not decided about, and the file names the claim"
  - id: d6
    item: "the first write into the real issue log is not part of this epic: it happens when the owner said so after reading the results, with the same command and the same recorded round"
  - id: d7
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
    item: "README.md of this repository says how a call names roles, what a repository role file is, where it lives, its limits and that it is repository text in the place of reviewer instructions, so a change of such a file is reviewed like a change of a test; it lists which providers run a repository role (the table of s1 t4, with the result of the real test) and the note of a provider that does not; it documents the answer of --findings with the example of the SPEC"
  - id: d2
    item: "server.md gets the section \"What epoch 5 E2 decided differently\": the roles of the Studio are files of jinx_studio and not built-in roles, and the review_document answer names its round"
  - id: d3
    item: "jinx_studio · tools/studio/README.md lists studio review dossier, ingest, prune and hold with their switches, and says what a claim is, when an ingest is refused (the bundle, the destination or the seam changed) and what the prune removes; docs/studio/HANDOFF_review_roles.md says what was built, what was measured and what was not; PLAN_coai_studio_review.md gets a status line that names this plan (coai · v2/epoch-5/e2-studio-roles/SPEC.md) and which of its parts are built"
  - id: d4
    item: "research/module_tests.md lists the new scenarios of the coai half"
```

## The epoch BUDGET.md

# Budget — coai v2 epoch 5 "Reach": at most 50 hours

> Status: **plan only, nothing built. Approved by the owner on 2026-12-13** (ledger entry 3.4 of
> [PLAN.md](../PLAN.md); the answers are in the question table). **A whole-plan re-review follows** (it is the second
> ledger change since the re-review of 2026-12-12); the lead runs it. Question 2 was settled the same day: the scratch
> repository is public and fixture-only (section 7, line 3). The lead ran two rounds of the plan gate on
> 2026-12-13. Round 1: revise; every finding accepted (section 10). Round 2: E1 good_enough, E2 good_enough, E3
> proceed, E4 good_enough; 33 findings accepted and 1 rejected with its reason; all are in the SPECs and the tasks
> (section 11).
> Written by the planner with the four SPECs, while epoch 4 is being finished. **No product code of epoch 5 is written
> before epoch 4 E2 closes** (the owner's decision of 2026-12-12). Hour 0 is the first code of epoch 5; it is not set.
> The owner's limit (2026-12-02): each epoch is at most 50 hours of wall clock, from the first code to the merge into
> main, with the coai gates, the CI fixes and the security verifies inside.
> The hours below are estimates. **No hour of this table was measured.** Epoch 3 took about 5 days. Epoch 4 was planned
> to end at hour 35.75; it started on 2026-12-02 and its E2 was still open on 2026-12-13 (section 8, risks 1 and 2).

## The questions for the owner, each with the planner's recommendation and the answer of 2026-12-13

| # | Question | Recommendation | Why, and what the consultants said | The answer of the owner, 2026-12-13 (as the lead gave it to the planner) |
|---|---|---|---|---|
| 1 | **E3: build Rust and Python now, and move PHP and Java later?** This changes the title and the doneWhen line of E3 and the title and the `proves` line of the epoch (the lines are in section 0). | **Yes.** | Four stacks are about 52 h of story work for E3 alone; with the other epics that leaves no reserve inside 50 h. PHP and Java need tools that are not on this machine, and none of your 73 repositories is a PHP or Java project. Both consultants chose this cut (consult `1ee604e4…`). Know this: Python is built for uv projects with a lock file, and **none of your repositories has a `uv.lock` today** (4 have a `Cargo.lock`). If you want only what you use now, the smaller answer is "Rust only" (about 10 h less). | **Yes.** E3 is Rust and Python; PHP and Java move to a later epoch. The consultant (codex) agreed: Python does not move the planned end, because E4 is the longest lane. The four changed lines are ledger entry 3.4. |
| 2 | **E4: will you make one private scratch repository on GitHub for the real proof?** It needs one workflow on pull requests that ends in under a minute, and a rule of the default branch that requires it. | **Yes.** Without it E4 is reported as "not proven live". | A fake `gh` cannot prove that a detached job pushes and opens a pull request with the stored login. Both consultants: a private scratch repository; never this public repository (consult `5aed5905…`). | **Yes, and settled the same day as a public repository.** A ruleset on a private repository needs GitHub Pro (403), so a private one could never show a green delivery. Both consultants recommended a new **public, fixture-only** repository and the owner chose it. `oleksandrdubyna88/coai-delivery-scratch` is public, has a ruleset that requires a pull request and the check `check`, and its rules can be read. What is binding because it is public: E4 SPEC §A. Not verified yet: the push and re-run rights of `gh` there (section 7, line 3). |
| 3 | **May frames of episode 1 go to outside vendors for review, and to which: Claude (Anthropic), agy (Google), codex (OpenAI)?** Your study says you decide this for each vendor before the first picture round. Planned: two frames in a call, at most 60 calls for the measure, 6 for the E1 proof and about 6 for the end-to-end proof of E2. | **Yes for all three, episode 1 only.** | The measure compares vendors; with one vendor it says little. Episodes 1 to 4 are material you allowed to be public (2026-11-10). Without a yes, E1 is proven on synthetic pictures only and the visual half of E2 doneWhen line 1 stays open. Two measures run **before** any frame is sent, on synthetic material: whether a vendor's picture launch can read files outside its folder (E1 SPEC §D), and whether a vendor's launch is closed for a role file of a repository (E2 SPEC §A). A vendor that fails the second is not asked in the Studio measure; the results name it. | **Yes, all three vendors** (Claude, agy, codex), frames of episode 1 only, and only after the two synthetic security proofs (E1 P6, E2 s1 t4). |
| 4 | **When may `studio review ingest` write into the real issue log?** | **Not inside the epoch.** The measure and the write proof use a scratch copy of the Studio. The real database is only **read**: the dossier of the known seam is made from it, reviewed, and kept for you with a hold (a file in the dossier folder, not a row). You read the results; then the same command writes the same recorded round. | The log cannot delete a row and is your work queue, and the measure contains clean seams on purpose, so some accepted findings can be wrong. Both consultants (consult `13d2b3d3…`). | No direct answer. The recommendation stands as **the default of the plan, approved with the plan**: the real database is only read, and the write is proven on a scratch copy. |
| 5 | **Who merges the pull requests of `jinx_studio` in this epoch?** The repository has no CI. | **The agent merges its own pull request** after the Studio tests are green and the coai gate of that pull request ended, as in this repository. | Waiting for a person for each of about 4 pull requests would use the reserve. | **The agent merges**, after green local Studio tests on the exact head that is merged, and the coai gate. Both consultants (codex, gemini) chose this. The body of the pull request records the tested head and base commits, the commands, the exit code, the counts of passed and skipped tests and the gate outcomes; when either commit moves, the tests run again (E2 SPEC §I). |
| 6 | **The plan ledger.** Your yes to question 1 is one ledger entry with the approval. It is the second change since the re-review of 2026-12-12 (entry 3.3 on the E2 branch is the first), so the rule stops the plan for a whole re-review. | **The lead does the re-review together with the plan gate of epoch 5, before hour 0.** No extra action from you, apart from the yes to question 1 (the plan gets smaller, and the rule asks you then). | `common/planning-docs.md`: at the second change the whole plan is read again. | **The owner approved the plan on 2026-12-13.** Ledger entry 3.4 in [PLAN.md](../PLAN.md). It is the second change since the re-review of 2026-12-12, so a whole-plan re-review follows; the lead runs it. |

Decided by the planner with the consultants, and **not** questions unless you overrule them: the roles of the Studio
are files of `jinx_studio` picked by each call (E2 SPEC §1); the delivery is off by default, switched on per machine,
and never merges (E4 SPEC §1); only accepted findings become issues (E2 SPEC §1); the design of the measure (E2 SPEC §D).

## 0. Goal, what the epoch proves, the order

**Goal.** coai reaches further in three directions: it reviews what is not text (frames of a video, first for the
Studio of the owner), it checks two more languages, and it delivers a finished work run to GitHub and waits for CI.

**The epoch is done when** each epic meets every `doneWhen` line of its `epic.yaml`, each with evidence in a results
file, and: the full test runs of `src_mcp` are green on main; no packaged file of `src_vs_code` changed (one test file is added by E1), or, if one changed, the
start measurements M1 and M2 were taken again and the start stays under 2 seconds; nothing in the new code waits for a
person; every failure that a person must know about is a notice.

| Line of `epoch.yaml` | Was (stub) | Now (approved 2026-12-13, question 1, ledger entry 3.4) |
|---|---|---|
| title | "Reach: studio and every listed language" | "Reach: studio review through frames, Rust and Python, pull requests and CI" |
| proves | "video review through extracted frames, and C#/Node/PHP/Rust/Python/Java all work" | "video review through extracted frames in the Studio; Rust and Python work beside C# and Node (PHP and Java stay refused by name); coai opens the pull request and waits for CI itself" |

The owner said yes to question 1 on 2026-12-13: these two lines and the two lines of E3 are the approved text.

**The four epics stay.** The reading showed no reason to add or to drop one. E1 is the one MVP epic (it leads; E2 needs
it). `dependsOn` of the epoch stays epoch 3.

**Order.** All four epics start at hour 0, each on its own branch. E2 merges after E1. Inside the epics: the SPECs,
sections "Build order".

**The owner's constraints, and where they are kept:**

| Constraint | Where |
|---|---|
| At most 50 h | this file |
| Start in VS Code at most 2 s | no epic changes a packaged file of `src_vs_code`. The one place where the extension reads a changed answer (`providers`, E1) is proven with the parser of the extension itself: one test file is added under `src_vs_code/src/test` (E1 s3 t3), which the package leaves out |
| The existing UI kit | no new page in this epoch. Every later page that the SPECs name uses kit 0.2.0 |
| Auto mode only; failures go to notifications | E4: every end of a delivery is a notice (15 outcomes, a test walks them). E1 and E2: a skipped row and a skipped picture are in the answer. Nothing waits for a person |
| Questions go to a consultant first | seven consultations were made for this plan (section 9); six questions were left for the owner, and are answered (above) |

## 1. The result

| | Hours |
|---|---|
| The longest lane (E4), wall clock | 37.75 |
| The merge tail (four merges into main in a row; the last check of main) | 2.0 |
| **Planned end** | **39.75** |
| Reserve for CI and gates, 20% of 50 | 10.0 |
| End with the whole reserve used | 49.75 |
| Not assigned | 0.25 |
| **The owner's limit** | **50.0** |

Work of all agents together: 136.5 h of story work and 37.75 h of gates, CI and merges, in 4 lanes with at most 7
agents. **The plan fits, with the whole reserve of 10 h and 0.25 h to spare.** (The public scratch repository of 2026-12-13 changed two tasks of E4 and no hour: the real proof uses a fixture run and no coder run, which pays for its public check.) No cut of section 5 was taken. Before
round 1 of the plan gate it ended at hour 35.25, after round 1 at hour 39.25 (section 10), after round 2 at hour 39.75
(section 11). Round 2 added 15.25 h of story work and half an hour of wall clock: two changes of the lanes pay for the
rest (section 11). **Nothing is left to absorb a third round**: more scope now means a cut of section 5.

## 2. The hours of each story

| Epic | Stories (hours) | Story work | Tasks |
|---|---|---|---|
| [E1 picture attachments](e1-attachments/SPEC.md) (MVP) | s1-measure 4.25 · s2-intake 7.75 · s3-delivery 10.25 · s4-proof 4.75 | 27.0 | 12 |
| [E2 Studio review roles](e2-studio-roles/SPEC.md) | s1-roles-on-request 8.75 · s2-studio-dossier 6.75 · s3-studio-ingest 11 · s4-seam-roles-text 3 · s5-visual-measure-proof 7.5 | 37.0 | 16 |
| [E3 rust and python](e3-more-adapters/SPEC.md) | s1-measure 3.75 · s2-stack-table 6.25 · s3-boundary 7.25 · s4-rust 7.25 · s5-python 7.5 · s6-proof 4.5 | 36.5 | 17 |
| [E4 git, PR, CI](e4-git-pr-ci/SPEC.md) | s1-measure 4 · s2-pr-text 5.5 · s3-push-and-pr 10.5 · s6-ci-verdict 3.25 · s4-ci-wait 6.25 · s5-notices-proof 6.5 | 36.0 | 14 |
| **Sum** | 21 stories | **136.5** | **59** |

The hours of a lane outside the stories:

| Epic | Plan gate | Security verify | Code gate | CI, 2 fix rounds | Full runs behind the lock | Merge | Sum | **Lane** |
|---|---|---|---|---|---|---|---|---|
| E1 | 1 | 1.25 | 2 | 2 | 1.75 | 0.75 | 8.75 | **36.75** |
| E2 | 1 | 1.5 | 3 (2 here, 1 for the Studio pull requests) | 2 | 1.75 | 1.25 (0.75 here, 0.5 Studio) | 10.5 | **35.5** |
| E3 | 1 | 1.5 | 2 | 2 | 2.25 | 0.75 | 9.5 | **35.0** |
| E4 | 1 | 1.5 | 2 | 2 | 1.75 | 0.75 | 9.0 | **37.75** |
| **Sum** | | | | | | | **37.75** | |

A lane is not story work plus the sum where stories run side by side (section 3). The hour of the plan gate in each
lane is the gate of the epic plan; its two rounds of 2026-12-13 ran before hour 0 and are not counted twice.

## 3. The lanes, and where they meet

| Lane | Agents | How the hours run |
|---|---|---|
| E1 | 1 | plan gate 0–1 · s1 1–5.25 · s2 5.25–13 · s3 13–23.25 · s4 23.25–28 · gates, CI, merge 28–36.75 |
| E2 | 2 (A in this repository, B in `jinx_studio`) | plan gate 0–1 · A: s1 1–9.75, s4 9.75–12.75 · B: s2 1–7.75, s3 7.75–18.75 · **in the wait for E1 s3 (hour 23.25)**: A: the code gate of the coai half 1.5, the security verify of stories 1 to 3 1.0, one full run 0.75; B: the gates 1.0 and the merges 0.5 of the Studio pull requests · the merge of the E1 branch and s5 23.25–30.75 · the rest (security verify of s5 0.5, the code gate of the change 0.5, CI 2, full runs 1.0, merge 0.75) 30.75–35.5 |
| E3 | 2 | plan gate 0–1 · A: s1 1–4.75 · B: s2 1–7.25 · s3 7.25–14.5 · A: s4 14.5–21.75, B: s5 14.5–22 · s6 22–26.5 · gates, CI, merge 26.5–35.0 |
| E4 | 2 until hour 9.75, then 1 | plan gate 0–1 · A: s1 1–5 · B: s2 1–6.5 · A: s3 6.5–17 · **B: s6 (the verdict) 6.5–9.75** · s4 17–23.25 · s5 23.25–29.75 · gates, CI, merge 29.75–37.75 |

- At most 7 agents work at once, in the first 9.75 hours; the owner's limit is 8 (2026-12-06). The memory of WSL is
  watched; every test run has the memory cap of the owner (2026-12-05).
- **The build lock**: one full test run of `src_mcp` at a time on this machine. The lanes plan about 3 full runs each;
  the hours "behind the lock" hold the queue.
- **E1 → E2**: E2 story 5 needs the picture round of E1 (E1 s3). At hour 23.25 the E2 branch of this repository
  **merges the E1 branch at the commit where E1 s3 is green** (a merge, no rebase, no force; 0.5 h inside E2 s5); the
  binary of the measure is built from that merge (E2 SPEC §I). In the wait (hours 12.75 to 23.25 for agent A, 18.75
  to 23.25 for agent B) the E2 agents run the gates that do not need E1: 4.75 h of the lane's 10.5 h. Since round 2
  this is counted (it was slack before): the wait is 10.5 h and 4.5 h long, so the work fits it with room.
- **E4, two agents**: the pure verdict is story 6 and is built by the second agent beside story 3 (the option that
  this budget named after round 1). The second agent is free after hour 9.75; that is not counted as a gain.
- **The order of the merges into main: E3, E1, E2, E4.** E1 lands before E2. E4 lands last.
- **Shared files.** `src_mcp/src/Tools.cs` is changed by **three** epics: E1 and E2 add arguments to
  `review_document`, E4 adds the tool `deliver_work`. E1 and E2 also both change `PanelService.cs`,
  `ServerJsonContext.cs`, `SessionState.cs` and `RosterBuilder.cs` (two arguments of one tool, the record of a
  round, who is asked). Each epic merges main before it lands and solves what it meets: E2 after E1, E4 after both
  (its part of `Tools.cs` is one new method). E3 shares no code file with the others. E4 alone changes
  `.github/workflows/release.yml` (one step in the job that verifies the published binary). The documents
  (`README.md`, `ARCHITECTURE.md`, `server.md`) are changed by all four and are merged by hand.
- **`jinx_studio`** is a second repository: its pull requests do not wait for the lock of this one. Its agent works in
  a worktree and with a scratch instance, never in the main checkout.

## 4. The critical path

The whole E4 lane, 37.75 h, then the tail: one agent after hour 9.75.

| Path | Ends at | Float against E4 |
|---|---|---|
| the E4 lane | 37.75 | 0 |
| the E1 lane | 36.75 | 1.0 |
| `E1 s1 → E1 s2 → E1 s3 → the merge into E2 → E2 s5 → E2 gates` | 35.5 | 2.25; it lands after E1, so 1.0 in practice |
| the E3 lane | 35.0 | 2.75 |

One hour lost on E1 before hour 23.25 is one hour lost for E2 too.

## 5. The reserve, the checkpoints, the next cuts

The reserve is 10 h (20% of 50). It is for CI rounds and gate rounds beyond the two planned ones, not for new scope.

| Checkpoint | What must be true | If not |
|---|---|---|
| Hour 6 | the three measure stories (story 1 of E1, E3 and E4) have their results files | the lane whose measure failed takes its fallback: codex skipped (E1); "ssh origin refused, https only" or the owner question about the environment (E4); the stack whose boundary is not safe stops (E3) |
| Hour 10 | E2 s1 t4: the real test of the closed launch has a result for each vendor | a vendor that failed runs no repository role; the measure is planned without it |
| Hour 23.25 | E1 s3 works: a picture round with FakeCli rows; the E2 branch merged it | E2 s5 starts later; cut 2 below is taken |
| Hour 30.75 | all story work is done | the cuts below, in order |
| Hour 42 | everything is merged, or the list of what is not | stop: report, and ask the owner before hour 50 |

The next cuts, in this order. None of them changes a `doneWhen` line. A cut helps the end only when it is on the lane
that is late; the lane is named.

| # | Cut | Saves | What is said then |
|---|---|---|---|
| 1 | E4 s5 t3: the real proof on GitHub | 1.5 h (E4, the longest lane) | "not proven live", as the task itself allows |
| 2 | E2 s3 t4: `studio review prune`; the claim of a round (`--hold`) stays | 2 h (E2) | nothing is pruned in this epoch, so no bundle that waits can be lost; the growth row says "removed by hand" and a todo is written |
| 3 | E1 P5 at 20 MB and the total of 50 MB: the sizes 1 MB and 5 MB stay; `maxBytes` is then at most 5 MB and `maxTotalBytes` the largest sum that P3 delivered | 0.5 h (E1) | the limits in the README are the tried ones |
| 4 | E3 s6 t2: the warm times of the proof (the second runs) | 0.25 h (E3) | the results name what was not measured |

**Not a cut: M4 and M5 of the E3 measure** (the cache sizes, the retained total, which repositories are accepted).
They are mandatory: the storage bound of E3 is built from them. Without them s3 t3 of E3 is not done and the epic is
not done (plan gate round 1). **Not a cut either: the real test of the closed launch** (E2 s1 t4) and **the
confinement probe** (E1 P6): they are the proof behind two security rules.

A cut that **needs the owner** (it changes a `doneWhen` line or the meaning of a result): Python out of E3 (about
12 h); one round for each case of the visual measure and not two (the rule of use then has no meaning); the Studio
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

The checklist of the owner (each line is a thing only the owner can do or say), with its state on 2026-12-13:

1. Epoch 4 E2 is closed (the decision of 2026-12-12). **Open.**
2. The answers to the six questions above. **Done 2026-12-13** (the last column of the question table). Question 4
   had no direct answer: the recommendation is the default of the plan, approved with the plan.
3. For question 2: the scratch repository exists and its required check can be read. **Done 2026-12-13.**
   - **How it was settled.** A ruleset or a branch protection on a private repository needs GitHub Pro (the API
     answered 403), so a private repository could only end `checks-unverified`. Both consultants recommended a new
     **public, fixture-only** repository, and the owner chose it.
   - **The facts, as the lead reported them:** `oleksandrdubyna88/coai-delivery-scratch` is public. It has a README and
     `.github/workflows/check.yml` with the job `check` on `pull_request` (`permissions: {}`, `echo ok`). The default
     workflow token is read-only; a pull request from a fork of an outside contributor needs approval; issues and the
     wiki are off. Ruleset 29432201 on the default branch is active: a pull request is required, the required status
     check is `check` (GitHub Actions, integration 15368), a non-fast-forward push and a deletion are blocked.
     `GET /repos/{owner}/{repo}/rules/branches/main` answers: the rules read works, and a delivery can end green.
   - **Binding because it is public** (E4 SPEC §A): only fixture commits from a fresh temp directory; a fixed neutral
     commit author; no local path and no detail of the environment in a pull request body; the public check before
     every push; the required context of the ruleset must equal the check that GitHub registers.
   - The first, private repository was renamed and is not used; this login may not delete a repository, so the owner
     deletes it.
   - **OPEN: the rights of `gh` there.** That `gh` on this machine may push to the scratch repository and re-run a
     workflow is not verified. The measure of E4 records it first (s1 t1) and the real proof confirms it before its
     first push (s5 t3). Without a right the proof says "not proven live".

4. For question 3: **yes for all three vendors** (Claude, agy, codex), frames of episode 1 only, after the two
   synthetic security proofs.
5. The agy quota is there (the plan gate of epoch 4 ran with codex only, because it was spent). **Open.**

The checklist of the lead:

1. The coai plan gate on the four `EPIC_BUNDLE.md` files. Rounds 1 and 2 are done and folded in (sections 10 and 11).
2. The ledger entry of the approval in [PLAN.md](../PLAN.md): **written, entry 3.4**. The whole-plan re-review
   (question 6): **follows; the lead runs it.** It ends with the line "re-reviewed" in the ledger.
3. The row of epoch 5 in the table "Epochs" of PLAN.md: **written with entry 3.4** (the yes to question 1).
4. Nothing to install for Rust and Python: cargo 1.99.1 and uv 0.11.26 are on this machine.
5. The open point of line 3 of the owner checklist is now only the rights of `gh` on the scratch repository; the tasks of E4 confirm them (s1 t1, s5 t3).
6. When this branch meets the branch of epoch 4 E2: the ledger lines go in the order 3.2, "re-reviewed 2026-12-12",
   3.3, 3.4, and the status line at the top of PLAN.md counts them (risk 11).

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
| 8 | **A repository role file is repository text in the place of reviewer instructions.** | Only on a named call; the frame is coai text; the hash is shown; the launch is closed outside the model (no write, no network), proven for each vendor by a real test; a vendor without the proof runs no repository role (E2 SPEC §A, §E) |
| 9 | **The agy quota.** | A vendor without quota is recorded as unmeasured or not asked; the results say so |
| 10 | **The ledger**: the approval of this plan (entry 3.4, 2026-12-13) is the second change since the re-review of 2026-12-12. | The rule stops the plan for a whole re-review; the lead runs it before hour 0 (question 6) |
| 11 | **`v2/PLAN.md` is changed on the branch of epoch 4 E2 too**, and that branch holds the ledger entries 3.2 and 3.3 and the line "re-reviewed 2026-12-12", which this branch does not have. | This branch adds one subsection, the row of epoch 5 in the table "Epochs" and the ledger entry 3.4, which stands after one empty line so that the two branches merge without a conflict and in the right order (a trial merge, section 9). The status line at the top of PLAN.md is not edited here (the E2 branch rewrites it); the lead brings it up to date at the re-review |
| 12 | **Private material in a public repository.** | The results files of E1 and E2 in this repository hold numbers, labels and hashes only; scenes are named by number |
| 13 | **A vendor fails a real security test** (the closed launch of E2, the confinement of E1). | It is a result, not a stop: that vendor runs no repository role, or gets pictures by the flag road with no read tool; the Studio measure then runs on fewer vendors and says so |
| 14 | **No float is left for scope.** The plan ends at hour 39.75 with 0.25 h outside the reserve. | A third round of findings, or a slip of the E4 lane, takes cut 1 first; the reserve stays for CI and gates |
| 15 | **A delivery can end `checks-unverified` on every repository where the rules of the base branch cannot be read.** The private scratch repository was such a one on 2026-12-13 (a ruleset there needs GitHub Pro; the read answered 403). **Settled the same day for the proof**: the scratch repository is now public, has a ruleset with the required check `check`, and the rules read answers, so a delivery there can end green. The risk stays for other repositories. | The measure of E4 looks for a read that works without the admin right; the README says what the outcome means |
| 16 | **The proof repository of E4 is public**: every push, branch name, commit author and pull request body there is public for ever. | Fixture commits only, made in a fresh temp directory, never from a real worktree and never by a model; a fixed neutral author; no local path and no detail of the environment in a pull request body; a public check with its own test runs before every push (E4 SPEC §A, s5 t3) |

## 9. How this plan was made, and what was not checked

- Read: the plan, the architecture, the five SPECs and the budget of epoch 4 as the model, the code at main `62f7dc2c`,
  `jinx_studio` at `cc9f88e` and the owner's study `PLAN_coai_studio_review.md`.
- Four scouts (agent type Explore, model sonnet) searched the code for the four epics; the planner (model Fable 5.2)
  read every fact that a decision rests on in the code itself.
- Seven consultations through `consask`, one question each (codex gpt-6.2-astra and agy gemini-4-carbon-high; in one of
  them the agy row timed out): where the Studio roles live `6e16b9d8…`; the scope of E3 `1ee604e4…`; the delivery
  switch and guards `694c2386…`; which findings become issues `6c53414b…`; the design of the measure `f6485b69…`
  (codex only); the real proof of E4 `5aed5905…`; the first write into the real log `13d2b3d3…`.
- `validate_work` accepts the tree (5 epochs, 24 epics, 93 stories, 312 tasks; the limits hold). It was run with a
  binary built from another branch of this repository on 2026-12-13, because the released binaries do not have the
  mode. One note stays: the word "key" in the task of the `review_run` table (it is the column `client_key`).
- A trial merge of this branch with `origin/feat/v2-ep4-e2` (at `82a80442` for the first plan, at `b5876db5` after round 2) and with `origin/main` (at `62f7dc2c`) was
  clean (`git merge-tree`, nothing written to a branch): the new subsection of PLAN.md lands between "The plan of
  epoch 4" and "Growth surfaces", and the ledger lines of the E2 branch are untouched. With the ledger entry 3.4 and
  the new row of epoch 5 (the owner's answers of 2026-12-13) the trial merge with the E2 branch at `b5876db5` is still
  clean, and the merged ledger reads 3.1, 3.2, "re-reviewed 2026-12-12", 3.3, 3.4.
- **Not done:** a third round of the coai plan gate on the text as it is now (round 2 ended good_enough or proceed on all four, so the gate asks for none); a security verify of the plan; any measurement. No hour is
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

## 11. What plan gate round 2 (2026-12-13) did to the hours

The lead ran round 2 on the four bundles of commit `dd133bf0`. Verdicts: E1 good_enough, E2 good_enough, E3 proceed,
E4 good_enough. Accepted: 7 of 8 on E1, 10 on E2, 6 on E3, 10 on E4. Rejected: one on E1 (a full decode of every
picture; the reason is in E1 SPEC §B). Each SPEC lists its findings and where each one is, in its last section. No
`doneWhen` line changed.

| Epic | Story work before | After | Change | Tasks | The main cost |
|---|---|---|---|---|---|
| E1 | 25.0 | 27.0 | +2.0 | 12 → 12 | the confinement probe and what the delivery does with its result; the verified total of one launch; the non-blocking open; the two compatibility proofs by a named mechanism |
| E2 | 30.0 | 37.0 | +7.0 | 15 → 16 | the closed launch of a repository role with a real test for each vendor (new task s1 t4, 2 h); the destination and the current seam bound at the ingest; a claim for each round, the lock and the races of hold and prune; the pinned contract of `--findings`; the merge of E1 and the read-only half of the proof |
| E3 | 34.0 | 36.5 | +2.5 | 17 → 17 | the storage limit of a job, enforced; uv workspaces (measure, member selection, a real fixture); the reader for a missing interpreter |
| E4 | 32.25 | 36.0 | +3.75 | 14 → 14 (5 → 6 stories) | the scan bound to the target branch with its memory; two new outcomes; the recovery of `queued` and `checking`; the merge commit of the base branch; the seam check in the release workflow |
| **Sum** | 121.25 | 136.5 | **+15.25** | 58 → 59 | |

The lane hours outside the stories went from 37.5 to 37.75 (the security verify of E2 has one more task).

**How 15.25 h of work became half an hour of wall clock.** The planned end went from hour 39.25 to hour 39.75. Two
changes of the lanes pay for the rest; neither removes content:

| Change | Effect |
|---|---|
| E4: the pure verdict (it was s4 t1) is story 6, built by the second agent beside story 3. Section 5 named this option after round 1 | the E4 lane is 37.75 and not 41.0 |
| E2: the gates that do not need E1 run in the wait for E1 story 3 (4.75 h). Before, that wait was slack that the plan did not count | the E2 lane is 35.5 and not 40.25 |

**Nothing was cut.** The four cuts of section 5 are still there for the epoch itself; cut 2 changed (the claim of a
round stays, because the proof of E2 uses it; only the prune can go). The reserve stays 10 hours. 0.25 h is left
outside it, so the plan has no room for more scope (risk 14).

Two things in the tasks are the planner's own and were not asked by the gate; the SPECs mark them: the memory of the
secret scan (E4 SPEC §C; without it finding e makes every first delivery scan the whole history), and the test file
under `src_vs_code/src/test` (E1; the mechanism that finding c asks for needs the parser of the extension).
