# Plan bundle: v2 epoch 5 e4-git-pr-ci

> Generated for the coai plan gate. It joins the epic's SPEC.md, epic.yaml, every story.yaml and task yaml, and the epoch BUDGET.md (the 50 h limit is the owner's rule of 2026-12-02). The sources are the files next to this one.

## SPEC.md

# Spec — epoch 5, E4 "Git/PR/CI takeovers"

> Status: **plan only, nothing built.** Approved by the owner on 2026-12-13 (ledger entry 3.4 of PLAN.md); a whole-plan re-review follows. Plan gate round 1 (2026-12-13): every finding was accepted and is in the text. Round 2 (2026-12-13): **good_enough**; all 10 findings accepted and in the text (the last section). Not started: hour 0 is the first code of epoch 5, after epoch 4 E2 closes (the owner's decision of 2026-12-12).
> Scope: `src_mcp` (one new tool, one new detached role job, a git push with guards, a `gh` client, a pure verdict). No file of `src_vs_code` changes.
> Written by the planner from `v2/`, the code at main `62f7dc2c` and the family tool `.agents/conventions/tools/pr-gate.mjs`, read-only.
> Parent plan: [PLAN.md](../../PLAN.md); budget and the owner questions: [BUDGET.md](../BUDGET.md); architecture: [server.md](../../architecture/server.md) §11; the work run it follows: [epoch 3 E5](../../epoch-3/e5-work-scheduler/SPEC.md), section K.
> Stories and tasks: the YAML tree under `stories/` (6 stories, 14 tasks, complexity sum 78, no task above complexity 7; story 6 holds the verdict task that was s4 t1).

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
   that is not `success` is red, and all `success` is the outcome `checks-unverified` (section D).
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
| Only fixture commits are pushed | each is made in a **fresh temp directory** that is a clone of the scratch repository, with fixed contents; never in a worktree of real work, and never by a model. The run of the proof is a fixture run, built by the run builder of the acceptance (s5 t2) |
| A fixed neutral commit author | author and committer are `coai delivery proof <proof@coai.invalid>` (a reserved domain: the address belongs to nobody), set in the configuration of the temp clone only. No personal name, e-mail address or path is in a commit |
| The pull request body holds no local path and no detail of the environment | the fixture run holds none; **the public check** runs on the title and the body that the pure builder of story 2 makes from the same run, before the push, and on the text read back from GitHub after it |
| **The public check** (s5 t3) | before every push, over every commit the push would add (author, committer, message, blobs), the branch name, the title and the body: an identity that is not the neutral one, another e-mail address, an absolute path of this machine, the login name of the user, the host name, an IP address. A hit stops the proof before the push; the results name the place and the class, never the value. The check has a test that plants each class |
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
| How | one refspec. No force, no lease, no `--all`, `--mirror`, `--tags`, `--delete` can be built |
| Hooks | the hardening of the coder git: no prompt, no hook of the repository (a pre-push hook is **not** run; the README says so) |
| Configuration of the repository | a repository that sets `core.sshCommand`, a credential helper, `url.….insteadOf` or a `pushurl` is refused with the name of the member. Only the configuration of the person of this machine counts |
| **The scan** | **every commit that the push would add** is scanned for secret shapes; for each, the blobs it adds or changes against each parent, and its message. A secret that one commit adds and a later commit removes is found (a test). A hit refuses the push; the notice names the commit, the file and the shape, never the value |
| **What the scan may leave out** | decided by **one value only**: the commit that the remote holds for the **target branch** right now. The commits reachable from it are not scanned again. Nothing is left out because another head of the remote holds it. No such branch on the remote: every commit reachable from the scanned commit is in the scan |
| **The value did not move** | it is read once more right before the push and must be the value the scan used; else `push-refused`, "the remote branch moved". The push is never forced, so the remote takes it only as a fast forward from that value: what the push adds is inside what was scanned. (`--force-with-lease` would give the same guarantee, but it is a force option, and guard "How" builds none) |
| **The memory of the scan** | the ids of commits that were scanned clean are kept in the data folder for each repository, under the version of the scan rules. A commit id fixes its content, so a clean commit stays clean under the same rules. It is the evidence of coai itself, never a head of the remote. So the first delivery of a repository scans its history once; a later one scans what is new |
| **The end of the scan** | one job scans at most 5000 commits or 500 MB of blobs, then ends `push-refused`, "too much to scan in one job", with the count that is left; the clean commits are remembered and the next `deliver_work` goes on from there |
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
no-checks, checks-unverified, head-moved, pr-closed, pr-merged, bad-read.

| Clause of the doneWhen line | Rule |
|---|---|
| "checks must exist" | green needs at least one check **on the commit coai pushed**, and every expected check of the base branch present. No check after 10 minutes, or an expected check that never appears, is `no-checks`. It is never green |
| "then pass" | every expected check `success`; every other check `success`, `skipped` or `neutral`. A failed, timed out or cancelled check is `red` and is named |
| "then pass", **when the expected checks cannot be read** (a missing right) | **never green.** A reported check that is not `success` (`skipped` and `neutral` too) is `red`. All reported checks `success`: the outcome **`checks-unverified`**, with its own notice: "the required checks could not be read, so green is not proven" |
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
| `pushing` (the effect is unknown) | the remote branch | it is the scanned commit: go on as `pushed`. Absent, or an ancestor of the scanned commit: push the same commit again (nothing is forced). Other commits: `push-refused` |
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

A closed list of 15: `green`, `red`, `no-checks`, `checks-unverified`, `conflict`, `deadline`, `head-moved`,
`pr-closed`, `pr-merged`, `rerun-uncertain`, `push-refused`, `pr-failed`, `bad-read`, `cancelled`, `failed`.
**Each one is a notice** with its own code (a constant of `ServerNoticeCodes`) and a sentence that says what to do
next, and a field of `role_status`. A test walks the list. Nothing waits for a person and nothing ends in silence (the
owner's rule: auto mode only, failures go to notifications).

**After a conflict.** The notice of `conflict` and the README say how to go on: merge the base branch into the work
branch on this machine, resolve the conflict, call `deliver_work` again. The facts accept that merge commit (section
B), the scan covers it, and the pull request is reused. coai itself never fetches and merges.

**The test seam of the acceptance** (s5 t2). The acceptance must prove the guards, so it keeps the production
address: `origin` of the test repository is a github.com address, and the address rules, the branch rules, the refspec
and the scan run on it unchanged. Only the transport of git is routed to the bare remote, by a rewrite that the seam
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
  not only the last tree. What the scan leaves out is decided by the remote value of the target branch alone, read
  again right before the push, and by the scan's own memory of clean commits; never by another head of the remote
  (section C).
- Green is never claimed without proof: with unreadable required checks the best outcome is `checks-unverified`.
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
  temp directory, with a fixed neutral author; the public check runs before every push and stops it on a personal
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

## epic.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: e4-git-pr-ci
title: "Git/PR/CI takeovers"
half: server
dependsOn: []
doneWhen:
  - "PR body from task.yaml + envelope; CI wait: checks must exist then pass; no-runner re-run once; conflicting PR reported"
spec: SPEC.md
```

## stories/s1-measure/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s1-measure
title: "Measure first: a push and the gh client from a detached job, and the JSON that gh answers, recorded as fixtures"
dependsOn: []
```

## stories/s1-measure/tasks/t1-measure-delivery/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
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
    item: "the scratch repository is PUBLIC, so the push of the measure is public for ever: it is one fixture commit (one fixed text file) made in a fresh temp directory that is a clone of the scratch repository, never in a worktree of real work; its author and committer are the fixed neutral identity of the SPEC (section A), and its branch has a fixed neutral name under work/; the public check of the SPEC runs before the push and stops it on a hit"
  - id: d4
    item: "the file records first if this login may push to the scratch repository and may re-run a workflow there (the permissions that gh reports for the repository, and the answer of a dry push): this was not verified before hour 0; a no is a result, and the file then says which right is missing"
  - id: d5
    item: "gh in the same environment: gh auth status exits 0 or not; the file records the exit code and the names of the hosts only, never a line that holds a login value"
  - id: d6
    item: "the reads are recorded as files, from pull requests of public repositories that exist (read only): gh pr view with the fields state, mergeable, headRefOid, baseRefName, statusCheckRollup for a pull request that is green, red, pending, conflicting and one with no check; gh pr list by head branch with zero and one result; gh run view of a run that was cancelled with zero steps, when one can be found"
  - id: d7
    item: "the file records which read gives the expected checks of a base branch (the rules of the branch, the classic protection) and what each answers without the admin right"
  - id: d8
    item: "the file records the exit codes and the error text of gh for: no login, a repository that is not found, a rate limit answer, no network (5 s timeout); these are the shapes the product must tell apart"
  - id: d9
    item: "the file ends with the table \"the product may rely on\": the remote form, the argv of each call, the fields, and the gh version as history only"
```

## stories/s1-measure/tasks/t2-fake-gh-and-remote/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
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

## stories/s2-pr-text/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s2-pr-text
title: "The title and the body of the pull request, built from the plan files and the coder envelopes by a pure function"
dependsOn: []
```

## stories/s2-pr-text/tasks/t1-pr-text-builder/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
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
```

## stories/s2-pr-text/tasks/t2-delivery-facts/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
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

## stories/s3-push-and-pr/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s3-push-and-pr
title: "The deliver job: off unless this machine switched it on; it pushes only the integration branch of a finished run and opens or reuses one pull request"
dependsOn:
  - s1-measure
  - s2-pr-text
```

## stories/s3-push-and-pr/tasks/t1-deliver-tool-and-switch/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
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
```

## stories/s3-push-and-pr/tasks/t2-guarded-push/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-guarded-push
title: "DeliveryGit: one push, of one named branch, to origin on GitHub, never forced, after the outgoing diff was scanned"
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
    item: "the push names the EXACT commit that was scanned: one argv with the remote origin and one refspec of the form <sha>:refs/heads/work/<feature id>/<epoch id>, the full commit id on the left, no plus sign; no --force, no --force-with-lease, no --all, no --mirror, no --tags and no --delete can be built: a test builds every legal request and searches the argv"
  - id: d3
    item: "the commit is fixed once, when the facts of the run are read; the scan covers it; just before the push the local branch is read again, and when it is not that commit the job ends push-refused with the words \"the branch moved after the scan\"; because the refspec names the commit, a move that comes even later cannot put an unscanned commit on the remote; a test moves the branch between the scan and the push (a hook of the test) and finds the refusal, and in a second case the remote holds exactly the scanned commit"
  - id: d4
    item: "the remote must be named origin and its URL must be a github.com repository in the form the measure proved; another host, a second push URL, a URL with a login inside it and a pushurl that differs from the fetch URL are refused before any network call, and the refusal never prints the URL with a login"
  - id: d5
    item: "configuration of the repository itself that names a program or rewrites the address (core.sshCommand, a credential helper, url insteadOf, a pushurl) is never used for the push: a repository that sets one of them is refused with the name of the member; only the configuration of the person of this machine counts"
  - id: d6
    item: "git runs with the hardening of the coder git (no prompt, no hook of the repository, no pager, a fixed identity is not needed since nothing is committed); a pre-push hook of the repository is not run, and the SPEC says so"
  - id: d7
    item: "before the push EVERY commit that the push would add is scanned for secret shapes with the scan of the coder instructions; what is left out of the scan is decided by ONE value only: the commit that the remote holds for the TARGET branch right now, read from the remote; the commits reachable from it are not scanned again, and nothing is left out because another head of the remote holds it; when the remote has no such branch, every commit reachable from the scanned commit is in the scan; for each commit: the blobs it adds or changes against each parent, and its message; a hit refuses the push, makes a notice that names the commit, the file and the shape and never the value, and ends the job push-refused"
  - id: d8
    item: "the value of the target branch is read once more right before the push and must be the value that the scan used; the push is never forced, so the remote takes it only as a fast forward from that value: what the push adds is then inside what was scanned; a value that changed in between ends the job push-refused with the words \"the remote branch moved\"; a test moves the remote branch between the scan and the push"
  - id: d9
    item: "the scan remembers what it scanned clean: the ids of clean commits are kept in the data folder for each repository under the version of the scan rules (a commit id fixes its content, so a clean commit stays clean under the same rules); this is the evidence of coai itself, never a head of the remote; so the first delivery of a repository scans its history once, and a later one scans only what is new"
  - id: d10
    item: "the test \"added and then removed\": one commit adds a file with a secret shape and the next commit removes it, so the diff of the two ends is clean: the push is refused and the notice names the first commit; the scan has an end: one job scans at most 5000 commits or 500 MB of blobs and then ends push-refused with the words \"too much to scan in one job\" and the count that is left; the clean commits are remembered, so the next deliver_work goes on from there; growth: the memory is about 41 bytes for a commit, at most one million commits for a repository (the oldest go first), and it is dropped when the scan rules change"
  - id: d11
    item: "a push that the remote rejects (the remote branch holds commits the run does not have, a rule of the repository) ends the job push-refused with the remote message; coai never fetches and merges to make it pass, and never retries with force"
  - id: d12
    item: "the whole product has one place that can build a push argv; a test of the source searches for the word in every other argv builder"
```

## stories/s3-push-and-pr/tasks/t3-open-or-reuse-pr/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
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

## stories/s4-ci-wait/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s4-ci-wait
title: "The wait for CI: checks must exist on the pushed commit and then pass; one re-run for a job that got no runner; a conflict is reported at once"
dependsOn:
  - s3-push-and-pr
  - s6-ci-verdict
```

## stories/s4-ci-wait/tasks/t2-wait-loop/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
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
    item: "the record is written BEFORE each step that has an effect (the intent) and after it (the result): queued, checking, pushing, pushed with the commit, pr-creating, pr-open with the number, waiting, rerun-asking, rerun-asked; what a recovery does from each is task t3"
  - id: d4
    item: "a failed read (a timeout, a rate limit answer, no network) is repeated with a pause that grows to 2 minutes; 10 failed reads in a row end the job with the outcome bad read; nothing waits without an end"
  - id: d5
    item: "role_cancel stops the wait in 5 seconds and leaves the pull request and the branch as they are; the answer says so"
  - id: d6
    item: "growth: one record file of at most 64 KiB for each deliver job, kept and removed by the retention of role jobs; the log gets one line for each change of the verdict, not one for each read"
```

## stories/s4-ci-wait/tasks/t3-recovery/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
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
    item: "pushing (the intent, the effect unknown): the remote branch is read: it is the scanned commit: go on as pushed; it is absent or an ancestor of the scanned commit: push the same commit again (the same refspec; nothing is forced); it holds other commits: push-refused"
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

## stories/s5-notices-proof/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s5-notices-proof
title: "A notice for every end, the epic acceptance with the doubles, one real proof on a scratch repository, the documents"
dependsOn:
  - s4-ci-wait
```

## stories/s5-notices-proof/tasks/t1-notices-and-status/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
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
    item: "red first; the outcomes are a closed list: green, red, no-checks, checks-unverified, conflict, deadline, head-moved, pr-closed, pr-merged, rerun-uncertain, push-refused, pr-failed, bad-read, cancelled, failed; a test walks the list and finds for each one a notice with its own code and a sentence that says what to do next"
  - id: d2
    item: "the codes, pr-closed, pr-merged, checks-unverified and rerun-uncertain among them, are constants of ServerNoticeCodes and members of its All list; the class of each is chosen so that the notifications page shows it on an existing tab: no file of the extension changes"
  - id: d3
    item: "the notice of conflict says how to go on: merge the base branch into the work branch on this machine, resolve the conflict, and call deliver_work again (the facts accept that merge commit); the README has the same steps"
  - id: d4
    item: "role_status of a deliver job shows the outcome, the branch, the pushed commit, the pull request number and address, the checks with their conclusions, and if a re-run was asked"
  - id: d5
    item: "a notice never holds a login value or a URL with a login; the body of a pull request is not copied into a notice"
  - id: d6
    item: "green is a notice too (class information): the main AI and the person learn that the pull request waits for a merge, which coai does not do"
```

## stories/s5-notices-proof/tasks/t2-epic-acceptance/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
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
    item: "with the switch off, with a secret shape in a commit that a later commit removed, with a branch that moved after the scan, with an origin on another host and with a remote that rejects the push: no push or no pull request, the named outcome, and the record of FakeGh and of the bare remote proves that nothing else happened"
  - id: d8
    item: "a second deliver_work after a new commit on the branch reuses the pull request (one edit call, no create), keeps a line that a person added to the body outside the coai section, and waits for the checks of the new commit only; an open pull request of the branch with another base is not touched and ends pr-failed with the reason mismatch"
  - id: d9
    item: "a pull request that is closed during the wait ends pr-closed and one that is merged ends pr-merged, each with its notice; with the required checks unreadable a skipped check makes the outcome red, and checks that are all green give checks-unverified, never green"
  - id: d10
    item: "a conflict that was resolved by hand: the base branch is merged into the work branch (a merge commit with no trailer) and deliver_work is called again: the facts accept it, the scan covers it and the pull request is reused; a commit with no trailer that is no merge of the base branch still refuses"
  - id: d11
    item: "a body of a reused pull request whose text outside the markers is too long for the limit, and one that changes between the two reads: the body is left as it is, with the notice, and the wait goes on"
  - id: d12
    item: "in every case the argv record holds no merge, no force and no call outside the table"
```

## stories/s5-notices-proof/tasks/t3-real-proof/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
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
    item: "only fixture commits are pushed: the run of the proof is a fixture run, built by the run builder of the acceptance (t2) in a fresh temp directory that is a clone of the scratch repository: fixed file contents, fixed dod answers, no model and no worktree of real work; then deliver_work from the detached job: the branch is pushed, the pull request is opened without a prompt, the check appears and passes, the outcome is green; the file records the times and the pull request number"
  - id: d5
    item: "the commit author and the committer of every commit of the proof are one fixed neutral identity (the name and the address of the SPEC, section A; the address is in a reserved domain and belongs to nobody), set in the configuration of the temp clone only; no personal name, e-mail address or path is in a commit"
  - id: d6
    item: "the public check, a named check of the proof that runs BEFORE the first push and again before each later push: over every commit the push would add (author, committer, message, every blob), the branch name, and the title and the body that the pure builder of s2 makes from the same run, it searches for: an author or committer that is not the neutral identity, an e-mail address other than the neutral one, an absolute path of this machine (a home folder, a temp folder, a drive path), the login name of the user, the host name, an IP address; a hit stops the proof before the push, and the file names the place and the class of the hit, never the value; a test of the check plants each class in a fixture and finds it, and passes on the clean fixture"
  - id: d7
    item: "after each delivery the title and the body of the pull request are read back from GitHub and the public check runs on them once more; the file records the result; the body holds no local path and no detail of the environment (no host name, no user name, no version of the system)"
  - id: d8
    item: "a second commit and a second deliver_work: the same pull request, and the verdict waits for the checks of the new commit"
  - id: d9
    item: "a branch made to conflict with the default branch: the outcome conflict; a workflow made to fail: the outcome red (both by fixture commits; when this login may not push a workflow file, the red case stays proven by the doubles and the file says so)"
  - id: d10
    item: "the no-runner case is not forced on GitHub: it stays proven by the recording and the file says so"
  - id: d11
    item: "this task is never run against another repository; when the scratch repository cannot be used (a missing right, a hit of the public check, a required context that differs), the file says \"not proven live\", lists what the doubles proved, and the epic report repeats the words"
  - id: d12
    item: "the file holds no login value; a pull request that somebody else opened in the public repository is never touched (the reuse rule: the head is exactly the branch of the run, in this repository); the pull requests of the proof stay open or are closed by hand by the owner: coai closes nothing"
```

## stories/s5-notices-proof/tasks/t4-docs/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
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
    item: "README.md says how to switch the delivery on, what deliver_work does step by step, each of the 15 outcomes with what to do next, the steps to resolve a conflict and deliver again, that coai owns one marked section of the pull request body and leaves the rest (and the short moment in which an edit of a person at the same time can be lost), that the first delivery of a repository scans its whole history and remembers what was clean, what checks-unverified means and which right of gh avoids it, and the list of what coai never does: merge, force, push another branch, push to another remote, close or delete"
  - id: d2
    item: "the module documents describe DeliveryGit, GitHubClient, CiVerdict and the deliver job with its states; the diagrams render"
  - id: d3
    item: "server.md gets the section \"What epoch 5 E4 decided differently from section 11\": the delivery is a job that is asked for, GitHub only, a stricter green than pr-gate, and the list of what is not built (coverage, audit, lock file drift, change log collection, merge)"
  - id: d4
    item: "research/module_tests.md lists the new scenarios and the two doubles"
```

## stories/s6-ci-verdict/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s6-ci-verdict
title: "The verdict on CI as a pure function, built beside story 3 by the second agent; story 4 needs it"
dependsOn:
  - s1-measure
```

## stories/s6-ci-verdict/tasks/t1-verdict-core/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-verdict-core
title: "CiVerdict: a pure function from one read of the pull request to wait, green, red, conflict, no checks, checks unverified, head moved, pr closed, pr merged or bad read, with the vectors of pr-gate"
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
    item: "a failed, timed out or cancelled check is red and is named, except the one case of t2 (a cancelled job with zero steps), which the verdict marks as \"no runner\""
  - id: d6
    item: "mergeable CONFLICTING is conflict at the first read; UNKNOWN is wait for at most 3 reads in a row and then a bad read; a pull request that somebody closed is the verdict pr-closed and one that somebody merged is pr-merged: both end the wait at once, whatever the checks say, and each is an outcome of its own"
  - id: d7
    item: "the expected set comes from the read of s1; when that read is refused for a missing right the set is unknown, and the verdict can then NEVER be green: a reported check that did not conclude success (skipped and neutral too) is red, and when every reported check concluded success the verdict is checks-unverified, a non-green outcome of its own with the words \"the required checks could not be read, so green is not proven\"; the vectors hold each case"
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
