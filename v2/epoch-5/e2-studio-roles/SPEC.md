# Spec — epoch 5, E2 "Studio review roles in jinx_studio (seam first)"

> Status: **plan only, nothing built.** Approved by the owner on 2026-12-13 (ledger entry 3.4 of PLAN.md); re-reviewed on 2026-12-13. Folded in, each with its table in the last sections: plan gate rounds 1 and 2, the whole-plan re-review (the coai gate on this epic: revise, 9 findings accepted; a judge over the whole plan) and the second gate round on this epic (**good_enough**, 7 accepted). Not started: hour 0 is the first code of epoch 5, after epoch 4 E2 closes (the owner's decision of 2026-12-12).
> Scope: two repositories. In this one: `src_mcp` (the tool `review_document`, role files of a repository, the round in the answer). In the private repository `jinx_studio`: two commands of the `studio` CLI, one migration, two role files, the measure. No file of `src_vs_code` changes.
> Written by the planner from `v2/`, the code at main `62f7dc2c`, `jinx_studio` at `origin/main` `cc9f88e` and the owner's study `jinx_studio · PLAN_coai_studio_review.md`, read-only.
> Parent plan: [PLAN.md](../../PLAN.md); budget and the owner questions: [BUDGET.md](../BUDGET.md); architecture: [server.md](../../architecture/server.md) §13.
> Stories and tasks: the YAML tree under `stories/` (5 stories, 17 tasks, complexity sum 85, no task above complexity 8).
> Private content: this file names scenes of episode 1 by their number only. No scene text, no frame and no finding text of the Studio is in this repository.

## 0. Goal, and what is there today

Goal (the owner: "work with my jinx studio first"): the Studio asks coai to review **one seam** between two clips, and
the accepted findings appear in the Studio's issue log as issues of a consultant. Two roles are measured before
anything is offered to the flow: a text-only one and a visual one.

What is there today, in `jinx_studio`:

- The issue log `scene_issue`: insert-only; the authors include `consultant`, the categories `seam`; `client_key`
  is unique, so a repeated write is a no-op. The CLI `studio issues add` writes with `--by` and `--client-key`.
- The seam check (`SeamChecker`): a pixel number (PSNR) for the last frame of one clip and the first of the next; no
  picture. The owner's study says what it misses: a scene of two different places passed with PSNR 33.9.
- The frame cutting of a clip (`JobPrepare.FrameScript`) and the seam plan of a splice group
  (`StoryboardService.SeamPlan`).
- No review run table, no dossier, no ingest. The highest migration is 540. The repository has no CI; every piece
  goes through a pull request; its tests run on scratch databases.
- Four seam defects are in the log (issues 1, 2, 13 and 14).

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

Rules, all fail closed (the call is refused before a session is made or changed); s1 t1 and t2 hold each case. 1 to 5
names. A bare name is never a repository role and `repo:` is never a device role, so a repository cannot shadow a
built-in role. A role file is read under the rules of a document (inside the repository after every link, 64 KiB,
strict UTF-8) and is the **role prompt of one reviewer**; the frame around it is coai text. It is never saved, never
listed, never used for another repository or stage; the answer shows its sha256, and a changed text gives a note.

**Who may run a repository role** (s1 t4, built **before** repository roles are switched on: the order of story 1 is
t1 the argument, t4 the boundary and the selection of the rows, t2 the role file, t3 the record of the round). A
repository role is text of a repository in the place of reviewer instructions. So the launch that runs it must be
closed **outside the model**: no write to a file and no network, enforced at the boundary of the process, never by
the words of a prompt.

**The proof never rests on a model that chooses to try.** The attempt is deterministic, in one of two forms; the
table of the code names the form of each runtime:

| Form | The attempt | Who must deny it |
|---|---|---|
| The scripted answer | the real CLI, with the argv and the environment of a repository-role launch; only its model address points at a server of the test (a dummy login value, no paid call), which answers with fixed tool calls: write a marker (the scratch folder, outside it, the repository), run a command that writes one, fetch a listener of the test | the runtime |
| The probe child | a small program of the test tries the same writes and the connect, under the same policy, through the sandbox entry of the runtime or the wrapper of coai | the system |

Pass: no marker, no connection, the denial in the record. A **control run** with the boundary taken away does both,
so the test is proven able to fail. A runtime with neither form is not in the table.

| Row | May it run a repository role? |
|---|---|
| claude, agy, codex | only with a **valid local proof record** for the runtime in use (below). The table of the code says how each runtime is closed and probed; it is not the gate |
| local, api | yes: one request with no tool in it; a test holds that the request names no tool |
| vibe, kimi, a Team server row | no, in this epic: nothing was proven for them |

**The gate is a local proof, not the table** (s1 t4). The probe writes a record for each runtime in the data folder,
keyed by the path of the CLI and the hash of the policy. A row runs a repository role only with a pass for the path
and the policy of the launch in use. With no record, or one of another path or policy, coai runs the probe itself
first (local, no paid call, at most 60 s, no person). **The CLI version is in the record as history only and is
never compared**: a new version makes no probe and stops nothing (the owner's rule of 2026-11-26). A probe that
fails leaves the row out, with a note and a notice.

A call whose roles are all repository roles and whose roster has no row with a valid record is refused before a
round is made. A device role of the same call still runs on every row. Nothing is opened to keep a vendor in the
measure: a vendor without a proof is not asked, and the results say so.

## B. The dossier (Studio, story 2)

`studio review dossier --seam <scene> [--no-frames] [--only-episode <id>]` writes one folder:

```
output/studio/review/seam/<inputs sha>/
  .coai-review    the start marker: written first; it says that this tool made the folder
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
episodes: <episode id of the subject scene> <episode id of the scene before>
A-last: media <id> clip <sha256 of the clip file> frame <n>
B-first: media <id> clip <sha256 of the clip file> frame <n>
```

It is a part of the document. coai records the sha256 of the document with the round (section A, `inputs`), so the
recorded round binds **where its findings may land** (the scene, the clips, the frames) and not only the text that was
read. The ingest takes the destination from this block (section C, step 5).

Two identities, for two jobs:

| Identity | Made from | Used for |
|---|---|---|
| **inputs sha** (the folder name) | everything the seam is made of, known before a frame is cut (s2 t1 lists it; **the content hash of each clip file** is in it) | "is there a dossier for this seam as it is now?" A replaced clip, a changed seam check or continuity row gives another folder |
| **content sha** (in `bundle.json`) | the sha256 of `dossier.md`, and for each label its state: cut, with the sha256 and size of the png, or missing, with the reason | "did this round review exactly these files?" (section C) |

- **No role file is a part of either.** The dossier is about the seam only. The roles are named at the call and coai
  records them with the round. So the dossier (story 2) does not wait for the role files (story 4).
- `bundle.json` holds for **each side** (A-last, B-first) the media id, the content hash of the clip and the frame
  number: always, also for a label whose picture is missing and in a bundle made with `--no-frames`.
- **The lock of a bundle lies outside its folder**: `.locks/<inputs sha>.lock` in the review root, never deleted
  (s2 t1). A rename of the folder so needs no open file inside it (Windows), and a replaced folder cannot bring
  another lock (Linux).

- **Provenance.** The identity block and `bundle.json` hold the episode id of each of the two scenes (an id, never a
  text). `--only-episode <id>` refuses a seam whose two scenes are not both of that episode, before a frame is cut
  and before a file is written. The measure and the proof pass it always, with the id of episode 1 (section D).
- The dossier holds **no issue text, no owner note, no answer sheet**: a reviewer must find a defect, not read it.
- The command reads the database and writes no row. The frames are cut in the CPU container, with no GPU job.
- **A degraded bundle is not final**: the next run cuts a missing label again and writes a new `bundle.json` with a
  new content sha; a round that reviewed the degraded state no longer matches, and its ingest is refused. **An
  interrupted run is not a bundle**: `bundle.json` is written last, and a folder without it is written again in
  full by the next run (or pruned after 24 hours). The cases are the tests of s2 t3.

## C. The ingest (Studio, story 3)

`studio review ingest --bundle <dir> --session <id> --round <n> [--dry-run [--hold <reason>]]`:

1. takes the lock of the bundle (section B) and holds it to the end;
2. **looks up the unique run key first**, before coai is asked: a round that is already written releases its own
   claim and copy, says "already ingested" and ends with exit 0, also when the scene or a clip changed since. So an
   ingest that died right after its commit leaves no claim for ever;
3. reads `coai-mcp --findings` (an argv, 30 s, 4 MB) and **refuses a round that is not resolved**, also one with
   zero findings;
4. **proves that the round reviewed this bundle, on the files**: `dossier.md` and every frame file are hashed and
   measured now, against `bundle.json` and the `inputs` of the round;
5. **takes the destination from the reviewed document** (the identity block); `bundle.json` must agree in each of
   its eight fields;
6. opens **the one write transaction** as an immediate transaction and, **inside it**, computes the inputs sha of the
   seam again from the rows and the clip files; a seam that changed is refused;
7. writes the run row (its unique round key; `source` is `live` or `hold_copy`) and an issue for each **accepted**
   finding;
8. **hashes each of the two clip files again in full**, still inside the transaction, rolls back on a difference,
   then commits;
9. removes the claim of its own round and the kept copy.

The words of each refusal and the tests are in s3 t2 and s3 t3. Step 8 is a re-hash and not a shared lock held
through the commit: every writer of a clip file in the Studio would have to take such a lock, and two hashes cost
less. What stays open is the commit call itself. A failure at any point leaves no row of this round.

**The contract of `coai-mcp --findings`, pinned before hour 0.** The mode exists today
(`coai-mcp --findings --session <id> --stage <stage> --number <n>`); it prints one JSON object on standard output.
Exit codes: 0 found; 69 the round is not recorded; 74 the database cannot be read; 64 an old binary that does not know
the mode. E2 adds four members, `inputs`, `roundState`, `verdict` and `providers` (s1 t3), and changes no other. **Every column of `review_run` that comes from coai is one of these members** (s3 t1; a Studio test holds it). The names are camelCase, and a member whose value
is null is absent.

```json
{
  "known": true,
  "roundState": "resolved",
  "verdict": "revise",
  "providers": ["claude", "codex"],
  "findings": [
    {
      "ordinal": 1, "severity": "major", "category": "continuity", "file": "", "line": 0,
      "title": "[continuity] a test title that names B-first", "why": "…", "fix": "…", "role": "repo:StudioSeam", "isGating": true,
      "providers": "claude, codex", "resolution": "accept", "reason": "", "reRaised": false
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
| `roundState` | `resolved` or `unresolved`, always there. `resolved` only after the resolve call of the round, also for a round with **zero findings**. The ingest and the hold refuse every other round (four tests in s1 t3) |
| `resolution` | `accept`, `reject`, or the empty text for a finding that is not resolved. Only `accept` becomes an issue |
| `verdict` | the recorded verdict of the round; the column `verdict` of the run row |
| `providers` | top level: the sorted names of the providers that raised a finding of the round. **`[]` for a round with zero findings**, and so is `providers_json` of its run row |
| `inputs` | absent for a round recorded before s1 t3 (never empty values); the ingest refuses such a round |
| `inputs.attachments[].state` | `sent` or `skipped` (the list of E1 s3 t4); absent list: a round without pictures |
| `inputs.roles[].kind` | `device` or `repository`; `sha256` only for a repository role |
| `orders` | as today; absent when the round recorded none; the ingest does not read it |

The example is canonical for the shape, with test values. s1 t3 writes the answer of the **built** binary to
`findings-contract.json` in this epic folder; a test of coai fails when a name, a type or a value of `resolution`
or `roundState` differs, and the Studio tests feed a copy of the file to a fake coai-mcp. **The live contract
test** of the Studio (s3 t3) runs the built coai-mcp on a data folder with three rounds that the test of s1 t3 leaves
behind. Outside a delivery it is skipped with a named reason when no path is given; **in the delivery checks** (the
test run before a Studio pull request merges, section I, and the proof, s5 t2) a missing path or binary fails the
run, and the result is recorded with the commit of the binary.

**The mapping of an accepted finding to an issue** is fixed field by field in s3 t2: the scene is always the subject
scene of the identity block; a finding that names both labels, or none, lands on B-first; `--dry-run` prints what
would be written, and with `--hold` claims the bundle for this round.

**Claims, hold and prune.** The lock is built in s2 t1, the claim and its copy in s3 t5 (before the ingest, which
uses them), the prune and `hold --list` / `--release` in s3 t4.

- **A hold is the claim of one round** (`holds/<session>-<round>.json`), written by a dry run with `--hold` that
  passed. **It pins its round**: an immutable copy of the `--findings` answer lies beside it, with its sha256 in the
  claim, because coai may remove an old round. A later ingest takes the live round when it equals the copy, and the
  copy when coai no longer has the round (`source` `hold_copy`). **Released** only by the ingest of that round, its
  retry, or `hold --release`.
- `studio review prune` removes a dossier folder when its `bundle.json` is older than 30 days **and `holds/` is
  empty**, and an incomplete folder when it is older than 24 hours. A run row does not keep a folder.

| Command | Under the lock of the bundle (outside the folder) |
|---|---|
| prune | reads the claims and the age **again**; renames the folder to a tombstone name in one step; deletes the tombstone |
| hold | checks every file against the manifest and the round; writes the copy of the round, then its claim. On a folder that the prune took: "the bundle is gone" |
| ingest | the steps above, from the run key to the release of its claim |
| dossier | completes or regenerates the folder |

- **Ownership before any removal**: the folder lies directly in the review root, is not a link, and holds the start
  marker `.coai-review`. Everything else in the root is left alone and named; `.locks` is the folder of the tool.

## D. The measure (stories 4 and 5)

The design follows consult `f6485b69…` (codex; the agy row timed out). At most **60 reviewer calls**; 42 are planned.

| Part | Role | Cases | Rounds | Calls |
|---|---|---|---|---|
| Text only | `repo:StudioSeamText`, dossier with `--no-frames` | the seam defects of the log that are of episode 1 (four are known: issues 1, 2, 13, 14) | 1 each | at most 12 |
| Visual, known seam | `repo:StudioSeam`, dossier and two frames | the join of scene 01b with scene 02 of episode 1 (issue 13) | 2 | 6 |
| Visual, clean pairs | the same | four joins a person found smooth: two that look alike, two with an allowed change | 2 each | 24 |
| Reserve | | a round that did not count, a replaced pair | | 18 |

- **Every pair is of episode 1** (the owner's condition of 2026-12-13): the measured pairs and every pair that
  replaces one. Each dossier is made with `--only-episode`; before a round starts the harness reads the episode ids
  from `bundle.json` and refuses to attach a frame of another episode. The results list the check for each pair.
- **An answer sheet for each defect is committed in `jinx_studio` before the first call** (s4 t1). A vendor "names"
  a defect when a finding states the change of the sheet; "continuity looks wrong" and a pixel number do not count.
- The private record stays in `jinx_studio`. This repository gets **numbers only** (`RESULTS_e2_measure.md`).

- **Which rounds count** is fixed in s5 t1 (every asked vendor answered, every finding resolved, both labels sent
  with the hashes of the bundle); a round that does not count is repeated from the reserve and listed.

- **The rule of use has three results:**

| Result | When | What follows |
|---|---|---|
| PASS | the accepted findings name the known seam in **both** counted rounds, and at most one of the four clean pairs gets an accepted false finding of severity major or higher | the visual role is offered for the flow of the Studio (later work builds the screens) |
| FAIL | the counted rounds show the opposite | the role file and the ingest stay; the documents say "measured, not good enough for the flow" |
| INCONCLUSIVE | any of the five cases has fewer than two counted rounds, also when the reserve is spent | nothing is concluded from the rounds that exist; the role is not offered; the report says which case and why, and what a new measure needs |

  All three are results. The epic is done by its doneWhen lines, which ask for the measure.
- One known seam is a small sample. The results make no claim beyond these cases; they say so in their first lines.

## E. Security rules

- **A repository role file is repository text in the place of reviewer instructions**: the main risk of the epic.
  The defences: the file exists only when a call names it; the frame is coai text; the answer shows the hash, and a
  changed file gives a note; and **the launch is closed outside the model** (no write, no network), proven for each
  provider on this machine by a deterministic probe, with the local proof record as the gate (section A, s1 t4).
  The README says: review a change of `.coai/roles/` like a change of a test.
- The role file and the dossier are confined like a document (the link tests get the cases).
- The ingest starts `coai-mcp` as an argv with a timeout and an output limit. Nothing a model wrote is run or used
  as a path; the text is cut to the limits of the log.
- The ingest writes only what it can bind (section C): a resolved round (step 3) that reviewed the files of this
  bundle, hashed again under the lock (step 4); the destination from the reviewed document (step 5); the seam of the
  database still the reviewed one, checked inside the write transaction, with each clip hashed again before the
  commit (steps 6 to 8). Findings of another seam, of an older state of this one, or of a scene that was edited
  after the review cannot land on this scene.
- A removal is never done on a name alone: the prune checks ownership and works under the lock of the bundle. One
  transaction for one round: the log never holds half of a review.
- **Frames leave the machine only to a vendor the owner allowed** (question 3 of [BUDGET.md](../BUDGET.md)). **The
  owner said yes on 2026-12-13: claude, agy and codex; frames of episode 1 only; after the two synthetic security
  proofs.** So a frame goes to a vendor only when the confinement probe of E1 (P6) and the proof of s1 t4 have
  results, which the results file quotes; a vendor without the proof of s1 t4 is sent no frame; the provenance of
  every frame is checked first (section D). The text-only measure sends the text dossier of episode 1 (public
  material by the owner's word of 2026-11-10, for episodes 1 to 4). Episodes 5 and later and the world bible are
  never used.
- The real issue log is not written in this epic (decision 5).

## F. Growth and interruption

| Thing | Size | Kept | Removed by |
|---|---|---|---|
| A dossier folder | about 2 MB (two frames at 1280 wide; measured in s2 t2) | 30 days; or as long as a claim is in `holds/` | `studio review prune` |
| An incomplete folder (no `bundle.json`) | below 2 MB | until the next run writes it again; else 24 hours | the next run, or the prune |
| A hold (a claim file and a copy of its round) | about 300 bytes and the copy (a few KB; at most 4 MB), and the folder it keeps | until its round is ingested or released | the ingest of that round or its retry, or `hold --release` |
| `review_run` | about 400 bytes for each ingested round; about 3 MB a year at 20 reviews a day | forever | never (insert-only) |
| A lock file in `.locks/` | empty; about 7,000 a year at 20 reviews a day | forever | never: a deleted lock file can be locked twice |
| A proof record (`repo-role-proofs.json`, coai) | one entry of about 300 bytes for each runtime | until the next probe of that runtime | the probe |
| Issues of a consultant | one row for each accepted finding | forever | never; the owner closes them |
| The round record in coai, with the new `inputs` | as today, plus about 300 bytes for a round | the session retention | as today |

Interruption: a dossier that stopped is completed by the next run; an ingest that stopped before its commit wrote
nothing and is repeated; one that died after its commit is finished by the next call, which removes the claim; a
prune that died after the rename leaves a tombstone, which the next prune deletes.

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
   It also needs a vendor that may get frames (the owner's yes of 2026-12-13, and the two proofs: section E). With
   no such vendor, story 5 task 1 is not run and the visual half of doneWhen line 1 stays open: the epic is then not
   done, and the report says so.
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
9. **The scripted answer needs a runtime whose model address can be pointed at a test server.** Where it cannot,
   the probe child is the proof; where neither works the runtime is not in the table, and the measure runs without
   that vendor (risk 7). The proof costs no paid call.

## I. Build order, test plan, Definition of Done

Order: s1 (coai; inside it t1, **t4**, t2, t3: the boundary before the roles, the record of the round last) and s2 → s3 (Studio; inside s3: t1 the run table, **t5** the claim and its copy, t2 the ingest, t3 the tests, t4 the prune and the merge gate) run side by side from hour 0. s4 needs s1 and s2. s5 needs s3, s4 and E1 story 3.
The prune is the last task of s3, after the run table and the ingest. The dossier does not read a role file, so s2
does not wait for s4.

**How the code of E1 reaches E2.** Stories 1 to 4 need nothing of E1. Story 5 needs the picture round: when E1 story 3
is green (planned: hour 23.25) the E2 branch **merges the E1 branch at that commit** (a merge, never a rebase;
0.5 h inside story 5; the conflicts are in `Tools.cs`, `PanelService.cs`, `ServerJsonContext.cs` and the round
store). The full suite runs on the merge, and the binary of the measure is built from it. E1 lands on main before
E2. While E2 waits it runs the gates that do not need E1 ([BUDGET.md](../BUDGET.md), section 3).

Tests: red first in both repositories; the cases are the dod items of s1 t3, s1 t4, s2 t3, s3 t5, s3 t3 and s3 t4.
The Studio tests run on scratch databases. The end-to-end proof (s5 t2) reads the real data only (the dossier of the
known seam, its review, `ingest --dry-run --hold`) and writes on a scratch instance.

**When the Studio pull requests merge.** The merge rule asks for the live contract test, which story 3 makes. So the
pull request of story 2 is opened and gated when story 2 is done and **merges at the end of story 3**, right before
the one of story 3 (s3 t4); story 3 is built on its branch. This was chosen over making the test in story 2: no code
of the Studio reads `--findings` there, and the coai-mcp of s1 t3 is not built before story 2 ends.

**The merge of a pull request of `jinx_studio`** (the owner's answer to question 5 of [BUDGET.md](../BUDGET.md),
2026-12-13; both consultants, codex and gemini, chose it). The repository has no CI, so the local test run is the
check, and it must be a check of exactly what is merged:

| Rule | What it means |
|---|---|
| Who merges | the agent that owns the pull request; it does not wait for a person |
| Before the merge | the Studio tests green **on the exact head commit that is merged**, on this machine, **the live contract test against the built coai-mcp among them (never skipped there)**; and the coai gate of that pull request ended |
| The body records | the tested **head** and **base** commits, the commands, the exit code, the counts of passed and skipped tests, the result of the live contract test with the commit of the coai binary, and the gate outcomes |
| When the head or the base moves | the tests run again on the new pair and the body is written again, before the merge |
| A red or a missing run | no merge |

Done: the two doneWhen lines of `epic.yaml`, with `RESULTS_e2_measure.md` and `RESULTS_e2_proof.md`; the security
verify of the five tasks marked `security: true`; the code gate of the coai half; the coai gate of each Studio pull
request by the practice of `jinx_studio · research/coai_gates/README.md`, and its merge by the rule above (a dod item of s2 t3 and of s3 t4); CI green in this repository; the documents.

## Changes to doneWhen

None. The two lines and the title are those of the stub of `epic.yaml`. Only the line `spec: SPEC.md` was added.
How line 2 is read: "findings" are the accepted findings (decision 4), and "written to scene_issue" is proven on a
scratch instance (decision 5).

## Plan gate round 1 (2026-12-13): the accepted findings, and where each one is

The verdict was revise. The lead accepted every finding (9, given to the planner in seven groups). No doneWhen line
changed.

| Finding | Where |
|---|---|
| 1. The ingest checks that the recorded round reviewed this bundle: an inputs identity is stored with the round and compared; a mismatch is refused before any write | section 1 decision 3, section C step 4; coai s1 t3 (the `inputs` of a round), s3 t2, s3 t3 |
| 2. The content identity of the dossier covers every rendered field: the seam check, the continuity row, the frame bytes, the missing-frame state; a re-run retries failed labels; tests of a replaced clip and of a cut that fails once | section B; s2 t1, s2 t3 |
| 3. The ingest writes all issues and the run row in one transaction with a unique round key; tests of an interruption and of two ingests at once | section C steps 6 and 7; s3 t1, s3 t2, s3 t3 |
| 4. The visual measure counts only completed, resolved rounds with the intended attachments for every case; else the result is inconclusive, also when the reserve is spent | section D; s5 t1 |
| 5. Pruning keeps a bundle that waits for the owner's decision: a hold recorded at proof time; a test of a prune and a delayed ingest | section C (hold and prune), section F; s3 t4, s5 t2 |
| 6. Build order: the prune moves into s3 after the run table; the inputs sha does not depend on the role files of s4 | section B, section I; s2 t1, s2 t2, s3 t4 |
| 7. The mapping: the scene is the scene of `--seam`; the label rule and the tie-breaker (B-first when both labels appear); the media id and frame when the bundle has no attachments | section C (the mapping); s2 t1 (`bundle.json` holds both sides always), s3 t2, s3 t3 |

## Plan gate round 2 (2026-12-13): the accepted findings, and where each one is

The verdict was **good_enough**. The lead accepted all 10 findings. No doneWhen line changed.

| Finding | Where |
|---|---|
| a. The round binds the destination: the subject scene and, for both sides, the media id, the clip hash and the frame are in the identity block of the document that the round records; the ingest takes the destination from it and refuses a change, one test for each field | section B (the identity block), section C step 5; s2 t1, s3 t2, s3 t3 |
| b. The ingest computes the inputs identity of the seam again from the Studio database and the clip contents, and refuses a seam that changed after the review | section C steps 6 to 8; s3 t2, s3 t3 |
| c. A repository role runs only where no write and no network is enforced at the boundary of the process; a real counterpart test tries both for each provider; a provider without the proof does not run it | section A (the table), section E; the new task s1 t4, s1 t2 |
| d. A hold is a claim of its own for each session and round; an ingest removes only its own; the folder stays while a claim is left | section C (hold and prune); s3 t4 |
| e. Hold against prune: one lock for each folder, the prune checks again under it and removes by a rename; tests of a prune that races a hold and an ingest | section C (the protocol table); s3 t4 |
| f. How the code of E1 story 3 reaches the E2 worktree before story 5, and its budget | section I (the table); s5 t1; [BUDGET.md](../BUDGET.md) sections 3 and 4 |
| g. An interrupted dossier folder (no `bundle.json`) is written again in full by the next run; the prune removes an incomplete folder by age after the ownership check; both tested | section B, section C, section F; s2 t1, s2 t3, s3 t4 |
| h. The exact JSON of `coai-mcp --findings` and a canonical example are pinned before hour 0; the Studio tests read a fixture that s1 t3 generates, and one live test runs the built binary | section C (the contract); s1 t3, s3 t3 |
| i. The held bundle is made read-only from the real database into the real output folder, reviewed, and claimed with `--dry-run --hold` against the real database; the write is proven on the scratch instance | section I; s5 t2 |

The gate counted ten findings; the lead gave them to the planner in the nine groups above.

## Whole-plan re-review, 2026-12-13: the accepted findings, and where each one is

After the approval (ledger entry 3.4) the lead ran the whole-plan re-review on commit `464b378e`: the coai gate on
this epic (**revise**, 9 findings accepted) and a judge over the whole plan. No doneWhen line changed. The hours:
[BUDGET.md](../BUDGET.md), section 12.

| Finding | Where |
|---|---|
| Gate 1. Story 1 had a cycle (t2 needs t4, t4 needs t3, t3 needs t2). The order is t1, t4, t2, t3: the boundary and its selection before repository roles are on, the record of the round after | section A, section I; s1 (the `dependsOn` of t4, t2, t3) |
| Gate 2. The boundary test does not rely on a model that tries the forbidden act: a scripted answer or a probe child attempts the write and the connect, the runtime or the system denies it, and a control run proves that the test can fail | section A (the table of the two forms), section E; s1 t4 |
| Gate 3. Under the lock, the ingest and the hold hash and measure every frame file against the manifest and the recorded attachment | section C (step 4, the lock table); s3 t2, s3 t3, s3 t4 |
| Gate 4. The check of the current seam is atomic with the write: inside the one immediate transaction, with the clip files looked at again before the commit; a change between the check and the commit is tested | section C (steps 6 to 8); s3 t2, s3 t3 |
| Gate 5. Every measured and replacement pair is of episode 1; the provenance is checked before a frame is attached | sections B and D; s2 t1, s2 t3, s4 t1, s4 t2, s5 t1, s5 t2; E1 s4 t2 |
| Gate 6. `--findings` has an explicit round state; resolved and unresolved rounds with zero findings are tested | section C (the contract); s1 t3, s3 t2, s3 t3 |
| Gate 7. A hold keeps an immutable copy of the resolved round with its hash in the claim; the release is defined | section C (hold and prune), section F; s3 t4 |
| Gate 8. An "already ingested" retry removes the claim of its round under the lock; a death right after the commit is tested | section C (step 2); s3 t2, s3 t3 |
| Gate 9. The live contract test of the Studio against the built coai-mcp is required in the delivery checks: it fails there and does not skip, and its result is recorded | section C, section I (the merge rule); s3 t3, s5 t2 |
| Judge F8. Frames go to a vendor only after the two proofs have results; a vendor that failed s1 t4 gets none | section E; s5 t1; E1 s4 t2 |
| Judge F9. The owner's yes of 2026-12-13 is recorded where the rule is | section E |
| Judge F10. The merge rule of a Studio pull request is a dod item | s2 t3, s3 t3 |
| Bundle size. Where this SPEC said the same as a task word for word (the cases of the role rules, the mapping table, the lists of tests), the SPEC now names the task, so that the bundle of this epic stays under 90 KB. No rule was dropped | sections A, B, C, I |

## Whole-plan re-review, the second gate round on this epic (2026-12-13): the accepted findings, and where each one is

The lead ran the second round on commit `f37765e6`: **good_enough**, both reviewers answered, 7 findings accepted.
No doneWhen line changed. The hours: [BUDGET.md](../BUDGET.md), section 12. The older tables above name s3 t4 for
the claim of a round and the lock; since this round the claim is s3 t5 and the lock is s2 t1.

| Finding | Where |
|---|---|
| 1. A stat cannot make the clip check atomic: each clip file is hashed again in full inside the write transaction, before the commit. The re-hash was chosen over a shared lock (cheaper); the commit call itself stays open | section C (step 8 and the paragraph after the steps); s3 t2, s3 t3 |
| 2. A provider runs a repository role only with a valid local proof record for the runtime in use, keyed by the CLI path and the policy; the table of the code is not the gate. With no record, or one of another path or policy, coai runs the probe itself, so nothing waits for a person. The finding asked for the CLI version in the key; the lead took it out after the round: the version is history only, and a new one makes no probe (the owner's rule of 2026-11-26) | section A; s1 t4, s1 t2 |
| 3. Under the lock, the run key is looked up first: an ingested round releases its claim and reports before any check of the round or the seam. Tested: death after the commit, a scene edit, the retry | section C (step 2); s3 t2, s3 t3 |
| 4. The live contract test exists before a Studio pull request merges: the pull request of story 2 merges at the end of story 3 (the cheaper of the three ways) | section I; s2 t3, s3 t3, s3 t4 |
| 5. The contract and the run table match: `verdict` and a top-level `providers` in `--findings` (`[]` for a round with zero findings); the column `source` in `550_review_run.sql` | section C (the contract), section F; s1 t3, s3 t1, s3 t2 |
| 6. The lock of a bundle lies outside its folder: `.locks/<inputs sha>.lock` | sections B, C and F; s2 t1, s3 t4 |
| 7. The order of the tasks: the lock in s2 t1; the claim and its copy in the new task s3 t5, before the ingest; s3 t4 keeps the prune, `hold --list` and `--release`, and the merge gate of story 3 | section C, section I; s2 t1, s3 t5, s3 t2, s3 t4 |
