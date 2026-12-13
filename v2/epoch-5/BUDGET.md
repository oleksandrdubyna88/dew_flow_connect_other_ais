# Budget — coai v2 epoch 5 "Reach": at most 50 hours

> Status: **plan only, nothing built. Approved by the owner on 2026-12-13** (ledger entry 3.4 of
> [PLAN.md](../PLAN.md); the answers are in the question table). **The whole-plan re-review of 2026-12-13 ran** (the approval is
> the second ledger change since the re-review of 2026-12-12): the coai gate on E4 (proceed, 5 findings accepted) and
> on E2 (revise, 9 accepted), and a judge over the whole plan (15 findings). All are folded in (section 12). The second gate
> round on E2 ended **good_enough** (7 accepted, folded in), and the ledger has the line "re-reviewed 2026-12-13". Question 2 was settled the same day: the scratch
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
| 1 | **E3: build Rust and Python now, and move PHP and Java later?** This changes the title and the doneWhen line of E3 and the title and the `proves` line of the epoch (the lines are in section 0). | **Yes.** | Four stacks are about 52 h of story work for E3 alone; with the other epics that leaves no reserve inside 50 h. PHP and Java need tools that are not on this machine, and none of your 73 repositories is a PHP or Java project. Both consultants chose this cut (consult `1ee604e4…`). Know this: Python is built for uv projects with a lock file, and **none of your repositories has a `uv.lock` today** (4 have a `Cargo.lock`). If you want only what you use now, the smaller answer is "Rust only" (about 12 h of story work less; the planned end does not move, because E4 is the longest lane). | **Yes.** E3 is Rust and Python; PHP and Java move to a later epoch. The consultant (codex) agreed: Python does not move the planned end, because E4 is the longest lane. The four changed lines are ledger entry 3.4. |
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
| Auto mode only; failures go to notifications | E4: every end of a delivery is a notice (16 outcomes, a test walks them). E1 and E2: a skipped row and a skipped picture are in the answer. Nothing waits for a person |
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

Work of all agents together: 140.0 h of story work and 37.75 h of gates, CI and merges, in 4 lanes with at most 7
agents. **The plan fits, with the whole reserve of 10 h and 0.25 h to spare.** (The public scratch repository of 2026-12-13 changed two tasks of E4 and no hour: the real proof is a fixture run whose coder is FakeCli (through `COAI_ROLE_*_CLI`); no model, which pays for its public check.) **The whole-plan re-review of 2026-12-13, with its second gate round on E2, added 3.5 h of story work and no wall clock** (section 12). No cut of section 5 was taken. Before
round 1 of the plan gate it ended at hour 35.25, after round 1 at hour 39.25 (section 10), after round 2 at hour 39.75
(section 11). Round 2 added 15.25 h of story work and half an hour of wall clock: two changes of the lanes pay for the
rest (section 11). **Nothing is left to absorb more**: more scope now means a cut of section 5.

## 2. The hours of each story

| Epic | Stories (hours) | Story work | Tasks |
|---|---|---|---|
| [E1 picture attachments](e1-attachments/SPEC.md) (MVP) | s1-measure 4.25 · s2-intake 7.75 · s3-delivery 10.25 · s4-proof 4.75 | 27.0 | 12 |
| [E2 Studio review roles](e2-studio-roles/SPEC.md) | s1-roles-on-request 10 · s2-studio-dossier 7.25 · s3-studio-ingest 11.5 · s4-seam-roles-text 3 · s5-visual-measure-proof 7.75 | 39.5 | 17 |
| [E3 rust and python](e3-more-adapters/SPEC.md) | s1-measure 3.75 · s2-stack-table 6.25 · s3-boundary 7.25 · s4-rust 7.25 · s5-python 7.5 · s6-proof 4.5 | 36.5 | 17 |
| [E4 git, PR, CI](e4-git-pr-ci/SPEC.md) | s1-measure 4.25 · s2-pr-text 5.5 · s3-push-and-pr 10.75 · s6-ci-verdict 3.5 · s4-ci-wait 6.5 · s5-notices-proof 6.5 | 37.0 | 14 |
| **Sum** | 21 stories | **140.0** | **60** |

