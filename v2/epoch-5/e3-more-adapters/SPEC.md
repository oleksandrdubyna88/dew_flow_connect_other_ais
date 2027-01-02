# Spec — epoch 5, E3 "rust and python adapters (php and java stay refused by name)"

> Status: **plan only, nothing built.** Approved by the owner on 2026-12-13 (ledger entry 3.4 of PLAN.md); the whole-plan re-review of 2026-12-13 changed nothing in this epic (its bundle got the new shape: BUDGET.md, section 12). Plan gate round 1 (2026-12-13): every finding was accepted and is in the text. Round 2 (2026-12-13): **proceed**; all 6 findings accepted and in the text (the last section). This spec is written for the scope "Rust and Python" and so changes the doneWhen line of the stub: the owner said yes on 2026-12-13 (question 1 of [BUDGET.md](../BUDGET.md)). Not started: hour 0 is the first code of epoch 5, after epoch 4 E2 closes.
> Scope: `src_mcp/core/Toolchain`, `src_mcp/runners/Toolchain`, `shared/toolchains.json`, test fixtures. No file of `src_vs_code` changes.
> Written by the planner from `v2/` and the code at main `62f7dc2c`, read-only.
> Parent plan: [PLAN.md](../../PLAN.md); budget and the owner questions: [BUDGET.md](../BUDGET.md); architecture: [server.md](../../architecture/server.md) §10; the model: [epoch 3 E4](../../epoch-3/e4-adapters-coder-hardening/SPEC.md).
> Stories and tasks: the YAML tree under `stories/` (6 stories, 17 tasks, complexity sum 84, no task above complexity 7).

## 0. Goal, and what is there today

Goal: a coder job on a **Rust** repository and on a **Python** repository gets real checks (restore, build, test) in the
same closed unit as C# and Node, and a failure comes back as a short digest. PHP and Java stay what they are today:
named, and refused.

What is there today:

- Two stacks are built: `dotnet` and `node`. Epoch 3 E4 built them in 7 stories and 34 tasks. An adapter is not an
  interface: it is a static detector, a data row in `shared/toolchains.json`, console readers that work on recorded
  output, and golden trees under `src_mcp/tests/fixtures/toolchain/`.
- The code decides between the two stacks with two-way switches (`adapter == "dotnet" ? … : …`) in seven places:
  `ToolchainResolve.DetectIn` and `DetectAll`, `FailureDigest.Readers`, `StepPlan`, `CheckDefinition`,
  `AffectedProjects`, and the one shared list of skipped folders in `ManifestSet.cs`. A third stack cannot be added without touching each.
- `php`, `rust`, `python` and `java` are rows with `"built": false` and their manifest names. A tree that holds one is
  refused: "known stack with no adapter yet".
- A check runs in a `systemd-run --user` unit: the home is hidden (`ProtectHome=tmpfs`), the environment is built from
  an allow-list, the PATH is the system folders and the node folders. Only the restore step has the network. Each job
  has its own cache folders for NuGet and npm. **Every new bind, writable path or environment name is a widening** and
  needs a security judgement (the rule of epoch 3 E4).
- On this machine: cargo 1.99.1 lies under the home (not on the PATH of a unit), `uv` 0.11.26 lies under the home,
  the system Python is 3.14.4. There is **no** php, composer, java, maven or gradle. CI sets up node and dotnet only.
- The repositories of the owner on this machine (73): a `Cargo.lock` in 4, a `pyproject.toml` in 2, a
  `requirements.txt` in 3, a `uv.lock` in **0**, a `composer.json` in 0, a `pom.xml` or gradle file in 0.

## 1. Decisions that change server.md and the stub

1. **Two stacks, not four: Rust and Python. PHP and Java move later.** The four stacks are about 52 hours of story
   work in one lane group against a limit of 50 hours for the whole epoch, and PHP and Java need tools that are not on
   this machine and repositories that the owner does not have. Both consultants chose this cut (consult `1ee604e4…`).
   It changes the doneWhen line of this epic and the `proves` line of the epoch: section "Changes to doneWhen".
