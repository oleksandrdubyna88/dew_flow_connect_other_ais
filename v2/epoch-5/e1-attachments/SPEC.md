# Spec — epoch 5, E1 "Picture attachments on review_document"

> Status: **plan only, nothing built, 2026-12-13. Not approved. No plan gate was run yet: the lead runs it.** Not started: hour 0 is the first code of epoch 5, after epoch 4 E2 closes (the owner's decision of 2026-12-12).
> Scope: `src_mcp` (the tool `review_document`, the document round, the three vendor launches), one new file in `shared/`. No file of `src_vs_code` and no file of `src_server` changes.
> Written by the planner from `v2/` and the code at main `62f7dc2c`, read-only.
> Parent plan: [PLAN.md](../../PLAN.md); budget and the owner questions: [BUDGET.md](../BUDGET.md); architecture: [server.md](../../architecture/server.md) §13.
> Stories and tasks: the YAML tree under `stories/` (4 stories, 12 tasks, complexity sum 60, no task above complexity 7).

## 0. Goal, and what is there today

Goal: a caller sends a document **and up to 8 pictures** to `review_document`, and the reviewers of the vendors that
can read pictures look at them. This is the base of the video review of the Studio: the Studio cuts frames from its
clips and sends them with a text dossier (E2).

What is there today:

- `review_document` takes `repoPath, branch, purposeText, documentPath, documentText, documentName, newReview, workItem`
  (`src_mcp/src/Tools.cs`). It has no argument for a picture. A document is text of at most 256 KiB
  (`DocumentRules.MaxBytes`), and `.png`, `.jpg` and `.webp` are on the list of files that are **not** a document.
- A document path is confined to the repository of the session after every link is followed (`DocumentReader.Canonical`,
  `CanonicalUnder`). This is the road a picture path must take too.
- A document round runs each reviewer in an **empty** scratch folder (`ScratchDirectory`, prefix `coai-plan-`). The
  prompt says: "no tool you can call … do not try to read a file" (`ReaderMaterial.Change` in `ReviewerPrompt.cs`). So a
  picture round needs its own words.
- The launches: claude gets `--add-dir <folder>` and a list of denied tools; codex runs `exec -s read-only -C <folder>`
  and has no picture flag today; agy runs `--mode plan` with a reader agent. No launch of a reviewer was ever measured
  with a picture.
- `SkippedRole(Role, Reason)` exists and reaches the answer in the reviewers sentence. This is the place of "skipped
  with a note".
- The chat of the extension can already send a picture to claude and agy by a path
  (`research/PLAN_a_picture_in_the_question.md`). That is another launch shape (a chat, not a reviewer), and codex was
  not tested there. Nothing of it is reused as a fact: story 1 measures the reviewer shape.
- `shared/runtime-capabilities.json` is the admission table of `consask`. Both halves generate code from it. It holds
  nothing about pictures.

## 1. Decisions that change server.md

1. **The capability record is a file of its own**: `shared/picture-capabilities.json`. server.md §13 says "a capability
   map in `runtime-capabilities.json`". That file is the consask table and both halves generate from it; a new column
   there changes two generators for a fact that only the server reads.
2. **The type of a picture is read from its bytes**, never from the name and never from the `mime` argument. A `mime`
   that differs from the bytes makes the picture skipped.
3. **The pictures are copied into the scratch folder of the round under fixed names** (`picture-01.png`). No reviewer
   gets a path of the caller, and no folder of the repository is opened to a reviewer.
4. **Video is not accepted.** The caller cuts the frames. (server.md §13 says the same; it is repeated because the
   doneWhen line names the Studio as the one who cuts.)
5. **A Team server row is skipped in a picture round.** Its wire (`ReviewRequestDto`) has one prompt string and no
   place for a file. Sending pictures to a Team server is later work.

## A. Story 1: the measure

One measure decides what the product may do. It uses **synthetic** pictures only: each shows a random word of 8
letters and a shape. A vendor "reads" a picture when its answer holds the word. Six points (P1 to P5 and the table):
the launch shape, codex by `-i` and by a path, two and eight pictures in one launch, broken files, and a 20 MB file.
At most 40 paid calls.

The result is `RESULTS_s1_pictures.md` and the shipped record `shared/picture-capabilities.json`:

| Member | Meaning |
|---|---|
| `status` | `measured`, `failed` or `unmeasured` |
| `delivery` | the road that worked: `path-in-prompt` or `image-flag` |
| `formats` | of png, jpg, webp |
| `measuredOn`, `source`, `version` | the date, the heading of the results file, the CLI version (history only: ledger entry 1.8, no code reads it to decide) |

A runtime that was not launched is `unmeasured`, never `failed`. Only claude, agy and codex can be measured here.

**When codex fails the measure**: the record says `failed`, a codex row is skipped with a note in every picture round,
and doneWhen line 2 is met by its own words ("codex (if measured)"). It is a result, not a failure of the epic.

## B. The argument `attachments`

```
attachments: [ { path: "output/…/A-last.png", label: "A-last", mime: "image/png" (optional) }, … ]
```

| Rule | Value | When it fails |
|---|---|---|
| Entries | at most 8 | the call is refused |
| Label | 1 to 32 characters of letters, digits, `-`, `_`; unique without case | the call is refused |
| Path | a regular file inside the repository of the session, after every link | the **call** is refused, nothing is read |
| Type | png, jpeg or webp by the first bytes | the picture is **skipped** with a note |
| Size of one picture | at most 20 MB | skipped with a note |
| Size of all ready pictures | at most 50 MB | the picture that passes the sum is skipped, in list order |
| Header | the width and height can be read | skipped with a note |
| Missing file, zero bytes | | skipped with a note |
| No picture ready | | the call is refused, with each label and its reason |

Two kinds of failure, on purpose. A path that tries to leave the repository is an attack or a caller bug: the whole
call stops. A file that is there but is not a readable picture is the case of doneWhen line 3 ("an unreadable frame is
skipped with a note"): the round goes on with the others, and the prompt tells the reviewers which label is missing.

A call without `attachments` is unchanged, to the byte (a test compares the prompt and the argv with a recording made
before the epic).

## C. The picture round

1. `AttachmentReader` opens each file **once**, with a size limit, hashes it (sha256) and decides ready or skipped.
2. `PictureStaging` writes the ready pictures into the scratch folder of the round as `picture-NN.<ext>` from the bytes
   that were hashed, and checks the hash after the write.
3. The prompt uses a new reader material. It says: the working folder holds only the named pictures; open each one;
   read and run nothing else. After the document it lists `Image 1 (A-last): picture-01.png`, and for a skipped one
   `Image 3 (wide): not sent — not a png, jpg or webp file`. Then the evidence rule: describe each picture in two lines,
   then judge; a finding that rests on a picture names its label.
4. Each row of the roster is asked or skipped:

| Row | In a picture round |
|---|---|
| claude, agy, codex with `status: measured` | launched, with the delivery of the record |
| the same with `failed` or `unmeasured` | skipped: "it cannot read pictures (failed)" |
| local, api, vibe, kimi | skipped: "it cannot read pictures (unmeasured)" |
| a Team server row | skipped: "it cannot read pictures (a Team server gets no file)" |

5. A skipped row is not a failed reviewer and does not make the round red. When **every** row is skipped the round ends
   `not_reviewed` and says why. It never ends `proceed`.
6. The folder is deleted when the round ends, on every road.

The answer gets the field `attachments` (label, sent or skipped, the reason, type, size, sha256). The session record
keeps the same list and never the bytes or a path. `providers` gets one optional field for each row, `pictures`, from
the shipped record; the description says it is a measurement and not a live probe. The released extension must still
read the answer: its parser runs against a recording with the new field (s3 t3).

A later round of the same document must get its pictures again. When the labels or a hash differ from the round
before, the answer has one note. It is not a refusal: a repaired frame is the normal case.

## D. Security rules

- A picture path takes the road of a document path. The test of links
  (`ALinkCannotCarryTheReaderOutsideTests`) gets the same cases for a picture.
- A file is opened once and never again by name: the staged copy is the bytes that were hashed (no time between the
  check and the use).
- No value of the caller is an item of an argv. An argv holds only staged names, which coai made.
- The reviewer of a picture round gets no tool and no folder beyond what the measure named. The test lists the
  difference to a text round item for item.
- A picture can hold text that tries to give the reviewer orders. The prompt frame says that the pictures are material
  to judge. The reviewer has no write tool and no network tool in a document round, as today.
- SVG is refused (it is text that can load other things). So is every type outside the three.
- The log holds the label, the size and 12 characters of the hash. It never holds a source path beside a staged path.
- Pictures leave this machine only to the vendors that the person enabled, like the text of a document does today.
  The README says so. Every measure of this epic uses synthetic pictures; the one round with real frames is the
  last task and waits for the owner's yes.

## E. Growth and interruption

| Thing | Size | Kept | Removed by |
|---|---|---|---|
| Staged pictures of one round | at most 50 MB | while the round runs | the round, on every end |
| The same after a kill | at most 50 MB for each killed round | at most 6 hours | the scratch sweep that exists (`PruneOldScratchDirs`, prefix `coai-plan-` in `shared/temp-sweep.json`) |
| The attachments list in a session record | about 200 bytes for each picture, at most 8 for each round | with the session | the session retention that exists |

A killed round leaves a session whose last round has no answer, like today. The next call starts a new round and must
send the pictures again.

## F. Not in E1

| Thing | Where |
|---|---|
| Pictures on `review_plan`, `review_code`, `review_feature`, `consask`, `cons` | later, on evidence |
| Pictures to a Team server | later (a wire change of `src_server`) |
| Video, PDF, SVG, a picture by URL | not planned |
| A picture field in the dialog or on a page of the extension | later; a page then uses the UI kit 0.2.0 |
| The roles of the Studio and the write into its issue log | E2 |

## G. Risks, and what was decided

1. **Codex cannot read a picture in the reviewer shape.** Then it is skipped with a note (section A). Two vendors stay.
2. **A vendor invents a description of a broken file.** P4 measures it; this is why coai checks the header itself and
   never sends an unreadable file.
3. **The agy quota** ended during the plan gate of epoch 4. The measure and the proof need about 20 agy calls. When
   the quota is spent, agy stays `unmeasured` and the results say so.
4. **The released extension reads `providers`.** A new optional field must not break it: s3 t3 proves it, and no file
   of the extension changes, so the 2 s start limit is not touched.
5. **A model reads a number in the dossier and reports it as a finding of the picture.** The evidence rule of the
   prompt is the defence; E2 measures how well it holds.

## H. Build order, test plan, Definition of Done

Order: s1 (measure, record) → s2 (argument, reader, staging) → s3 (prompt, delivery, skip, record) → s4 (acceptance,
the real round, docs). E2 story 5 needs s3.

Tests: every code task is red first. The unit tests use the synthetic pictures of s1. The acceptance (s4 t1) runs the
real binary with FakeCli rows. One real round (s4 t2) uses two frames that the Studio cut from episode 1, in a session
opened on the `jinx_studio` repository; this repository gets the labels, sizes and hashes only, and no frame. A frame is
sent only to a vendor the owner allowed for frames (question 3 of [BUDGET.md](../BUDGET.md)); without a yes the real
round is not run on frames, and the results say "not proven on Studio frames".

Done: the three doneWhen lines of `epic.yaml`, each with its evidence in `RESULTS_e1_proof.md`; the security verify of
the four tasks marked `security: true`; the code gate; CI green; the documents of s4 t3.

## Changes to doneWhen

None. The three lines and the title are those of the stub of `epic.yaml`. Only the line `spec: SPEC.md` was added.
