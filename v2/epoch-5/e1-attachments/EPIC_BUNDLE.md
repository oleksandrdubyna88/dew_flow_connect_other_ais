# Plan bundle: v2 epoch 5 e1-attachments

> Generated for the coai plan gate. It joins the epic's SPEC.md, epic.yaml, every story.yaml and task yaml, and the epoch BUDGET.md (the 50 h limit is the owner's rule of 2026-12-02). The sources are the files next to this one.

## SPEC.md

# Spec — epoch 5, E1 "Picture attachments on review_document"

> Status: **plan only, nothing built.** Approved by the owner on 2026-12-13 (ledger entry 3.4 of PLAN.md); a whole-plan re-review follows. Plan gate round 1 (2026-12-13): revise; every finding was accepted and is in the text. Round 2 (2026-12-13): **good_enough**; 7 findings accepted and in the text, 1 rejected with its reason (the last section). Not started: hour 0 is the first code of epoch 5, after epoch 4 E2 closes (the owner's decision of 2026-12-12).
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
sent only to a vendor the owner allowed for frames (question 3 of [BUDGET.md](../BUDGET.md)); without a yes the real
round is not run on frames, and the results say "not proven on Studio frames".

Done: the three doneWhen lines of `epic.yaml`, each with its evidence in `RESULTS_e1_proof.md`; the security verify of
the four tasks marked `security: true`; the code gate; CI green; the documents of s4 t3.

## Changes to doneWhen

None. The three lines and the title are those of the stub of `epic.yaml`. Only the line `spec: SPEC.md` was added.

## Plan gate round 1 (2026-12-13): the accepted findings, and where each one is

The verdict was revise. The lead accepted every finding (11, given to the planner in seven groups). No doneWhen line
changed.

| Finding | Where |
|---|---|
| 1. The record holds, for each vendor, the formats, `maxBytes` and a verified picture count; P3 has a pass rule; P5 records the size limit | section A; s1 t1 (P3, P5, the table), s1 t2 |
| 2. The delivery checks each ready picture against the row of the vendor and skips the vendor with a note that names the format, the size or the count; a vendor gets the complete set or nothing; tests of a mixed roster and of eight pictures | section C; s3 t2, s3 t3, s4 t1 |
| 3. The acceptance asserts "every vendor marked measured is launched, every other is skipped", not "all three" | section C; s4 t1 d1 |
| 4. The intake checks that a picture is complete (png to IEND, jpeg end marker, webp length); a png cut after its header is in the P4 fixtures and the reader tests | section B step 7; s1 t1 (P4), s1 t2, s2 t2 |
| 5. The check order: confine first (a path or a dangling link that leaves refuses the call), a missing confined target is skipped, a thing that is not a regular file refuses and is never opened | section B steps 1 to 3; s2 t2 d1 |
| 6. No time between the check and the use: one open without a link, the handle verified; a test swaps a link in | section B step 4, section D; s2 t2 d2 |
| 7. A later round after a picture round: a text-only call is refused unless the pictures are sent again or `noAttachments: true` is passed | section C (the table); s3 t4, s4 t1 |
| 8. The cleanup of 6 hours: the real retention is stated, a sweep on a timer is added, the files are mode 0600 | section E, section D; s2 t3 |

## Plan gate round 2 (2026-12-13): the accepted findings, and where each one is

The verdict was **good_enough**. The lead accepted 7 findings and rejected 1. No doneWhen line changed.

| Finding | Where |
|---|---|
| a. A confinement probe: a canary file outside the scratch folder; the record says for each vendor if the picture launch reads outside; then the flag road with no read tool, or the written residual risk and the flags | section A (P6, `confinement`), section D; s1 t1, s1 t2, s3 t2 |
| b. The call cap fits its own arithmetic: 27 + 6 + 27 + 12 + 9 + 3 + 6 = 90, cap 95; P1 is one picture for each launch | section A (the last column); s1 t1 |
| c. The two compatibility proofs name their mechanism: the parser of the extension run by node on a fixture that the built coai-mcp wrote; a frozen copy of the session types of before E1 | section C; s3 t3, s3 t4 |
| d. When neither road works, the row of codex is `failed` | section A; s1 t1 (P2) |
| e. A FIFO swap: the open is non-blocking, then `fstat`; a regular file before a byte is read; a test at the seam of the link swap | section B step 4, section D; s2 t2 |
| f. Combinations: the largest sum of bytes really delivered in one launch is recorded (`maxTotalBytes`) and enforced beside the size and the count; an acceptance case where the combination is beyond the evidence | section A, section C; s1 t1 (P5 total), s1 t2, s3 t2, s3 t3, s4 t1 |
| g. **Rejected**: a full decode of every picture. The reason is in section B: a decoder in the server adds attack surface, and a cut file is the real failure, which the walk to the end catches | section B |

## epic.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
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

## stories/s1-measure/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s1-measure
title: "Measure first: each of claude, agy and codex reads a picture in the launch shape of a document reviewer, and the result is a shipped record"
dependsOn: []
```

## stories/s1-measure/tasks/t1-measure-pictures/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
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
```

## stories/s1-measure/tasks/t2-capability-record/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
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

## stories/s2-intake/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s2-intake
title: "The argument attachments: checked, confined to the repository, read once, staged under fixed names; an unreadable picture is skipped with a note"
dependsOn:
  - s1-measure
```

## stories/s2-intake/tasks/t1-attachments-argument/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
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
```

## stories/s2-intake/tasks/t2-attachment-reader/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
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
```

## stories/s2-intake/tasks/t3-staging/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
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

## stories/s3-delivery/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s3-delivery
title: "A picture round: the prompt names each picture, a measured vendor gets it by its measured road, every other row is skipped with a note"
dependsOn:
  - s2-intake
```

## stories/s3-delivery/tasks/t1-prompt-and-material/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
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
```

## stories/s3-delivery/tasks/t2-vendor-delivery/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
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
```

## stories/s3-delivery/tasks/t3-skip-with-note/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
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
```

## stories/s3-delivery/tasks/t4-round-record/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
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

## stories/s4-proof/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s4-proof
title: "Proof: the epic acceptance on the real binary, one real round with two frames that the Studio extracted, the documents"
dependsOn:
  - s3-delivery
```

## stories/s4-proof/tasks/t1-epic-acceptance/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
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
```

## stories/s4-proof/tasks/t2-real-round/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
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
    item: "a frame of the Studio is sent only to a vendor that the owner allowed for frames (BUDGET.md question 3): the provider rows of the other vendors are switched off for this round; with no allowed vendor the round is not run on frames, the file says \"not proven on Studio frames\" and quotes the acceptance of t1 on the synthetic pictures"
```

## stories/s4-proof/tasks/t3-docs/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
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