2. **Python means uv with a lock file.** A project is a `pyproject.toml` with a `uv.lock` beside it, and its tests
   run with pytest, which the lock file must name. Every other layout (`requirements.txt` alone, `setup.py`, a
   `Pipfile`, poetry) is refused with its own sentence. Reason: a check must be repeatable and must run with the
   network off after restore; only a lock file gives that. **Fact for the owner: none of the owner's repositories has a
   `uv.lock` today** (story 1 counts them again). The refusal says the one command that makes a project acceptable.
3. **A stack table replaces the switches** (story 2), before any new stack is added. C# and Node must give the same
   bytes after it.
4. **A stack may have no build step** (Python), and may require files beside its manifest (the lock files).
5. **The check unit is widened narrowly**: read-only binds of the toolchain folders that the measure names, and job
   folders for the caches. The whole cargo home is never bound: it holds the login file of the registry.
6. **No default test selection** for the new stacks: a task runs the tests of its package (Rust) or of the project
   (Python). Lint, format, audit and coverage steps are not rows of this epic.

## A. Story 1: the measure

`RESULTS_s1_toolchains.md` answers, in the real unit: the smallest set of binds and environment names with which
`cargo fetch --locked`, `cargo build --locked --offline`, `cargo test --locked --offline`, `uv sync --locked` and
`uv run --no-sync pytest` work (M1, M2); which files under each tool's home hold a login and that the set does not
open them (M3); that a second run writes nothing into the checkout, and the cache sizes (M4); which of the owner's
repositories each rule accepts (M5). The console output of the failing cases is recorded for the readers (t2).

Two more facts are measured, because the product is built on them (plan gate round 2):

| Fact | Measured in | Used by |
|---|---|---|
| A uv workspace of two members where the tests of one import the other: which sync installs every member, which arguments run the tests of one member and of all (`--all-packages`, `--package`), and what a sync without them leaves out | M2 (s1 t1) | the member selection of section D; s5 t1, s5 t2 |
| What uv prints for an interpreter version that is not installed, when it may neither download one nor use the system Python (the pins of section D) | the recording of s1 t2 | the reader of s5 t3 |

The other stories read the table "the product may rely on" at the end of that file. Nothing is built on a guess.

**M4 and M5 are mandatory.** The storage bound of section F is built from the sizes of M4. No cut of the budget removes
them: without them the bound is not stated, s3 t3 is not done and the epic is not done.

## B. The stack table (story 2)

One static table, keyed by the adapter id of `shared/toolchains.json`:

| Member of a row | dotnet | node | rust | python |
|---|---|---|---|---|
| Detector | `DotnetDetector` | `NodeDetector` | `RustDetector` | `PythonDetector` |
| Requires at the root of the workspace | — | a lock file (as today) | `Cargo.lock` | `uv.lock`, pytest in it |
| Steps | restore, build, test | restore, build, test | restore, build, test | restore, test |
| Failure readers | MSBuild, VSTest, MTP | npm, tsc, jest, vitest, node test | rustc, cargo test | uv, pytest |
| Skipped folders (today one shared list, and every folder whose name starts with a dot) | `bin`, `obj` | `node_modules` | adds `target` | adds `__pycache__` |
| Boundary row (story 3) | none new | none new | toolchain binds, two job folders | uv and interpreter binds, two job folders |

Rules: static functions and data, no interface with one implementation, no reflection. A data row without a table row
(or the other way) fails a test. A refused stack is a first-class case of the golden trees: `composer.json`, `pom.xml`,
`build.gradle.kts`, and a tree that mixes a built stack with a refused one (refused as a whole, like today).

## C. Rust (story 4)

- **Detect**: `Cargo.toml` is read as text by a small reader (package name, workspace members and exclude, the path
  dependencies). No TOML package is added and cargo is not started. **A tree is refused only for two reasons**: a
  manifest above 1 MiB, or structural fields that cannot be read (the package name, the workspace members and
  exclude). A dependency form that the reader does not know is never a refusal: it makes every member affected.
- **The lock file belongs to the workspace root.** A `Cargo.lock` at the root covers every member; a member without a
  lock of its own is valid; a member manifest that is found first is resolved to its root. A root (or a stand-alone
  package) without `Cargo.lock` is refused, and the sentence names the root and `cargo generate-lockfile`.
