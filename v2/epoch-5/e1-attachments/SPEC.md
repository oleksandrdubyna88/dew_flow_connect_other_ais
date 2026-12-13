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
