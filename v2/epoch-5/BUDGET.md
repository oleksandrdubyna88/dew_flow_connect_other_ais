# Budget — coai v2 epoch 5 "Reach": at most 50 hours

> Status: **plan only, nothing built, 2026-12-13. NOT approved. The coai plan gate was not run yet: the lead runs it.**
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
| Auto mode only; failures go to notifications | E4: every end of a delivery is a notice (11 outcomes, a test walks them). E1 and E2: a skipped row and a skipped picture are in the answer. Nothing waits for a person |
| Questions go to a consultant first | seven consultations were made for this plan (section 9); six questions are left for the owner (above) |

## 1. The result

| | Hours |
|---|---|
| The longest lane (E2), wall clock | 33.25 |
| The merge tail (four merges into main in a row; the last check of main) | 2.0 |
| **Planned end** | **35.25** |
| Reserve for CI and gates, 20% of 50 | 10.0 |
| End with the whole reserve used | 45.25 |
| Not assigned | 4.75 |
| **The owner's limit** | **50.0** |

Work of all agents together: 103 h of story work and 37.5 h of gates, CI and merges, in 4 lanes with at most 7 agents.

## 2. The hours of each story

| Epic | Stories (hours) | Story work | Tasks |
|---|---|---|---|
| [E1 picture attachments](e1-attachments/SPEC.md) (MVP) | s1-measure 3 · s2-intake 6 · s3-delivery 8 · s4-proof 4 | 21.0 | 12 |
| [E2 Studio review roles](e2-studio-roles/SPEC.md) | s1-roles-on-request 6 · s2-studio-dossier 5 · s3-studio-ingest 5.5 · s4-seam-roles-text 3 · s5-visual-measure-proof 6 | 25.5 | 14 |
| [E3 rust and python](e3-more-adapters/SPEC.md) | s1-measure 3.5 · s2-stack-table 6 · s3-boundary 6 · s4-rust 5.5 · s5-python 5.5 · s6-proof 4 | 30.5 | 17 |
| [E4 git, PR, CI](e4-git-pr-ci/SPEC.md) | s1-measure 4 · s2-pr-text 4.5 · s3-push-and-pr 7 · s4-ci-wait 5.5 · s5-notices-proof 5 | 26.0 | 13 |
| **Sum** | 20 stories | **103.0** | **56** |

The hours of a lane outside the stories:

| Epic | Plan gate | Security verify | Code gate | CI, 2 fix rounds | Full runs behind the lock | Merge | Sum | **Lane** |
|---|---|---|---|---|---|---|---|---|
| E1 | 1 | 1.25 | 2 | 2 | 1.75 | 0.75 | 8.75 | **29.75** |
| E2 | 1 | 1.25 | 3 (2 here, 1 for the Studio pull requests) | 2 | 1.75 | 1.25 (0.75 here, 0.5 Studio) | 10.25 | **33.25** |
| E3 | 1 | 1.5 | 2 | 2 | 2.25 | 0.75 | 9.5 | **31.0** |
| E4 | 1 | 1.5 | 2 | 2 | 1.75 | 0.75 | 9.0 | **31.0** |
| **Sum** | | | | | | | **37.5** | |

A lane is not story work plus the sum where stories run side by side (section 3).

## 3. The lanes, and where they meet

| Lane | Agents | How the hours run |
|---|---|---|
| E1 | 1 | plan gate 0–1 · s1 1–4 · s2 4–10 · s3 10–18 · s4 18–22 · gates, CI, merge 22–29.75 |
| E2 | 2 (A in this repository, B in `jinx_studio`) | plan gate 0–1 · A: s1 1–7, s4 7–10 · B: s2 1–6, s3 6–11.5 · **wait for E1 s3 (hour 18)** · s5 18–24 · gates, CI, merges 24–33.25 |
| E3 | 2 | plan gate 0–1 · A: s1 1–4.5 · B: s2 1–7 · s3 7–13 · A: s4, B: s5 13–18.5 · s6 18.5–22.5 · gates, CI, merge 22.5–31 |
| E4 | 2 for the first stories, then 1 | plan gate 0–1 · A: s1 1–5 · B: s2 1–5.5 · s3 5.5–12.5 · s4 12.5–18 · s5 18–23 · gates, CI, merge 23–31 |

- At most 7 agents work at once, in the first 7 hours; the owner's limit is 8 (2026-12-06). The memory of WSL is
  watched; every test run has the memory cap of the owner (2026-12-05).
