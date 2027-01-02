# Spec — epoch 5, E4 "Git/PR/CI takeovers"

> Status: **plan only, nothing built.** Approved by the owner on 2026-12-13 (ledger entry 3.4 of PLAN.md); the whole-plan re-review of 2026-12-13 is folded in (the last section). Plan gate round 1 (2026-12-13): every finding was accepted and is in the text. Round 2 (2026-12-13): **good_enough**; all 10 findings accepted and in the text (the last section). Not started: hour 0 is the first code of epoch 5, after epoch 4 E2 closes (the owner's decision of 2026-12-12).
> Scope: `src_mcp` (one new tool, one new detached role job, a git push with guards, a `gh` client, a pure verdict). No file of `src_vs_code` changes.
> Written by the planner from `v2/`, the code at main `62f7dc2c` and the family tool `.agents/conventions/tools/pr-gate.mjs`, read-only.
> Parent plan: [PLAN.md](../../PLAN.md); budget and the owner questions: [BUDGET.md](../BUDGET.md); architecture: [server.md](../../architecture/server.md) §11; the work run it follows: [epoch 3 E5](../../epoch-3/e5-work-scheduler/SPEC.md), section K.
> Stories and tasks: the YAML tree under `stories/` (6 stories, 14 tasks, complexity sum 78, no task above complexity 7; 16 outcomes; story 6 holds the verdict task that was s4 t1).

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
   block, but only when the expected set could be read: when it could not, the verdict is **never green**: a check
   that is not `success` is red, and all `success` is the outcome `checks-unverified` (section D). A base branch that
   requires **no** check can never give green either: the outcome is `no-required-checks`.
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
disk. On the bare repository it also records the conditional push (the lease form of section C): taken when the
remote branch holds the expected value, the absent branch included; rejected after a move, a reset, a deletion or a
creation in between, with the exit code and the message of each. The reads use pull requests of public repositories, read only.

**The scratch repository** (question 2 of [BUDGET.md](../BUDGET.md); settled on 2026-12-13: both consultants
recommended a new public repository that holds fixtures only, and the owner chose it). The measure (s1 t1) and the
real proof (s5 t3) use it and no other.

| Fact, as the lead reported it on 2026-12-13 | Value |
|---|---|
| The repository | `oleksandrdubyna88/coai-delivery-scratch`, **public** |
| What it holds | a README and `.github/workflows/check.yml`: one job named `check` on `pull_request`, with `permissions: {}`, that runs `echo ok` |
| Its settings | the default workflow token is read-only; a pull request from a fork of any outside contributor needs approval before a workflow runs; issues and the wiki are off |
| The ruleset | number 29432201 on the default branch, active: a pull request is required; the required status check is `check` (GitHub Actions, integration 15368); a non-fast-forward push and a deletion are blocked |
| The rules read | `GET /repos/{owner}/{repo}/rules/branches/main` answers: the required checks can be read, so a delivery there can end `green` |
| **Not verified yet** | that `gh` on this machine may push there and may re-run a workflow. The measure records it first (s1 t1), and the proof confirms it before its first push (s5 t3) |

**What is binding because the repository is public.** Every push, branch name, commit author and pull request body
there is public for ever. So, for the measure and the proof:

| Rule | How it is kept |
|---|---|
| Only fixture commits are pushed | each is made in a **fresh temp directory** that is a clone of the scratch repository, with fixed contents; never in a worktree of real work, and never by a model. The run of the proof is a real work run **whose coder is FakeCli** (through `COAI_ROLE_*_CLI`): fixture tasks with fixed file contents and fixed dod answers. Every later change of the proof (the second delivery, the failing workflow) is one more fixture task of the same run, merged by the run with its trailers |
| **Two neutral identities, and no other** | `coai delivery proof <proof@coai.invalid>` on the fixture commits (the setup of the clone, the commits of the FakeCli coder), set in the configuration of the temp clone only; and `coai <coai@invalid>` on the merge commits of the run, which the product fixes itself (`CandidateGit`). Both addresses are in reserved domains and belong to nobody. Any other author or committer is a hit of the public check. No personal name, e-mail address or path is in a commit |
| The pull request body holds no local path and no detail of the environment | the fixture run holds none; **the public check** runs on the title and the body that the pure builder of story 2 makes from the same run, before the push, and on the text read back from GitHub after it |
| **The public check** (s5 t3) | before every push, over every commit the push would add (author, committer, message, blobs), the branch name, the title and the body: an identity that is neither of the two neutral ones, an e-mail address other than their two, an absolute path of this machine, the login name of the user, the host name, an IP address. A hit stops the proof before the push; the results name the place and the class, never the value. The results record for each push the result of the check and the commit range it covered. The check has a test that plants each class |
| The push of the measure (s1 t1), which runs before the public check exists | one fixture commit; the measure compares it with the fixture field by field (the identity, the exact bytes of the one file, the message, the branch name) and does not push on a difference |
| The conflict case of the proof | a second fixture run that starts from an **older** commit of the default branch whose README line a later commit changed. The proof never pushes to the default branch. With only one commit on the default branch the case stays proven by the doubles |
| The required context is the registered check | the proof reads the required context of the ruleset and the name of the check that GitHub registered for a pull request commit; they must be equal (`check`). If they differ, no delivery could end green: the proof stops and names both |
| An outside pull request | is never touched: the reuse rule of section C wants the head to be exactly the branch of the run, in this repository |

These rules bind the measure and the proof of this epic. They are not a new rule of the product: what `deliver_work`
pushes for a person is that person's branch, and section F says what the product itself guards.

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
| Body | fixed parts in a fixed order; at most 60000 characters for the whole merged body; tasks are cut from the end, each leaves one line, down to a minimal section (the scope, the work id, the count of tasks); the text of a person is never cut |
| **An overflow**: the text of a person and the minimal section together pass 60000 characters, or the text outside the markers alone passes it | the body is **not changed**; the result says so and the caller makes a notice |
| A closing word before an issue reference ("closes #12", "fix: owner/repo#3", also "does not close #12") | made harmless: GitHub closes nothing |
| A name with `@` | written so that nobody is notified |
| A secret shape in any input text | replaced by a marker and counted; the caller makes a notice |
| What coai owns in the body | **one section between two marker lines** (an opening and a closing HTML comment with a fixed name). The input text cannot forge a marker: an HTML comment of the input is written as text |
| A body that exists (a reused pull request) | a second pure function merges: one well-formed pair of markers: only the text between them is replaced. No marker: the section is added after the text that is there. A broken pair: the body is **not changed**, and a notice says so. The text of a person outside the section stays, byte for byte |
| Control characters, an HTML comment, a details tag | removed or written as text |
| Evidence of one dod item | at most 600 characters |

`DeliveryFacts` reads what the run merged from the run's own files and from the trailers of the first-parent line.

| A commit on the first-parent line | Result |
|---|---|
| has a trailer of this run, and its job is a job of this run | a task of the run |
| a merge commit whose other parent is a commit of the base branch | **accepted without a trailer**: it is how a conflict with the base branch is resolved by hand. The facts list it as "merged the base branch", the body names it, and it is scanned like every commit |
| anything else | the delivery stops: the branch holds something the run did not merge; the refusal names the commit |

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
| How | one refspec, and **one condition**: `--force-with-lease=<ref>:<baseline>`, where the baseline is the exact remote value that the scan used, or empty when the remote had no such branch. A pure rule builds the request only when the baseline is absent or an ancestor of the scanned commit, so the update is always a fast forward and **nothing is ever overwritten**: the option only makes the remote refuse when its value is another one. No bare `--force`, no lease without an explicit value, no plus sign, no `--all`, `--mirror`, `--tags`, `--delete` can be built |
| Hooks | the hardening of the coder git: no prompt, no hook of the repository (a pre-push hook is **not** run; the README says so) |
| Configuration of the repository | a repository that sets `core.sshCommand`, a credential helper, `url.….insteadOf` or a `pushurl` is refused with the name of the member. Only the configuration of the person of this machine counts |
| **The scan** | **every commit that the push would add** is scanned for secret shapes; for each, the blobs it adds or changes against each parent, and its message. A secret that one commit adds and a later commit removes is found (a test). A hit refuses the push; the notice names the commit, the file and the shape, never the value |
| **What the scan may leave out** | decided by **one value only**: the commit that the remote holds for the **target branch** right now. The commits reachable from it are not scanned again. Nothing is left out because another head of the remote holds it. No such branch on the remote: every commit reachable from the scanned commit is in the scan |
| **The push is conditional on the scanned value** | the remote takes the push only while the target branch holds exactly the baseline of the scan, **the absent branch included**. A branch that was moved on, reset to an older commit, deleted or created between the last read and the push is rejected: `push-refused`, "the remote branch moved". So a reset or a deletion cannot make the push publish history that this scan left out (two tests: a plain push would publish the commits between, or the whole history). The measure records the lease form on a bare repository first (s1 t1) |
| **The memory of the scan** | the ids of commits that were scanned clean are kept in the data folder for each repository, under the version of the scan rules. A commit id fixes its content, so a clean commit stays clean under the same rules. It is the evidence of coai itself, never a head of the remote. So the first delivery of a repository scans its history once; a later one scans what is new |
| **The end of the scan** | one job scans at most 5000 commits or 500 MB of blobs. A history that is only long ends `push-refused`, "too much to scan in one job", with the count that is left; the clean commits are remembered. **One commit whose blobs are above the limit of a job** can never be scanned: it is refused by name, with the commit, the file, its size and the words to take the file out of the history of the branch. No message promises that a retry gets further |
| A rejected push | the outcome `push-refused` with the message of the remote. coai never fetches and merges to make it pass |

The pull request (`GitHubClient`, `gh` as an argv, 60 s, prompts off, 4 MB):

- **Reuse** only when all of this holds: the pull request is open, its head is exactly this branch, its head
  repository is this repository (not a fork), and its base is the branch a new one would get (the default branch).
  Then only the coai section of its body is replaced (section B). A closed or merged one is never reopened.
- **A body that a person changes at the same time.** The body is read once for the merge and once more right before
  the edit. When the text outside the markers differs between the two reads, the edit is not made, a notice says so,
  and the delivery goes on to the wait. GitHub has no write that depends on the old text: a change in the milliseconds
  between the second read and the edit can still be lost. That window is stated here and in the README; it is not
  closed.
- **A mismatch** (another base, a head in another repository): the pull request is not touched; the job ends
  `pr-failed` with the reason "mismatch", the number, what differs, and the two ways on (retarget or close it by hand,
  then deliver again).
- **A new one** is a normal pull request (not a draft: many repositories do not run checks on a draft), with no
  reviewer, label or assignee. `gh pr create` has no file argument for a title: **the title is exactly one item of the
  argv** (`--title=<text>`; the launcher starts the program with an argv and no shell). **The body goes through
  `--body-file`** and is never an argv item.
- The client can build only: view, list, create, edit the body, read checks, and the one re-run. It has **no** call
  that merges, closes, approves, deletes a branch or switches auto-merge on.

## D. The wait for CI (stories 6 and 4)

`CiVerdict` (story 6, built beside story 3) is a pure function from one read to one of: wait, green, red, conflict,
no-checks, no-required-checks, checks-unverified, head-moved, pr-closed, pr-merged, bad-read.

| Clause of the doneWhen line | Rule |
|---|---|
| "checks must exist" | green needs at least one check **on the commit coai pushed**, and every expected check of the base branch present. No check after 10 minutes, or an expected check that never appears, is `no-checks`. It is never green |
| "then pass" | every expected check `success`; every other check `success`, `skipped` or `neutral`. A failed, timed out or cancelled check is `red` and is named |
| "then pass", **when the expected checks cannot be read** (a missing right) | **never green.** A reported check that is not `success` (`skipped` and `neutral` too) is `red`. All reported checks `success`: the outcome **`checks-unverified`**, with its own notice: "the required checks could not be read, so green is not proven" |
| "then pass", **when the base branch requires no check** (the set was read and is empty) | **never green.** A failed, timed out or cancelled check is `red`. Every reported check ended and none failed: the outcome **`no-required-checks`**, with its own notice: "the base branch requires no check, so green is not proven". The acceptance has the case of one optional check that succeeds |
| "no-runner re-run once" | a cancelled job with zero steps and no runner: one re-run of the failed jobs of that run, recorded. The same again: `red`, "no runner twice" |
| "conflicting PR reported" | `CONFLICTING` at the first read: `conflict`, a notice that says how to resolve it (section E). `UNKNOWN` is waited for 3 reads |

More rules: a read whose head is another commit is `head-moved` (somebody pushed; coai stops and says so). A pull
request that somebody closed is `pr-closed`, one that somebody merged is `pr-merged`: both end the wait at once,
whatever the checks say. A read every 20 seconds; one deadline (default 45 minutes, at most 360), kept as an absolute
time; a failed read is repeated with a pause that grows to 2 minutes, and 10 in a row end the job `bad-read`. Nothing
waits without an end.

**Recovery** (s4 t3). A job that was killed never repeats an effect from its record alone. It looks at the remote
branch and the pull request first:

| Persisted state | What the recovery reads | What it does |
|---|---|---|
| `queued`, `checking` (nothing has an effect yet) | — | **the read-only checks run again from the start** (the switch, the facts of the run, the rules of the push, the scan) before any push. A branch that moved while the job was dead is found by them |
| `pushing` (the effect is unknown); the record holds the scanned commit **and the remote baseline of the scan** (a commit, or absent) | the remote branch | it is the scanned commit: go on as `pushed`. It is exactly the recorded baseline (absent included): push the same commit again with the same condition. **Any other value: the baseline changed**: nothing is pushed from the record; the job goes back to `checking`, scans again against the new value and pushes only with a condition on it. A value that the scanned commit does not descend from: `push-refused` |
| `pushed`, `pr-creating` | the open pull request of the branch | one that matches: adopt it, create none. None: create. A mismatch: `pr-failed` |
| `pr-open`, `waiting` | the pull request | wait on, with the deadline of the first start and the pushed commit of the record |
| `rerun-asking` (the effect is unknown) | the attempt number of the run | above the recorded one: the re-run is known to have happened: `rerun-asked`, the wait goes on. **In every other case the re-run is uncertain and is never asked again**: the job ends with the outcome **`rerun-uncertain`**; its notice says that a re-run may or may not have been asked and names the run |
| a `gh run rerun` that failed | the attempt number, and the exit | it rose: `rerun-asked`. A recorded refusal of s1 (no right, not found): `red`, "no runner; the re-run was refused". Every other case: `rerun-uncertain`. The one re-run is one request; it is not tried again |
| `rerun-asked` | the pull request | wait on; no second re-run |
| a record that cannot be read, a state outside this table | — | `failed`, with a notice. The recovery never guesses |

The tests kill the job in each state, recover it, and prove from the records of FakeGh and of the bare remote: no push
before the read-only checks passed again (`queued`, `checking`), at most one push that changed the remote, at most
one create, at most one re-run that was asked.

## E. The outcomes and the notices (story 5)

A closed list of 16: `green`, `red`, `no-checks`, `no-required-checks`, `checks-unverified`, `conflict`, `deadline`, `head-moved`,
`pr-closed`, `pr-merged`, `rerun-uncertain`, `push-refused`, `pr-failed`, `bad-read`, `cancelled`, `failed`.
**Each one is a notice** with its own code (a constant of `ServerNoticeCodes`) and a sentence that says what to do
next, and a field of `role_status`. A test walks the list. Nothing waits for a person and nothing ends in silence (the
owner's rule: auto mode only, failures go to notifications).

**After a conflict.** The notice of `conflict` and the README say how to go on: merge the base branch into the work
branch on this machine, resolve the conflict, call `deliver_work` again. The facts accept that merge commit (section
B), the scan covers it, and the pull request is reused. coai itself never fetches and merges.

**The test seam of the acceptance** (s5 t2). The acceptance must prove the guards, so it keeps the production
address: `origin` of the test repository is a github.com address, and the address rules, the branch rules, the refspec,
the push condition and the scan run on it unchanged. Only the transport of git is routed to the bare remote, by a rewrite that the seam
adds to the git argv. The seam is compiled only with a symbol that the test build of the binary defines.

That the seam cannot be switched on in the shipped binary is proven in two places:

| Where | What is checked |
|---|---|
| The ordinary test suite | the Release configuration of the project does not define the symbol (the test reads the project files) |
| **The release workflow**, in the job that verifies what it publishes (beside the step "Smoke the published binary" of `.github/workflows/release.yml`) | the published files do not hold the name of the setting; the published binary is run with the setting in its environment, **a fake git first on the PATH** that records its argv, and **no network**: the recorded argv holds no rewrite. A failure stops the release |

The check of the published binary is not a test of the ordinary suite, because the ordinary suite does not have the
published binary.

## F. Security rules

- The switch is per machine (decision 2). A test puts its name into every repository file that coai reads; the tool
  still refuses.
- One push argv builder in the product; a source test searches every other builder. The no-push tests of the work run
  stay and still pass: a run does not push.
- What is pushed is what was scanned: the refspec names the commit, and the scan covers every commit the push adds,
  not only the last tree. What the scan leaves out is decided by the remote value of the target branch alone and by
  the scan's own memory of clean commits; never by another head of the remote. **The push is conditional on that
  exact value**, the absent branch included, and a recovery pushes only on the recorded baseline: a reset or a
  deletion of the remote branch cannot publish history that was not scanned (section C, section D).
- Green is never claimed without proof: with unreadable required checks the best outcome is `checks-unverified`,
  and with a base branch that requires no check it is `no-required-checks`.
- A re-run whose effect is not known is never asked a second time (`rerun-uncertain`).
- A recovery looks before it acts: no effect is repeated from a record alone (section D).
- coai changes only its own marked section of a pull request body; the text of a person is never rewritten.
- The test seam does not exist in the shipped binary; the release workflow proves it on the published binary
  (section E).
- The text that leaves the machine (title, body) is built from plan files and coder reports. Those hold text a model
  wrote. The rules of section B make it harmless for GitHub (closing words, mentions) and scan it for secret shapes.
- The code that leaves the machine is the diff of the branch. It is scanned for secret shapes before the push. The
  scan finds shapes, not every secret: the README says that the delivery is for repositories whose work branch may be
  pushed, and the code gate of each task ran before.
- No login value is read, logged, stored or passed. An error text of `gh` or git is cut and scanned before it reaches
  a notice or the log.
- **The proof repository is public** (section A). The measure and the proof push fixture commits only, from a fresh
  temp directory, with the two neutral identities of section A and no other; the public check runs before every push and stops it on a personal
  name, address, path, host or user name; the body of a pull request holds no local path and no detail of the
  environment. Nothing of a real worktree and no output of a model goes there.
- The security verify covers the eight tasks marked `security: true`.

## G. Growth, interruption, and what is not in E4

| Thing | Size | Kept | Removed by |
|---|---|---|---|
| The record of a deliver job | at most 64 KiB | with the job | the retention of role jobs |
| The body file of a job | at most 60000 characters | while the job runs | the job, on every end |
| The memory of the scan (clean commit ids) | about 41 bytes for a commit; at most one million commits for a repository (about 41 MB) | in the data folder, with the repository entry | the oldest go first at the limit; all of it when the scan rules change |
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
2. **The real GitHub proof needs the scratch repository and two rights there** (question 2). The repository exists and
   is public (section A). Not verified yet: that this login may push there and re-run a workflow; the proof confirms
   it first. Without a right the epic says "not proven live" and rests on the doubles. The proof never runs against
   this repository or another repository of the owner.
3. **A pull request made by coai counts in the pull request cap of a repository that has one.** The delivery is off by
   default and is one explicit call, so the caller decides.
4. **`gh` changes its JSON.** The recordings carry the version as history; a field that is missing is a `bad-read`,
   never a guess.
5. **The re-run needs the right to re-run a workflow.** Without it the outcome is `red` with the words "no runner; the
   re-run was refused".
6. **The required checks cannot be read without the admin right.** The measure (s1) looks for a read that works
   without it. When there is none for a repository, no delivery there is ever `green`: the best outcome is
   `checks-unverified`. That is the price of never claiming green without proof; the README says so. The scratch
   repository is not such a repository since 2026-12-13: it is public, it has a ruleset, and the rules read answers.
7. **The first delivery of a large repository** scans its whole history (the target branch is new on the remote, and
   no other head may shorten the scan). Above 5000 commits or 500 MB it takes more than one `deliver_work` call; the
   memory of the scan makes each later call shorter. The results of s1 name the size of the repositories of this
   machine.
8. **The proof repository is public for ever.** A personal address, path or name that is pushed there cannot be taken
   back. The rules and the public check of section A are the defence; the check runs before every push.
9. **A repository whose base branch requires no check never gives green** (`no-required-checks`). That is the gate's
   reading of "checks must exist then pass": a check that nothing requires proves nothing. The README says so, and
   says how to require a check.

## I. Build order, test plan, Definition of Done

Order: s1 and s2 side by side → s3 (t2 the push rules, then t1 the tool, then t3 the pull request), and **beside s3
the second agent builds s6** (the verdict, a pure function that needs only the recordings of s1) → s4 (the loop, the
recovery; it needs s3 and s6) → s5.

Story 6 holds the task that was s4 t1 (`t1-verdict-core`), unchanged in content apart from the rule of
`checks-unverified`. It is a story of its own so that the story graph says what can run side by side. The task ids of
story 4 stay `t2-wait-loop` and `t3-recovery`, so that the findings of both gate rounds still name them.

Tests: red first. The text and the verdict by vectors files; the push guards by building every legal request and
searching the argv; a recovery from each persisted state; the job by FakeGh and BareRemote on the test build of the
real binary through the seam (s5 t2: each clause of the doneWhen line, each refusal, the reuse, the mismatch, a
conflict resolved by hand, a body that cannot be changed); the seam check of the published binary in the release
workflow; one real proof on the scratch repository (s5 t3).

Shared files with other epics: `src_mcp/src/Tools.cs` (E1 and E2 add arguments to `review_document`; E4 adds the tool
`deliver_work`) and `.github/workflows/release.yml` (E4 only). See [BUDGET.md](../BUDGET.md), section 3.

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
| 2. `pr-closed` and `pr-merged` are verdicts, outcomes and notice codes | sections D and E; s6 t1 (it was s4 t1 in round 1), s5 t1, s5 t2 |
| 3. The push names the exact scanned commit (`<sha>:refs/heads/work/…`) and is refused when the branch moved between the scan and the push; a test of a move | section C; s3 t2, s5 t2 |
| 4. The secret scan covers every commit and blob the push would add, not only the last diff; test: added and then removed | section C; s3 t2, s5 t2 |
| 5. The recovery reconciles each interrupted effect by reading the remote branch and the pull request first; an uncertain re-run is a state of its own; the transition of each persisted state is written and tested, with no second push or re-run | section D (the table); s4 t2, s4 t3 (new task) |
| 6. When the required checks cannot be read, every reported check must be `success` (round 2 went further: all `success` is then `checks-unverified`, never green) | section 1 decision 5, section D; s6 t1 (it was s4 t1 in round 1), s5 t2 |
| 7. A pull request is reused only when its repository and its base match the target; else an outcome that says what to do | section C; s3 t3, s5 t2 |
| 8. Only a marked section of the body, which coai owns, is updated; the text of a person stays | section B; s2 t1, s3 t3, s5 t2 |
| 9. The acceptance keeps the production address and guards and routes only the transport to the bare remote; a test proves the seam cannot be switched on in the shipped binary | section E; s5 t2 |
| 10. Task order: the pure `DeliveryRules` of t2 depend on nothing, and t1 depends on t2 | section C, section I; s3 t1, s3 t2, s3 t3 (`dependsOn`) |

## Plan gate round 2 (2026-12-13): the accepted findings, and where each one is

The verdict was **good_enough**. The lead accepted all 10 findings. No doneWhen line changed.

| Finding | Where |
|---|---|
| a. The seam check of the published binary moves to the release workflow (a fake git on the PATH, no network); the ordinary suite checks that the Release configuration lacks the symbol | section E (the table); s5 t2 |
| b. A conflict can be resolved: the facts accept a merge commit of the base branch without a trailer (still scanned); the conflict notice and the README say how to resolve and deliver again | section B (the table), section E; s2 t2, s5 t1, s5 t2, s5 t4 |
| c. A body overflow (the text of a person and the minimal section above 60000 characters, or the text outside the markers alone): the body is left unchanged, with a notice | section B; s2 t1, s5 t2 |
| d. E4 shares `src_mcp/src/Tools.cs` with E1 and E2 | section I; [BUDGET.md](../BUDGET.md) section 3 |
| e. The scan leaves out only what the remote value of the target branch holds, checked again right before the push that is not forced; never another head of the remote | section C (three rows of the guard table), section F; s3 t2 |
| f. An uncertain re-run is never repeated: the explicit outcome `rerun-uncertain` | section D (the recovery table), section E; s4 t3, s5 t1 |
| g. A body edit at the same time: read again right before the edit, refuse when the text outside the markers changed; the remaining window is stated | section C; s3 t3 |
| h. Unknown required checks: the outcome `checks-unverified`, with its notice; never green | section 1 decision 5, section D; s6 t1, s5 t1, s5 t2 |
| i. The recovery covers `queued` and `checking`: the read-only checks run again before any push, with a test | section D (the recovery table); s4 t2, s4 t3 |

The gate counted ten findings; the lead gave them to the planner in the nine groups above.

Two things in this round are the planner's own, and are marked so for the code gate. **The memory of the scan**
(section C): finding e removes every other remote head from the scan, so the first delivery of a repository must scan
its whole history; the memory keeps that to one time. **Story 6**: the verdict task moved out of story 4 so that the
second agent builds it beside story 3; this is the option that section 5 of the budget named after round 1.

## After the approval, 2026-12-13: the scratch repository is public

Question 2 was settled on the day of the approval and belongs to ledger entry 3.4 (no entry of its own). A ruleset on
a private repository needs GitHub Pro, and without a ruleset every delivery of the proof would end
`checks-unverified`. Both consultants recommended a new public repository that holds fixtures only; the owner chose
it. No doneWhen line and no hour changed.

| What changed | Where |
|---|---|
| The facts of the repository, and the five rules that are binding because it is public | section A (two tables), section F, risks 2, 6 and 8 |
| The push of the measure is one fixture commit from a temp clone, with the neutral author; the rights of this login are recorded first | s1 t1 |
| The real proof: a fixture run and no model; the neutral author; **the public check with its test**; the required context against the registered check; the rights confirmed first | s5 t3 |

## Whole-plan re-review, 2026-12-13: the accepted findings, and where each one is

After the approval (ledger entry 3.4) the lead ran the whole-plan re-review on commit `464b378e`: the coai gate on
this epic (**proceed**, 5 findings accepted) and a judge over the whole plan. No doneWhen line changed.

| Finding | Where |
|---|---|
| Gate 1. The push is conditional on the exact remote value the scan used, the absent branch included; a reset or a deletion between the last read and the push publishes nothing that was not scanned; both tested | section C (rows "How" and "The push is conditional"), section F; s3 t2, s1 t1 (the lease form measured), s5 t2 |
| Gate 2. A recovery of an interrupted push keeps the remote baseline of the scan and pushes only on that exact value; a changed baseline means a new scan | section D (the recovery table, row `pushing`); s4 t2, s4 t3 |
| Gate 3. An empty set of required checks is not green: the outcome `no-required-checks`; an acceptance case with one optional check that succeeds | section 1 decision 5, sections D and E, risk 9; s6 t1, s5 t1, s5 t2 |
| Gate 4. What the measure needs before its scratch push exists before s1 t1: the measure compares its one commit with the fixture and needs no later story | section A; s1 t1 |
| Gate 5. One blob above the scan limit is refused with a message that says what to do; no text promises that a retry gets further | section C (the end of the scan); s3 t2 |
| Judge F1. Two neutral identities and no other: the fixture commits and the merge commits of the run | section A; s5 t3 |
| Judge F2. The measure does not use the public check; it compares its commit with the fixture | section A; s1 t1 |
| Judge F3. The later changes of the proof are more fixture tasks of the run, merged with trailers | section A; s5 t3 |
| Judge F4. The run of the proof has FakeCli as its coder | section A; s5 t3 |
| Judge F7. The verdict task names s4 t2 for the no-runner case | s6 t1 |
| Judge F15. The conflict case starts from an older commit of the default branch; the results record the check and the commit range of each push | section A; s5 t3 |

One thing changed against round 2 on purpose: round 2 (finding e) allowed "a check right before the push" in place
of a lease. The re-review showed the gap of that check (a reset or a deletion after it), so the push now carries the
lease condition. It is the one force option that can be built, and the rule beside it makes it unable to overwrite.
