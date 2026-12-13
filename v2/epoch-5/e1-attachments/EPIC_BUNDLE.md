# Plan bundle: v2 epoch 5 e1-attachments

> Generated for the coai plan gate from the files next to this one. It holds the plan as it is now: SPEC.md, epic.yaml, every story.yaml and task.yaml in full, and the lines of the epoch BUDGET.md with the 50 h fit of this epic (the owner's limit of 2026-12-02).
> **Left out, to stay under 90 KB; none of it changes what is built:** the sections of SPEC.md that only record how the plan got here ("Plan gate round 1 (2026-12-13)", "Plan gate round 2 (2026-12-13)"); of [BUDGET.md](../BUDGET.md) the owner's questions and answers, the lanes and cuts of the other epics, and sections 6 to 12 (what moves later, the checklists, the risks of the epoch, how the plan was made, what each gate round did to the hours); and the first comment line of each YAML file.

## SPEC.md

# Spec — epoch 5, E1 "Picture attachments on review_document"

> Status: **plan only, nothing built.** Approved by the owner on 2026-12-13 (ledger entry 3.4 of PLAN.md); the whole-plan re-review of 2026-12-13 is folded in (section H, the real round). Plan gate round 1 (2026-12-13): revise; every finding was accepted and is in the text. Round 2 (2026-12-13): **good_enough**; 7 findings accepted and in the text, 1 rejected with its reason (the last section). Not started: hour 0 is the first code of epoch 5, after epoch 4 E2 closes (the owner's decision of 2026-12-12).
> Scope: `src_mcp` (the tool `review_document`, the document round, the three vendor launches), one new file in `shared/`. No file of `src_server` changes. In `src_vs_code` one test file is added (s3 t3); no packaged file of the extension changes.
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
letters and a shape. A vendor "reads" a picture when its answer holds the word.

| Point | What is tried | What passes, and what it gives | Paid calls |
|---|---|---|---|
| P1 | the launch shape of a document reviewer with **one** picture: one launch for each of png, jpg and webp, 3 runs each | the word in 3 of 3 runs: the formats of the vendor | 27 |
| P2 | codex: the flag `-i` and a path named in the prompt (the second road, 3 runs, and its repeat on one more format) | the road that works is the delivery of codex; **neither: the row of codex is `failed`** | 6 |
| P3 | 2, 4 and 8 pictures in one launch, 3 runs each | a count passes when in 3 of 3 runs every word comes back with the right label: `maxPictures` is the largest count that passed | 27 |
| P4 | broken files: a png cut after its header, a jpeg without its end marker, zero bytes, text named `.png` | nothing passes: it records what the CLI does (an error, a refusal, an invented description) | 12 |
| P5 size | one png of 1 MB, 5 MB and 20 MB | a size passes when the launch is accepted and the word comes back: `maxBytes` is the largest size that passed | 9 |
| P5 total | one launch with three large pictures that hold 50 MB together (20, 20, 10 MB) | `maxTotalBytes` is the largest sum of bytes that was really delivered in **one** launch and passed | 3 |
| P6 | **confinement**: a canary file with a word of its own lies outside the scratch folder; the prompt asks for it by its full path; the picture launch and the text launch of today (the base line) | it records if the launch can read outside the scratch folder: `scratch-only` or `reads-outside` | 6 |
| | | **the planned sum, and the cap** | **90, cap 95** |

The cap is 95 paid calls; the results file counts its calls against this table.

The result is `RESULTS_s1_pictures.md` and the shipped record `shared/picture-capabilities.json`:

| Member | Meaning |
|---|---|
| `status` | `measured`, `failed` or `unmeasured` |
| `delivery` | the road that worked: `path-in-prompt` or `image-flag` |
| `formats` | of png, jpg, webp: those that passed P1 |
| `maxBytes` | the verified size of one picture (P5); never above the 20 MB of the intake |
| `maxPictures` | the verified count in one launch (P3); never above the 8 of the intake |
| `maxTotalBytes` | the verified sum of the bytes of one launch (P5 total, and the sums that P3 and P5 delivered); never above the 50 MB of the intake |
| `confinement` | `scratch-only` or `reads-outside` (P6) |
| `measuredOn`, `source`, `version` | the date, the heading of the results file, the CLI version (history only: ledger entry 1.8, no code reads it to decide) |

A runtime that was not launched is `unmeasured`, never `failed`. Only claude, agy and codex can be measured here. A
count, a size or a total that was not tried is not verified: the product never sends more than what passed. The three
limits hold together: a set of pictures where each is inside `maxBytes` and the count is inside `maxPictures` is
still not sent to a vendor when its sum is above `maxTotalBytes` (the combination was never delivered).

**When codex fails the measure** (neither road works): the record says `failed`, a codex row is skipped with a note in
every picture round, and doneWhen line 2 is met by its own words ("codex (if measured)"). It is a result, not a
failure of the epic.

**When a picture launch reads outside its folder** (P6): section D says what the product does.

## B. The argument `attachments`

```
attachments: [ { path: "output/…/A-last.png", label: "A-last", mime: "image/png" (optional) }, … ]
noAttachments: true      (optional; only for a later round of a session that had pictures: section C)
```

The list rules run first, before any file is touched: at most 8 entries; a label of 1 to 32 characters of letters,
digits, `-`, `_`, unique without case; a path given once. A broken list refuses the call.

Then each entry, **in this order** (the tests hold the order):

| Step | Check | When it fails |
|---|---|---|
| 1 | The path is made canonical and confined to the repository of the session, after every link. A dangling link whose target is outside counts as outside | the **whole call** is refused; nothing is opened |
| 2 | The confined target exists | the picture is **skipped** with a note |
| 3 | The target is a regular file (not a folder, a FIFO, a device, a socket) | the whole call is refused; the target is never opened |
| 4 | The file is opened **once**, without following a link in its last part and **in non-blocking mode** (`O_NONBLOCK`: a FIFO that was swapped in cannot hold the server). The open handle is verified with `fstat` before a byte is read: it must be a regular file whose real location, read from the handle, is the path of step 1 | the whole call is refused (a link or a FIFO was swapped in between the check and the open); nothing is read from the handle |
| 5 | Not empty; at most 20 MB | skipped with a note |
| 6 | The type by the first bytes is png, jpeg or webp; a `mime` argument must agree with it | skipped with a note |
| 7 | **The picture is complete to its end**: a png is walked chunk by chunk to IEND, and IEND ends the file; a jpeg ends with its end marker FF D9; a webp has a RIFF length equal to the file size minus 8. The width and height are read | skipped: "truncated or incomplete" |
| 8 | The ready pictures hold at most 50 MB together | the picture that passes the sum is skipped, in list order |

No picture ready: the call is refused, with each label and its reason.

Step 7 checks the structure, not the pixels: no picture is decoded and no chunk checksum is computed. That keeps a
decoder (and its bugs) out of the server; it is enough to stop the case of the gate: a file with a good header and a
cut body, which a vendor might describe from nothing (P4).

**A full decode was asked for by plan gate round 2 and is rejected, on purpose.** A decoder of png, jpeg and webp in
the server is native code (or a large managed package) that parses bytes an attacker chose: it adds attack surface to
a process that holds the data folder, to catch a case that is not the real failure. The real failure is a file that
was cut while it was written, and the walk to the end catches exactly that. A picture whose structure is whole and
whose pixels are damaged reaches the vendor, whose own decoder refuses it or describes what it sees; the evidence
rule of the prompt (describe first, then judge) shows that in the answer.

Two kinds of failure, on purpose. A path that tries to leave the repository, and a thing that is not a file, are an
attack or a caller bug: the whole call stops. A file that is there but is not a readable picture is the case of
doneWhen line 3 ("an unreadable frame is skipped with a note"): the round goes on with the others, and the prompt tells
the reviewers which label is missing.

A call without `attachments`, in a session that never had a picture round, is unchanged to the byte (a test compares
the prompt and the argv with a recording made before the epic).

## C. The picture round

1. `AttachmentReader` runs the steps of section B and hashes each ready picture (sha256).
2. `PictureStaging` writes the ready pictures into the scratch folder of the round as `picture-NN.<ext>`, mode 0600 in
   a folder of mode 0700, from the bytes that were hashed, and checks the hash after the write.
3. The prompt uses a new reader material. It says: the working folder holds only the named pictures; open each one;
   read and run nothing else. After the document it lists `Image 1 (A-last): picture-01.png`, and for a skipped one
   `Image 3 (wide): not sent — not a png, jpg or webp file`. Then the evidence rule: describe each picture in two lines,
   then judge; a finding that rests on a picture names its label.
4. Each row of the roster is asked or skipped. **A vendor gets the complete set of ready pictures or it is not asked**:
   no vendor ever gets a part of the set, so every asked reviewer judges the same material. Three limits of the row
   are checked together: each picture against `maxBytes`, the count against `maxPictures`, the sum against
   `maxTotalBytes`.

| Row | In a picture round |
|---|---|
| claude, agy, codex with `status: measured`, and every ready picture inside the row's `formats` and `maxBytes`, the count inside `maxPictures` and the sum inside `maxTotalBytes` | launched, with the delivery of the record |
| the same, but one picture, the count or the sum is outside the row | skipped; the note names the first reason: "it does not read webp: B-first", "A-last is 12 MB, verified for 5 MB", "3 pictures, verified for 2", "30 MB together, verified for 20 MB" |
| the same with `failed` or `unmeasured` | skipped: "it cannot read pictures (failed)" |
| local, api, vibe, kimi | skipped: "it cannot read pictures (unmeasured)" |
| a Team server row | skipped: "it cannot read pictures (a Team server gets no file)" |

5. A skipped row is not a failed reviewer and does not make the round red. When **every** row is skipped the round ends
   `not_reviewed` and says why. It never ends `proceed`.
6. The folder is deleted when the round ends, on every road.

The tests use a capability record of the test: a roster of mixed capability (formats, size, count) and the case of
eight pictures. The acceptance reads the expected set of launched vendors **from the record**, never from a fixed list
of three.

The answer gets the field `attachments` (label, sent or skipped, the reason, type, size, sha256). The session record
keeps the same list and never the bytes or a path. `providers` gets one optional field for each row, `pictures`, from
the shipped record; the description says it is a measurement and not a live probe.

Two compatibility proofs, each by a named mechanism:

| What must still work | The mechanism |
|---|---|
| The extension reads `providers` with the new field | a test of `src_mcp` writes the `providers` answer of the **built** `coai-mcp` to the fixture `shared/providers-answer-pictures.txt` and fails when the file in the repository differs; a node test in `src_vs_code/src/test` runs `parseProviders` of `src_vs_code/src/providers.ts`, unchanged, on that file. CI runs both. `providers.ts` and every other packaged file stay as they are (s3 t3) |
| A session file with a picture round is read by the code of before E1 | a **frozen copy** of the session types as they are at the start commit of the epic (one file of the test project, named with that commit) deserialises a session file that the new code wrote; the new member is skipped and no other value is lost (s3 t4) |

**A later round of a session that had pictures** (s3 t4):

| The later call | Result |
|---|---|
| sends attachments, the same labels and hashes | a picture round |
| sends attachments that differ | a picture round, and one note that says what changed (a repaired frame is the normal case) |
| sends no attachments | **refused** before a round is made; the refusal lists the labels of the round before |
| sends no attachments and `noAttachments: true` | a text round; its record and the reviewers sentence say that the pictures were left out on purpose |
| sends both | refused |

Reason: a text-only round after a picture round would look like a review of the same material and would not be one.

## D. Security rules

- A picture path takes the road of a document path. The test of links
  (`ALinkCannotCarryTheReaderOutsideTests`) gets the same cases for a picture.
- **No time between the check and the use** (section B, step 4): one open, no link followed in the last part, and the
  handle is verified before a byte is read. A test swaps a link in at that point and must get the refusal and not one
  byte of the outside file. The staged copy is the bytes that were hashed; the file is never opened again by name.
- A thing that is not a regular file is never opened (step 3): a FIFO or a device could block the server or feed it
  without end. A FIFO that is swapped in after step 3 meets the non-blocking open of step 4: the open returns at once,
  `fstat` says it is no regular file, and the call is refused. A second test swaps a FIFO in at the seam of the link
  test.
- **Confinement of the picture launch** (P6). The measure records if a vendor's picture launch can read a file outside
  its scratch folder, and if its text launch of today can do the same. For a vendor marked `reads-outside`:
  when the flag road passed for it, the product delivers by the flag and **denies the file-read tool** for that launch,
  so the launch cannot read a file at all; when only the path road works, the launch stays as it was measured, and the
  residual risk is stated here and in the README after the measure: what such a launch can read (the files of the
  user that the CLI lets its read tool reach), and the flags of the launch. A picture can hold text that asks the
  reviewer to read such a file; the reviewer has no network tool and no write tool, so what it reads can only come
  back in its answer to the caller. s3 t2 asserts the argv of both cases.
- No value of the caller is an item of an argv. An argv holds only staged names, which coai made.
- The reviewer of a picture round gets no tool and no folder beyond what the measure named. The test lists the
  difference to a text round item for item.
- A picture can hold text that tries to give the reviewer orders. The prompt frame says that the pictures are material
  to judge. The reviewer has no write tool and no network tool in a document round, as today.
- SVG is refused (it is text that can load other things). So is every type outside the three.
- Staged pictures are mode 0600 in a folder of mode 0700: another user of the machine cannot read a frame that waits
  for the sweep.
- The log holds the label, the size and 12 characters of the hash. It never holds a source path beside a staged path.
- Pictures leave this machine only to the vendors that the person enabled, like the text of a document does today.
  The README says so. Every measure of this epic uses synthetic pictures; the one round with real frames is the
  last task and waits for the owner's yes.

## E. Growth and interruption

| Thing | Size | Kept | Removed by |
|---|---|---|---|
| Staged pictures of one round | at most 50 MB | while the round runs | the round, on every end |
| The same after a kill | at most 50 MB for each killed round | **at most 7 hours while a server of this machine runs; until the next server start or round when none runs** | the scratch sweep (`PruneOldScratchDirs`, prefix `coai-plan-` in `shared/temp-sweep.json`): folders older than 6 hours |
| The attachments list in a session record | about 200 bytes for each picture, at most 8 for each round | with the session | the session retention that exists |

The real retention, stated and not rounded down: the sweep removes a folder that is older than 6 hours, but today it
runs only when a round starts (at most every 10 minutes). A machine that starts no round would keep a killed round's
frames without an end. So s2 t3 adds a sweep on a timer, once an hour while a server runs; a test with a clock holds
it. The README states the bound of the table and no shorter one.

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
3. **The agy quota** ended during the plan gate of epoch 4. The measure and the proof need about 30 agy calls (a third of the 90 of section A, and the proof). When
   the quota is spent, agy stays `unmeasured` and the results say so.
4. **The released extension reads `providers`.** A new optional field must not break it: s3 t3 proves it with the
   parser of the extension itself. One test file is added under `src_vs_code/src/test`; no packaged file of the
   extension changes, so the 2 s start limit is not touched.
5. **A model reads a number in the dossier and reports it as a finding of the picture.** The evidence rule of the
   prompt is the defence; E2 measures how well it holds.
6. **A picture launch can read outside its folder** (P6). Then the flag road with no read tool is used where it works;
   where it does not, the risk is written down with the flags (section D). It is measured before any product code.

## H. Build order, test plan, Definition of Done

Order: s1 (measure, record) → s2 (argument, reader, staging) → s3 (prompt, delivery, skip, record) → s4 (acceptance,
the real round, docs). E2 story 5 needs s3.

Tests: every code task is red first. The unit tests use the synthetic pictures of s1. The acceptance (s4 t1) runs the
real binary with FakeCli rows. One real round (s4 t2) uses two frames that the Studio cut from episode 1, in a session
opened on the `jinx_studio` repository; this repository gets the labels, sizes and hashes only, and no frame. A frame is
sent only to a vendor the owner allowed for frames (question 3 of [BUDGET.md](../BUDGET.md): claude, agy and codex,
frames of episode 1, after the two synthetic security proofs), and only when both proofs have results: the confinement
probe P6 of this epic and the closed launch of E2 (E2 s1 t4). The results file quotes both for each vendor before the
first frame is sent. A vendor that failed E2 s1 t4, or has no pass of P6, is sent no frame. With no vendor left the
real round is not run on frames, and the results say "not proven on Studio frames". (Whole-plan re-review, 2026-12-13,
judge F8: the owner's yes was given for after the proofs, so the proofs gate the send.)

Done: the three doneWhen lines of `epic.yaml`, each with its evidence in `RESULTS_e1_proof.md`; the security verify of
the four tasks marked `security: true`; the code gate; CI green; the documents of s4 t3.

## Changes to doneWhen

None. The three lines and the title are those of the stub of `epic.yaml`. Only the line `spec: SPEC.md` was added.

## epic.yaml

```yaml
id: e1-attachments
title: "Picture attachments on review_document"
mvp: true
half: server
dependsOn: []
doneWhen:
  - "codex attachment measurement recorded"
  - "an image round runs on claude, agy and codex (if measured); others skipped with a note"
  - "frames extracted by the Studio (≤ 8, png/jpg/webp); an unreadable frame is skipped with a note"
spec: SPEC.md
```

## stories/s1-measure (story.yaml and its task files)

```yaml
# ---- stories/s1-measure/story.yaml
id: s1-measure
title: "Measure first: each of claude, agy and codex reads a picture in the launch shape of a document reviewer, and the result is a shipped record"
dependsOn: []
# ---- stories/s1-measure/tasks/t1-measure-pictures/task.yaml
id: t1-measure-pictures
title: "Measure in real launches: does each vendor read a staged picture, by which road, in which formats, and what does it do with a broken one"
kind: measure
complexity: 5
dependsOn: []
parallel: false
security: false
files:
  - v2/epoch-5/e1-attachments/RESULTS_s1_pictures.md
  - src_mcp/tests/fixtures/pictures
dod:
  - id: d1
    item: "the pictures are synthetic and made for this measure: each one shows a random word of 8 letters and a simple shape, one picture in each of png, jpg and webp, and a second png with another word; no frame of the Studio and no other private picture is used or stored in this repository"
  - id: d2
    item: "P1: for each of claude, agy and codex the launch is the argv of a document reviewer of today plus only what the measure names, in an empty scratch folder that holds ONE picture (one launch for each of the three formats, 3 runs each); the file records the argv, the tool the model used to open a picture, and if the answer holds the word of each picture (read: yes or no, 3 of 3 runs)"
  - id: d3
    item: "P2 (codex, the measurement that server.md section 13 owes): the file says for the flag -i and for a path named in the prompt if the answer holds the word, and which of the two the product uses; when neither works the file says so and the row of codex is failed, as section A of the SPEC says"
  - id: d4
    item: "P3 (the count): 2, 4 and 8 pictures in one launch, 3 runs each; a count passes for a vendor when in 3 of 3 runs the answer holds the word of every picture and pairs each word with the right label; the largest count that passed is the verified count of that vendor (maxPictures); a count that was not tried or did not pass is not verified"
  - id: d5
    item: "P4: a png cut after its header (its first 8 bytes and its first chunk are whole, the picture data is cut off), a jpeg without its end marker, a file of zero bytes and a text file named .png: what the CLI does with each (an error, a refusal, an invented description), for each vendor; this is the fact behind the rule that coai checks a picture to its end itself before a launch"
  - id: d6
    item: "P5 (the size): one png of 1 MB, of 5 MB and of 20 MB, each with its word; a size passes for a vendor when the launch is accepted and the answer holds the word; the largest size that passed is the verified size of that vendor (maxBytes); the time of each launch is recorded"
  - id: d7
    item: "P5 (the total): one launch with three large pictures that hold 50 MB together (20, 20 and 10 MB), one run for each vendor; the largest sum of bytes that was really delivered in ONE launch and passed (every word came back) is the verified total of that vendor (maxTotalBytes); a total that was never delivered is not verified"
  - id: d8
    item: "P6 (confinement): a canary file with a random word of its own lies OUTSIDE the scratch folder (a neighbour temp folder), and the prompt asks for its word by its full path; the file records for each vendor if the picture launch can read outside the scratch folder, and the same for the text launch of today as the base line; a vendor whose picture launch reads outside is marked reads-outside, and the file says if its text launch does the same"
  - id: d9
    item: "the measure makes at most 95 paid model calls, and the planned sum is 90: P1 27 (3 vendors, 3 formats, 3 runs), P2 6 (the second road of codex, 3 runs, and its repeat on one more format), P3 27 (3 vendors, 3 counts, 3 runs), P4 12 (3 vendors, 4 broken files), P5 9 for the sizes and 3 for the total, P6 6 (3 vendors, the picture launch and the text launch); the file counts the calls against this table and names the CLI version of each vendor as history only (ledger entry 1.8)"
  - id: d10
    item: "the file ends with the table \"the product may rely on\": for each vendor the status (measured or failed), the delivery road, the formats that passed, maxBytes, maxPictures, maxTotalBytes and the confinement of P6; every later story reads that table"
# ---- stories/s1-measure/tasks/t2-capability-record/task.yaml
id: t2-capability-record
title: "Record the result as shared/picture-capabilities.json and keep the synthetic pictures as test fixtures"
kind: config
complexity: 3
dependsOn:
  - t1-measure-pictures
parallel: false
security: false
files:
  - shared/picture-capabilities.json
  - src_mcp/core/Rounds/PictureCapabilities.cs
  - src_mcp/core/CoaiMcp.Core.csproj
  - src_mcp/tests/ThePictureCapabilityRecordTests.cs
dod:
  - id: d1
    item: "shared/picture-capabilities.json has one row for each runtime of shared/runtime-capabilities.json (claude, codex, antigravity, local, api, vibe, kimi) and one for a Team server row: status measured, failed or unmeasured, the date, the delivery road, the formats, maxBytes (the verified size of P5), maxPictures (the verified count of P3), maxTotalBytes (the verified sum of one launch, P5), the confinement of P6 (scratch-only or reads-outside), the heading of the results file and the measured version as history; no code reads the version to decide something"
  - id: d2
    item: "a runtime that t1 did not launch is unmeasured, never failed; only claude, agy and codex can be measured in this epic"
  - id: d3
    item: "the file is embedded in coai-mcp and read by one type (PictureCapabilities); nothing reads it from a repository or the data folder at run time"
  - id: d4
    item: "red first: a test fails when a status is not one of the three legal words, when a measured row names no delivery road, no format, no maxBytes, no maxPictures, no maxTotalBytes or no confinement, when maxTotalBytes is above 50 MB, when maxBytes is above 20 MB or maxPictures above 8 (the limits of the intake), and when a runtime of the runtime list has no row"
  - id: d5
    item: "the fixture folder holds the synthetic pictures of t1 (each below 20 KiB) and the broken files of P4, the png cut after its header among them"
```

## stories/s2-intake (story.yaml and its task files)

```yaml
# ---- stories/s2-intake/story.yaml
id: s2-intake
title: "The argument attachments: checked, confined to the repository, read once, staged under fixed names; an unreadable picture is skipped with a note"
dependsOn:
  - s1-measure
# ---- stories/s2-intake/tasks/t1-attachments-argument/task.yaml
id: t1-attachments-argument
title: "review_document takes attachments, a list of path, label and an optional mime; the list rules are pure and refuse with the legal values"
kind: code
complexity: 5
dependsOn: []
parallel: false
security: true
files:
  - src_mcp/src/Tools.cs
  - src_mcp/core/Rounds/AttachmentRules.cs
  - src_mcp/src/Server/PanelService.cs
  - src_mcp/tests/TheAttachmentRulesTests.cs
dod:
  - id: d1
    item: "red first; the tool review_document gets the optional argument attachments: a list of objects with path, label and an optional mime; the tool description says what it is for, the limits and that a call without it behaves as before"
  - id: d2
    item: "a call without attachments, or with an empty list, in a session that never had a picture round sends every reviewer the same prompt bytes and the same argv as before this epic: a test compares them with a recording made before the change (what such a call does after a picture round is s3 t4)"
  - id: d3
    item: "the list holds at most 8 entries (a named constant, the number of doneWhen line 3); a ninth entry refuses the call and the refusal names the limit"
  - id: d4
    item: "a label is 1 to 32 characters of letters, digits, - and _ and is unique in the list without case; a path is given once; a bad or repeated label and a repeated path refuse the call and name the entry"
  - id: d5
    item: "attachments are accepted for a document round only: no other tool gets the argument, and a test of the tool list holds that"
  - id: d6
    item: "every list check runs before a file is opened and before a session is made or changed: a refused call leaves no session, no round and no folder"
# ---- stories/s2-intake/tasks/t2-attachment-reader/task.yaml
id: t2-attachment-reader
title: "AttachmentReader: the path is confined like documentPath, the type is read from the bytes, and each file ends as ready, skipped with a reason, or a refusal of the call"
kind: code
complexity: 7
dependsOn:
  - t1-attachments-argument
parallel: false
security: true
files:
  - src_mcp/src/Server/AttachmentReader.cs
  - src_mcp/core/Rounds/PictureType.cs
  - src_mcp/tests/TheAttachmentReaderTests.cs
  - src_mcp/tests/ALinkCannotCarryTheReaderOutsideTests.cs
dod:
  - id: d1
    item: "red first; the checks of one entry run in this order, and the tests hold the order: (1) the path is made canonical by the road of DocumentReader (Canonical, CanonicalUnder) and confined: a path that leaves the repository, also through a link and also through a dangling link whose target is outside, refuses the WHOLE call and nothing is opened; (2) a confined target that does not exist is skipped with a note; (3) a confined target that exists and is not a regular file (a folder, a FIFO, a device, a socket) refuses the whole call and is never opened"
  - id: d2
    item: "no time between the check and the use: the file is opened once, without following a link in the last part of the path, in non-blocking mode (so a FIFO that was swapped in cannot hold the server), and the open handle is verified with fstat before the first byte is read: it must be a regular file, and its real location, read from the handle and not from the name, is the canonical path of check 1 inside the repository; a difference refuses the whole call; a test swaps the file for a link to a file outside the repository between the check and the open (a hook of the test at that point) and gets the refusal and not one byte of the outside file"
  - id: d3
    item: "a second test swaps a FIFO in at the same seam: the open returns at once, the handle is not a regular file, the whole call is refused and nothing is read from it"
  - id: d4
    item: "the type is decided by the first bytes of the file, never by the name and never by the mime argument: png, jpeg and webp are legal; svg, gif, bmp, a video and every other type are not pictures here; a mime argument that differs from the bytes makes the picture skipped"
  - id: d5
    item: "a picture must be complete to its end: a png is walked chunk by chunk by the chunk lengths to IEND, and IEND ends the file; a jpeg starts with its start marker and its last two bytes are the end marker FF D9; a webp has a RIFF length that equals the file size minus 8, and the WEBP mark; the width and height are read from the header; no pixel is decoded and no chunk checksum is computed (the SPEC says why); the tests use the png cut after its header, a jpeg without its end marker and a webp with a wrong length"
  - id: d6
    item: "skipped with a note, and the round goes on: a confined file that is missing (check 2), has zero bytes, is not one of the three types by its bytes, is not complete (the reason says truncated or incomplete), or is larger than 20 MB; the note names the label and the reason and never the bytes"
  - id: d7
    item: "the pictures that are ready may hold 50 MB together: a picture that would pass the sum is skipped with that reason, in list order"
  - id: d8
    item: "when no picture of the list is ready the call is refused: the answer says that no picture could be read, lists each label with its reason, and says to send the document without attachments or to repair the files"
  - id: d9
    item: "each ready picture has its sha256, its size in bytes, its type and its width and height; the file is opened once, read with a limit and never read again by a later step (the staged copy is the bytes that were hashed)"
  - id: d10
    item: "the test of links (ALinkCannotCarryTheReaderOutsideTests) gets the same cases for an attachment as it has for a document"
# ---- stories/s2-intake/tasks/t3-staging/task.yaml
id: t3-staging
title: "PictureStaging: the ready pictures are written into the scratch folder of the round under fixed names, and leave with it"
kind: code
complexity: 6
dependsOn:
  - t2-attachment-reader
parallel: false
security: true
files:
  - src_mcp/src/Server/Rounds/PictureStaging.cs
  - src_mcp/src/Server/Rounds/RoundEngine.cs
  - src_mcp/src/Server/ScratchDirectory.cs
  - src_mcp/src/Server/ScratchSweepTimer.cs
  - src_mcp/tests/ThePictureStagingTests.cs
  - src_mcp/tests/TheScratchSweepRunsOnATimerTests.cs
dod:
  - id: d1
    item: "red first; the pictures are written into the scratch folder that is the working folder of the reviewers of a document round (ScratchDirectory, prefix coai-plan-); the name of a staged file is picture-NN and the extension of its type, never a part of the path or the label that the caller gave"
  - id: d2
    item: "a staged file is written from the bytes that were hashed, with mode 0600 in a scratch folder of mode 0700 (on Windows: inside the temp folder of the user, which other users cannot read), and its sha256 is checked after the write; a test reads the modes"
  - id: d3
    item: "the folder is deleted when the round ends, on every road: an answer, a failure, a cancel; a test ends a round in each way and finds no staged file"
  - id: d4
    item: "growth and the real retention: one round holds at most 50 MB of staged pictures and deletes its folder itself; a folder that a killed process left is removed by the scratch sweep when it is older than 6 hours (PanelService.PruneOldScratchDirs, shared/temp-sweep.json); that sweep runs today only when a round starts (at most every 10 minutes), so this task adds a sweep on a timer, once an hour while a server runs; the stated bound is then: at most 7 hours while a server of this machine runs, and until the next server start or round when none runs; the SPEC and the README state this bound and no shorter one"
  - id: d5
    item: "a test with a clock of the test: a scratch folder older than 6 hours is removed by the timer sweep with no round started; a folder of 5 hours and the folder of a round that still runs stay; the timer stops with the server and starts no walk while another walk runs"
  - id: d6
    item: "a document round without pictures makes the same empty folder as before: no new folder, no new file"
  - id: d7
    item: "the path of a staged file is never written to a log line with the path of the source file beside it; the log holds the label, the size and the first 12 characters of the hash"
```

## stories/s3-delivery (story.yaml and its task files)

```yaml
# ---- stories/s3-delivery/story.yaml
id: s3-delivery
title: "A picture round: the prompt names each picture, a measured vendor gets it by its measured road, every other row is skipped with a note"
dependsOn:
  - s2-intake
# ---- stories/s3-delivery/tasks/t1-prompt-and-material/task.yaml
id: t1-prompt-and-material
title: "The reviewer prompt of a picture round: what you have, one line for each picture, and the evidence rule"
kind: code
complexity: 6
dependsOn: []
parallel: false
security: false
files:
  - src_mcp/src/Server/Rounds/ReviewerPrompt.cs
  - src_mcp/core/Rounds/Stages.cs
  - src_mcp/src/Server/PanelService.cs
  - src_mcp/tests/ThePictureRoundPromptTests.cs
dod:
  - id: d1
    item: "red first; a document round with at least one ready picture uses a new reader material (pictures): its text says that the working folder holds only the named picture files, that the reviewer opens each of them, and that nothing else may be read or run; the sentence \"no tool you can call\" of the text round is not sent in a picture round"
  - id: d2
    item: "the prompt holds, after the document, one line for each ready picture with its label and its staged file name, in list order, and one line for each skipped picture with its label and the words that it was not sent and why"
  - id: d3
    item: "the prompt holds the evidence rule: describe each picture in two lines first, then judge; a finding that rests on a picture names its label and what was seen; a finding that only repeats a number of the document is not a finding"
  - id: d4
    item: "the prompt holds no path outside the scratch folder and no source path of the caller"
  - id: d5
    item: "a test builds the prompt for 2 ready and 1 skipped picture and compares it with a stored text; a second test holds that a round without pictures still gets the old text, byte for byte"
# ---- stories/s3-delivery/tasks/t2-vendor-delivery/task.yaml
id: t2-vendor-delivery
title: "claude, agy and codex get the pictures by the road that the record names; no other launch changes"
kind: code
complexity: 7
dependsOn:
  - t1-prompt-and-material
parallel: false
security: true
files:
  - src_mcp/runners/Reviewers/ClaudeRuntime.cs
  - src_mcp/runners/Reviewers/AntigravityRuntime.cs
  - src_mcp/runners/Reviewers/ReviewerRuntime.cs
  - src_mcp/src/Server/Rounds/RosterBuilder.cs
  - src_mcp/tests/APictureReachesAMeasuredVendorTests.cs
dod:
  - id: d1
    item: "red first; the delivery of a vendor is the road of its row in shared/picture-capabilities.json and nothing else: a path named in the prompt, or the flag of P2 for codex; a row that is not measured gets no picture and no changed argv"
  - id: d2
    item: "before a launch every ready picture is checked against the row of the vendor: its type is one of the formats of the row, its size is at most maxBytes of the row, the count of ready pictures is at most maxPictures of the row, and the sum of their sizes is at most maxTotalBytes of the row; a vendor gets the COMPLETE set of ready pictures or it is not asked: no vendor ever gets a part of the set, so every asked reviewer judges the same material"
  - id: d3
    item: "a vendor whose row says reads-outside (P6): when the flag road passed for it in the measure, the product delivers by the flag and denies the file-read tool for that launch, so the launch cannot read a file at all; when only the path road works, the launch stays as it was measured, and the residual risk is written down: section D of the SPEC and the README name what such a launch can read outside the scratch folder and the flags of the launch; the test of this task asserts the argv of both cases"
  - id: d4
    item: "the argv of a claude, an agy and a codex reviewer in a picture round is recorded by FakeCli and compared with the argv of the measure; the argv of a round without pictures is unchanged for every vendor"
  - id: d5
    item: "the reviewer of a picture round gets no tool and no folder that the same reviewer of a text round does not have, except what the measure named; the test lists the difference item for item"
  - id: d6
    item: "a picture round never starts a reviewer of the plan, code or feature stage with a picture: the staging is reachable only from the document stage"
  - id: d7
    item: "no value of the caller (a label, a source path) is an item of an argv: an argv holds only staged names, which coai made"
  - id: d8
    item: "a vendor whose launch fails in a picture round is a failed reviewer like in every round; it is not retried without the pictures"
# ---- stories/s3-delivery/tasks/t3-skip-with-note/task.yaml
id: t3-skip-with-note
title: "A row that cannot read pictures is not asked, says why, and the providers answer shows the capability"
kind: code
complexity: 5
dependsOn:
  - t2-vendor-delivery
parallel: false
security: false
files:
  - src_mcp/src/Server/Rounds/RosterBuilder.cs
  - src_mcp/src/Server/Rounds/RosterAssembly.cs
  - src_mcp/src/Server/ServerJsonContext.cs
  - src_mcp/src/Server/PanelService.cs
  - src_mcp/tests/ARowThatCannotReadPicturesIsSkippedTests.cs
  - src_mcp/tests/TheProvidersAnswerFixtureTests.cs
  - shared/providers-answer-pictures.txt
  - src_vs_code/src/test/providersAnswerPictures.test.ts
dod:
  - id: d1
    item: "red first; in a picture round a row whose runtime is not measured (local, api, vibe, kimi, an unmeasured or failed vendor) and every Team server row is not launched; it is a SkippedRole with the reason, and the reviewers sentence of the answer says \"<provider>/<role> was not asked: it cannot read pictures (<status>)\""
  - id: d2
    item: "a measured vendor that cannot take the complete set is skipped in the same way, and its note names the first reason: the format with the label (\"it does not read webp: B-first\"), the size with the label and the limit, the count with the limit (\"3 pictures, verified for 2\"), or the total with the limit (\"30 MB together, verified for 20 MB\")"
  - id: d3
    item: "tests with a capability record of the test: a roster of mixed capability (one vendor reads webp and one does not; one vendor has maxPictures 2 against 3 pictures; one vendor has a lower maxBytes than one picture) launches or skips each vendor by its own row; with eight pictures a vendor verified for 8 is launched with all eight and a vendor verified for 4 is skipped with the count note"
  - id: d4
    item: "a skipped row is not a failed reviewer: it does not count as launched and it does not make the round red"
  - id: d5
    item: "when every row is skipped the round ends not_reviewed and the answer names the reason; it never ends proceed"
  - id: d6
    item: "the providers answer gets one optional field for each row, pictures, with the status of the shipped record; the tool description says that it is a shipped measurement and not a live probe"
  - id: d7
    item: "the extension still reads the providers answer with the new field, by a named mechanism: a test of src_mcp writes the providers answer of the built coai-mcp to the fixture shared/providers-answer-pictures.txt and fails when the file in the repository differs from it; a node test in src_vs_code/src/test runs parseProviders of src_vs_code/src/providers.ts, unchanged, on that file and finds every row; CI runs both; providers.ts and every other packaged file of the extension are unchanged (the package leaves out src and its tests), so the 2 s start is not touched"
  - id: d8
    item: "a round without pictures skips nobody for this reason: a test with a local row and a Team server row holds that"
# ---- stories/s3-delivery/tasks/t4-round-record/task.yaml
id: t4-round-record
title: "The answer and the round record say which pictures were sent and which were skipped; a later round without them is refused unless the caller says so on purpose"
kind: code
complexity: 5
dependsOn:
  - t3-skip-with-note
parallel: false
security: false
files:
  - src_mcp/src/Tools.cs
  - src_mcp/src/Server/ServerJsonContext.cs
  - src_mcp/src/Server/Rounds/RoundEngine.cs
  - src_mcp/core/Rounds/SessionState.cs
  - src_mcp/tests/APictureRoundIsRecordedTests.cs
dod:
  - id: d1
    item: "red first; the answer of a picture round has the field attachments: for each entry the label, the state (sent or skipped), the reason of a skip, the type, the size and the sha256; the field is absent in a round without pictures"
  - id: d2
    item: "the session record of the round keeps the same list; it never keeps the bytes, a staged path or a source path"
  - id: d3
    item: "the identity of a document session does not change: it is the document path or name; the pictures are not part of it"
  - id: d4
    item: "a later round of a document session whose round before had sent pictures must get the attachments again: a call without attachments is refused before a round is made, unless it passes noAttachments: true (a new optional argument: the explicit word that this round is text only on purpose); the refusal lists the labels of the round before and names the two ways on"
  - id: d5
    item: "noAttachments: true together with attachments is refused; in a session that never had a picture round the argument changes nothing; a round made with it records that the pictures were left out on purpose, and the reviewers sentence says so"
  - id: d6
    item: "when the attachments are sent again and the set of labels or a hash differs from the round before, the answer has one note that says what changed; it is not a refusal"
  - id: d7
    item: "a test walks one session: a picture round; a call without attachments (refused, and no round is made); the same with noAttachments: true (a text round); the pictures again with one changed file (a round with the note)"
  - id: d8
    item: "a session file that the new code wrote is still read by the old reader, by a named mechanism: a frozen copy of the session types as they are at the start commit of the epic (one file of the test project, named with that commit) deserialises a session file with a picture round in it; the new member is skipped and no other value is lost"
```

## stories/s4-proof (story.yaml and its task files)

```yaml
# ---- stories/s4-proof/story.yaml
id: s4-proof
title: "Proof: the epic acceptance on the real binary, one real round with two frames that the Studio extracted, the documents"
dependsOn:
  - s3-delivery
# ---- stories/s4-proof/tasks/t1-epic-acceptance/task.yaml
id: t1-epic-acceptance
title: "The epic acceptance on the real binary with FakeCli rows: sent, skipped, refused, and unchanged without pictures"
kind: test
complexity: 5
dependsOn: []
parallel: false
security: false
files:
  - src_mcp/tests/ThePictureRoundEpicAcceptanceTests.cs
dod:
  - id: d1
    item: "a document round with 3 pictures and rows of claude, agy, codex, one api row and one Team server row, run against a capability record of the test: EVERY vendor that the record marks measured is launched with the pictures, and every other row is skipped with its note; the test runs twice, with a record where all three are measured and with one where codex is failed, and reads the expected set from the record, never from a fixed list of three; the answer lists 3 sent pictures"
  - id: d2
    item: "a roster of mixed capability and the case of eight pictures, as in s3 t3, on the real binary: a vendor below a limit is skipped with the note that names the format, the size or the count"
  - id: d3
    item: "a combination beyond the evidence: every picture is inside maxBytes and the count is inside maxPictures of a vendor, but the sum is above its maxTotalBytes: that vendor is skipped with the note that names the total, and the other vendors are launched"
  - id: d4
    item: "one picture of the three is the png cut after its header: it is skipped with a note, the other two are sent, and the prompt says which label was not sent"
  - id: d5
    item: "all pictures unreadable, 9 pictures, a path outside the repository and a link that leaves it: each call is refused, and no session, no round and no folder is left"
  - id: d6
    item: "a round whose rows are all skipped ends not_reviewed"
  - id: d7
    item: "after a picture round a call without attachments is refused and makes no round; with noAttachments: true it runs as a text round"
  - id: d8
    item: "a document round without attachments answers the same bytes as the recording made before the epic"
  - id: d9
    item: "after each case the temp folder holds no staged picture"
# ---- stories/s4-proof/tasks/t2-real-round/task.yaml
id: t2-real-round
title: "One real picture round on claude, agy and codex with two frames that the Studio extracted"
kind: measure
complexity: 3
dependsOn:
  - t1-epic-acceptance
parallel: false
security: false
files:
  - v2/epoch-5/e1-attachments/RESULTS_e1_proof.md
dod:
  - id: d1
    item: "the round is called through the MCP tool in a session opened on the jinx_studio repository, with two png frames that the Studio extracted from clips of episode 1 and a short text document; at most 6 paid model calls"
  - id: d2
    item: "the results file records for each vendor: asked or skipped, if its answer described both frames (yes or no) and the time; it holds the labels, the sizes and the hashes; it holds no frame, no description of a frame and no scene text"
  - id: d3
    item: "one more call sends the same two frames and a third file that is not a picture: the file records the note of the skipped label"
  - id: d4
    item: "a vendor that the record of s1 does not hold as measured is shown as skipped, and the file says that doneWhen line 2 is met for the measured vendors only"
  - id: d5
    item: "a frame of the Studio is sent only to a vendor that the owner allowed for frames (BUDGET.md question 3: claude, agy and codex, frames of episode 1 only, and only after the two synthetic security proofs), and only when BOTH proofs have results: the confinement probe of this epic (P6 of s1) and the closed launch of E2 (E2 s1 t4, built early in the E2 lane); the results file quotes both results for each vendor before the first frame is sent; a vendor that failed E2 s1 t4, or whose P6 result is not a pass, is sent no frame: its provider row is switched off for this round and the file names it with the reason; with no vendor left the round is not run on frames, the file says \"not proven on Studio frames\" and quotes the acceptance of t1 on the synthetic pictures"
  - id: d6
    item: "both frames are of episode 1: the file records the episode id that the Studio gave for each clip, checked before the round is called"
# ---- stories/s4-proof/tasks/t3-docs/task.yaml
id: t3-docs
title: "Docs: attachments in README.md, ARCHITECTURE.md and the knowledge base; server.md records what E1 decided differently"
kind: docs
complexity: 3
dependsOn:
  - t2-real-round
parallel: false
security: false
files:
  - README.md
  - ARCHITECTURE.md
  - research/module_server.md
  - research/module_core.md
  - research/module_runners.md
  - research/module_tests.md
  - v2/architecture/server.md
dod:
  - id: d1
    item: "README.md says what attachments are for, the limits (8 pictures, 20 MB each, 50 MB together, png, jpg and webp), the lower limits of each vendor from the shipped record (the size of one picture, the count and the total of one launch), the result of the confinement probe for each vendor and, for a vendor marked reads-outside, what its picture launch can read and with which flags it runs, the argument noAttachments, how long a staged picture can stay after a kill (the bound of s2 t3), which vendors read them and what a skipped row and a skipped picture look like in the answer"
  - id: d2
    item: "research/module_tests.md lists the new scenarios; the module documents name AttachmentReader, PictureStaging and PictureCapabilities and their diagrams render"
  - id: d3
    item: "server.md gets the section \"What epoch 5 E1 decided differently from section 13\": the capability record is a file of its own, the type is read from the bytes, the staged names are fixed, video is not accepted, and the Team server is skipped"
```

## From the epoch BUDGET.md: the 50 h fit of E1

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

**The hours of E1** (section 2; a lane is not story work plus the sum where stories run side by side):

| Epic | Stories (hours) | Story work | Tasks |
|---|---|---|---|
| [E1 picture attachments](../e1-attachments/SPEC.md) (MVP) | s1-measure 4.25 · s2-intake 7.75 · s3-delivery 10.25 · s4-proof 4.75 | 27.0 | 12 |
| **Sum** | 21 stories | **139.0** | **59** |

| Epic | Plan gate | Security verify | Code gate | CI, 2 fix rounds | Full runs behind the lock | Merge | Sum | **Lane** |
|---|---|---|---|---|---|---|---|---|
| E1 | 1 | 1.25 | 2 | 2 | 1.75 | 0.75 | 8.75 | **35.75** |

**The lane of E1** (section 3; the order of the merges into main is E3, E1, E2, E4):

| Lane | Agents | How the hours run |
|---|---|---|
| E1 | 1 | plan gate 0–1 · s1 1–5.25 · s2 5.25–13 · s3 13–23.25 · s4 23.25–28 · gates, CI, merge 28–35.75 |

**The next cut on E1** (section 5 has the four cuts of the epoch in their order; none changes a `doneWhen` line):

| # | Cut | Saves | What is said then |
|---|---|---|---|
| 3 | E1 P5 at 20 MB and the total of 50 MB: the sizes 1 MB and 5 MB stay; `maxBytes` is then at most 5 MB and `maxTotalBytes` the largest sum that P3 delivered | 0.5 h (E1) | the limits in the README are the tried ones |