- **The build lock**: one full test run of `src_mcp` at a time on this machine. The lanes plan about 3 full runs each;
  the hours "behind the lock" hold the queue.
- **E1 → E2**: E2 story 5 needs the picture round of E1 (E1 s3). In the wait (hours 10 to 18) the E2 agents run the
  code gate of the coai half and the gates of the Studio pull requests; that slack is not counted as a gain.
- **Shared files**: E1 and E2 both change `Tools.cs`, `PanelService.cs` and `ServerJsonContext.cs` (two arguments of
  one tool). E1 merges first; E2 merges main and solves it. E3 and E4 share no file with them or with each other,
  apart from the documents (`README.md`, `ARCHITECTURE.md`, `server.md`), which are merged by hand.
- **`jinx_studio`** is a second repository: its pull requests do not wait for the lock of this one. Its agent works in
  a worktree and with a scratch instance, never in the main checkout.

## 4. The critical path

`E1 s1 → E1 s2 → E1 s3 → E2 s5 → E2 gates → E2 merge` : 33.25 h, then the tail.

One hour lost on E1 before hour 18 is one hour lost for the epoch. The other three lanes have 2.25 to 3.5 h of float.

## 5. The reserve, the checkpoints, the next cuts

The reserve is 10 h (20% of 50). It is for CI rounds and gate rounds beyond the two planned ones, not for new scope.

| Checkpoint | What must be true | If not |
|---|---|---|
| Hour 5.5 | the three measure stories (story 1 of E1, E3 and E4) have their results files | the lane whose measure failed takes its fallback: codex skipped (E1); "ssh origin refused, https only" or the owner question about the environment (E4); the stack whose boundary is not safe stops (E3) |
| Hour 18 | E1 s3 works: a picture round with FakeCli rows | E2 s5 starts later; cut 1 and cut 2 below are taken |
| Hour 24 | all story work is done | the cuts below, in order |
| Hour 40 | everything is merged, or the list of what is not | stop: report, and ask the owner before hour 50 |

The next cuts, in this order. None of them changes a `doneWhen` line:

| # | Cut | Saves | What is said then |
|---|---|---|---|
| 1 | E4 s5 t3: the real proof on GitHub | 1.5 h | "not proven live", as the task itself allows |
| 2 | E2: `studio review dossier --prune` | 0.5 h | the growth row says "removed by hand" and a todo is written |
| 3 | E1 P5 (the 20 MB measure): the limit of one picture goes down to the largest size that was tried | 0.5 h | the limit in the README is the tried one |
| 4 | E3 M4 and M5 of the measure, and the warm times of the proof | 0.75 h | the results name what was not measured |
| 5 | E1 s3 t4: the note when the pictures differ from the round before | 0.5 h | the answer lists the pictures of each round; a caller compares them itself |

A cut that **needs the owner** (it changes a `doneWhen` line or the meaning of a result): Python out of E3 (about
10 h); one round for each case of the visual measure and not two (4 h of calls and reading, and the rule of use loses
its meaning); the Studio half of E2 without the ingest. The Studio epics E1 and E2 are cut last ("work with my jinx
studio first").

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

1. The coai plan gate on the four `EPIC_BUNDLE.md` files; the accepted findings go into the SPECs and the tasks, and
   this file gets a section "What the plan gate did to the hours".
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
| 5 | **The boundary of the check unit is widened** for two toolchains. | Measured first; narrow read-only binds; witness tests; a security judgement of seven lines (E3 SPEC §E). A stack whose bind would open a login file stops |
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
- `validate_work` accepts the tree (5 epochs, 24 epics, 92 stories, 309 tasks; the limits hold). It was run with a
  binary built from another branch of this repository on 2026-12-13, because the released binaries do not have the
  mode. One note stays: the word "key" in the task of the `review_run` table (it is the column `client_key`).
- A trial merge of this branch with `origin/feat/v2-ep4-e2` (at `82a80442`) and with `origin/main` (at `62f7dc2c`) was
  clean (`git merge-tree`, nothing written to a branch): the new subsection of PLAN.md lands between "The plan of
  epoch 4" and "Growth surfaces", and the ledger lines of the E2 branch are untouched.
- **Not done:** the coai plan gate (the lead runs it); a security verify of the plan; any measurement. No hour is
  measured. The EPIC_BUNDLE.md files were made by a small script of the planner in the shape of the epoch 4 bundles
  (the repository has no generator for them); `v2/_gen/v2-spec.json` was not updated (it was not updated for epoch 4
  either).