The hours of a lane outside the stories:

| Epic | Plan gate | Security verify | Code gate | CI, 2 fix rounds | Full runs behind the lock | Merge | Sum | **Lane** |
|---|---|---|---|---|---|---|---|---|
| E1 | 1 | 1.25 | 2 | 2 | 1.75 | 0.75 | 8.75 | **35.75** |
| E2 | 1 | 1.5 | 3 (2 here, 1 for the Studio pull requests) | 2 | 1.75 | 1.25 (0.75 here, 0.5 Studio) | 10.5 | **35.75** |
| E3 | 1 | 1.5 | 2 | 2 | 2.25 | 0.75 | 9.5 | **35.0** |
| E4 | 1 | 1.5 (0.5 of it beside story 4, by the second agent) | 2 | 2 | 1.75 | 0.75 | 9.0 | **37.75** |
| **Sum** | | | | | | | **37.75** | |

A lane is not story work plus the sum where stories run side by side (section 3). The E1 lane is 28 + 7.75 = 35.75
(the plan gate is its first hour); an earlier text said 36.75, an error of addition that the re-review found. The hour of the plan gate in each
lane is the gate of the epic plan; its two rounds of 2026-12-13 ran before hour 0 and are not counted twice.

## 3. The lanes, and where they meet

| Lane | Agents | How the hours run |
|---|---|---|
| E1 | 1 | plan gate 0–1 · s1 1–5.25 · s2 5.25–13 · s3 13–23.25 · s4 23.25–28 · gates, CI, merge 28–35.75 |
| E2 | 2 (A in this repository, B in `jinx_studio`) | plan gate 0–1 · A: s1 1–11 (t1, t4 the closed launch, t2, t3), s4 11–14 · B: s2 1–8.25, s3 8.25–19.75 (t1, t5, t2, t3, t4; the pull request of s2 merges at its end) · **in the wait for E1 s3 (hour 23.25)**: A: the code gate of the coai half 1.5, the security verify of stories 1 to 3 1.0, one full run 0.75; B: the gates 1.0 and the merges 0.5 of the Studio pull requests · the merge of the E1 branch and s5 23.25–31 · the rest (security verify of s5 0.5, the code gate of the change 0.5, CI 2, full runs 1.0, merge 0.75) 31–35.75 |
| E3 | 2 | plan gate 0–1 · A: s1 1–4.75 · B: s2 1–7.25 · s3 7.25–14.5 · A: s4 14.5–21.75, B: s5 14.5–22 · s6 22–26.5 · gates, CI, merge 26.5–35.0 |
| E4 | 2 until hour 10, then 1, and the second again for half an hour beside story 4 | plan gate 0–1 · A: s1 1–5.25 · B: s2 1–6.5 · A: s3 6.5–17.25 · **B: s6 (the verdict) 6.5–10** · A: s4 17.25–23.75 · **B, beside s4: the security verify of stories 2, 3 and 6 (0.5 h of the 1.5 h)** · s5 23.75–30.25 · gates, CI, merge 30.25–37.75 (7.5 h: the 8 h of the lane less that half hour) |

- At most 7 agents work at once, in the first 10 hours; the owner's limit is 8 (2026-12-06). The memory of WSL is
  watched; every test run has the memory cap of the owner (2026-12-05).
- **The build lock**: one full test run of `src_mcp` at a time on this machine. The lanes plan about 3 full runs each;
  the hours "behind the lock" hold the queue.
- **E1 → E2**: E2 story 5 needs the picture round of E1 (E1 s3). At hour 23.25 the E2 branch of this repository
  **merges the E1 branch at the commit where E1 s3 is green** (a merge, no rebase, no force; 0.5 h inside E2 s5); the
  binary of the measure is built from that merge (E2 SPEC §I). In the wait (hours 14 to 23.25 for agent A, 19.75
  to 23.25 for agent B) the E2 agents run the gates that do not need E1: 4.75 h of the lane's 10.5 h. Since round 2
  this is counted (it was slack before): the wait is 9.25 h and 3.5 h long, so the work (3.25 h and 1.5 h) fits it with room.