- **Affected packages** of a changed file: the package that holds it **and every member that depends on it through
  path dependencies, also through other members** (the reverse closure). A change of `Cargo.lock` or of the root
  manifest affects every member. A dependency form that the reader does not know makes every member affected: the safe
  side. Golden tree: `app` depends on `lib`; a change in `lib` must test `app`.
- **A change outside every package that can be named uniquely affects the whole workspace**: a file of the root that
  belongs to no member (`.cargo/config.toml`, `rust-toolchain.toml`), a shared file that a member includes from
  outside its own folder, and a file that two packages could claim. Golden tree: a change of `.cargo/config.toml`
  selects every member.
- **Steps** (fixed argv; a package name is one item): `cargo fetch --locked` with the network; build and test with
  `--locked --offline`. **The whole workspace is named with `--workspace`**, never the default members only; a
  selection names each affected package with `-p`. Golden tree: default-members that leave out a crate with a failing
  test: the whole-workspace check is red.
- **Read**: a compile error (file, line, message), a failed test (name, first lines), a fetch that cannot resolve (a
  restore failure).
- **Zero tests are not green, also on exit 0.** `cargo test` exits 0 when no test ran. The step runner reads the test
  count from the output of every test step after it ended, also on exit 0; a sum of zero is the result "no tests ran"
  and the check is not green (the road the dotnet and node stacks use for zero tests).
- **A build script (`build.rs`) and a proc macro run code of the repository and of its dependencies at build time.**
  That is the same trust as an npm script or an MSBuild target today: it runs inside the unit, without the network and
  without the home. The detector names a build script as a note in the answer.

## D. Python (story 5)

- **Detect**: `pyproject.toml` with a `uv.lock` **at its workspace root**. A uv workspace is read from the text; a
  member has no lock of its own and is valid.
- **Members of a uv workspace**, by the result of M2. The check of one member names that member for the sync and
  for the test (the package argument); the check of the whole workspace names every member (the all-packages
  argument). The affected members of a changed file are the member that holds it and the members that depend on it by
  a workspace source, as for rust; a change outside every member affects all. The fixture is a workspace of two
  members where the tests of `app` import the package `lib`: a sync that leaves `lib` out fails the import.
- **Where pytest is.** The detector finds where pytest is named: the project dependencies, a dependency group or an
  extra, and that the lock file holds it. The definition records the place. Refused, each with its own sentence: pytest
  named nowhere ("add pytest to a dependency group"); pytest named but not in the lock file ("run uv lock").
- **Steps**: `uv sync --locked` with the network, into the environment folder **of the job** (never a `.venv` in the
  checkout, and one that lies there is not used). **The sync installs what holds pytest**: for a dependency group the
  argv names it (`--group <name>`), for an extra it names the extra. Then `uv run --no-sync pytest` without the
  network. No build step. The test: pytest only in a group that a plain sync does not install.
- **The interpreter is only one that uv manages, and it is never downloaded by a check.** The unit of every python
  step holds `UV_PYTHON_PREFERENCE=only-managed` and `UV_PYTHON_DOWNLOADS=never`, and both argv hold
  `--python-preference only-managed` and `--no-python-downloads`: the pin is there twice on purpose, so one mistake
  does not open it. A version that is not installed fails the **restore** step with a sentence that names the version
  and the command the person runs (`uv python install`). The system Python is never started. That failure has a
  reader of its own (s5 t3), built on the real output that s1 t2 recorded, with a test.
- **Read**: a failed test (id, file, line, the assert), a collection error, zero tests (not green), a lock file that
  does not match.

## E. The boundary (story 3) and the security judgement

The judgement that the security verify of this epic must confirm, line by line (each has a witness test, s3 t2):

1. A rust check binds read-only **only** the toolchain folders of the measure; a python check only the uv binary and
   the interpreter folder. Never the cargo home, the uv data folder or the home.
2. The login files (the cargo credentials file, the uv and pip configuration files, the netrc file, the ssh folder,
   the hosts file of gh) are not readable in the unit.
