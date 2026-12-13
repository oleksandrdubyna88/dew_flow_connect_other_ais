# Plan bundle: v2 epoch 5 e4-git-pr-ci

> Generated for the coai plan gate. It joins the epic's SPEC.md, epic.yaml, every story.yaml and task yaml, and the epoch BUDGET.md (the 50 h limit is the owner's rule of 2026-12-02). The sources are the files next to this one.

## SPEC.md

# Spec — epoch 5, E4 "Git/PR/CI takeovers"

> Status: **plan only, nothing built, 2026-12-13. Not approved. No plan gate was run yet: the lead runs it.** Not started: hour 0 is the first code of epoch 5, after epoch 4 E2 closes (the owner's decision of 2026-12-12).
> Scope: `src_mcp` (one new tool, one new detached role job, a git push with guards, a `gh` client, a pure verdict). No file of `src_vs_code` changes.
> Written by the planner from `v2/`, the code at main `62f7dc2c` and the family tool `.agents/conventions/tools/pr-gate.mjs`, read-only.
> Parent plan: [PLAN.md](../../PLAN.md); budget and the owner questions: [BUDGET.md](../BUDGET.md); architecture: [server.md](../../architecture/server.md) §11; the work run it follows: [epoch 3 E5](../../epoch-3/e5-work-scheduler/SPEC.md), section K.
> Stories and tasks: the YAML tree under `stories/` (5 stories, 13 tasks, complexity sum 71, no task above complexity 7).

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
   block.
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
| Body | fixed parts in a fixed order; at most 60000 characters; tasks are cut from the end, each leaves one line |
| A closing word before an issue reference ("closes #12", "fix: owner/repo#3", also "does not close #12") | made harmless: GitHub closes nothing |
| A name with `@` | written so that nobody is notified |
| A secret shape in any input text | replaced by a marker and counted; the caller makes a notice |
| Control characters, an HTML comment, a details tag | removed or written as text |
| Evidence of one dod item | at most 600 characters |

`DeliveryFacts` reads what the run merged from the run's own files and from the trailers of the first-parent line. A
merge commit on the branch that the run did not make stops the delivery: the branch holds something else.

## C. The deliver job (story 3)

`deliver_work(workId, timeoutMinutes = 45)` answers at once with a job id. The job is read with `role_status` and
stopped with `role_cancel`. It takes no heavy slot and starts no model.

```
refused at the start ──► (no job)
queued ─► checking ─► pushing ─► pushed ─► pr-open ─► waiting ─► one of the outcomes
                 │         │                    │           └─► (one re-run asked) ─► waiting
                 └─────────┴────────────────────┴─► push-refused | pr-failed | failed | cancelled
```

The guards of the push (`DeliveryGit`, the one place in the product that can build a push argv):

| Guard | Rule |
|---|---|
| Which branch | the integration branch of the run record. Never an argument. Never the default branch, a tag, or a branch outside `work/` |
| Which remote | `origin`, a github.com repository, in the form the measure proved. No second push URL, no URL with a login in it |
| How | one refspec with the full name on both sides and no plus sign. No force, no lease, no `--all`, `--mirror`, `--tags`, `--delete` can be built |
| Hooks | the hardening of the coder git: no prompt, no hook of the repository (a pre-push hook is **not** run; the README says so) |
| Configuration of the repository | a repository that sets `core.sshCommand`, a credential helper, `url.….insteadOf` or a `pushurl` is refused with the name of the member. Only the configuration of the person of this machine counts |
| Before | the diff from the merge base with the default branch is scanned for secret shapes; a hit refuses the push and makes a notice that names the file and the shape, never the value |
| A rejected push | the outcome `push-refused` with the message of the remote. coai never fetches and merges to make it pass |

The pull request (`GitHubClient`, `gh` as an argv, 60 s, prompts off, 4 MB): an **open** pull request whose head is
exactly this branch is reused and its body replaced; a closed or merged one is never reopened. A new one is a normal
pull request (not a draft: many repositories do not run checks on a draft), with no reviewer, label or assignee. The
title and the body go through a file. The client can build only: view, list, create, edit the body, read checks, and
the one re-run. It has **no** call that merges, closes, approves, deletes a branch or switches auto-merge on.

## D. The wait for CI (story 4)

`CiVerdict` is a pure function from one read to one of: wait, green, red, conflict, no-checks, head-moved, bad-read.

| Clause of the doneWhen line | Rule |
|---|---|
| "checks must exist" | green needs at least one check **on the commit coai pushed**, and every expected check of the base branch present. No check after 10 minutes, or an expected check that never appears, is `no-checks`. It is never green |
| "then pass" | every expected check `success`; every other check `success`, `skipped` or `neutral`. A failed, timed out or cancelled check is `red` and is named |
| "no-runner re-run once" | a cancelled job with zero steps and no runner: one re-run of the failed jobs of that run, recorded. The same again: `red`, "no runner twice" |
| "conflicting PR reported" | `CONFLICTING` at the first read: `conflict`, a notice. `UNKNOWN` is waited for 3 reads |

More rules: a read whose head is another commit is `head-moved` (somebody pushed; coai stops and says so). When the
expected checks cannot be read for a missing right, the set is empty and the answer says "the required checks could not
be read: every reported check had to pass". A read every 20 seconds; one deadline (default 45 minutes, at most 360);
a failed read is repeated with a pause that grows to 2 minutes, and 10 in a row end the job `bad-read`. Nothing waits
without an end. The record is written before each step that has an effect, so a job that is killed and recovered does
not push twice and does not ask for a second re-run.

## E. The outcomes and the notices (story 5)

A closed list: `green`, `red`, `no-checks`, `conflict`, `deadline`, `head-moved`, `push-refused`, `pr-failed`,
`bad-read`, `cancelled`, `failed`. **Each one is a notice** with its own code and a sentence that says what to do next,
and a field of `role_status`. A test walks the list. Nothing waits for a person and nothing ends in silence (the
owner's rule: auto mode only, failures go to notifications).

## F. Security rules

- The switch is per machine (decision 2). A test puts its name into every repository file that coai reads; the tool
  still refuses.
- One push argv builder in the product; a source test searches every other builder. The no-push tests of the work run
  stay and still pass: a run does not push.
- The text that leaves the machine (title, body) is built from plan files and coder reports. Those hold text a model
  wrote. The rules of section B make it harmless for GitHub (closing words, mentions) and scan it for secret shapes.
- The code that leaves the machine is the diff of the branch. It is scanned for secret shapes before the push. The
  scan finds shapes, not every secret: the README says that the delivery is for repositories whose work branch may be
  pushed, and the code gate of each task ran before.
- No login value is read, logged, stored or passed. An error text of `gh` or git is cut and scanned before it reaches
  a notice or the log.
- The security verify covers the seven tasks marked `security: true`.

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

Order: s1 and s2 side by side → s3 → s4 → s5.

Tests: red first. The text and the verdict by vectors files; the push guards by building every legal request and
searching the argv; the job by FakeGh and BareRemote on the real binary (s5 t2: each clause of the doneWhen line, each
refusal, the reuse); one real proof on the scratch repository (s5 t3).

Done: the doneWhen line of `epic.yaml` with `RESULTS_e4_proof.md`; the security verify; the code gate; CI green; the
documents.

## Changes to doneWhen

None. The line and the title are those of the stub of `epic.yaml`. Only the line `spec: SPEC.md` was added.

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
    item: "the push of the measure goes only to the scratch repository of the owner checklist (BUDGET.md section 7), or, when there is none, to a bare repository on this disk: no branch is pushed to this repository or to any other repository of the owner"
  - id: d3
    item: "gh in the same environment: gh auth status exits 0 or not; the file records the exit code and the names of the hosts only, never a line that holds a login value"
  - id: d4
    item: "the reads are recorded as files, from pull requests of public repositories that exist (read only): gh pr view with the fields state, mergeable, headRefOid, baseRefName, statusCheckRollup for a pull request that is green, red, pending, conflicting and one with no check; gh pr list by head branch with zero and one result; gh run view of a run that was cancelled with zero steps, when one can be found"
  - id: d5
    item: "the file records which read gives the expected checks of a base branch (the rules of the branch, the classic protection) and what each answers without the admin right"
  - id: d6
    item: "the file records the exit codes and the error text of gh for: no login, a repository that is not found, a rate limit answer, no network (5 s timeout); these are the shapes the product must tell apart"
  - id: d7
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
    item: "a closing word before an issue reference (close, closes, closed, fix, fixes, fixed, resolve, resolves, resolved, in any case, also with a colon or a full repository name) is made harmless so that GitHub closes nothing, and a name with @ is written so that nobody is notified; the vectors hold each form, also \"does not close #12\""
  - id: d4
    item: "a secret shape in any text of the input (the shapes of the instructions scan that exists) is replaced by a fixed marker and counted; the count is part of the result, and the caller makes a notice of it"
  - id: d5
    item: "the body is at most 60000 characters: tasks are cut from the last one, each cut task leaves one line with its id, and the body says how many were cut; evidence of one dod item is cut at 600 characters"
  - id: d6
    item: "control characters are removed; an HTML comment and a details tag of the input are written as text; Markdown of the input stays inside its own section and cannot close it"
  - id: d7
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
    item: "a merge commit on the branch that has no trailer of this run, or whose job is not a job of this run, makes the facts refuse: the branch holds something the run did not merge, and the refusal names the commit"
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
dependsOn: []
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
```

## stories/s3-push-and-pr/tasks/t2-guarded-push/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-guarded-push
title: "DeliveryGit: one push, of one named branch, to origin on GitHub, never forced, after the outgoing diff was scanned"
kind: security
complexity: 7
dependsOn:
  - t1-deliver-tool-and-switch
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
    item: "the push is one argv: the remote origin and one refspec with the full name on both sides and no plus sign; no --force, no --force-with-lease, no --all, no --mirror, no --tags and no --delete can be built: a test builds every legal request and searches the argv"
  - id: d3
    item: "the remote must be named origin and its URL must be a github.com repository in the form the measure proved; another host, a second push URL, a URL with a login inside it and a pushurl that differs from the fetch URL are refused before any network call, and the refusal never prints the URL with a login"
  - id: d4
    item: "configuration of the repository itself that names a program or rewrites the address (core.sshCommand, a credential helper, url insteadOf, a pushurl) is never used for the push: a repository that sets one of them is refused with the name of the member; only the configuration of the person of this machine counts"
  - id: d5
    item: "git runs with the hardening of the coder git (no prompt, no hook of the repository, no pager, a fixed identity is not needed since nothing is committed); a pre-push hook of the repository is not run, and the SPEC says so"
  - id: d6
    item: "before the push the diff from the merge base with the default branch to the head is scanned for secret shapes with the scan of the coder instructions; a hit refuses the push, makes a notice that names the file and the shape and never the value, and ends the job push-refused"
  - id: d7
    item: "a push that the remote rejects (the remote branch holds commits the run does not have, a rule of the repository) ends the job push-refused with the remote message; coai never fetches and merges to make it pass, and never retries with force"
  - id: d8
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
  - t2-guarded-push
parallel: false
security: true
files:
  - src_mcp/runners/Delivery/GitHubClient.cs
  - src_mcp/runners/Delivery/GhAnswers.cs
  - src_mcp/src/Server/Delivery/DeliverWork.cs
  - src_mcp/tests/ThePullRequestIsOpenedOrReusedTests.cs
dod:
  - id: d1
    item: "red first, with FakeGh; an open pull request whose head is exactly the pushed branch of the same repository is reused: its body is replaced by the new text and its number is the result; a closed or merged one is never reopened, and a new one is opened"
  - id: d2
    item: "a new pull request gets the title and the body through a file argument, the base is the default branch of the remote read by gh, and the head is the branch; it is opened as a normal pull request, not as a draft, and with no reviewer, no label and no assignee"
  - id: d3
    item: "every gh call is an argv through the process launcher with a timeout of 60 seconds, the prompts switched off and an output limit of 4 MB; an answer that is not the expected JSON is a failed read, never a guess"
  - id: d4
    item: "the client can build only the calls of the table of s1: view, list, create, edit of the body, checks, and the one rerun of s4; it has no call that merges, closes, approves, deletes a branch or switches auto-merge on, and a test searches the built argv of every method"
  - id: d5
    item: "no login value is read, logged or passed by coai: gh uses its own stored login; a failure for a missing login ends the job pr-failed with the sentence to log gh in on this machine"
  - id: d6
    item: "the body text and the title never pass through a shell and are never an argv item: they are written to a file of the job folder that is deleted with the job"
```

## stories/s4-ci-wait/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s4-ci-wait
title: "The wait for CI: checks must exist on the pushed commit and then pass; one re-run for a job that got no runner; a conflict is reported at once"
dependsOn:
  - s3-push-and-pr
```

## stories/s4-ci-wait/tasks/t1-verdict-core/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-verdict-core
title: "CiVerdict: a pure function from one read of the pull request to wait, green, red, conflict, no checks, head moved or bad read, with the vectors of pr-gate"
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
    item: "mergeable CONFLICTING is conflict at the first read; UNKNOWN is wait for at most 3 reads in a row and then a bad read; a closed or merged pull request ends the wait with its state"
  - id: d7
    item: "the expected set comes from the read of s1; when that read is refused for a missing right the set is empty and the answer says \"the required checks could not be read: every reported check had to pass\""
```

## stories/s4-ci-wait/tasks/t2-wait-loop/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-wait-loop
title: "The wait loop of the deliver job: a read every 20 seconds, one deadline, one re-run of a job without a runner, and a state that survives a restart"
kind: code
complexity: 6
dependsOn:
  - t1-verdict-core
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
    item: "the states of the job are written to its record before each step that has an effect (pushing, pushed with the commit, pull request number, waiting, re-run asked): a job that is killed and started again by the recovery does not push a second time and does not ask for a second re-run"
  - id: d4
    item: "a failed read (a timeout, a rate limit answer, no network) is repeated with a pause that grows to 2 minutes; 10 failed reads in a row end the job with the outcome bad read; nothing waits without an end"
  - id: d5
    item: "role_cancel stops the wait in 5 seconds and leaves the pull request and the branch as they are; the answer says so"
  - id: d6
    item: "growth: one record file of at most 64 KiB for each deliver job, kept and removed by the retention of role jobs; the log gets one line for each change of the verdict, not one for each read"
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
    item: "red first; the outcomes are a closed list: green, red, no-checks, conflict, deadline, head-moved, push-refused, pr-failed, bad-read, cancelled, failed; a test walks the list and finds for each one a notice with its own code and a sentence that says what to do next"
  - id: d2
    item: "the codes are constants of ServerNoticeCodes and members of its All list; the class of each is chosen so that the notifications page shows it on an existing tab: no file of the extension changes"
  - id: d3
    item: "role_status of a deliver job shows the outcome, the branch, the pushed commit, the pull request number and address, the checks with their conclusions, and if a re-run was asked"
  - id: d4
    item: "a notice never holds a login value or a URL with a login; the body of a pull request is not copied into a notice"
  - id: d5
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
dod:
  - id: d1
    item: "a work run of two tasks made with FakeCli, then deliver_work: the branch arrives in the bare remote, FakeGh got one create call, and the body file holds the dod items of both tasks from task.yaml and the evidence from the envelopes (doneWhen: PR body)"
  - id: d2
    item: "checks absent, then pending, then green: the job waits and ends green; checks that never appear: no-checks; one red check: red with its name (doneWhen: checks must exist then pass)"
  - id: d3
    item: "a cancelled job with zero steps: one rerun call, then green; the same twice: red, and FakeGh got exactly one rerun call (doneWhen: no-runner re-run once)"
  - id: d4
    item: "a conflicting pull request: the outcome conflict at the first read and a notice (doneWhen: conflicting PR reported)"
  - id: d5
    item: "with the switch off, with a secret shape in the diff, with an origin on another host and with a remote that rejects the push: no push or no pull request, the named outcome, and the record of FakeGh and of the bare remote proves that nothing else happened"
  - id: d6
    item: "a second deliver_work after a new commit on the branch reuses the pull request (one edit call, no create) and waits for the checks of the new commit only"
  - id: d7
    item: "in every case the argv record holds no merge, no force and no call outside the table"
```

## stories/s5-notices-proof/tasks/t3-real-proof/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t3-real-proof
title: "One real proof on the private scratch repository of the owner checklist, or the words \"not proven live\""
kind: measure
complexity: 4
dependsOn:
  - t2-epic-acceptance
parallel: false
security: true
files:
  - v2/epoch-5/e4-git-pr-ci/RESULTS_e4_proof.md
dod:
  - id: d1
    item: "the scratch repository is private, holds nothing of value, has one workflow on pull requests that ends in under a minute and a rule of the default branch that requires it; the proof runs only there"
  - id: d2
    item: "a work run of one small task on a clone of it, then deliver_work from the detached job: the branch is pushed, the pull request is opened without a prompt, the check appears and passes, the outcome is green; the file records the times and the pull request number"
  - id: d3
    item: "a second commit and a second deliver_work: the same pull request, and the verdict waits for the checks of the new commit"
  - id: d4
    item: "a branch made to conflict with the default branch: the outcome conflict; a workflow made to fail: the outcome red"
  - id: d5
    item: "the no-runner case is not forced on GitHub: it stays proven by the recording and the file says so"
  - id: d6
    item: "when the owner made no scratch repository, this task is not run against any other repository: the file says \"not proven live\", lists what the doubles proved, and the epic report repeats the words"
  - id: d7
    item: "the file holds no login value; the pull requests of the proof stay open or are closed by hand by the owner: coai closes nothing"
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
    item: "README.md says how to switch the delivery on, what deliver_work does step by step, each outcome with what to do next, and the list of what coai never does: merge, force, push another branch, push to another remote, close or delete"
  - id: d2
    item: "the module documents describe DeliveryGit, GitHubClient, CiVerdict and the deliver job with its states; the diagrams render"
  - id: d3
    item: "server.md gets the section \"What epoch 5 E4 decided differently from section 11\": the delivery is a job that is asked for, GitHub only, a stricter green than pr-gate, and the list of what is not built (coverage, audit, lock file drift, change log collection, merge)"
  - id: d4
    item: "research/module_tests.md lists the new scenarios and the two doubles"
```

## The epoch BUDGET.md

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
