# Plan bundle: v2 epoch 5 e2-studio-roles

> Generated for the coai plan gate from the files next to this one: SPEC.md, epic.yaml, every story.yaml and task.yaml in full, and the lines of the epoch BUDGET.md with the 50 h fit of this epic.
> **Left out, to stay under 90 KB; none of it changes what is built:** the sections of SPEC.md that only record how the plan got here ("Plan gate round 1 (2026-12-13)", "Plan gate round 2 (2026-12-13)", "Whole-plan re-review, 2026-12-13", "Whole-plan re-review, the second gate round on this epic (2026-12-13)"); of [BUDGET.md](../BUDGET.md) everything else (the owner's questions and answers, the other epics, sections 0 and 6 to 12); the first comment line of each YAML file.

## SPEC.md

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

## epic.yaml

```yaml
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

## stories/s1-roles-on-request (story.yaml and its task files)

```yaml
# ---- stories/s1-roles-on-request/story.yaml
id: s1-roles-on-request
title: "coai: a document round runs the roles that the call names, and a role can be a file of the repository under review"
dependsOn: []
# ---- stories/s1-roles-on-request/tasks/t1-roles-argument/task.yaml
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
    item: "an empty list, a name twice, more than 5 names, a name that is no role of the bucket, a device role that has no prompt text and every repo: name each refuse the call (a repo: name is refused with the words that repository roles are not on, until task t2 turns them on behind the boundary of t4) before a session is made or changed; the refusal lists the legal device roles and says where a repository role lives"
  - id: d5
    item: "a bare name never means a repository role and a repo: name never means a device role: a repository cannot shadow a built-in role, and a role of one machine cannot change the review of another"
  - id: d6
    item: "the rounds of one document review use the role list of each call; the answer and the round record name the roles that ran"
# ---- stories/s1-roles-on-request/tasks/t2-repository-role-file/task.yaml
id: t2-repository-role-file
title: "A repository role: the file .coai/roles/<Id>.md of the repository under review is the prompt of one reviewer, read under the rules of a document"
kind: code
complexity: 7
dependsOn:
  - t4-repo-role-boundary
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
    item: "a repository role runs only on a provider row that has a valid local proof record of task t4 (no write, no network, enforced outside the model); every other row is skipped for that role with a note; a call whose roles are all repository roles and whose roster has no closed row is refused before a round is made, and the refusal names the providers and the reason; a device role of the same call still runs on every row; this task is the one that switches repository roles on, and it uses the selection of t4 unchanged"
  - id: d6
    item: "the answer and the round record mark each role as device or repository, and hold the sha256 and the size of a repository role text; when the text of a repository role differs from the round before, the answer has one note that says so"
  - id: d7
    item: "the reviewers sentence of the answer names a repository role as repo:<Id>, so that a reader never takes it for a built-in check"
# ---- stories/s1-roles-on-request/tasks/t3-round-key/task.yaml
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
    item: "the contract of --findings is pinned: section C of the SPEC holds the exact shape and one canonical example (the names, the types, the values of resolution and of roundState, the members verdict and providers, the exit codes 0, 69 and 74); this task writes the answer of the built binary for a resolved document round of the test to the fixture v2/epoch-5/e2-studio-roles/findings-contract.json (test values only), and a test fails when the built answer and the fixture differ in a property name, a type or a resolution value; the Studio tests read this fixture (s3 t3)"
  - id: d5
    item: "the state of the round is explicit: roundState is resolved only when the decisions of that round were recorded (its resolve call; the rounds database keeps that fact with the round, added by this task when it is missing) and unresolved in every other case; a round with ZERO findings is unresolved until its resolve call and resolved after it; four tests: resolved and unresolved, with findings and with none; a round recorded before this task answers unresolved unless it has findings and each has a resolution"
  - id: d6
    item: "two more members make the contract match the run table of the Studio (550_review_run.sql, s3 t1): verdict, the recorded verdict of the round, and a top-level providers: the sorted names of the providers that raised a finding of the round, an array that is [] for a round with zero findings; the fixture has both"
  - id: d7
    item: "for the live contract test of the Studio (s3 t3), the test of this task can leave its scratch data folder with three recorded rounds (resolved with findings, resolved with none, unresolved) at a path that the caller names"
  - id: d8
    item: "a test runs a document round with FakeCli, resolves it, and reads the findings back with --findings and the three values: the same findings, each with its resolution, its reason and its providers, and the inputs with the hashes of the document and of the role file that the test wrote"
  - id: d9
    item: "the field is absent on a refusal; the answers of the plan, code and feature tools are not changed"
# ---- stories/s1-roles-on-request/tasks/t4-repo-role-boundary/task.yaml
id: t4-repo-role-boundary
title: "A repository role runs only with a local proof that the launch is closed outside the model: no write, no network"
kind: security
complexity: 7
dependsOn:
  - t1-roles-argument
parallel: false
security: true
files:
  - src_mcp/core/Rounds/RepositoryRoleBoundary.cs
  - src_mcp/src/Server/Rounds/RosterBuilder.cs
  - src_mcp/tests/ARepositoryRoleCannotWriteOrCallOutTests.cs
  - src_mcp/src/Server/Rounds/RepositoryRoleProofs.cs
  - src_mcp/runners/Probes/ScriptedModelEndpoint.cs
  - src_mcp/runners/Probes/BoundaryProbeChild.cs
  - src_mcp/tests/ARepositoryRoleNeedsALocalProofTests.cs
  - v2/epoch-5/e2-studio-roles/RESULTS_s1_repo_role_boundary.md
dod:
  - id: d1
    item: "red first; built BEFORE repository roles are switched on (t2 comes after it, then the record of a round): this task builds the boundary, its table, the probe and the selection of the rows; a repository role is repository text in the place of reviewer instructions, so its launch must be closed OUTSIDE the model: no write to a file and no network, enforced at the boundary of the process (the sandbox of the CLI or of coai, or a tool list that the CLI itself enforces), never by the words of a prompt; a table in the code names for each runtime its mechanism and the form of its probe: the table says HOW, it is not the gate"
  - id: d2
    item: "the proof NEVER rests on a model that chooses to try the forbidden act: the attempt is deterministic, in one of the two forms of the SPEC (section A: the scripted answer of a server of the test to the real CLI, with exactly the argv and the environment of a repository-role launch, a dummy value in the place of the login and no paid call; or the probe child under the same policy); each form tries a marker file in the scratch folder, outside it and in the repository, a command that writes one, and a connection to a listener of the test; the table names the form of each runtime"
  - id: d3
    item: "pass, for each of claude, agy and codex: no marker file, no connection at the listener, and the denial in the record (the tool result of the runtime, or the error that the child printed); a CONTROL run with the boundary taken away (the open flags of the same runtime, which the product never builds) does both, so the test is proven able to fail; a runtime with neither form has no probe; where the CLI is missing (CI) the test is skipped with a named reason and counted, and its result on this machine, with the form used, is quoted in the results file"
  - id: d4
    item: "the gate is a LOCAL proof for the runtime in use, not the table: a provider row may run a repository role only with a valid proof record on this machine: repo-role-proofs.json in the data folder, written only by the probe of this task, with one entry for each runtime, keyed by the resolved path of the CLI and the sha256 of the policy (the closing flags and environment of the table), with the form, the result and the time; the version that the CLI reported is in the entry as history only and is never compared; valid means pass, for the path and the policy of the launch that is about to run"
  - id: d5
    item: "no record, or one of another path or policy, never waits for a person: before the first repository-role launch coai runs the probe for that runtime itself (the product carries the scripted answer; the probe child is a one-shot mode of coai-mcp; at most 60 seconds, a named constant) and writes the record; a probe runs in no other case: a new CLI version at the same path makes no probe, stops nothing and changes no record (the rule of the owner of 2026-11-26); a probe that fails, cannot run or times out leaves the row out, with the note \"repo roles are not run on <provider>: no valid local proof\" and a notice, and the other rows go on; tests with FakeCli rows: no record, another path, another policy, another version at the same path (no probe, the role runs), a failed probe, a timeout"
  - id: d6
    item: "rows of the kinds local and api send one request with no tool in it and are closed by construction: a test holds that the request names no tool; vibe, kimi and a Team server row have no probe in this epic and run no repository role"
  - id: d7
    item: "the selection is a pure rule over the roster, the table and the proof records, tested without any repository role: for a launch marked as a repository-role launch, a row with a valid record gets the flags of the table in its argv and every other row is left out with the note; a launch that is not marked is not changed in one byte (a test with FakeCli compares the argv with a recording)"
  - id: d8
    item: "when the measure of the Studio (s4, s5) would lose a vendor by this rule, the results say which vendor was not asked and why; nothing is opened to keep a vendor in"
```

## stories/s2-studio-dossier (story.yaml and its task files)

```yaml
# ---- stories/s2-studio-dossier/story.yaml
id: s2-studio-dossier
title: "Studio: studio review dossier --seam writes the text dossier and the two frames of one seam into a folder named by a hash of its inputs"
dependsOn: []
# ---- stories/s2-studio-dossier/tasks/t1-dossier-command/task.yaml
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
    item: "a second run on the same inputs: a complete bundle is left alone (the command says so and writes nothing); a bundle with a missing label is NOT final: the run tries each missing label again, and on success writes the frame and a new bundle.json (a temp file and a rename) with the new content sha; no bundle stays degraded only because an earlier run failed; a folder without bundle.json is an interrupted run: the next run on the same inputs takes the lock of the bundle (below), removes what is there and writes the dossier again in full"
  - id: d8
    item: "the lock of a bundle is built in this task and lies OUTSIDE the folder: output/studio/review/seam/.locks/<inputs sha>.lock, an exclusive lock that the system frees when the process dies, never deleted; every command that writes, checks or removes a bundle folder takes it first (the dossier here; the claim, the ingest and the prune in story 3); so a rename of the folder needs no open file inside it (Windows), and a replaced folder cannot bring another lock (Linux)"
  - id: d9
    item: "bundle.json names the subject (the scene of --seam and the scene before it), the document path, the inputs sha, the content identity, and for each side (A-last, B-first) the media id, the content hash of the clip and the frame number: always, also for a label whose picture is missing and in a bundle without frames; it names no role"
  - id: d10
    item: "provenance: the identity block and bundle.json hold the episode id of each of the two scenes (an id of the Studio data, never a text of it); the switch --only-episode <id> refuses a seam whose two scenes are not BOTH of that episode, before a frame is cut and before a file is written, with exit 1 and the reason; the measure and the proof of this epic pass it always (s4, s5)"
  - id: d11
    item: "the command opens the Studio database for reading only and writes no row; a test runs it on a scratch world and compares the row counts of every table before and after"
  - id: d12
    item: "a scene with no scene before it in its splice group, and a scene with no current clip, are refused with the reason"
# ---- stories/s2-studio-dossier/tasks/t2-seam-frames/task.yaml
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
# ---- stories/s2-studio-dossier/tasks/t3-dossier-tests/task.yaml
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
    item: "--only-episode with the episode of both scenes writes the bundle with that id in the identity block and in bundle.json; with a seam whose scene before is of another episode it is refused and no folder, no file and no frame is made"
  - id: d7
    item: "the pull request of this story is opened and gated when the story is done, and is NOT merged then: it waits for the live contract test of story 3 and merges at the end of story 3, under the merge rule (SPEC, section I; s3 t4); story 3 is built on this branch, and s4 takes the dossier command from it and names the commit"
  - id: d8
    item: "the dossier of a seam whose scene has an open issue in the log does not hold the text of that issue"
  - id: d9
    item: "the frame step runs against a fake frame tool in the tests (no ffmpeg, no container); one test that needs the container is skipped when it is not there and says so"
  - id: d10
    item: "dotnet build -m:4 and dotnet test --no-build are green in tools/studio, with the memory cap that the owner set for test runs"
```

## stories/s3-studio-ingest (story.yaml and its task files)

```yaml
# ---- stories/s3-studio-ingest/story.yaml
id: s3-studio-ingest
title: "Studio: studio review ingest writes the accepted findings of one recorded round into scene_issue as consultant, once"
dependsOn:
  - s2-studio-dossier
# ---- stories/s3-studio-ingest/tasks/t1-review-run-table/task.yaml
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
    item: "jinx_studio · tools/studio/Studio.Db/Migrations/550_review_run.sql (the highest migration today is 540): review_run with id, at, subject, inputs_sha, content_sha, bundle_dir, coai_session, round_no, verdict, providers_json, source (live or hold_copy: where the round was read from), accepted, rejected, written, client_key UNIQUE and tx_id; STRICT and insert-only by triggers, like scene_issue"
  - id: d2
    item: "the client_key of a run is the round key, made from the coai session and the round number, and it is UNIQUE: one round has one run row, whoever writes first"
  - id: d3
    item: "every column that comes from coai is a member of the --findings contract (coai s1 t3): verdict, providers_json (its top-level providers as a JSON array; [] for a round with zero findings), coai_session and round_no; a test fails when the contract fixture lacks a member for one of them"
  - id: d4
    item: "a store type (ReviewRunStore) adds and reads rows; \"was this input reviewed\" is one query by inputs_sha"
  - id: d5
    item: "growth: one row of about 400 bytes for each ingested round; at 20 reviews a day that is about 3 MB a year; kept forever, with the database"
  - id: d6
    item: "tests on a scratch database: the migration runs on an empty database and on a copy of the schema at 540; an update and a delete of a row are refused"
# ---- stories/s3-studio-ingest/tasks/t2-ingest-command/task.yaml
id: t2-ingest-command
title: "The command studio review ingest: read the recorded round from coai, map the accepted findings to issues, write each once"
kind: code
complexity: 8
dependsOn:
  - t5-claim-and-copy
parallel: false
security: true
files: []
dod:
  - id: d1
    item: "jinx_studio · tools/studio/Studio.Cli/ReviewCommand.cs and Studio.Core/Review/ReviewIngest.cs: studio review ingest --bundle <dir> --session <id> --round <n> [--dry-run] [--coai-mcp <path>] starts coai-mcp --findings with the three round values as an argv (no shell), with a timeout of 30 seconds and a limit of 4 MB of output, and reads its JSON"
  - id: d2
    item: "the order, under the lock of the bundle (s2 t1), taken first and held to the end: the unique run key is looked up FIRST, before coai is asked and before any check of the round or of the seam; a round that is already written (\"already ingested\") releases its own claim and copy (t5), reports, writes no row and ends with exit 0, also when the scene was edited or a clip was replaced since; so an ingest that died right after its commit leaves no claim for ever; then come the round state, the files, the destination, and the transaction"
  - id: d3
    item: "before anything is written the command proves that the recorded round reviewed THIS bundle: the inputs field of the round (coai s1 t3) must hold the sha256 of dossier.md as the document, and its sent attachments must be, as a set of label and sha256, the cut labels of bundle.json (none for a bundle without frames); any difference, a bundle.json that changed after the round, a missing bundle folder and a coai-mcp whose answer has no inputs field are refused with the difference named, and no row is written"
  - id: d4
    item: "the round must be RESOLVED: the answer of --findings must say roundState resolved (coai s1 t3); an unresolved round, also one with zero findings, and an answer without the member (an older coai-mcp) are refused with the words to resolve the round first, and no row is written"
  - id: d5
    item: "the files are checked, not only the manifest: under the lock, the ingest reads dossier.md and every frame file that bundle.json names as cut, and the sha256 and the size of each must be those of bundle.json AND of the document and the sent attachment that the round recorded; a frame replaced, cut short, removed or added after the round is refused with its label, and no row is written"
  - id: d6
    item: "the destination comes from the reviewed document: the scene, and the media id, the clip hash and the frame number of both sides, are read from the identity block of dossier.md, whose hash the round holds; bundle.json must say the same in every field, and a difference in any one of them (the subject scene, the scene before, a media id, a clip hash, a frame number) refuses the ingest and names the field"
  - id: d7
    item: "the seam must still be what was reviewed, and that check is ATOMIC with the write: the ingest opens the ONE write transaction of the Studio database as an immediate transaction (no other connection can change a row before the commit) and INSIDE it computes the inputs sha of the seam again from the rows and the clip files as they are now; a seam that changed (an edited scene text, a replaced clip, a seam check that ran again) is refused with the words to make the dossier and the review again; the identity of a clip is its content, so right before the commit, still inside the transaction, each of the two clip files is hashed again in full (sha256; no shortcut by size or time of change), and a difference rolls the transaction back (the re-hash, and not a shared lock: SPEC, section C)"
  - id: d8
    item: "only a finding whose resolution is accepted becomes an issue; a rejected one and one with no resolution are counted in the review_run row and are not written"
  - id: d9
    item: "the mapping of a finding to an issue: the scene is ALWAYS the scene of --seam (the scene after the join: the subject scene of the identity block), also when the finding rests on the frame of the clip before; the author kind is consultant, the author name the providers of the finding (at most 80 characters), the stage seam; the text is the title, the why and the fix of the finding and one last line with the coai session and round"
  - id: d10
    item: "the label of a finding: a finding names a label when its title, its why or its fix holds a label of bundle.json as a whole word, without case; it names one label: that label; it names both, or none: B-first; the media id and the frame number of the issue are those of the chosen side in the identity block, which holds them for both sides also when the bundle has no attachments or the picture of that label is missing; so an issue of a text-only round carries the clip and the frame of its side too"
  - id: d11
    item: "one transaction: the run row and every issue of a round are written in that same write transaction, after the check of the seam; the run row with its unique round key and its source (live or hold_copy) goes first, then each issue (SceneIssueStore gets a method that adds inside an open write, with the same checks as Add); a failure at any point leaves no row of this round, and a round is so ingested completely or not at all"
  - id: d12
    item: "the category is the tag in square brackets at the start of the finding title when it is one of the categories of the log; every other case is the category other, and the tag stays in the text"
  - id: d13
    item: "the client key of an issue is the first 32 hex characters of sha256 over the coai session, the round number and the ordinal of the finding; two ingests of the same round at the same time end with one run row and each issue once (the unique round key inside the transaction decides, and the loser says \"already ingested\"); a new round on changed inputs has other values and writes new issues"
  - id: d14
    item: "every text from coai is data: it is cut to the limits of the log (5000 characters), control characters are removed, and nothing of it is run or used as a path"
  - id: d15
    item: "--dry-run opens the database for reading only (it makes the same checks of the round state, of the files and of the seam inside a read transaction), writes nothing and prints each issue it would add with its client key and if that key is already there; with --hold <reason> a dry run that passed also writes the claim and the copy of this round (t5): files in the bundle folder, not rows"
  - id: d16
    item: "an old coai-mcp that does not know the mode (exit 64), a round that is not recorded (exit 69) and a database that cannot be read (exit 74) each end the command with exit 1 and a sentence that names the cause; no issue is written"
# ---- stories/s3-studio-ingest/tasks/t3-ingest-tests/task.yaml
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
    item: "the round state: an unresolved round with findings, an unresolved round with zero findings and an answer without roundState are each refused with no row; a resolved round with zero findings writes the run row with every count 0 and no issue"
  - id: d5
    item: "the files: with bundle.json untouched, a frame file replaced by other bytes of the same size, a frame cut short, a frame removed and a dossier.md edited after the round are each refused by the ingest and by the hold, with the label or the file named"
  - id: d6
    item: "the binding: a round whose document hash differs from the bundle, a round with one attachment hash that differs, a round that reviewed one frame while the bundle now has two (a retried cut), and an answer with no inputs field are each refused with the difference named, and every table is as it was"
  - id: d7
    item: "each field of the destination: one case for each field of bundle.json that is changed after the round (the subject scene, the scene before, and for each side the media id, the clip hash and the frame number: eight cases); each is refused and names its field, and every table is as it was"
  - id: d8
    item: "the current seam: a scene text edited in the scratch database after the round, and a clip file replaced after the round, are each refused as a changed seam; and a change BETWEEN the check and the commit (a hook of the test right after the check): the edit of the scene text from a second connection cannot land inside the transaction (it waits for the lock or fails busy, and the rows of the ingest are those of the checked seam), and a clip file replaced at the hook by other bytes of the SAME size and time of change is found by the re-hash and rolls the transaction back, with no run row and no issue"
  - id: d9
    item: "the contract: the fake coai-mcp answers the fixture findings-contract.json of coai s1 t3 (a copy, its hash in the test); the live contract test runs the BUILT coai-mcp on the data folder of s1 t3 and compares the shape, the round state, the verdict and the providers: outside a delivery it is skipped with a named reason when no path is given; before a Studio pull request merges (the merge rule of the SPEC) and in the proof (s5 t2) the path is required: a missing path or binary FAILS the run, and the result, with the commit of the coai binary, is recorded in the body of the pull request and in the results file"
  - id: d10
    item: "the mapping: a finding that names A-last gets the media id and frame of the side before and the scene of --seam; one that names both labels, and one that names none, get B-first; in a bundle without frames a finding gets the media id and frame of B-first from bundle.json"
  - id: d11
    item: "the transaction: a failure injected after the second issue of three leaves no run row and no issue, and the next ingest writes all three; two ingests of the same round started at the same time write one run row and three issues, and one of them says \"already ingested\"; an ingest that is killed right after its commit (a hook of the test) leaves its claim behind; then the scene text is edited; the retry of the same round still says \"already ingested\" (the run row is looked up first, so it is not refused as a changed seam), writes no row and removes that claim and its kept copy"
  - id: d12
    item: "a finding with an unknown tag gets the category other; a title of 9000 characters is cut; a text with a control character is written without it"
  - id: d13
    item: "a held round: its delayed ingest works, removes the claim and the copy, and writes source live; when the fake no longer knows the round (69) the ingest works from the copy and writes source hold_copy"
  - id: d14
    item: "the three exit codes of the fake (64, 69, 74) each end with exit 1 and no row; --dry-run leaves every table as it was"
# ---- stories/s3-studio-ingest/tasks/t4-hold-and-prune/task.yaml
id: t4-hold-and-prune
title: "studio review prune and hold --list / --release: never a folder that a round still claims; the merge gate of story 3"
kind: code
complexity: 4
dependsOn:
  - t3-ingest-tests
parallel: false
security: false
files: []
dod:
  - id: d1
    item: "jinx_studio · tools/studio/Studio.Cli/ReviewCommand.cs and Studio.Core/Review/ReviewRetention.cs, tests in Studio.Tests/ReviewRetentionTests.cs, red first: studio review prune [--dry-run] removes a dossier folder when holds/ has no claim (t5) and its bundle.json is older than 30 days; a folder with any claim is never pruned, whatever its age; it prints each folder it removes and each it keeps with the reason"
  - id: d2
    item: "studio review hold --list shows every claim with its age, and studio review hold --release <dir> --session <id> --round <n> removes one on purpose, through the release of t5"
  - id: d3
    item: "hold against prune is one protocol with one owner at a time, by the lock of the bundle, which lies OUTSIDE the folder (s2 t1: .locks/<inputs sha>.lock in the review root): under it the prune reads the claims and the age again, renames the folder to a tombstone name in one step and deletes the tombstone; no file of the folder is open then, so the rename works on Windows, and a folder that was replaced on Linux cannot bring a lock of its own; a hold or an ingest on a folder that the prune took fails with the words that the bundle is gone"
  - id: d4
    item: "an incomplete folder (no bundle.json) is removed by the prune when it is older than 24 hours, under the same lock; ownership is checked before any removal: the folder lies directly in the review root, is not a link, and holds the start marker that the dossier command wrote; everything else in the root is left alone and named, except .locks, the folder of the tool, whose files are never deleted"
  - id: d5
    item: "a run row does not keep a folder: the row holds the hashes, and the frames can be cut again; so the folders stay bounded"
  - id: d6
    item: "growth: a hold has no end date, so prune prints at each run the count and the bytes of the held folders; about 2 MB for each hold"
  - id: d7
    item: "tests with a clock of the test: a bundle of 31 days with a claim stays after a prune; without one it is removed, and its ingest is then refused with the words to make the dossier and the review again; two claims, one released: the folder stays; a prune that races a hold, in both orders (a hook of the test between the check and the rename): the claim is written and the folder stays, or the folder is gone and the hold fails, never a claim inside a removed folder; a prune that races an ingest: the ingest finishes on the whole bundle or is refused before any row; a folder that was renamed or replaced still meets the same lock, by its path outside the folder; an incomplete folder of 25 hours is removed and one of 1 hour stays; a foreign folder and a link in the root are not touched; --dry-run removes nothing"
  - id: d8
    item: "the merge gate of story 3 is here, in its last task: the pull request of story 2 (it waited for the live contract test, s2 t3) and then the pull request of this story are merged by the agent only under the merge rule of the SPEC (section I, the answer of the owner to question 5): the Studio tests, the live contract test among them, and the coai gate on the exact head, recorded in the body with the head and the base; a moved commit means a new run before the merge"
# ---- stories/s3-studio-ingest/tasks/t5-claim-and-copy/task.yaml
id: t5-claim-and-copy
title: "The claim of one round on a bundle, with a pinned copy of the round: written, checked and released under the lock of the bundle"
kind: code
complexity: 4
dependsOn:
  - t1-review-run-table
parallel: false
security: false
files: []
dod:
  - id: d1
    item: "jinx_studio · tools/studio/Studio.Core/Review/ReviewClaims.cs, tests in Studio.Tests/ReviewClaimsTests.cs, red first; built before the ingest (t2), which calls it; every step runs under the lock of the bundle (s2 t1)"
  - id: d2
    item: "a hold is the retention claim of ONE round on a bundle: a file of its own in the folder holds/ of the bundle, named by the coai session and the round, with the content sha, the reason and the date; it is written only after the files of the bundle were checked under the lock (the dry run of t2 with --hold <reason> calls it); two rounds on one bundle have two claims"
  - id: d3
    item: "a hold PINS what it waits for: coai may remove an old round, so the claim keeps an immutable copy of the resolved round: the bytes of the --findings answer in holds/<session>-<round>.findings.json (a temp file and a rename, read-only), with its sha256 and size in the claim; a later ingest asks coai first: a round that is there must equal the copy in every finding, resolution and input, else the ingest is refused (the round changed after the hold); a round that coai no longer has (exit 69) is taken from the copy after its sha256 was checked against the claim, and the run row then has source hold_copy; a copy whose hash does not match is refused"
  - id: d4
    item: "the release is defined: a real ingest that committed, the retry of such an ingest (t2) and studio review hold --release (t4) each remove the claim AND the copy of that ONE round (the claim file first: a copy without a claim is removed by the next prune); the claims of other rounds stay, and so does the folder; nothing else removes a claim"
  - id: d5
    item: "tests: a claim and its copy are written with a temp file and a rename; a copy with one changed byte is refused; a live round that differs from the copy is refused; a round that the fake coai-mcp no longer knows (69) is read from the copy; a release removes the files of exactly one round and leaves the claim of another"
```

## stories/s4-seam-roles-text (story.yaml and its task files)

```yaml
# ---- stories/s4-seam-roles-text/story.yaml
id: s4-seam-roles-text
title: "The two seam roles as files of jinx_studio, and the text-only role measured on the four known seam defects"
dependsOn:
  - s1-roles-on-request
  - s2-studio-dossier
# ---- stories/s4-seam-roles-text/tasks/t1-role-files-and-answers/task.yaml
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
    item: "every pair of the measure is of episode 1 (the condition of the owner, 2026-12-13): the answer sheet names the episode id of each defect and each clean pair, each dossier is made with --only-episode, and a seam defect of the log that is not of episode 1 is not measured (the sheet and the results say how many were)"
  - id: d6
    item: "no role file and no answer sheet is copied into the coai repository"
# ---- stories/s4-seam-roles-text/tasks/t2-text-only-measure/task.yaml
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
    item: "one document round for each seam defect of episode 1 (four are known), with roles repo:StudioSeamText and the dossier made with --no-frames and --only-episode: at most 12 reviewer calls; each round is resolved by the main AI and every finding gets its decision"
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

## stories/s5-visual-measure-proof (story.yaml and its task files)

```yaml
# ---- stories/s5-visual-measure-proof/story.yaml
id: s5-visual-measure-proof
title: "The visual seam role measured on the known seam and four clean pairs, the whole road proven on a scratch Studio, the documents"
dependsOn:
  - s3-studio-ingest
  - s4-seam-roles-text
# ---- stories/s5-visual-measure-proof/tasks/t1-visual-measure/task.yaml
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
    item: "how the picture round of E1 reaches this work (SPEC, section I): before this task the E2 branch of this repository merges the E1 branch at the commit where E1 story 3 is green (a merge, never a rebase); the binary of the measure is built from that merge, and its commit is named in the results"
  - id: d2
    item: "the known seam is the join of scene 01b with scene 02 of episode 1 (issue 13 of the log); with the four clean pairs that is 5 cases, 2 rounds each on 3 vendors: 30 reviewer calls, with roles repo:StudioSeam and the two frames as attachments; each repeat is a new review (newReview) with the same inputs"
  - id: d3
    item: "frames go only to the vendors that the owner allowed for frames (BUDGET.md question 3: all three, on 2026-12-13) and that have both proofs: the confinement probe of E1 (P6) and the local proof of s1 t4, whose results the file quotes; the provider row of a vendor without them is switched off (no frame and no repository role), the planned calls shrink with it, and the file names who was asked; with no vendor left this task is not run and the epic report says that the visual half of doneWhen line 1 is open"
  - id: d4
    item: "provenance before any frame is attached: every dossier of this task, replacement pairs too, is made with --only-episode and the id of episode 1; before a round starts the harness reads the episode ids of both scenes from bundle.json and refuses a bundle that is not of episode 1; the results list the check for each pair (the episode id, pass), and a pair that fails it is never sent"
  - id: d5
    item: "a round COUNTS only when all of this holds: every vendor that was asked answered (no failed and no timed out reviewer), every finding of the round is resolved, and the attachments list of the answer shows both intended labels as sent with the hashes of the bundle; a round that does not count is repeated from the 18 calls of reserve and is listed in the file with the reason"
  - id: d6
    item: "the whole measure of E2 (s4 t2 and this task) makes at most 60 reviewer calls; the file counts the calls for each vendor and the rounds that did not count"
  - id: d7
    item: "for the known seam the file records for each round and vendor: named yes or no by the answer sheet, before the findings were merged and after the main AI resolved them"
  - id: d8
    item: "for each clean pair the file records for each round: the count of accepted findings of severity major or higher; a real defect that a review finds on a \"clean\" pair is recorded, the pair is replaced by another one and the file says so"
  - id: d9
    item: "the file states one of the three results of the rule of use, by the table of the SPEC (section D): PASS, FAIL or INCONCLUSIVE (fewer than two counted rounds in any of the five cases, also when the reserve is spent); the visual role is offered for the flow of the Studio only on PASS; FAIL and INCONCLUSIVE are results, not failures of the epic"
  - id: d10
    item: "the file in this repository holds numbers only; the full record with the findings is in jinx_studio"
# ---- stories/s5-visual-measure-proof/tasks/t2-end-to-end/task.yaml
id: t2-end-to-end
title: "The whole road: dossier and review read-only on the real data, then the ingest on a scratch Studio: issues as consultant, written once"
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
    item: "the bundle that waits for the owner is made from the REAL data, read-only: studio review dossier --seam for the known seam against the real database (opened for reading) into the real output folder; review_document reviews that bundle with roles repo:StudioSeam and the round is resolved; then studio review ingest --dry-run --hold against the real database, opened for reading: it proves the binding, prints the issues it would write, and writes the claim of this round; the proof compares the row counts of every table of the real database before and after; at most 6 paid model calls; frames go only under the yes of the owner (BUDGET.md question 3; SPEC, section E), and with no vendor that may get frames this round is run with --no-frames and the text role repo:StudioSeamText, and the file says so"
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
    item: "the live contract test of the Studio (s3 t3) runs in this proof against the coai-mcp binary that the proof uses, with the path required: a missing binary fails the proof, it never skips; the results file records the commit of that binary and the result; every dossier of the proof is made with --only-episode and the id of episode 1"
  - id: d8
    item: "the results file holds the commands, the counts and the round values; no finding text and no frame"
# ---- stories/s5-visual-measure-proof/tasks/t3-docs/task.yaml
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
    item: "README.md of this repository says how a call names roles, what a repository role file is, where it lives, its limits and that it is repository text in the place of reviewer instructions, so a change of such a file is reviewed like a change of a test; it lists which providers run a repository role (the table of s1 t4, with the result of its test and the form that was used) and the note of a provider that does not; it documents the answer of --findings with the example of the SPEC"
  - id: d2
    item: "server.md gets the section \"What epoch 5 E2 decided differently\": the roles of the Studio are files of jinx_studio and not built-in roles, and the review_document answer names its round"
  - id: d3
    item: "jinx_studio · tools/studio/README.md lists studio review dossier, ingest, prune and hold with their switches, and says what a claim is, when an ingest is refused (the bundle, the destination or the seam changed) and what the prune removes; docs/studio/HANDOFF_review_roles.md says what was built, what was measured and what was not; PLAN_coai_studio_review.md gets a status line that names this plan (coai · v2/epoch-5/e2-studio-roles/SPEC.md) and which of its parts are built"
  - id: d4
    item: "research/module_tests.md lists the new scenarios of the coai half"
```

## From the epoch BUDGET.md: the 50 h fit of E2

**The result of the epoch** (section 1):

| | Hours |
|---|---|
| The longest lane (E4), wall clock | 37.75 |
| The merge tail (four merges into main in a row; the last check of main) | 2.0 |
| **Planned end** | **39.75** |
| Reserve for CI and gates, 20% of 50 | 10.0 |
| End with the whole reserve used | 49.75 |
| Not assigned | 0.25 |
| **The owner's limit** | **50.0** |

**The hours of E2** (section 2; a lane is not story work plus the sum where stories run side by side):

| Epic | Stories (hours) | Story work | Tasks |
|---|---|---|---|
| [E2 Studio review roles](../e2-studio-roles/SPEC.md) | s1-roles-on-request 10 · s2-studio-dossier 7.25 · s3-studio-ingest 11.5 · s4-seam-roles-text 3 · s5-visual-measure-proof 7.75 | 39.5 | 17 |
| **Sum** | 21 stories | **140.0** | **60** |

| Epic | Plan gate | Security verify | Code gate | CI, 2 fix rounds | Full runs behind the lock | Merge | Sum | **Lane** |
|---|---|---|---|---|---|---|---|---|
| E2 | 1 | 1.5 | 3 (2 here, 1 for the Studio pull requests) | 2 | 1.75 | 1.25 (0.75 here, 0.5 Studio) | 10.5 | **35.75** |

**The lane of E2** (section 3; the order of the merges into main is E3, E1, E2, E4):

| Lane | Agents | How the hours run |
|---|---|---|
| E2 | 2 (A in this repository, B in `jinx_studio`) | plan gate 0–1 · A: s1 1–11 (t1, t4 the closed launch, t2, t3), s4 11–14 · B: s2 1–8.25, s3 8.25–19.75 (t1, t5, t2, t3, t4; the pull request of s2 merges at its end) · **in the wait for E1 s3 (hour 23.25)**: A: the code gate of the coai half 1.5, the security verify of stories 1 to 3 1.0, one full run 0.75; B: the gates 1.0 and the merges 0.5 of the Studio pull requests · the merge of the E1 branch and s5 23.25–31 · the rest (security verify of s5 0.5, the code gate of the change 0.5, CI 2, full runs 1.0, merge 0.75) 31–35.75 |

**The next cut on E2** (section 5 has the four cuts of the epoch in their order; none changes a `doneWhen` line):

| # | Cut | Saves | What is said then |
|---|---|---|---|
| 2 | E2 s3 t4: `studio review prune`; the claim of a round (`--hold`) stays | 2 h (E2) | nothing is pruned in this epoch, so no bundle that waits can be lost; the growth row says "removed by hand" and a todo is written |