- **E4, two agents**: the pure verdict is story 6 and is built by the second agent beside story 3 (the option that
  this budget named after round 1). The second agent is free after hour 10. Since the whole-plan re-review half an hour of that is counted: it runs the
  security verify of stories 2, 3 and 6 while the first agent builds story 4 (story 3, the push, is then verified by
  an agent that did not write it). The rest of its time is not counted as a gain.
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

The whole E4 lane, 37.75 h, then the tail: one agent after hour 10, with the second for half an hour of security verify.

| Path | Ends at | Float against E4 |
|---|---|---|
| the E4 lane | 37.75 | 0 |
| the E1 lane | 35.75 | 2.0 |
| `E1 s1 → E1 s2 → E1 s3 → the merge into E2 → E2 s5 → E2 gates` | 35.75 | 2.0; it lands after E1, which ends at the same hour |
| the E3 lane | 35.0 | 2.75 |

One hour lost on E1 before hour 23.25 is one hour lost for E2 too.

## 5. The reserve, the checkpoints, the next cuts

The reserve is 10 h (20% of 50). It is for CI rounds and gate rounds beyond the two planned ones, not for new scope.

| Checkpoint | What must be true | If not |
|---|---|---|
| Hour 6 | the three measure stories (story 1 of E1, E3 and E4) have their results files | the lane whose measure failed takes its fallback: codex skipped (E1); "ssh origin refused, https only" or the owner question about the environment (E4); the stack whose boundary is not safe stops (E3) |
| Hour 10 | E2 s1 t4 (the second task of its story): the probe of the closed launch has a result and a local proof record for each vendor | a vendor without a proof runs no repository role and is sent no frame; the measure is planned without it |
| Hour 23.25 | E1 s3 works: a picture round with FakeCli rows; the E2 branch merged it | E2 s5 starts later; cut 2 below is taken |
| Hour 31 | all story work is done | the cuts below, in order |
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
not done (plan gate round 1). **Not a cut either: the test of the closed launch** (E2 s1 t4) and **the
confinement probe** (E1 P6): they are the proof behind two security rules.

A cut that **needs the owner** (it changes a `doneWhen` line or the meaning of a result): Python out of E3 (about
12 h of story work, the number of question 1; it does not move the planned end while E4 is the longest lane); one round for each case of the visual measure and not two (the rule of use then has no meaning); the Studio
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
   - **Binding because it is public** (E4 SPEC §A): only fixture commits from a fresh temp directory; two neutral
     commit identities and no other; no local path and no detail of the environment in a pull request body; the public check before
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
   (question 6): **ran on 2026-12-13 and is folded in (section 12)**, with its second gate round on E2
   (good_enough). The line "re-reviewed 2026-12-13" stands under entry 3.4.
3. The row of epoch 5 in the table "Epochs" of PLAN.md: **written with entry 3.4** (the yes to question 1).
4. Nothing to install for Rust and Python: cargo 1.99.1 and uv 0.11.26 are on this machine.
5. The open point of line 3 of the owner checklist is now only the rights of `gh` on the scratch repository; the tasks of E4 confirm them (s1 t1, s5 t3).
6. When this branch meets the branch of epoch 4 E2: the ledger lines go in the order 3.2, "re-reviewed 2026-12-12",
   3.3, 3.4, and the status line at the top of PLAN.md counts them (risk 11). This branch merges into main **after**
   the branch of epoch 4 E2; the exact text of the status line for that merge is in the note of entry 3.4.

## 8. Risks