3. The registry cache, the target folder, the uv cache and the environment are folders of the job. Two jobs never
   share one. The checkout is never a cache.
4. The environment gets only the measured names, and every value is a path that coai made.
5. Only restore has the network. Build and test run with the offline switches and cannot open a connection.
6. A bind source that is a link, or that resolves outside the measured folder, is refused before the unit starts.
7. A dotnet or node check gets none of the new binds and names (a recording made before the change proves it).
8. uv never starts the system Python and never downloads an interpreter, also in restore (section D).

**The witness probes the layout of production.** It builds its binds with the function that production uses, over a
synthetic home that has the same relative layout as the real one: the toolchain folders, and marker files where the
login files are their neighbours. A step in the unit that reads a marker must fail. A control case widens one bind by
one level (the whole cargo home) and must turn the witness red: so the witness is proven to fail when a bind widens to
the neighbour login files.

## F. Growth and interruption

| Thing | Size | Kept | Removed by |
|---|---|---|---|
| The registry cache and target folder of a rust job | measured in s1 (a fixture, and the largest Rust repository of this machine); **at most the limit of one job** | with the job | the role job retention that removes the NuGet and npm folders today |
| The uv cache and the environment of a python job | measured in s1; at most the limit of one job | with the job | the same |
| Recorded console output (fixtures) | below 200 KiB together | in the repository | — |

**A limit for each job, enforced** (s3 t3). The job folders of a check (the caches, the target folder, the
environment) may hold at most a named number of bytes together. It is a setting; the first value is 8 GiB, and M4
must justify it or change it (M4 is mandatory, section A).

| When | What happens |
|---|---|
| after every step, before the next one starts | the size of the job folders is read |
| the size is above the limit | the check ends with the outcome `storage-limit`: not green; it names the folder and the two numbers; the folders of the job are removed at once |
| a step fills the disk before the check | a failed step with the error of the tool; the folders are removed in the same way |

**The retained total is computed**: the limit of one job × the count of jobs that the retention keeps. The retention
row names both numbers and the product in GiB; the README states it. A test runs a step that writes more than a small
limit of the test and finds the outcome, the names and the removed folders.

A killed check leaves its folders to the same retention, like a killed dotnet check today; each is inside the limit
as it was at its last finished step.

## G. Not in E3

| Thing | Where |
|---|---|
| PHP (composer, PHPUnit) and Java (maven, gradle) adapters | later; first when the owner has a repository of that stack |
| Python without uv: `requirements.txt`, poetry, `Pipfile`, `setup.py` | later, on evidence; refused by name now |
| Default test selection (`testFor`) for Rust and Python | later |
| Lint, format, audit and coverage steps (clippy, rustfmt, ruff, cargo audit) | later, with the checks of server.md §11 |
| Rust and Python toolchains on CI | not planned; the real-unit tests are skipped on CI and counted |
| The todo "a solution owns only the projects it names" (moved here by the budget of epoch 4) | later; it is a C# topic and no part of two new stacks. It keeps its plan entry |

## H. Risks, and what was decided

1. **The boundary is the hard part**, not the detectors. When the measure shows that a toolchain needs a bind that
   opens a login file, that stack stops at story 3 and is reported; the other stack goes on.
2. **The real proof does not run on CI.** CI has no cargo and no uv. The proof runs on this machine and is quoted in
   `RESULTS_e3_proof.md`; the test output counts the skips.
3. **Python with uv only fits no repository of the owner today.** The fixture proves the adapter; the owner's Python
   repositories get the refusal sentence until they have a lock file. This is said in question 1.
4. **The stack table touches seven files of working code.** The golden trees and recordings of C# and Node are the
   net: they must pass with no changed expectation.
5. **Two agents in one lane** (stories 4 and 5 side by side) both change `shared/toolchains.json` and
   `ToolchainStacks.cs`: these two tasks are not marked parallel, and the second one merges the first.
6. **A uv workspace behaves differently from the plan** (M2 shows that a member cannot be named for the test). Then
   the python check runs the whole workspace only, the answer says so, and the member selection moves later.

## I. Build order, test plan, Definition of Done

