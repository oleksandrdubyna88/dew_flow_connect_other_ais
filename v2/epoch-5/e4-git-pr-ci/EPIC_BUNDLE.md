# Plan bundle: v2 epoch 5 e4-git-pr-ci

> Generated for the coai plan gate from the files next to this one. It holds the plan as it is now: SPEC.md, epic.yaml, every story.yaml and task.yaml in full, and the lines of the epoch BUDGET.md with the 50 h fit of this epic (the owner's limit of 2026-12-02).
> **Left out, to stay under 90 KB; none of it changes what is built:** the sections of SPEC.md that only record how the plan got here ("Plan gate round 1 (2026-12-13)", "Plan gate round 2 (2026-12-13)", "After the approval, 2026-12-13", "Whole-plan re-review, 2026-12-13"); of [BUDGET.md](../BUDGET.md) the owner's questions and answers, the lanes and cuts of the other epics, and sections 6 to 12 (what moves later, the checklists, the risks of the epoch, how the plan was made, what each gate round did to the hours); and the first comment line of each YAML file.

## SPEC.md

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

## epic.yaml

```yaml
id: e4-git-pr-ci
title: "Git/PR/CI takeovers"
half: server
dependsOn: []
doneWhen:
  - "PR body from task.yaml + envelope; CI wait: checks must exist then pass; no-runner re-run once; conflicting PR reported"
spec: SPEC.md
```

## stories/s1-measure (story.yaml and its task files)

```yaml
# ---- stories/s1-measure/story.yaml
id: s1-measure
title: "Measure first: a push and the gh client from a detached job, and the JSON that gh answers, recorded as fixtures"
dependsOn: []
# ---- stories/s1-measure/tasks/t1-measure-delivery/task.yaml
id: t1-measure-delivery
title: "Measure in the environment of a detached role job: does git push work, does gh work, with which remote form, and what do the reads of a pull request answer"
kind: measure
complexity: 5
dependsOn: []
parallel: false
security: true
files:
  - v2/epoch-5/e4-git-pr-ci/RESULTS_s1_delivery.md
dod:
  - id: d1
    item: "the process is started with the environment that RoleRunEnvironment gives a detached job (the passthrough names and the coai prefixes, nothing else): the file records for a remote in the https form and in the ssh form if git ls-remote and a push of a scratch branch work without a prompt, and which name of the environment each one misses when it fails"
  - id: d2
    item: "the push of the measure goes only to the scratch repository of the owner checklist (oleksandrdubyna88/coai-delivery-scratch, BUDGET.md section 7), or, when the push there is refused, to a bare repository on this disk: no branch is pushed to this repository or to any other repository of the owner"
  - id: d3
    item: "the scratch repository is PUBLIC, so the push of the measure is public for ever: it is one fixture commit (one fixed text file) made in a fresh temp directory that is a clone of the scratch repository, never in a worktree of real work; before the push the measure compares that one commit with the fixture, field by field: the author and the committer are the fixture identity of the SPEC (section A: coai delivery proof <proof@coai.invalid>), the bytes of the one file are the bytes of the fixture, the message is the fixed message, and the branch has the fixed neutral name under work/; a difference in any of them stops the push (this needs nothing that a later story builds)"
  - id: d4
    item: "the conditional push is measured on the bare repository of this disk, in the remote form that was proven: a push with the one lease condition of s3 t2 is taken when the remote branch holds the expected value (also the value \"absent\"), and is rejected when the branch was moved on, reset to an older commit, deleted or created in between; the file records the exit code and the message of each case: they are the shapes that the product reads as \"the remote branch moved\""
  - id: d5
    item: "the file records first if this login may push to the scratch repository and may re-run a workflow there (the permissions that gh reports for the repository, and the answer of a dry push): this was not verified before hour 0; a no is a result, and the file then says which right is missing"
  - id: d6
    item: "gh in the same environment: gh auth status exits 0 or not; the file records the exit code and the names of the hosts only, never a line that holds a login value"
  - id: d7
    item: "the reads are recorded as files, from pull requests of public repositories that exist (read only): gh pr view with the fields state, mergeable, headRefOid, baseRefName, statusCheckRollup for a pull request that is green, red, pending, conflicting and one with no check; gh pr list by head branch with zero and one result; gh run view of a run that was cancelled with zero steps, when one can be found"
  - id: d8
    item: "the file records which read gives the expected checks of a base branch (the rules of the branch, the classic protection) and what each answers without the admin right"
  - id: d9
    item: "the file records the exit codes and the error text of gh for: no login, a repository that is not found, a rate limit answer, no network (5 s timeout); these are the shapes the product must tell apart"
  - id: d10
    item: "the file ends with the table \"the product may rely on\": the remote form, the argv of each call, the fields, and the gh version as history only"
# ---- stories/s1-measure/tasks/t2-fake-gh-and-remote/task.yaml
id: t2-fake-gh-and-remote
title: "The test doubles: a fake gh that answers the recorded JSON by a script, and a bare repository on disk as the remote"
kind: test
complexity: 5
dependsOn:
  - t1-measure-delivery
parallel: false
security: false
files:
  - src_mcp/tests_fakegh/FakeGh.csproj
  - src_mcp/tests_fakegh/Program.cs
  - src_mcp/tests/BareRemote.cs
  - src_mcp/tests/fixtures/gh/README.md
  - src_mcp/tests/TheFakeGhTests.cs
dod:
  - id: d1
    item: "FakeGh is a small program like FakeCli: a script file says which recorded answer and exit code follows which argv, in order; it writes every argv it got to a record folder; an argv that the script does not expect ends with exit 99 and its text"
  - id: d2
    item: "the fixture folder holds the recordings of t1, each with the argv that made it; a recording holds no login value and no private repository name"
  - id: d3
    item: "BareRemote makes a bare repository in the test folder of the run and a clone whose origin is that folder; it can make the remote reject a push and can move the remote branch (another commit), for the cases of s3 and s4"
  - id: d4
    item: "a test proves the doubles: a scripted sequence is answered in order, and a push to the bare remote arrives"
  - id: d5
    item: "nothing of the doubles is part of the shipped binary: a test of the publish list holds that"
```

## stories/s2-pr-text (story.yaml and its task files)

```yaml
# ---- stories/s2-pr-text/story.yaml
id: s2-pr-text
title: "The title and the body of the pull request, built from the plan files and the coder envelopes by a pure function"
dependsOn: []
# ---- stories/s2-pr-text/tasks/t1-pr-text-builder/task.yaml
id: t1-pr-text-builder
title: "PullRequestText: the title and the body from task.yaml and the envelope of each merged task; the text is made safe before it leaves the machine"
kind: code
complexity: 6
dependsOn: []
parallel: false
security: true
files:
  - src_mcp/core/Delivery/PullRequestText.cs
  - src_mcp/core/Delivery/PullRequestTextRules.cs
  - src_mcp/tests/ThePullRequestTextTests.cs
  - shared/pr-text-vectors.json
dod:
  - id: d1
    item: "red first; the input is data only: the feature, epoch and scope titles, and for each task its id, its title, its dod items from task.yaml, and from its coder envelope the dod answers (met, evidence), the notes, the green flag of the checks and the head commit; the function reads no file and starts nothing"
  - id: d2
    item: "the body has fixed parts in a fixed order: what was run (the scope and the work id), one section for each merged task (the title, each dod item with met or not met and its evidence), the tasks that were not merged with their reason, the checks of the last candidate, and one last line that says coai made the text; the title is the scope title, cut at 120 characters"
  - id: d3
    item: "the body that coai writes is ONE section between two marker lines that only coai writes (an opening and a closing HTML comment with a fixed name); a second pure function merges it into a body that exists: exactly one well-formed pair of markers: only the text between them is replaced; no marker: the section is added after the text that is there; a broken pair (one marker, two pairs, a nested pair): the body is NOT changed and the result says so; every word a person wrote outside the section stays, byte for byte; the vectors hold each case"
  - id: d4
    item: "the limit of 60000 characters holds for the whole merged body: the section is cut further when the text of a person is long, down to a minimal section (the scope, the work id and the count of tasks); when the text of a person and the minimal section together pass the limit, or the text outside the markers alone already passes it, the body is NOT changed, the result says so and the caller makes a notice; the text of a person is never cut; the vectors hold both cases"
  - id: d5
    item: "a closing word before an issue reference (close, closes, closed, fix, fixes, fixed, resolve, resolves, resolved, in any case, also with a colon or a full repository name) is made harmless so that GitHub closes nothing, and a name with @ is written so that nobody is notified; the vectors hold each form, also \"does not close #12\""
  - id: d6
    item: "a secret shape in any text of the input (the shapes of the instructions scan that exists) is replaced by a fixed marker and counted; the count is part of the result, and the caller makes a notice of it"
  - id: d7
    item: "the body is at most 60000 characters: tasks are cut from the last one, each cut task leaves one line with its id, and the body says how many were cut; evidence of one dod item is cut at 600 characters"
  - id: d8
    item: "control characters are removed; an HTML comment and a details tag of the input are written as text; Markdown of the input stays inside its own section and cannot close it"
  - id: d9
    item: "the vectors file has at least 30 cases with the expected text, and the test reads only that file"
# ---- stories/s2-pr-text/tasks/t2-delivery-facts/task.yaml
id: t2-delivery-facts
title: "DeliveryFacts: read what a finished work run merged, from its own files and the trailers of the integration branch"
kind: code
complexity: 5
dependsOn:
  - t1-pr-text-builder
parallel: false
security: false
files:
  - src_mcp/src/Server/Delivery/DeliveryFacts.cs
  - src_mcp/src/Server/Work/WorkRunStore.cs
  - src_mcp/tests/TheDeliveryFactsTests.cs
dod:
  - id: d1
    item: "red first; for a work id the facts are: the integration branch and its head, the start commit, the merged tasks in merge order (from the Coai-Task trailers of the first-parent line, which the run wrote), the tasks that were not merged with their reason, and for each merged task the envelope of its job"
  - id: d2
    item: "the task texts are read from the plan files AT the start commit of the run, with the reader that start_work used; a plan file changed later does not change the text"
  - id: d3
    item: "a merge commit on the first-parent line whose other parent is a commit of the base branch needs no trailer: it is how a conflict with the base branch is resolved by hand; the facts list it as \"merged the base branch\", the body names it, and it is scanned like every commit; every other commit on the first-parent line that has no trailer of this run, or whose job is not a job of this run, makes the facts refuse: the branch holds something the run did not merge, and the refusal names the commit"
  - id: d4
    item: "a run that is still running, a run of another data folder and an unknown id are refused by name; a run that ended partial is accepted and its unmerged tasks are in the facts"
  - id: d5
    item: "the test builds a run with two merged tasks and one failed task with FakeCli and compares the facts and the built body with stored text"
```

## stories/s3-push-and-pr (story.yaml and its task files)

```yaml
# ---- stories/s3-push-and-pr/story.yaml
id: s3-push-and-pr
title: "The deliver job: off unless this machine switched it on; it pushes only the integration branch of a finished run and opens or reuses one pull request"
dependsOn:
  - s1-measure
  - s2-pr-text
# ---- stories/s3-push-and-pr/tasks/t1-deliver-tool-and-switch/task.yaml
id: t1-deliver-tool-and-switch
title: "The tool deliver_work starts a detached job of the role deliver; the switch COAI_WORK_DELIVER is off by default and only this machine can set it"
kind: code
complexity: 6
dependsOn:
  - t2-guarded-push
parallel: false
security: true
files:
  - src_mcp/src/Tools.cs
  - src_mcp/src/Server/Delivery/DeliverService.cs
  - src_mcp/src/Server/Delivery/DeliverSettings.cs
  - src_mcp/src/Server/RoleJobs/RoleDescriptors.cs
  - src_mcp/src/Server/PanelSettings.cs
  - src_mcp/tests/TheDeliverSwitchTests.cs
dod:
  - id: d1
    item: "red first; the tool deliver_work(workId, timeoutMinutes) answers at once with the job id and the state, like start_work; the job is read with role_status and stopped with role_cancel; the tool description says what it does, that it never merges, and each refusal"
  - id: d2
    item: "the setting COAI_WORK_DELIVER has the values off and github; a machine without the setting is off; with off the tool refuses and the refusal names the setting, its values and that the person of this machine sets it"
  - id: d3
    item: "the setting is read only from the settings of this device (the file of the data folder and the environment of the server); no file of a repository, no plan file and no argument of a tool can set it or change it: a test puts the name into every repository file that coai reads and the tool still refuses"
  - id: d4
    item: "timeoutMinutes is 1 to 360, default 45 (COAI_WORK_DELIVER_MINUTES, the same range); a value outside is refused with the range"
  - id: d5
    item: "the start is refused before a job is made for: a run that is not ended, a run with no merged task, a second deliver job of the same run that is still alive, and a repository whose origin the rules of t2 do not take"
  - id: d6
    item: "the deliver job takes no heavy slot and starts no model; it is one more row of the role table, and the roles answer lists it as a role that needs no model"
  - id: d7
    item: "order: the pure rules of the push (DeliveryRules, task t2) are built first and this task depends on them: the start refusal for an origin that the rules do not take calls that code, it does not repeat it"
# ---- stories/s3-push-and-pr/tasks/t2-guarded-push/task.yaml
id: t2-guarded-push
title: "DeliveryGit: one push, of one named branch, to origin on GitHub, conditional on the remote value that was scanned and never overwriting, after every outgoing commit was scanned"
kind: security
complexity: 7
dependsOn: []
parallel: false
security: true
files:
  - src_mcp/runners/Worktrees/DeliveryGit.cs
  - src_mcp/core/Delivery/DeliveryRules.cs
  - src_mcp/tests/TheGuardedPushTests.cs
  - src_mcp/tests/NothingElseIsEverPushedTests.cs
dod:
  - id: d1
    item: "red first; the only branch that can be pushed is the integration branch of the run (work/<feature id>/<epoch id>), read from the run record and never from an argument; the default branch of the remote, a branch that does not start with work/ and a tag are refused by a pure rule with vectors"
  - id: d2
    item: "the push names the EXACT commit that was scanned and the EXACT remote value that the scan used: one argv with the remote origin, one refspec of the form <sha>:refs/heads/work/<feature id>/<epoch id> (the full commit id on the left, no plus sign), and one condition, --force-with-lease=refs/heads/work/<feature id>/<epoch id>:<baseline>, where the baseline is the commit that the remote branch held when the scan read it, or the empty value when the remote had no such branch (git then takes the push only when the branch still does not exist)"
  - id: d3
    item: "the condition never overwrites anything: a pure rule refuses to build the request unless the baseline is absent or an ancestor of the scanned commit, so the update is a fast forward by construction and the option only makes the remote refuse when its value is another one; no --force, no lease without an explicit value, no plus sign, no --all, no --mirror, no --tags and no --delete can be built: a test builds every legal request and searches the argv"
  - id: d4
    item: "the commit is fixed once, when the facts of the run are read; the scan covers it; just before the push the local branch is read again, and when it is not that commit the job ends push-refused with the words \"the branch moved after the scan\"; because the refspec names the commit, a move that comes even later cannot put an unscanned commit on the remote; a test moves the branch between the scan and the push (a hook of the test) and finds the refusal, and in a second case the remote holds exactly the scanned commit"
  - id: d5
    item: "the remote must be named origin and its URL must be a github.com repository in the form the measure proved; another host, a second push URL, a URL with a login inside it and a pushurl that differs from the fetch URL are refused before any network call, and the refusal never prints the URL with a login"
  - id: d6
    item: "configuration of the repository itself that names a program or rewrites the address (core.sshCommand, a credential helper, url insteadOf, a pushurl) is never used for the push: a repository that sets one of them is refused with the name of the member; only the configuration of the person of this machine counts"
  - id: d7
    item: "git runs with the hardening of the coder git (no prompt, no hook of the repository, no pager, a fixed identity is not needed since nothing is committed); a pre-push hook of the repository is not run, and the SPEC says so"
  - id: d8
    item: "before the push EVERY commit that the push would add is scanned for secret shapes with the scan of the coder instructions; what is left out of the scan is decided by ONE value only: the commit that the remote holds for the TARGET branch right now, read from the remote; the commits reachable from it are not scanned again, and nothing is left out because another head of the remote holds it; when the remote has no such branch, every commit reachable from the scanned commit is in the scan; for each commit: the blobs it adds or changes against each parent, and its message; a hit refuses the push, makes a notice that names the commit, the file and the shape and never the value, and ends the job push-refused"
  - id: d9
    item: "so the push is conditional on the exact remote value that the scan used, the absent branch included: a remote branch that was moved on, reset to an older commit, deleted, or created between the last read and the push makes the remote reject the push; the job ends push-refused with the words \"the remote branch moved\", and no commit that was not scanned is published; two tests with the bare remote and a hook between the last read and the push: a reset to an ancestor of the baseline (a plain push would publish the commits between, which this scan left out) and a deletion (a plain push would publish the whole history): both are refused and the remote holds nothing new"
  - id: d10
    item: "the scan remembers what it scanned clean: the ids of clean commits are kept in the data folder for each repository under the version of the scan rules (a commit id fixes its content, so a clean commit stays clean under the same rules); this is the evidence of coai itself, never a head of the remote; so the first delivery of a repository scans its history once, and a later one scans only what is new"
  - id: d11
    item: "the test \"added and then removed\": one commit adds a file with a secret shape and the next commit removes it, so the diff of the two ends is clean: the push is refused and the notice names the first commit; the scan has an end: one job scans at most 5000 commits or 500 MB of blobs; a history that is only long ends push-refused with the words \"too much to scan in one job\", the count that is left, and the fact that the clean commits are remembered; ONE commit whose blobs to scan are above the limit of a job can never be scanned: it is refused by name, with the commit, the file and its size and the words to take that file out of the history of the branch, and its message never says to call again; no message promises that a retry gets further; growth: the memory is about 41 bytes for a commit, at most one million commits for a repository (the oldest go first), and it is dropped when the scan rules change"
  - id: d12
    item: "a push that the remote rejects (the remote branch holds commits the run does not have, a rule of the repository) ends the job push-refused with the remote message; coai never fetches and merges to make it pass, and never retries with force"
  - id: d13
    item: "the whole product has one place that can build a push argv; a test of the source searches for the word in every other argv builder"
# ---- stories/s3-push-and-pr/tasks/t3-open-or-reuse-pr/task.yaml
id: t3-open-or-reuse-pr
title: "GitHubClient: find the open pull request of the branch or open one, through gh as an argv with timeouts; never merge"
kind: code
complexity: 6
dependsOn:
  - t1-deliver-tool-and-switch
parallel: false
security: true
files:
  - src_mcp/runners/Delivery/GitHubClient.cs
  - src_mcp/runners/Delivery/GhAnswers.cs
  - src_mcp/src/Server/Delivery/DeliverWork.cs
  - src_mcp/tests/ThePullRequestIsOpenedOrReusedTests.cs
dod:
  - id: d1
    item: "red first, with FakeGh; an open pull request is reused only when all of this holds: its head is exactly the pushed branch, its head repository is this repository (not a fork), and its base is the branch that a new pull request would get (the default branch of the remote); then only the coai section of its body is replaced (the merge of s2 t1) and its number is the result; a closed or merged one is never reopened, and a new one is opened"
  - id: d2
    item: "an open pull request of the branch that does not match (another base, a head in another repository) is not touched: the job ends pr-failed with the reason \"mismatch\", the number of that pull request, what differs and the two ways on (retarget or close it by hand, then deliver again)"
  - id: d3
    item: "on a reuse, when the body of the pull request has a broken pair of markers, the body is left as it is, a notice says so, and the delivery goes on to the wait for CI"
  - id: d4
    item: "a body that a person changes at the same time: the body is read once for the merge and once more right before the edit; when the text outside the markers differs between the two reads the edit is not made, a notice says that the body changed in that moment, and the delivery goes on to the wait; GitHub has no write that depends on the old text, so a change in the milliseconds between the second read and the edit can still be lost: the SPEC and the README say so"
  - id: d5
    item: "a new pull request gets the body through --body-file and the title as ONE item of the argv (--title=<text>: gh pr create has no file argument for a title); the launcher starts the program with an argv and no shell, so the title is never parsed by a shell; the base is the default branch of the remote read by gh, and the head is the branch; it is opened as a normal pull request, not as a draft, and with no reviewer, no label and no assignee"
  - id: d6
    item: "every gh call is an argv through the process launcher with a timeout of 60 seconds, the prompts switched off and an output limit of 4 MB; an answer that is not the expected JSON is a failed read, never a guess"
  - id: d7
    item: "the client can build only the calls of the table of s1: view, list, create, edit of the body, checks, and the one rerun of s4; it has no call that merges, closes, approves, deletes a branch or switches auto-merge on, and a test searches the built argv of every method"
  - id: d8
    item: "no login value is read, logged or passed by coai: gh uses its own stored login; a failure for a missing login ends the job pr-failed with the sentence to log gh in on this machine"
  - id: d9
    item: "the body text never passes through a shell and is never an argv item: it is written to a file of the job folder that is deleted with the job; the title never passes through a shell and is exactly one argv item: at most 120 characters, one line, control characters removed, made by the pure rules of s2 t1; a test gives a title with quotes, a dollar sign, a backtick, a line break and a leading dash and finds it as one unchanged item, on one line"
```

## stories/s4-ci-wait (story.yaml and its task files)

```yaml
# ---- stories/s4-ci-wait/story.yaml
id: s4-ci-wait
title: "The wait for CI: checks must exist on the pushed commit and then pass; one re-run for a job that got no runner; a conflict is reported at once"
dependsOn:
  - s3-push-and-pr
  - s6-ci-verdict
# ---- stories/s4-ci-wait/tasks/t2-wait-loop/task.yaml
id: t2-wait-loop
title: "The wait loop of the deliver job: a read every 20 seconds, one deadline, one re-run of a job without a runner, and a state that survives a restart"
kind: code
complexity: 6
dependsOn: []
parallel: false
security: false
files:
  - src_mcp/src/Server/Delivery/CiWait.cs
  - src_mcp/src/Server/Delivery/DeliverRecord.cs
  - src_mcp/src/Server/Delivery/DeliveryJsonContext.cs
  - src_mcp/tests/TheCiWaitTests.cs
dod:
  - id: d1
    item: "red first, with FakeGh and a clock of the test; the loop reads every 20 seconds and ends at the first verdict that is not wait, or at the deadline of the job with the outcome deadline and the checks that were still pending"
  - id: d2
    item: "a cancelled job with zero steps and no runner is re-run once (the rerun of failed jobs of that run); the record keeps that it was done; a second one of the same kind ends red with the words \"no runner twice\""
  - id: d3
    item: "the record is written BEFORE each step that has an effect (the intent) and after it (the result): queued, checking, pushing (with the scanned commit AND the remote baseline of the scan, a commit or the word absent), pushed with the commit, pr-creating, pr-open with the number, waiting, rerun-asking, rerun-asked; what a recovery does from each is task t3"
  - id: d4
    item: "a failed read (a timeout, a rate limit answer, no network) is repeated with a pause that grows to 2 minutes; 10 failed reads in a row end the job with the outcome bad read; nothing waits without an end"
  - id: d5
    item: "role_cancel stops the wait in 5 seconds and leaves the pull request and the branch as they are; the answer says so"
  - id: d6
    item: "growth: one record file of at most 64 KiB for each deliver job, kept and removed by the retention of role jobs; the log gets one line for each change of the verdict, not one for each read"
# ---- stories/s4-ci-wait/tasks/t3-recovery/task.yaml
id: t3-recovery
title: "A deliver job that was killed is recovered by looking at the remote first: no second push, no second pull request, no second re-run"
kind: code
complexity: 6
dependsOn:
  - t2-wait-loop
parallel: false
security: true
files:
  - src_mcp/src/Server/Delivery/DeliverRecovery.cs
  - src_mcp/src/Server/Delivery/DeliverRecord.cs
  - src_mcp/tests/ADeliveryIsRecoveredFromEachStateTests.cs
dod:
  - id: d1
    item: "red first; the recovery never repeats an effect from the record alone: for each persisted state it reads the remote branch and the pull request first, and the SPEC holds the table of the transitions; the tests kill the job in each state (a hook of the test), recover it, and read the record of FakeGh and of the bare remote"
  - id: d2
    item: "queued and checking (nothing has an effect yet): the recovery runs the read-only checks again from the start (the switch, the facts of the run, the rules of the push, the scan) before any push; a branch that moved while the job was dead is found by them; the test kills the job in each of the two states and finds no push before the checks passed again"
  - id: d3
    item: "pushing (the intent, the effect unknown): the record holds the scanned commit and the remote baseline of the scan; the remote branch is read: it is the scanned commit: go on as pushed; it is exactly the recorded baseline (absent included): push the same commit again with the same condition; it is ANY other value: the baseline changed, so nothing is pushed from the record: the job goes back to checking, scans again against the new value and pushes only with a condition on that new value; a value that the scanned commit does not descend from ends push-refused; the tests cover each of the four cases, and the one where the branch was deleted while the job was dead"
  - id: d4
    item: "pushed and pr-creating: the open pull request of the branch is looked for: one that matches (s3 t3) is adopted and none is created; none: it is created; so a kill between the create and the record makes no second pull request"
  - id: d5
    item: "pr-open and waiting: the wait goes on with the deadline of the first start (an absolute time in the record), and the head pin is the pushed commit of the record"
  - id: d6
    item: "rerun-asking (the intent, the effect unknown): the attempt number of the run is read; it is above the recorded one: the re-run is known to have happened, the state is rerun-asked and the wait goes on; in every other case the re-run is uncertain and is NEVER asked again: the job ends with the outcome rerun-uncertain, and its notice says that a re-run may or may not have been asked and names the run to look at"
  - id: d7
    item: "a gh run rerun that fails (a non-zero exit, a timeout) is recorded as it is and is not tried again: when the attempt number rose, the re-run happened and the wait goes on; when the exit is one of the recorded refusals of s1 (no right, not found) the outcome is red with the words \"no runner; the re-run was refused\"; in every other case the outcome is rerun-uncertain"
  - id: d8
    item: "in every recovery test the records prove: at most one push that changed the remote, at most one create, at most one rerun call that was accepted"
  - id: d9
    item: "a record that cannot be read, or a state that is not in the table, ends the job failed with a notice; the recovery never guesses"
```

## stories/s5-notices-proof (story.yaml and its task files)

```yaml
# ---- stories/s5-notices-proof/story.yaml
id: s5-notices-proof
title: "A notice for every end, the epic acceptance with the doubles, one real proof on a scratch repository, the documents"
dependsOn:
  - s4-ci-wait
# ---- stories/s5-notices-proof/tasks/t1-notices-and-status/task.yaml
id: t1-notices-and-status
title: "Every end of a deliver job is a notice and a field of role_status; nothing ends in silence"
kind: code
complexity: 5
dependsOn: []
parallel: false
security: false
files:
  - src_mcp/core/Notices/ServerNoticeCodes.cs
  - src_mcp/src/Server/Delivery/DeliverNotices.cs
  - src_mcp/src/Server/RoleJobs/RoleJobProjection.cs
  - src_mcp/tests/EveryDeliveryEndIsANoticeTests.cs
dod:
  - id: d1
    item: "red first; the outcomes are a closed list: green, red, no-checks, no-required-checks, checks-unverified, conflict, deadline, head-moved, pr-closed, pr-merged, rerun-uncertain, push-refused, pr-failed, bad-read, cancelled, failed; a test walks the list and finds for each one a notice with its own code and a sentence that says what to do next"
  - id: d2
    item: "the codes, pr-closed, pr-merged, checks-unverified, no-required-checks and rerun-uncertain among them, are constants of ServerNoticeCodes and members of its All list; the class of each is chosen so that the notifications page shows it on an existing tab: no file of the extension changes"
  - id: d3
    item: "the notice of conflict says how to go on: merge the base branch into the work branch on this machine, resolve the conflict, and call deliver_work again (the facts accept that merge commit); the README has the same steps"
  - id: d4
    item: "role_status of a deliver job shows the outcome, the branch, the pushed commit, the pull request number and address, the checks with their conclusions, and if a re-run was asked"
  - id: d5
    item: "a notice never holds a login value or a URL with a login; the body of a pull request is not copied into a notice"
  - id: d6
    item: "green is a notice too (class information): the main AI and the person learn that the pull request waits for a merge, which coai does not do"
# ---- stories/s5-notices-proof/tasks/t2-epic-acceptance/task.yaml
id: t2-epic-acceptance
title: "The epic acceptance on the real binary with FakeGh and a bare remote: each clause of the doneWhen line and each refusal"
kind: test
complexity: 6
dependsOn:
  - t1-notices-and-status
parallel: false
security: true
files:
  - src_mcp/tests/TheDeliveryEpicAcceptanceTests.cs
  - src_mcp/tests/TheReleaseBuildHasNoDeliverySeamTests.cs
  - .github/workflows/release.yml
dod:
  - id: d1
    item: "the test seam: the acceptance keeps the production address and every guard: origin of the test repository is a github.com address, and the address rules, the branch rules, the refspec and the scan run on it unchanged; only the transport of git is routed to the bare remote (a rewrite of the address that the seam adds to the git argv, from a setting that only the test build of the binary reads)"
  - id: d2
    item: "the seam cannot be switched on in the shipped binary, proven in two places: its code is compiled only with a symbol, and the ordinary test suite checks that the Release configuration of the project does not define that symbol (it reads the project files); and the release workflow, in the job that verifies what it publishes (beside the step that smokes the published binary), searches the published files for the name of the setting and runs the published binary with the setting of the seam in its environment, a fake git first on the PATH that records its argv, and no network: no file holds the name and the recorded argv holds no rewrite, and the step fails the release otherwise"
  - id: d3
    item: "a work run of two tasks made with FakeCli, then deliver_work: the scanned commit arrives in the bare remote, FakeGh got one create call with the title as one argv item, and the body file holds the dod items of both tasks from task.yaml and the evidence from the envelopes, inside the coai section (doneWhen: PR body)"
  - id: d4
    item: "checks absent, then pending, then green: the job waits and ends green; checks that never appear: no-checks; one red check: red with its name (doneWhen: checks must exist then pass)"
  - id: d5
    item: "a cancelled job with zero steps: one rerun call, then green; the same twice: red, and FakeGh got exactly one rerun call (doneWhen: no-runner re-run once)"
  - id: d6
    item: "a conflicting pull request: the outcome conflict at the first read and a notice (doneWhen: conflicting PR reported)"
  - id: d7
    item: "with the switch off, with a secret shape in a commit that a later commit removed, with a branch that moved after the scan, with a remote branch that was reset and one that was deleted between the last read and the push, with an origin on another host and with a remote that rejects the push: no push or no pull request, the named outcome, and the record of FakeGh and of the bare remote proves that nothing else happened"
  - id: d8
    item: "a second deliver_work after a new commit on the branch reuses the pull request (one edit call, no create), keeps a line that a person added to the body outside the coai section, and waits for the checks of the new commit only; an open pull request of the branch with another base is not touched and ends pr-failed with the reason mismatch"
  - id: d9
    item: "a pull request that is closed during the wait ends pr-closed and one that is merged ends pr-merged, each with its notice; with the required checks unreadable a skipped check makes the outcome red, and checks that are all green give checks-unverified, never green; one optional check that succeeds on a base branch that requires no check gives no-required-checks, never green"
  - id: d10
    item: "a conflict that was resolved by hand: the base branch is merged into the work branch (a merge commit with no trailer) and deliver_work is called again: the facts accept it, the scan covers it and the pull request is reused; a commit with no trailer that is no merge of the base branch still refuses"
  - id: d11
    item: "a body of a reused pull request whose text outside the markers is too long for the limit, and one that changes between the two reads: the body is left as it is, with the notice, and the wait goes on"
  - id: d12
    item: "in every case the argv record holds no merge, no bare force, no lease without its explicit value and no call outside the table"
# ---- stories/s5-notices-proof/tasks/t3-real-proof/task.yaml
id: t3-real-proof
title: "One real proof on the public, fixture-only scratch repository of the owner checklist, or the words \"not proven live\""
kind: measure
complexity: 5
dependsOn:
  - t2-epic-acceptance
parallel: false
security: true
files:
  - v2/epoch-5/e4-git-pr-ci/RESULTS_e4_proof.md
  - src_mcp/tests/Support/ProofPublicCheck.cs
  - src_mcp/tests/TheProofPublicCheckTests.cs
dod:
  - id: d1
    item: "the proof runs only on oleksandrdubyna88/coai-delivery-scratch: a PUBLIC repository that holds fixtures only (a README and one workflow whose job \"check\" runs on pull requests in about a minute), with a ruleset on the default branch that requires a pull request and the status check \"check\"; everything the proof puts there (every commit, branch name, commit author, title and body of a pull request) is public for ever, and the proof is written for that"
  - id: d2
    item: "first, before anything is pushed: the file records that this login may push there and may re-run a workflow (not verified before hour 0; the measure of s1 looked first); when a right is missing the proof is not run, the file says \"not proven live\" with the missing right, and the acceptance of t2 stands"
  - id: d3
    item: "the required check is the registered check: the proof reads the rules of the default branch (the read of s1) and the check runs that GitHub registered for a commit of a pull request there, and the required context of the ruleset must equal the name of the registered check (\"check\"); when they differ no delivery could end green, so the proof stops and the file names both names"
  - id: d4
    item: "only fixture commits are pushed: the run of the proof is a real work run whose coder is FakeCli (through COAI_ROLE_*_CLI), so no model writes anything; its tasks are fixture tasks with fixed file contents and fixed dod answers; it runs in a fresh temp directory that is a clone of the scratch repository, never in a worktree of real work; then deliver_work from the detached job: the branch is pushed, the pull request is opened without a prompt, the check appears and passes, the outcome is green; the file records the times and the pull request number"
  - id: d5
    item: "two neutral identities and no other are on the commits of the proof: \"coai delivery proof <proof@coai.invalid>\" on the fixture commits (the setup of the clone and the commits of the FakeCli coder), set in the configuration of the temp clone only; and \"coai <coai@invalid>\" on the merge commits of the run, which the product fixes itself (CandidateGit); both addresses are in reserved domains and belong to nobody; no personal name, e-mail address or path is in a commit"
  - id: d6
    item: "the public check, a named check of the proof that runs BEFORE the first push and again before each later push: over every commit the push would add (author, committer, message, every blob), the branch name, and the title and the body that the pure builder of s2 makes from the same run, it searches for: an author or committer that is neither of the two neutral identities, an e-mail address other than their two addresses, an absolute path of this machine (a home folder, a temp folder, a drive path), the login name of the user, the host name, an IP address; a hit stops the proof before the push, and the file names the place and the class of the hit, never the value; a test of the check plants each class in a fixture and finds it, and passes on the clean fixture, with a merge commit of the run in it; the file records for each push the result of the check and the commit range it covered (the remote baseline and the pushed commit)"
  - id: d7
    item: "after each delivery the title and the body of the pull request are read back from GitHub and the public check runs on them once more; the file records the result; the body holds no local path and no detail of the environment (no host name, no user name, no version of the system)"
  - id: d8
    item: "every later change of the proof is one more fixture task of the SAME run, merged by the run with its trailers (a commit made by hand has no trailer, and the facts would refuse it): a second task and a second deliver_work give the same pull request, and the verdict waits for the checks of the new commit"
  - id: d9
    item: "the red case is a fixture task that changes the workflow file so that the job fails: the outcome red; when this login may not push a workflow file, the red case stays proven by the doubles and the file says so"
  - id: d10
    item: "the conflict case is a second fixture run that starts from an OLDER commit of the default branch whose README line a later commit of the default branch changed; its task changes the same line, so its pull request conflicts: the outcome conflict; the proof never pushes to the default branch (the ruleset wants a pull request); when the default branch has only one commit there is no such older commit, and the conflict case stays proven by the doubles: the file says which of the two happened"
  - id: d11
    item: "the no-runner case is not forced on GitHub: it stays proven by the recording and the file says so"
  - id: d12
    item: "this task is never run against another repository; when the scratch repository cannot be used (a missing right, a hit of the public check, a required context that differs), the file says \"not proven live\", lists what the doubles proved, and the epic report repeats the words"
  - id: d13
    item: "the file holds no login value; a pull request that somebody else opened in the public repository is never touched (the reuse rule: the head is exactly the branch of the run, in this repository); the pull requests of the proof stay open or are closed by hand by the owner: coai closes nothing"
# ---- stories/s5-notices-proof/tasks/t4-docs/task.yaml
id: t4-docs
title: "Docs: deliver_work, the switch, what coai never does with a repository, and what moved later"
kind: docs
complexity: 3
dependsOn:
  - t3-real-proof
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
    item: "README.md says how to switch the delivery on, what deliver_work does step by step, each of the 16 outcomes with what to do next, the steps to resolve a conflict and deliver again, that coai owns one marked section of the pull request body and leaves the rest (and the short moment in which an edit of a person at the same time can be lost), that the first delivery of a repository scans its whole history and remembers what was clean, what checks-unverified means and which right of gh avoids it, that a push is conditional on the remote value that was scanned and never overwrites, that a base branch without a required check can never give green, and the list of what coai never does: merge, overwrite a remote branch, push another branch, push to another remote, close or delete"
  - id: d2
    item: "the module documents describe DeliveryGit, GitHubClient, CiVerdict and the deliver job with its states; the diagrams render"
  - id: d3
    item: "server.md gets the section \"What epoch 5 E4 decided differently from section 11\": the delivery is a job that is asked for, GitHub only, a stricter green than pr-gate, and the list of what is not built (coverage, audit, lock file drift, change log collection, merge)"
  - id: d4
    item: "research/module_tests.md lists the new scenarios and the two doubles"
```

## stories/s6-ci-verdict (story.yaml and its task files)

```yaml
# ---- stories/s6-ci-verdict/story.yaml
id: s6-ci-verdict
title: "The verdict on CI as a pure function, built beside story 3 by the second agent; story 4 needs it"
dependsOn:
  - s1-measure
# ---- stories/s6-ci-verdict/tasks/t1-verdict-core/task.yaml
id: t1-verdict-core
title: "CiVerdict: a pure function from one read of the pull request to wait, green, red, conflict, no checks, no required checks, checks unverified, head moved, pr closed, pr merged or bad read, with the vectors of pr-gate"
kind: code
complexity: 7
dependsOn: []
parallel: false
security: false
files:
  - src_mcp/core/Delivery/CiVerdict.cs
  - src_mcp/core/Delivery/CiRead.cs
  - shared/ci-verdict-vectors.json
  - src_mcp/tests/TheCiVerdictTests.cs
dod:
  - id: d1
    item: "red first; the vectors file holds the cases of the family tool pr-gate that apply (its tests are the source, named in the file) and the cases that differ, each with the reason; the test reads only that file"
  - id: d2
    item: "a check counts only when it belongs to the commit that coai pushed: a read whose head is another commit gives head moved, and a check of an older commit is never counted"
  - id: d3
    item: "green needs at least one check on that commit, every expected check of the base branch present and concluded success, and every other check concluded success, skipped or neutral; an expected check that is skipped or neutral is NOT green and is named (this is stricter than pr-gate, on purpose: the doneWhen line says pass)"
  - id: d4
    item: "no check at all, and an expected check that never appears, are \"no checks\" when the window for a first check (10 minutes, a named constant) is over; before that the verdict is wait"
  - id: d5
    item: "a failed, timed out or cancelled check is red and is named, except the one case of s4 t2 (a cancelled job with zero steps), which the verdict marks as \"no runner\""
  - id: d6
    item: "mergeable CONFLICTING is conflict at the first read; UNKNOWN is wait for at most 3 reads in a row and then a bad read; a pull request that somebody closed is the verdict pr-closed and one that somebody merged is pr-merged: both end the wait at once, whatever the checks say, and each is an outcome of its own"
  - id: d7
    item: "the expected set comes from the read of s1; when that read is refused for a missing right the set is unknown, and the verdict can then NEVER be green: a reported check that did not conclude success (skipped and neutral too) is red, and when every reported check concluded success the verdict is checks-unverified, a non-green outcome of its own with the words \"the required checks could not be read, so green is not proven\"; the vectors hold each case"
  - id: d8
    item: "the expected set was read and is EMPTY (the base branch requires no check): the verdict can never be green either; a failed, timed out or cancelled check is red; when every reported check ended and none failed, the verdict is no-required-checks, a non-green outcome of its own with the words \"the base branch requires no check, so green is not proven\"; the vectors hold: one optional check that succeeds and no required check; no check at all and no required check (no-checks after the window)"
```

## From the epoch BUDGET.md: the 50 h fit of E4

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

**The hours of E4** (section 2; a lane is not story work plus the sum where stories run side by side):

| Epic | Stories (hours) | Story work | Tasks |
|---|---|---|---|
| [E4 git, PR, CI](../e4-git-pr-ci/SPEC.md) | s1-measure 4.25 · s2-pr-text 5.5 · s3-push-and-pr 10.75 · s6-ci-verdict 3.5 · s4-ci-wait 6.5 · s5-notices-proof 6.5 | 37.0 | 14 |
| **Sum** | 21 stories | **139.0** | **59** |

| Epic | Plan gate | Security verify | Code gate | CI, 2 fix rounds | Full runs behind the lock | Merge | Sum | **Lane** |
|---|---|---|---|---|---|---|---|---|
| E4 | 1 | 1.5 (0.5 of it beside story 4, by the second agent) | 2 | 2 | 1.75 | 0.75 | 9.0 | **37.75** |

**The lane of E4** (section 3; the order of the merges into main is E3, E1, E2, E4):

| Lane | Agents | How the hours run |
|---|---|---|
| E4 | 2 until hour 10, then 1, and the second again for half an hour beside story 4 | plan gate 0–1 · A: s1 1–5.25 · B: s2 1–6.5 · A: s3 6.5–17.25 · **B: s6 (the verdict) 6.5–10** · A: s4 17.25–23.75 · **B, beside s4: the security verify of stories 2, 3 and 6 (0.5 h of the 1.5 h)** · s5 23.75–30.25 · gates, CI, merge 30.25–37.75 (7.5 h: the 8 h of the lane less that half hour) |

**The next cut on E4** (section 5 has the four cuts of the epoch in their order; none changes a `doneWhen` line):

| # | Cut | Saves | What is said then |
|---|---|---|---|
| 1 | E4 s5 t3: the real proof on GitHub | 1.5 h (E4, the longest lane) | "not proven live", as the task itself allows |