| # | Risk | What the plan does |
|---|---|---|
| 1 | **Waiting for a person uses the wall clock.** Epoch 4 started on 2026-12-02 and its E2 was still open on 2026-12-13, with owner decisions of 2026-12-12 and 2026-12-13 in its ledger entries. The planner did not study how much of that time was waiting. | Every owner input of this epoch is asked **before** hour 0 (section 7). Inside the epoch nothing waits: each missing answer has a written fallback ("not proven live", "not proven on Studio frames") |
| 2 | **The hours are estimates.** None was measured; two earlier epochs took longer than planned. | The checkpoints of section 5; the cuts are listed before they are needed |
| 3 | **E2 hangs on E1 and on a second, private repository without CI.** | Stories 1 to 4 of E2 do not wait; the Studio half is proven by its own tests and a scratch instance |
| 4 | **Codex cannot read a picture as a reviewer.** | It is skipped with a note; the doneWhen line allows it ("if measured") |
| 5 | **The boundary of the check unit is widened** for two toolchains. | Measured first; narrow read-only binds; witness tests; a security judgement of eight lines (E3 SPEC §E). A stack whose bind would open a login file stops |
| 6 | **The real toolchain tests and the real GitHub proof do not run on CI.** | They run on this machine and are quoted in results files; skipped tests are counted in the output |
| 7 | **A push is the first thing coai does that leaves the machine with code.** | Off by default; one branch, one remote; conditional on the remote value that was scanned, and never overwriting; a secret scan before; no merge (E4 SPEC §C, §F) |
| 8 | **A repository role file is repository text in the place of reviewer instructions.** | Only on a named call; the frame is coai text; the hash is shown; the launch is closed outside the model (no write, no network), proven on this machine by a deterministic probe that does not depend on what a model does; the gate is the local proof record of the runtime in use, and a vendor without one runs no repository role (E2 SPEC §A, §E) |
| 9 | **The agy quota.** | A vendor without quota is recorded as unmeasured or not asked; the results say so |
| 10 | **The ledger**: the approval of this plan (entry 3.4, 2026-12-13) is the second change since the re-review of 2026-12-12. | The rule stops the plan for a whole re-review; the lead runs it before hour 0 (question 6) |
| 11 | **`v2/PLAN.md` is changed on the branch of epoch 4 E2 too**, and that branch holds the ledger entries 3.2 and 3.3 and the line "re-reviewed 2026-12-12", which this branch does not have. | This branch adds one subsection, the row of epoch 5 in the table "Epochs" and the ledger entry 3.4, which stands after one empty line so that the two branches merge without a conflict and in the right order (a trial merge, section 9). The status line at the top of PLAN.md is not edited here (the E2 branch rewrites it); the lead brings it up to date at the re-review |
| 12 | **Private material in a public repository.** | The results files of E1 and E2 in this repository hold numbers, labels and hashes only; scenes are named by number |
| 13 | **A vendor fails a real security test** (the closed launch of E2, the confinement of E1). | It is a result, not a stop: that vendor runs no repository role, or gets pictures by the flag road with no read tool; the Studio measure then runs on fewer vendors and says so |
| 14 | **No float is left for scope.** The plan ends at hour 39.75 with 0.25 h outside the reserve. | A third round of findings, or a slip of the E4 lane, takes cut 1 first; the reserve stays for CI and gates |
| 15 | **A delivery can end `checks-unverified` on every repository where the rules of the base branch cannot be read.** The private scratch repository was such a one on 2026-12-13 (a ruleset there needs GitHub Pro; the read answered 403). **Settled the same day for the proof**: the scratch repository is now public, has a ruleset with the required check `check`, and the rules read answers, so a delivery there can end green. The risk stays for other repositories. | The measure of E4 looks for a read that works without the admin right; the README says what the outcome means |
| 16 | **The proof repository of E4 is public**: every push, branch name, commit author and pull request body there is public for ever. | Fixture commits only, made in a fresh temp directory, never from a real worktree and never by a model; two neutral identities and no other; no local path and no detail of the environment in a pull request body; a public check with its own test runs before every push (E4 SPEC §A, s5 t3) |
| 17 | **The push of E4 carries a lease condition**, the one force option that the product can build. Round 2 allowed a check before the push in its place; the re-review showed the gap of that check (a reset or a deletion of the remote branch after it). | A pure rule builds the request only when the remote value is absent or an ancestor of the scanned commit, so the update is always a fast forward and nothing is overwritten; a test builds every legal request and searches the argv; the measure records the form first (E4 SPEC §C, s1 t1, s3 t2) |
| 18 | **A repository whose base branch requires no check can never end green** (`no-required-checks`). | It is the reading of "checks must exist then pass" that the gate asked for; the notice and the README say how to require a check (E4 SPEC §D, §H) |
| 19 | **The proof of a closed launch does not follow the CLI version.** The record is keyed by the CLI path and the policy hash; the version is in it as history only (the owner's rule of 2026-11-26: a new CLI version never stops, refuses or re-measures anything). So a CLI that is updated in place keeps its proof, also when the new version closes the launch less well. | The policy hash covers every flag and variable that coai passes, so a change on the side of coai makes a new probe. A new probe of an unchanged path and policy runs only when the record is not there. The results file of the measure quotes the version that the record holds (E2 SPEC §A; s1 t4) |

## 9. How this plan was made, and what was not checked

- Read: the plan, the architecture, the five SPECs and the budget of epoch 4 as the model, the code at main `62f7dc2c`,
  `jinx_studio` at `cc9f88e` and the owner's study `PLAN_coai_studio_review.md`.
- Four scouts (agent type Explore, model sonnet) searched the code for the four epics; the planner (model Fable 5.2)
  read every fact that a decision rests on in the code itself.
- Seven consultations through `consask`, one question each (codex gpt-6.2-astra and agy gemini-4-carbon-high; in one of
  them the agy row timed out): where the Studio roles live `6e16b9d8…`; the scope of E3 `1ee604e4…`; the delivery
  switch and guards `694c2386…`; which findings become issues `6c53414b…`; the design of the measure `f6485b69…`
  (codex only); the real proof of E4 `5aed5905…`; the first write into the real log `13d2b3d3…`.
- `validate_work` accepts the tree (5 epochs, 24 epics, 93 stories, 313 tasks; the limits hold). It was run with a
  binary built from another branch of this repository on 2026-12-13, because the released binaries do not have the
  mode. One note stays: the word "key" in the task of the `review_run` table (it is the column `client_key`).
- A trial merge of this branch with `origin/feat/v2-ep4-e2` (at `82a80442` for the first plan, at `b5876db5` after round 2) and with `origin/main` (at `62f7dc2c`) was
  clean (`git merge-tree`, nothing written to a branch): the new subsection of PLAN.md lands between "The plan of
  epoch 4" and "Growth surfaces", and the ledger lines of the E2 branch are untouched. With the ledger entry 3.4 and
  the new row of epoch 5 (the owner's answers of 2026-12-13) the trial merge with the E2 branch at `b5876db5` is still
  clean, and the merged ledger reads 3.1, 3.2, "re-reviewed 2026-12-12", 3.3, 3.4. After the whole-plan re-review
  the two trial merges were run again (main at `62f7dc2c`, the E2 branch at `0f83ef89`): clean, in the same order;
  the one changed line of the epoch 3 SPEC (the adapters row, judge F11) meets no change of that branch.
- **Not done:** a third round of the coai plan gate on the text as it is now (round 2 ended good_enough or proceed on all four, so the gate asks for none); a security verify of the plan; any measurement. No hour is
  measured. The EPIC_BUNDLE.md files are made by a small script of the planner
  (the repository has no generator for them); since the whole-plan re-review they have the shape of section 12, and
  the script fails when a bundle reaches 90 000 bytes. `v2/_gen/v2-spec.json` was not updated (it was not updated for
  epoch 4 either): its tool `gen-v2.mjs` writes the YAML tree **from** that file, so running it would overwrite the
  planned trees, and nothing writes the file from the tree. It still lists PHP and Java under epoch 5 E3 (judge F11).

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

## 12. What the whole-plan re-review (2026-12-13) did to the hours

The rule of the ledger stopped the plan after the approval (entry 3.4, the second change since 2026-12-12). The lead
ran the re-review on commit `464b378e`: the coai gate on E4 (**proceed**, 5 findings accepted), the coai gate on E2
(**revise**, 9 accepted) and a judge over the whole plan (15 findings, one of them blocking: the identities of the
commits of the E4 proof). Each SPEC lists its findings and where each one is, in its last section. No `doneWhen` line
changed, and no `epic.yaml` or `epoch.yaml`.

| Epic | Story work before | After | Change | The cost |
|---|---|---|---|---|
| E1 | 27.0 | 27.0 | 0 | text only: frames are sent after the two proofs have results |
| E2 | 37.0 | 39.5 | +2.5 | The re-review, +1.5: s1 +0.5 (the closed launch proven without a model; the round state in `--findings`), s2 +0.25 (the episode ids, `--only-episode`), s3 +0.5 (the files hashed under the lock, the seam checked inside the write transaction, the kept copy of a held round, the claim removed on a retry), s5 +0.25 (the provenance check, the live contract test required). The second gate round, +1.0: s1 +0.75 (the local proof record and the probe that the product runs itself; `verdict` and `providers` in the contract; the data folder for the live test), s2 +0.25 (the lock of a bundle, which moved here from s3), s3 0 (the lock left it; the run key first, the re-hash and `source` came) |
| E3 | 36.5 | 36.5 | 0 | none |
| E4 | 36.0 | 37.0 | +1.0 | s1 +0.25: the lease form measured on a bare repository. s3 +0.25: the conditional push, its pure rule and two tests; one commit above the scan limit. s6 +0.25: the outcome `no-required-checks` and its vectors. s4 +0.25: the recovery of a push by the recorded baseline |
| **Sum** | 136.5 | 140.0 | **+3.5** | 60 tasks (E2 has the new task s3 t5, the claim and its copy, cut out of s3 t4) and 21 stories |

**The planned end stays at hour 39.75.**

| Lane | Before | After | Why |
|---|---|---|---|
| E1 | 36.75 | 35.75 | no change of work: the earlier number was an error of addition (28 + 7.75) |
| E2 | 35.5 | 35.75 | +0.25 h in story 5, which is on the path. The +2.25 h of stories 1 to 3 lie in the wait for E1 story 3 (agent A waits 9.25 h and has 3.25 h of gates there, agent B waits 3.5 h and has 1.5 h) |
| E3 | 35.0 | 35.0 | |
| E4 | 37.75 | 37.75 | +0.5 h on the path (stories 3 and 4); the +0.5 h of stories 1 and 6 lie where an agent waited (A after story 1, B after story 6). Paid by one change of the lane: the second agent, free after hour 10, runs half an hour of the security verify beside story 4. No content is removed |

The reserve stays 10 hours and 0.25 h stays outside it. The cuts of section 5 are unchanged. The order of story 1 of
E2 changed (t1, t4, t2, t3) and one outcome was added in E4 (16).

**The second gate round on E2** (the lead, on commit `f37765e6`): **good_enough**, both reviewers answered, 7 findings
accepted; the E2 SPEC lists them in its last section. E2 has one task more (17; the epoch 60). The pull request of
Studio story 2 now merges at the end of story 3, when the live contract test exists. With this round every epic is
gated on the text as it is: E4 proceed, E2 good_enough after two rounds, E1 and E3 unchanged since their gate but
for the text fixes of the judge. The ledger line "re-reviewed 2026-12-13" was written then. After the round the lead settled the key of the
proof record of a repository role: the CLI path and the policy hash, with the version as history only (risk 19).

**The bundles.** A reviewer refused two bundles for their size (E2 115 KB, E4 116 KB). Every `EPIC_BUNDLE.md` is now
under 90 KB (the script that makes them fails at 90 000 bytes). Nothing was deleted from the plan. What a bundle no
longer repeats, as its head says:

| Left out of a bundle | Where it is |
|---|---|
| The sections of a SPEC that only record how the plan got here: the tables of plan gate rounds 1 and 2 and of this re-review, and in E4 the note on the public scratch repository | the SPEC, its last sections |
| The whole of this file. A bundle holds the lines with the 50 h fit of its epic: the result table (section 1), the rows of the epic in the two tables of section 2, its lane (section 3) and its cut (section 5) | this file: the questions and answers, the lanes and cuts of the other epics, sections 0 and 6 to 12 |
| The first comment line of each YAML file (the same line in every file); the files of one story stand in one block | the YAML files |

In the E2 SPEC, text that said the same as a task word for word (the cases of the role rules, the mapping table of
an issue, the lists of tests, the table of the merge of the E1 branch) now names the task or is one paragraph, and
long dod items of E2 were worded shorter; after the second gate round the same was done again (the steps of the
ingest, the security rules, the claims). No rule was dropped. Sizes now: E1 57 KB, E2 just under 90 KB, E3 54 KB,
E4 85 KB. **E2 has no room left**: text that is added to E2 later must take as much out.