Order: s1 and s2 side by side → s3 → s4 and s5 side by side (two agents) → s6.

Tests: red first. Detectors on golden trees; steps as stored definitions; readers on the recordings of s1; the
boundary by unit tests of the properties and by witness tests in a real unit; the fixtures red and then green in a real
unit; two coder jobs as the acceptance. `--validate-toolchain` accepts both rows.

Done: the doneWhen line of `epic.yaml` with `RESULTS_e3_proof.md`; the security verify of the three tasks marked
`security: true` with the judgement of section E; the code gate; CI green; the documents.

## Changes to doneWhen

| Line | Was | Now | Reason |
|---|---|---|---|
| title | "php, rust, python, java adapters" | "rust and python adapters (php and java stay refused by name)" | decision 1 |
| 1 | "each stack's fixture repo goes green end to end" | "the rust and the python fixture repo each go from red to green end to end in the real check unit; php and java manifests are still refused by name" | decision 1; "red to green" and "the real check unit" make the line testable |

The `proves` line of [epoch.yaml](../epoch.yaml) changes with it (BUDGET.md, section 0). These changes make the plan
**smaller**, so they needed the owner's yes. **The owner said yes on 2026-12-13** (ledger entry 3.4 of PLAN.md): PHP
and Java move to a later epoch. (Four stacks would have been about 52 hours of story work, which does not fit the
epoch with a reserve.)

## Plan gate round 1 (2026-12-13): the accepted findings, and where each one is

The lead accepted every finding (10, given to the planner in eight groups). The words of the doneWhen line did not
change.

| Finding | Where |
|---|---|
| 1. The affected packages of Rust include the members that depend on the changed one through path dependencies, also through others; golden test: a change in lib must test app | section C; s4 t1, s6 t1 (the fixture) |
| 2. A whole-workspace build and test names every member (`--workspace`), not the default members; test: default-members that leave out a failing crate | section C; s4 t2 |
| 3. `cargo test` with exit 0 and zero tests is not green: the count is checked after the step also on exit 0 | section C; s4 t3 (and s5 t3 for pytest) |
| 4. pytest must be in what the sync installs: the detected group or extra is named in the sync, or the project is refused with a sentence; test: pytest only in a group that is not selected | section D; s5 t1, s5 t2, s6 t1 |
| 5. uv is pinned to managed interpreters and no downloads, in the environment and in the argv; a missing version fails restore and is named; never the system Python | section D, section E line 8; s3 t1, s5 t2 |
| 6. The lock file belongs to the workspace root, for Cargo and for uv; a member without its own lock is valid | section B (the table), sections C and D; s2 t2, s4 t1, s5 t1 |
| 7. Budget cut 4 must not remove M4 and M5: they are mandatory, or the storage bound and the epic stay unfinished | section A, section F; s1 t1, s3 t3; BUDGET.md section 5 |
| 8. The security witness probes the bind layout of production (a synthetic home with the same relative layout) and must fail when a bind widens to neighbour login files | section E; s3 t2 |

## Plan gate round 2 (2026-12-13): the accepted findings, and where each one is

The verdict was **proceed**. The lead accepted all 6 findings. No doneWhen line changed in this round.

| Finding | Where |
|---|---|
| a. The output of uv for a missing managed interpreter is recorded, and the python failure reader has a reader and a test for it | section A (the table), section D; s1 t2, s5 t3 |
| b. uv workspaces: how the members sync and test is measured; the detector and the steps select members; a real fixture whose tests import a member package | section A, section D; s1 t1 (M2), s5 t1, s5 t2, s6 t1 |
| c. The rust detector refuses only a manifest above 1 MiB or unreadable structural fields; an unknown dependency form falls back to every member | section C; s4 t1 |
| d. A storage limit for each job, enforced by a size check that ends the check with a clear outcome; the failure path is tested; the retained total is the limit times the retention | section F; s3 t3 |
| e. Rust: a change outside a uniquely named package (`.cargo/config.toml`, shared included files) affects the whole workspace, with a test | section C; s4 t1 |

The gate counted six findings; the lead gave them to the planner in the five groups above.
