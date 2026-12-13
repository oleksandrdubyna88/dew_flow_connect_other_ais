# Spec — epoch 5, E4 "Git/PR/CI takeovers"

> Status: **plan only, nothing built, 2026-12-13. Not approved.** Plan gate round 1 (2026-12-13): every finding was accepted and is in the text (the last section). Round 2 was not run yet. Not started: hour 0 is the first code of epoch 5, after epoch 4 E2 closes (the owner's decision of 2026-12-12).
> Scope: `src_mcp` (one new tool, one new detached role job, a git push with guards, a `gh` client, a pure verdict). No file of `src_vs_code` changes.
> Written by the planner from `v2/`, the code at main `62f7dc2c` and the family tool `.agents/conventions/tools/pr-gate.mjs`, read-only.
> Parent plan: [PLAN.md](../../PLAN.md); budget and the owner questions: [BUDGET.md](../BUDGET.md); architecture: [server.md](../../architecture/server.md) §11; the work run it follows: [epoch 3 E5](../../epoch-3/e5-work-scheduler/SPEC.md), section K.
> Stories and tasks: the YAML tree under `stories/` (5 stories, 14 tasks, complexity sum 77, no task above complexity 7).

## 0. Goal, and what is there today

Goal: after a work run merged its tasks into the integration branch, coai can **deliver** that branch itself: push it,
open the pull request with a body made from the plan, wait for CI, and say how it ended. Today the main AI does these
steps by hand and spends its turns on waiting.

What is there today:

- A work run (`start_work`) ends with the integration branch `work/<feature id>/<epoch id>` on this disk. The spec of
  the scheduler says: "The run never pushes", and names this epic for the pull request, the push and CI.
- **coai starts no `git push` and no `gh` anywhere.** Tests hold that. There is no fake `gh` and no bare remote in the
  tests.
- Every process goes through `IProcessLauncher` as an argv with a timeout. Git of a coder runs with hardening
  (`CoderGit`: no prompt, no hook). The one writer of a ref is `CandidateGit.AdvanceAsync`, for `refs/heads/work/` and
  `refs/heads/coder/` only.
- Each merge commit of a run has the trailers `Coai-Task`, `Coai-Job`, `Coai-Work`. Each coder job has an envelope:
  the dod answers (`met`, `evidence`), the notes, the checks report.
- A detached role job gets a small environment (`RoleRunEnvironment`): the passthrough names with the home, and the
  coai prefixes. A login variable of GitHub and the socket of the ssh agent do **not** pass. So it is not known if a
  detached job can push at all: story 1 measures it. On this machine `origin` is in the ssh form, and git has the `gh`
  helper for the https form.
- The family tool `pr-gate` already holds the rules of a safe wait, with 39 tests: checks must exist, an empty set of
  expected checks is a refusal, a cancelled job with zero steps and no runner is re-run once, a conflict ends the wait
  at once, one deadline. It is a Node tool of the conventions repository; the product cannot call it.
- Notices: a code is a constant of `ServerNoticeCodes`; the notifications page builds its tabs from the class of a
  notice, so a new code needs no change of the extension.

## 1. Decisions that change server.md

1. **The delivery is a job that somebody asks for**: the tool `deliver_work(workId)`. A work run never pushes by
   itself. server.md §11 describes "takeovers" as steps of the pipeline; here they are one explicit call.
2. **Off by default, switched on by this machine only.** `COAI_WORK_DELIVER` is `off` or `github`. A repository, a
   plan file and a tool argument can never switch it on. Both consultants chose this (consult `694c2386…`).
3. **coai never merges.** It opens or reuses a pull request and waits. Green is a notice: "the pull request waits for
   a merge".
4. **GitHub only**, through the `gh` client of the machine and its stored login. coai reads, stores and passes no
   login value.
5. **Green is stricter than in `pr-gate`.** An expected check must conclude `success`. `pr-gate` counts `skipped` and
   `neutral` as a pass; the doneWhen line says "pass". For a check that is not expected, `skipped` and `neutral` do not
   block, but only when the expected set could be read: when it could not, every reported check must be `success`.
6. **The verdict rules are ported, not called**: a pure function in `src_mcp/core` with a vectors file. The vectors
   name the `pr-gate` tests they come from, and each difference has its reason.
7. Not built from server.md §11 in this epic: the coverage step, the audit step, the lock file drift check, the
   change log collection (section G).

## A. Story 1: the measure, and the doubles

`RESULTS_s1_delivery.md` answers, in the environment of a detached job: does `git push` work in the https form and in
the ssh form without a prompt; does `gh` find its login; what do the reads answer for a green, red, pending,
conflicting and check-less pull request; which read gives the expected checks of a base branch without the admin
right; how do the failures of `gh` look (no login, not found, rate limit, no network).

The pushes of the measure go only to the scratch repository of the owner checklist, or to a bare repository on this
disk. The reads use pull requests of public repositories, read only.

From the recordings: **FakeGh** (a small program like FakeCli: a script file says which recorded answer follows which
argv; an unexpected argv ends with exit 99) and **BareRemote** (a bare repository in the test folder as `origin`; it
can reject a push and can move the remote branch).

## B. The text of the pull request (story 2)

A pure function from data to a title and a body. The data: the scope titles; for each merged task its id, title and
dod items **from `task.yaml` at the start commit of the run**, and from its envelope the dod answers, the notes and the
checks flag; the tasks that were not merged, with the reason.

| Rule | Value |
|---|---|
| Title | the scope title, at most 120 characters |
| Body | fixed parts in a fixed order; at most 60000 characters for the whole merged body; tasks are cut from the end, each leaves one line; the text of a person is never cut |
| A closing word before an issue reference ("closes #12", "fix: owner/repo#3", also "does not close #12") | made harmless: GitHub closes nothing |
| A name with `@` | written so that nobody is notified |
| A secret shape in any input text | replaced by a marker and counted; the caller makes a notice |
| What coai owns in the body | **one section between two marker lines** (an opening and a closing HTML comment with a fixed name). The input text cannot forge a marker: an HTML comment of the input is written as text |
| A body that exists (a reused pull request) | a second pure function merges: one well-formed pair of markers: only the text between them is replaced. No marker: the section is added after the text that is there. A broken pair: the body is **not changed**, and a notice says so. The text of a person outside the section stays, byte for byte |
| Control characters, an HTML comment, a details tag | removed or written as text |
| Evidence of one dod item | at most 600 characters |

`DeliveryFacts` reads what the run merged from the run's own files and from the trailers of the first-parent line. A
merge commit on the branch that the run did not make stops the delivery: the branch holds something else.

## C. The deliver job (story 3)

`deliver_work(workId, timeoutMinutes = 45)` answers at once with a job id. The job is read with `role_status` and
stopped with `role_cancel`. It takes no heavy slot and starts no model.

Task order: the pure rules of the push (`DeliveryRules`, task t2) are built first; the tool and its start refusals
(t1) call them; the pull request (t3) comes last.

The persisted states. The record is written **before** each step that has an effect (the intent) and after it:

```
refused at the start ──► (no job)
queued ─► checking ─► pushing ─► pushed ─► pr-creating ─► pr-open ─► waiting ─► one of the outcomes
                                                                   └─► rerun-asking ─► rerun-asked ─► waiting
any state ─► push-refused | pr-failed | failed | cancelled
```

The guards of the push (`DeliveryGit`, the one place in the product that can build a push argv):

| Guard | Rule |
|---|---|
| Which branch | the integration branch of the run record. Never an argument. Never the default branch, a tag, or a branch outside `work/` |
| **Which commit** | the commit is fixed once, when the facts of the run are read, and the scan covers it. The refspec is `<sha>:refs/heads/work/<feature id>/<epoch id>`: the full commit id on the left, no plus sign. Just before the push the local branch is read again: when it moved, the job ends `push-refused` ("the branch moved after the scan"). Because the refspec names the commit, a later move cannot put an unscanned commit on the remote |
| Which remote | `origin`, a github.com repository, in the form the measure proved. No second push URL, no URL with a login in it |
| How | one refspec. No force, no lease, no `--all`, `--mirror`, `--tags`, `--delete` can be built |
| Hooks | the hardening of the coder git: no prompt, no hook of the repository (a pre-push hook is **not** run; the README says so) |
| Configuration of the repository | a repository that sets `core.sshCommand`, a credential helper, `url.….insteadOf` or a `pushurl` is refused with the name of the member. Only the configuration of the person of this machine counts |
| **The scan** | **every commit that the push would add to the remote** is scanned for secret shapes: the commits reachable from the scanned commit and from no head that the remote reports now; for each, the blobs it adds or changes against each parent, and its message. A secret that one commit adds and a later commit removes is found (a test). A hit refuses the push; the notice names the commit, the file and the shape, never the value. More than 5000 commits or 500 MB to scan: refused, "too much to scan" |
| A rejected push | the outcome `push-refused` with the message of the remote. coai never fetches and merges to make it pass |

The pull request (`GitHubClient`, `gh` as an argv, 60 s, prompts off, 4 MB):

- **Reuse** only when all of this holds: the pull request is open, its head is exactly this branch, its head
  repository is this repository (not a fork), and its base is the branch a new one would get (the default branch).
  Then only the coai section of its body is replaced (section B). A closed or merged one is never reopened.
- **A mismatch** (another base, a head in another repository): the pull request is not touched; the job ends
  `pr-failed` with the reason "mismatch", the number, what differs, and the two ways on (retarget or close it by hand,
  then deliver again).
- **A new one** is a normal pull request (not a draft: many repositories do not run checks on a draft), with no
  reviewer, label or assignee. `gh pr create` has no file argument for a title: **the title is exactly one item of the
  argv** (`--title=<text>`; the launcher starts the program with an argv and no shell). **The body goes through
  `--body-file`** and is never an argv item.
- The client can build only: view, list, create, edit the body, read checks, and the one re-run. It has **no** call
  that merges, closes, approves, deletes a branch or switches auto-merge on.

## D. The wait for CI (story 4)

`CiVerdict` is a pure function from one read to one of: wait, green, red, conflict, no-checks, head-moved, pr-closed,
pr-merged, bad-read.

| Clause of the doneWhen line | Rule |
|---|---|
| "checks must exist" | green needs at least one check **on the commit coai pushed**, and every expected check of the base branch present. No check after 10 minutes, or an expected check that never appears, is `no-checks`. It is never green |
| "then pass" | every expected check `success`; every other check `success`, `skipped` or `neutral`. **When the expected checks cannot be read** (a missing right), **every reported check must be `success`**: `skipped` and `neutral` do not count then, and the answer says "the required checks could not be read: every reported check had to pass". A failed, timed out or cancelled check is `red` and is named |
| "no-runner re-run once" | a cancelled job with zero steps and no runner: one re-run of the failed jobs of that run, recorded. The same again: `red`, "no runner twice" |
| "conflicting PR reported" | `CONFLICTING` at the first read: `conflict`, a notice. `UNKNOWN` is waited for 3 reads |

More rules: a read whose head is another commit is `head-moved` (somebody pushed; coai stops and says so). A pull
request that somebody closed is `pr-closed`, one that somebody merged is `pr-merged`: both end the wait at once,
whatever the checks say. A read every 20 seconds; one deadline (default 45 minutes, at most 360), kept as an absolute
time; a failed read is repeated with a pause that grows to 2 minutes, and 10 in a row end the job `bad-read`. Nothing
waits without an end.

**Recovery** (s4 t3). A job that was killed never repeats an effect from its record alone. It looks at the remote
branch and the pull request first:

| Persisted state | What the recovery reads | What it does |
|---|---|---|
| `pushing` (the effect is unknown) | the remote branch | it is the scanned commit: go on as `pushed`. Absent, or an ancestor of the scanned commit: push the same commit again (nothing is forced). Other commits: `push-refused` |
| `pushed`, `pr-creating` | the open pull request of the branch | one that matches: adopt it, create none. None: create. A mismatch: `pr-failed` |
| `pr-open`, `waiting` | the pull request | wait on, with the deadline of the first start and the pushed commit of the record |
| `rerun-asking` (the effect is unknown): the state **`rerun-uncertain`** | the attempt number of the run | above the recorded one: the re-run happened: `rerun-asked`, none is asked again. The same in two reads 20 seconds apart: it did not happen: ask once. A read that fails: stay, and count a failed read |
| a `gh run rerun` that failed | the attempt number | it rose: `rerun-asked`. It did not: `red`, "no runner; the re-run failed", with the error. The one re-run is one request; it is not tried again |
| `rerun-asked` | the pull request | wait on; no second re-run |
| a record that cannot be read, a state outside this table | — | `failed`, with a notice. The recovery never guesses |

The tests kill the job in each state, recover it, and prove from the records of FakeGh and of the bare remote: at most
one push that changed the remote, at most one create, at most one re-run that was accepted.

## E. The outcomes and the notices (story 5)

A closed list of 13: `green`, `red`, `no-checks`, `conflict`, `deadline`, `head-moved`, `pr-closed`, `pr-merged`,
`push-refused`, `pr-failed`, `bad-read`, `cancelled`, `failed`. **Each one is a notice** with its own code (a constant
of `ServerNoticeCodes`) and a sentence that says what to do next, and a field of `role_status`. A test walks the list.
Nothing waits for a person and nothing ends in silence (the owner's rule: auto mode only, failures go to
notifications).

**The test seam of the acceptance** (s5 t2). The acceptance must prove the guards, so it keeps the production
address: `origin` of the test repository is a github.com address, and the address rules, the branch rules, the refspec
and the scan run on it unchanged. Only the transport of git is routed to the bare remote, by a rewrite that the seam
adds to the git argv. The seam is compiled only with a symbol that the test build of the binary defines. A test proves
that it cannot be switched on in the shipped binary: the release publish does not define the symbol, the published
files do not hold the name of its setting, and a published binary that gets the setting adds no rewrite.

## F. Security rules

- The switch is per machine (decision 2). A test puts its name into every repository file that coai reads; the tool
  still refuses.
- One push argv builder in the product; a source test searches every other builder. The no-push tests of the work run
  stay and still pass: a run does not push.
- What is pushed is what was scanned: the refspec names the commit, and the scan covers every commit the push adds,
  not only the last tree (section C).
- A recovery looks before it acts: no effect is repeated from a record alone (section D).
- coai changes only its own marked section of a pull request body; the text of a person is never rewritten.
- The test seam does not exist in the shipped binary (section E).
- The text that leaves the machine (title, body) is built from plan files and coder reports. Those hold text a model
  wrote. The rules of section B make it harmless for GitHub (closing words, mentions) and scan it for secret shapes.
- The code that leaves the machine is the diff of the branch. It is scanned for secret shapes before the push. The
  scan finds shapes, not every secret: the README says that the delivery is for repositories whose work branch may be
  pushed, and the code gate of each task ran before.
- No login value is read, logged, stored or passed. An error text of `gh` or git is cut and scanned before it reaches
  a notice or the log.
- The security verify covers the eight tasks marked `security: true`.

## G. Growth, interruption, and what is not in E4

| Thing | Size | Kept | Removed by |
|---|---|---|---|
| The record of a deliver job | at most 64 KiB | with the job | the retention of role jobs |
| The body file of a job | at most 60000 characters | while the job runs | the job, on every end |
| Log lines | one for each change of the verdict, not one for each read | the log retention | as today |
| Remote branches `work/…` and pull requests | one for each delivered scope | until a person merges or closes | **a person**; coai deletes and closes nothing |

| Not in E4 | Where |
|---|---|
| Merging, auto-merge, closing, deleting a branch | not planned |
| GitLab, Bitbucket, a GitHub Enterprise host | later, on evidence |
| A delivery that a work run starts by itself at its end | later; first the explicit call must prove itself |
| Coverage, audit, lock file drift, change log collection (server.md §11) | later epoch |
| Review threads: reading and answering them | later |
| A page for deliveries | later; the notifications page and `role_status` show everything now; a page then uses the UI kit 0.2.0 |

## H. Risks, and what was decided

1. **A detached job cannot push on this machine** (the ssh form, no agent socket). The measure says which form works.
   When only the https form works, the refusal for an ssh origin says so and names the fix. No login variable is
   added to the environment of a role job in this epic; if the measure shows that one is needed, that is a widening
   and goes to the owner as a question.
2. **No real GitHub proof without a scratch repository** (question 2). Then the epic says "not proven live" and rests
   on the doubles. The proof never runs against this repository or another repository of the owner.
3. **A pull request made by coai counts in the pull request cap of a repository that has one.** The delivery is off by
   default and is one explicit call, so the caller decides.
4. **`gh` changes its JSON.** The recordings carry the version as history; a field that is missing is a `bad-read`,
   never a guess.
5. **The re-run needs the right to re-run a workflow.** Without it the outcome is `red` with the words "no runner; the
   re-run was refused".

## I. Build order, test plan, Definition of Done

Order: s1 and s2 side by side → s3 (t2 the push rules, then t1 the tool, then t3 the pull request) → s4 (the verdict,
the loop, the recovery) → s5.

Tests: red first. The text and the verdict by vectors files; the push guards by building every legal request and
searching the argv; a recovery from each persisted state; the job by FakeGh and BareRemote on the test build of the
real binary through the seam (s5 t2: each clause of the doneWhen line, each refusal, the reuse, the mismatch); one real
proof on the scratch repository (s5 t3).

Done: the doneWhen line of `epic.yaml` with `RESULTS_e4_proof.md`; the security verify; the code gate; CI green; the
documents.

## Changes to doneWhen

None. The line and the title are those of the stub of `epic.yaml`. Only the line `spec: SPEC.md` was added.

## Plan gate round 1 (2026-12-13): the accepted findings, and where each one is

The lead accepted every finding (12, given to the planner in ten groups). The words of the doneWhen line did not
change.

| Finding | Where |
|---|---|
| 1. `gh pr create` has no file argument for a title: the title is one argv item, the body goes through `--body-file` | section C; s3 t3 d2 and d6 (now the items on a new pull request and on the title), s5 t2 |
| 2. `pr-closed` and `pr-merged` are verdicts, outcomes and notice codes | sections D and E; s4 t1, s5 t1, s5 t2 |
| 3. The push names the exact scanned commit (`<sha>:refs/heads/work/…`) and is refused when the branch moved between the scan and the push; a test of a move | section C; s3 t2, s5 t2 |
| 4. The secret scan covers every commit and blob the push would add, not only the last diff; test: added and then removed | section C; s3 t2, s5 t2 |
| 5. The recovery reconciles each interrupted effect by reading the remote branch and the pull request first; an uncertain re-run is a state of its own; the transition of each persisted state is written and tested, with no second push or re-run | section D (the table); s4 t2, s4 t3 (new task) |
| 6. When the required checks cannot be read, every reported check must be `success` | section 1 decision 5, section D; s4 t1, s5 t2 |
| 7. A pull request is reused only when its repository and its base match the target; else an outcome that says what to do | section C; s3 t3, s5 t2 |
| 8. Only a marked section of the body, which coai owns, is updated; the text of a person stays | section B; s2 t1, s3 t3, s5 t2 |
| 9. The acceptance keeps the production address and guards and routes only the transport to the bare remote; a test proves the seam cannot be switched on in the shipped binary | section E; s5 t2 |
| 10. Task order: the pure `DeliveryRules` of t2 depend on nothing, and t1 depends on t2 | section C, section I; s3 t1, s3 t2, s3 t3 (`dependsOn`) |
