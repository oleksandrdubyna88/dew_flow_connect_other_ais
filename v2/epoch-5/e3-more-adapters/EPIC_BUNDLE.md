# Plan bundle: v2 epoch 5 e3-more-adapters

> Generated for the coai plan gate from the files next to this one. It holds the plan as it is now: SPEC.md, epic.yaml, every story.yaml and task.yaml in full, and the lines of the epoch BUDGET.md with the 50 h fit of this epic (the owner's limit of 2026-12-02).
> **Left out, to stay under 90 KB; none of it changes what is built:** the sections of SPEC.md that only record how the plan got here ("Plan gate round 1 (2026-12-13)", "Plan gate round 2 (2026-12-13)"); of [BUDGET.md](../BUDGET.md) the owner's questions and answers, the lanes and cuts of the other epics, and sections 6 to 12 (what moves later, the checklists, the risks of the epoch, how the plan was made, what each gate round did to the hours); and the first comment line of each YAML file.

## SPEC.md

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

## epic.yaml

```yaml
id: e3-more-adapters
title: "rust and python adapters (php and java stay refused by name)"
half: server
dependsOn: []
doneWhen:
  - "the rust and the python fixture repo each go from red to green end to end in the real check unit; php and java manifests are still refused by name"
spec: SPEC.md
```

## stories/s1-measure (story.yaml and its task files)

```yaml
# ---- stories/s1-measure/story.yaml
id: s1-measure
title: "Measure first: cargo and uv inside the check unit of today, what they need to see, and what their output looks like"
dependsOn: []
# ---- stories/s1-measure/tasks/t1-measure-toolchains/task.yaml
id: t1-measure-toolchains
title: "Measure cargo and uv in the check unit: which folders they must read, which they must write, and if build and test run with the network off"
kind: measure
complexity: 5
dependsOn: []
parallel: false
security: true
files:
  - v2/epoch-5/e3-more-adapters/RESULTS_s1_toolchains.md
dod:
  - id: d1
    item: "the unit is the one a check runs in today (systemd-run --user, the home hidden, the environment built from the allow-list); the measure adds one read-only bind or one environment name at a time and records the smallest set with which each command works"
  - id: d2
    item: "M1 rust: cargo fetch --locked with the network; cargo build --locked --offline and cargo test --locked --offline without it; the file names each folder cargo and rustc read (the toolchain) and each folder they write (the registry cache, the target folder), and if this machine has a rustup folder or a plain toolchain"
  - id: d3
    item: "M2 python: uv sync --locked with the network into a job folder; uv run --no-sync pytest without it; the file names the uv binary, the interpreter folder that uv manages, the cache folder and the environment folder; and for a uv workspace of two members where the tests of one import the other: which sync installs every member, which runs the tests of one member and of all (--all-packages, --package), and what a sync without them leaves out"
  - id: d4
    item: "M3: the file says for each tool which files under its home folder hold a login (the cargo credentials file, the uv and pip configuration files) and proves with one command in the unit that the smallest set does not make any of them readable"
  - id: d5
    item: "M4: the same run twice: the second run writes nothing into the checkout and its time is recorded; the size of each cache folder after one fixture run is recorded (growth); M4 and M5 are mandatory: no cut of the budget removes them, because the storage bound of s3 t3 is built from M4"
  - id: d6
    item: "M5: which of the Python repositories of this machine the rule \"a pyproject.toml with a uv.lock beside it\" accepts today (the count; 0 was found at plan time) and which the Rust rule \"a Cargo.toml with a Cargo.lock\" accepts (4 were found)"
  - id: d7
    item: "the file ends with the table \"the product may rely on\": for each stack the binds, the environment names, the three commands and the versions as history only"
# ---- stories/s1-measure/tasks/t2-recorded-output/task.yaml
id: t2-recorded-output
title: "Record the console output of cargo and pytest for the failure readers, as fixture files"
kind: config
complexity: 3
dependsOn:
  - t1-measure-toolchains
parallel: false
security: false
files:
  - src_mcp/tests/fixtures/toolchain/README.md
dod:
  - id: d1
    item: "the fixture folder gets recorded output, each from a real run of the measure: a rustc compile error, a failed cargo test (one test, and three tests in two crates), a cargo test with zero tests, a cargo fetch that could not resolve; a failed pytest (an assert, an exception, a collection error), a pytest with zero tests, a uv sync whose lock file does not match, and a uv sync and a uv run for an interpreter version that is not installed, with the pins of s3 t1 set (what uv prints when it may neither download one nor use the system Python)"
  - id: d2
    item: "each file starts with the command line and the tool version that made it, like the dotnet and node recordings do"
  - id: d3
    item: "the README of the folder lists the new files and what each one is for"
  - id: d4
    item: "no recording holds a home path of this machine: the paths are those inside the unit"
```

## stories/s2-stack-table (story.yaml and its task files)

```yaml
# ---- stories/s2-stack-table/story.yaml
id: s2-stack-table
title: "One table of stacks in the place of the two-way switches; C# and Node behave byte for byte as before"
dependsOn: []
# ---- stories/s2-stack-table/tasks/t1-adapter-table/task.yaml
id: t1-adapter-table
title: "ToolchainStacks: one row for each built stack (detector, step plan, failure readers, skipped folders); the switches on \"dotnet or node\" read the table"
kind: code
complexity: 7
dependsOn: []
parallel: false
security: false
files:
  - src_mcp/core/Toolchain/ToolchainStacks.cs
  - src_mcp/core/Toolchain/ToolchainResolve.cs
  - src_mcp/core/Toolchain/FailureDigest.cs
  - src_mcp/core/Toolchain/StepPlan.cs
  - src_mcp/core/Toolchain/CheckDefinition.cs
  - src_mcp/core/Toolchain/AffectedProjects.cs
  - src_mcp/core/Toolchain/ManifestSet.cs
  - src_mcp/tests/TheStackTableTests.cs
dod:
  - id: d1
    item: "red first; a test lists every place that today decides by comparing an adapter id with \"dotnet\" or \"node\" (ToolchainResolve.DetectIn and DetectAll, FailureDigest.Readers, StepPlan, CheckDefinition, AffectedProjects, the list of skipped folders in ManifestSet.cs) and fails while one of them still holds such a comparison"
  - id: d2
    item: "the table is keyed by the adapter id of shared/toolchains.json; a row holds static functions and data only: no interface with one implementation is made, and no row is found by reflection"
  - id: d3
    item: "a stack whose row in shared/toolchains.json says built but has no row in the table, and a table row with no data row, each fail a test: the two lists cannot drift"
  - id: d4
    item: "every golden tree and every recorded output of dotnet and node gives the same bytes as before this task: the existing tests pass without a changed expectation"
  - id: d5
    item: "the public API guard of the core project is updated on purpose and its diff holds only the new type"
# ---- stories/s2-stack-table/tasks/t2-optional-build/task.yaml
id: t2-optional-build
title: "A stack may have no build step and may name the files that make it acceptable; the data file says both"
kind: code
complexity: 5
dependsOn:
  - t1-adapter-table
parallel: false
security: false
files:
  - shared/toolchains.json
  - src_mcp/core/Toolchain/ToolchainTables.cs
  - src_mcp/core/Toolchain/ToolchainParse.cs
  - src_mcp/core/Toolchain/StepPlan.cs
  - src_mcp/tests/TheToolchainDataTests.cs
dod:
  - id: d1
    item: "red first; a stack row of shared/toolchains.json may leave the build step out: the check then runs restore and test, and the checks report shows no build row for it (it does not show a build that passed)"
  - id: d2
    item: "a stack row may name \"requires\": files that must lie at the ROOT of the workspace of a manifest (a lock file); a stand-alone project is its own root; a member of a workspace has no such file of its own and is valid; a root without the file is refused with a sentence that names the missing file, the root and the command that makes it"
  - id: d3
    item: "the reader of the data file refuses a row with an unknown member and a step with an empty argv; the vectors of the data file get the two new members"
  - id: d4
    item: "dotnet and node rows are unchanged, and their resolved definitions are the same bytes as before"
# ---- stories/s2-stack-table/tasks/t3-refused-first-class/task.yaml
id: t3-refused-first-class
title: "A refused stack is a first-class case of the golden trees: php and java by name, and a tree that mixes a built stack with a refused one"
kind: test
complexity: 4
dependsOn:
  - t2-optional-build
parallel: false
security: false
files:
  - src_mcp/tests/TheRefusedStacksTests.cs
  - src_mcp/tests/fixtures/toolchain/trees/README.md
dod:
  - id: d1
    item: "golden trees for: a composer.json alone, a pom.xml alone, a build.gradle.kts alone, and a tree with a C# project and a composer.json; each has the expected answer stored"
  - id: d2
    item: "the refusal of php and of java names the stack, says \"known stack with no adapter yet\" and lists the built stacks; it is the same sentence before and after this epic, apart from the list of built stacks"
  - id: d3
    item: "a mixed tree is refused as a whole by default, like today; the test holds that no check of the built part is started"
  - id: d4
    item: "a Python manifest that the adapter does not take (requirements.txt alone, setup.py, a Pipfile, a pyproject.toml without uv.lock) has its own golden tree and its own sentence; the expectations of these trees are filled by s5"
```

## stories/s3-boundary (story.yaml and its task files)

```yaml
# ---- stories/s3-boundary/story.yaml
id: s3-boundary
title: "The check unit sees the Rust toolchain and uv, read-only and narrow, and gives each job its own cache folders"
dependsOn:
  - s1-measure
  - s2-stack-table
# ---- stories/s3-boundary/tasks/t1-binds-and-environment/task.yaml
id: t1-binds-and-environment
title: "BoundaryHost: the read-only binds, the job folders and the environment names of a stack come from its row, and only the measured ones exist"
kind: security
complexity: 7
dependsOn: []
parallel: false
security: true
files:
  - src_mcp/runners/Toolchain/BoundaryHost.cs
  - src_mcp/runners/Toolchain/StackBoundary.cs
  - shared/toolchains.json
  - src_mcp/tests/TheStackBoundaryTests.cs
dod:
  - id: d1
    item: "red first; the unit of a rust check binds read-only exactly the toolchain folders that the measure named, and the unit of a python check exactly the uv binary and the interpreter folder; no check binds the whole cargo home, the whole uv data folder or the home"
  - id: d2
    item: "the registry cache, the target folder, the uv cache and the Python environment are folders of the job, made by coai under the job folder like the NuGet and npm folders of today; the checkout is never the place of a cache"
  - id: d3
    item: "the environment of the unit gets only the names of the table of s1 (the homes and cache paths of the tools, the offline switches); every value is a path that coai made; no name of the caller environment is passed through for these stacks"
  - id: d4
    item: "the unit of every python step, restore too, gets UV_PYTHON_PREFERENCE=only-managed and UV_PYTHON_DOWNLOADS=never: uv never starts the system Python and never downloads an interpreter, also when the network is open for restore"
  - id: d5
    item: "the PATH of the unit gets the bound toolchain folders after the system folders; a dotnet or node check gets none of the new binds and none of the new names: a test compares its unit properties with a recording made before the change"
  - id: d6
    item: "a bind source that is a link, or that resolves outside the folder the measure named, is refused before the unit starts, with the reason"
  - id: d7
    item: "only the restore step has the network, as today; build and test of both stacks run with the offline switches of the measure"
# ---- stories/s3-boundary/tasks/t2-security-witness/task.yaml
id: t2-security-witness
title: "Witness tests in a real unit: a check of each stack cannot read a login file and cannot write outside its job folders"
kind: test
complexity: 5
dependsOn:
  - t1-binds-and-environment
parallel: false
security: true
files:
  - src_mcp/tests/TheStackBoundaryWitnessTests.cs
dod:
  - id: d1
    item: "the tests run a real unit and are skipped with a named reason where systemd-run or the toolchain is missing (CI); the skip is counted in the test output"
  - id: d2
    item: "the witness builds its binds with the function that production uses, not with a copy of the list, over a synthetic home that has the same relative layout as the real one: the toolchain folders of the measure, and marker files at the places of the login files that are their neighbours (the cargo credentials file beside the bin and registry folders of the cargo home, the uv and pip configuration files, the netrc file, the ssh folder, the hosts file of gh); a step inside the unit that tries to read each marker fails"
  - id: d3
    item: "the witness can fail: a control case widens one bind by one level (the whole cargo home in the place of its toolchain folders) and the same test then reads a marker and is red; so a later change that widens a bind to the neighbour login files turns the witness red"
  - id: d4
    item: "a step that tries to write into the bound toolchain folder, into the checkout of another job and into the home fails; a write into its own job cache works"
  - id: d5
    item: "the test and build steps of each stack cannot open a network connection: a step that tries gets an error"
  - id: d6
    item: "the security judgement of the epic (SPEC section E) is the list these tests prove; each line of the list names its test"
# ---- stories/s3-boundary/tasks/t3-cache-retention/task.yaml
id: t3-cache-retention
title: "The new job folders leave with the job, and their size is measured and bounded"
kind: code
complexity: 5
dependsOn:
  - t1-binds-and-environment
parallel: false
security: false
files:
  - src_mcp/src/Server/RoleJobs/CoderJobFolders.cs
  - src_mcp/src/Server/RoleJobs/RoleJobRetention.cs
  - src_mcp/tests/TheStackCacheRetentionTests.cs
dod:
  - id: d1
    item: "red first; the registry cache, the target folder, the uv cache and the environment folder of a job are removed by the retention that removes the NuGet and npm folders of a job today; a test ends a job in each way (done, failed, cancelled, lost) and finds none of them after the retention ran"
  - id: d2
    item: "growth: the SPEC names the measured size of each folder for the fixture and for the largest Rust repository of this machine; the retention row says how many jobs are kept and what that is in GiB at most"
  - id: d3
    item: "the sizes of M4 and the retained total are mandatory inputs of this task: without them the storage bound is not stated, this task is not done and the epic is not done; the budget may not cut them"
  - id: d4
    item: "a limit for each job, enforced: the job folders of a check (the caches, the target folder, the environment) may hold at most a named number of bytes together, a setting with a default that M4 justifies (the SPEC names the first value, 8 GiB); the size is checked after every step and before the next one starts; above the limit the check ends with the outcome storage-limit, which is not green, names the folder and the two numbers, and the folders of the job are removed at once"
  - id: d5
    item: "the retained total is computed, not guessed: the limit of one job times the count of jobs that the retention keeps; the SPEC and the README state the product; a test runs a step that writes more than a small limit of the test and finds the outcome, the names and the removed folders; a step that fills the disk before the check is a failed step with the error of the tool, and its folders are removed in the same way"
  - id: d6
    item: "a target folder is never shared between two jobs: two jobs at once on the same repository each build in their own folder (the test starts two)"
```

## stories/s4-rust (story.yaml and its task files)

```yaml
# ---- stories/s4-rust/story.yaml
id: s4-rust
title: "The rust adapter: a Cargo.toml with a Cargo.lock is detected, fetched, built and tested, and a failure is read from the console"
dependsOn:
  - s3-boundary
# ---- stories/s4-rust/tasks/t1-rust-detector/task.yaml
id: t1-rust-detector
title: "RustDetector: packages and workspaces from Cargo.toml, read as text, never by running cargo"
kind: code
complexity: 5
dependsOn: []
parallel: false
security: false
files:
  - src_mcp/core/Toolchain/RustDetector.cs
  - src_mcp/core/Toolchain/CargoManifest.cs
  - src_mcp/tests/TheRustDetectorTests.cs
  - src_mcp/tests/fixtures/toolchain/trees/README.md
dod:
  - id: d1
    item: "red first, on golden trees: one package; a workspace with two members; a workspace with a member glob; a virtual workspace; a package inside a folder that the workspace excludes; a Cargo.toml without a Cargo.lock"
  - id: d2
    item: "the detector reads Cargo.toml as text with a small reader of the members it needs (package name, workspace members and exclude, the path dependencies of a member and of the workspace): no TOML package is added, no cargo process is started, and a tree is refused by name only for a manifest above 1 MiB or one whose structural fields cannot be read (the package name, the workspace members and exclude); a dependency form that the reader does not know is never a refusal: it makes every member affected (the item on affected packages)"
  - id: d3
    item: "the lock file belongs to the workspace root: a Cargo.lock at the root covers every member, a member without a lock of its own is valid, and a member manifest that is found first is resolved to its root; a root (or a stand-alone package) without a Cargo.lock is refused: the sentence names the root and the command cargo generate-lockfile; golden trees: members without locks under a root with one (accepted), and a root without one (refused)"
  - id: d4
    item: "a manifest with a build script (build.rs) or a path dependency outside the repository is detected and named in the answer as a note; the check still runs, inside the same unit"
  - id: d5
    item: "the affected packages of a changed file are the package whose folder holds it AND every workspace member that depends on it through path dependencies, also through other members (the reverse closure; the small reader reads the path dependencies of each member manifest and the path entries of the workspace dependencies); a change of Cargo.lock or of the root Cargo.toml affects every member; a dependency form that the reader does not know makes every member affected (the safe side), with a note"
  - id: d6
    item: "a change outside every package that can be named uniquely affects the WHOLE workspace: a file of the root that belongs to no member (.cargo/config.toml, rust-toolchain.toml), a shared file that a member includes from outside its own folder, and a file that two packages could claim; golden tree: a change of .cargo/config.toml selects every member"
  - id: d7
    item: "golden tree: a workspace of the crates lib and app, where app depends on lib by a path: a change of a file in lib selects lib and app, and the test step runs the tests of app; a change in app selects app only"
# ---- stories/s4-rust/tasks/t2-rust-steps/task.yaml
id: t2-rust-steps
title: "The rust row: restore, build and test as argv, and the row is switched to built"
kind: code
complexity: 5
dependsOn:
  - t1-rust-detector
parallel: false
security: false
files:
  - shared/toolchains.json
  - src_mcp/core/Toolchain/ToolchainStacks.cs
  - src_mcp/tests/TheRustStepsTests.cs
dod:
  - id: d1
    item: "red first; the row of rust in shared/toolchains.json says built and holds the three argv of the measure: fetch with the lock file and the network, build and test with the lock file and offline; each is a fixed argv, and a package name is one item of it, never a part of a shell line"
  - id: d2
    item: "the build and the test of the whole workspace name every member with --workspace, never the default members only; the steps of a selection name each affected package with its own -p item"
  - id: d3
    item: "golden tree: a workspace whose default-members leave out a crate with a failing test: the whole-workspace definition holds --workspace, and the recorded run of it is red"
  - id: d4
    item: "the resolved definition of each golden tree of t1 is stored and compared"
  - id: d5
    item: "--validate-toolchain accepts the row and the definition of the rust fixture"
  - id: d6
    item: "the row names no format, lint or audit step: those stay with the defaults topic of later work and the SPEC says so"
# ---- stories/s4-rust/tasks/t3-rust-failures/task.yaml
id: t3-rust-failures
title: "The failure readers of rust: a compile error and a failed test become digest rows, from the recorded console output"
kind: code
complexity: 6
dependsOn:
  - t2-rust-steps
parallel: false
security: false
files:
  - src_mcp/core/Toolchain/RustFailures.cs
  - src_mcp/core/Toolchain/FailureDigest.cs
  - src_mcp/tests/TheRustFailureReaderTests.cs
dod:
  - id: d1
    item: "red first, on the recordings of s1: a compile error gives the file, the line and the message; a failed test gives the test name and the first lines of its output; zero tests is its own result and is not green; a fetch that could not resolve is a restore failure with the cargo message"
  - id: d2
    item: "the count of tests is read from the output of every test step also when the step exits 0: when the sum over all test binaries of the step is zero, the result is \"no tests ran\" and the check is NOT green, by the road that the dotnet and node stacks use for zero tests; the test: a recorded cargo test that exits 0 with zero tests, in one package and in a workspace"
  - id: d3
    item: "a reader takes at most the limits of the digest of today (rows and bytes); output beyond them is counted, not dropped silently"
  - id: d4
    item: "text of the console is data: control characters are removed, and nothing of it is used as a path that is opened"
  - id: d5
    item: "an output that no reader knows gives the row \"the step failed; the output was not understood\" with the last lines, like the other stacks"
```

## stories/s5-python (story.yaml and its task files)

```yaml
# ---- stories/s5-python/story.yaml
id: s5-python
title: "The python adapter: a pyproject.toml with a uv.lock is detected, synced and tested with pytest; every other layout is refused by name"
dependsOn:
  - s3-boundary
# ---- stories/s5-python/tasks/t1-python-detector/task.yaml
id: t1-python-detector
title: "PythonDetector: a project is a pyproject.toml with a uv.lock at its workspace root; the other layouts get their own sentence"
kind: code
complexity: 5
dependsOn: []
parallel: false
security: false
files:
  - src_mcp/core/Toolchain/PythonDetector.cs
  - src_mcp/core/Toolchain/PyprojectManifest.cs
  - src_mcp/tests/ThePythonDetectorTests.cs
  - src_mcp/tests/fixtures/toolchain/trees/README.md
dod:
  - id: d1
    item: "red first, on golden trees: one project with uv.lock; a uv workspace with two members that have no lock of their own (accepted: the lock belongs to the workspace root); a pyproject.toml without uv.lock; requirements.txt alone; setup.py alone; a Pipfile; a project with a poetry.lock"
  - id: d2
    item: "the detector reads pyproject.toml as text with a small reader (project name, the uv workspace members, the dependency groups): no package is added and no Python process is started"
  - id: d3
    item: "each layout that is not taken is refused with its own sentence that names what was found and the one command that makes the project acceptable (uv lock), or says that the layout has no adapter"
  - id: d4
    item: "the detector finds WHERE pytest is named: the project dependencies, a dependency group or an extra of pyproject.toml, and that the lock file holds it; the definition records the place; pytest in two groups: the first by name is taken and the answer names it"
  - id: d5
    item: "member selection in a uv workspace, by the result of M2: the definition of a member check names the member for the sync and for the test (the package argument of the measure), and the definition of the whole workspace names every member (the all-packages argument); the affected members of a changed file are the member that holds it and the members that depend on it by a workspace source, as for rust; a change outside every member affects all"
  - id: d6
    item: "refused, each with its own sentence: pytest named nowhere in pyproject.toml (\"no test runner: add pytest to a dependency group\"), and pytest in pyproject.toml but not in the lock file (\"the lock file is behind: run uv lock\"); coai never installs a tool that the lock file does not name"
  - id: d7
    item: "the folders that are never searched for manifests get __pycache__ from the row of the stack; a folder whose name starts with a dot (.venv) is skipped already"
# ---- stories/s5-python/tasks/t2-python-steps/task.yaml
id: t2-python-steps
title: "The python row: restore and test as argv, no build step, and the row is switched to built"
kind: code
complexity: 5
dependsOn:
  - t1-python-detector
parallel: false
security: false
files:
  - shared/toolchains.json
  - src_mcp/core/Toolchain/ToolchainStacks.cs
  - src_mcp/tests/ThePythonStepsTests.cs
dod:
  - id: d1
    item: "red first; the row of python says built, has no build step and holds the two argv of the measure: sync with the lock file into the environment folder of the job, and pytest through uv without a sync and without the network"
  - id: d2
    item: "the sync installs what holds pytest: for pytest in a dependency group the restore argv names that group (--group <name>), for an extra it names the extra, for the project dependencies nothing is added; the test: a project with pytest only in a group that a plain sync does not install: the stored definition names the group, and the fixture run of it finds pytest"
  - id: d3
    item: "stored definitions for a uv workspace: of one member, and of the whole workspace, each with the member arguments of M2; the fixture run of the workspace proves that the tests of app import the package lib: a sync that leaves lib out fails the import, and the case of the test that does so is red"
  - id: d4
    item: "the interpreter is the one uv manages and the project asks for: both argv hold --python-preference only-managed and --no-python-downloads, and the unit holds the two names of s3 t1; a version that is not installed fails the RESTORE step with a sentence that names the version and the command the person runs to install it (uv python install); it is never the system Python and never a download; the test: a project that asks for a version that is not there"
  - id: d5
    item: "the environment folder is the job folder of s3: no .venv is made in the checkout, and a .venv that lies in the checkout is not used"
  - id: d6
    item: "the resolved definition of each golden tree of t1 is stored and compared; --validate-toolchain accepts the row and the definition of the python fixture"
  - id: d7
    item: "the system Python of the machine is never started by a check"
# ---- stories/s5-python/tasks/t3-python-failures/task.yaml
id: t3-python-failures
title: "The failure readers of python: a failed test, a collection error and a lock file that does not match"
kind: code
complexity: 5
dependsOn:
  - t2-python-steps
parallel: false
security: false
files:
  - src_mcp/core/Toolchain/PythonFailures.cs
  - src_mcp/core/Toolchain/FailureDigest.cs
  - src_mcp/tests/ThePythonFailureReaderTests.cs
dod:
  - id: d1
    item: "red first, on the recordings of s1: a failed pytest gives the test id, the file, the line and the first lines of the assert; a collection error is a row of its own; zero tests is its own result and is not green (pytest says so with its own exit code, and the count is read also on exit 0); a sync whose lock file does not match is a restore failure with the uv message; a missing managed interpreter has a reader of its own: the digest row names the version that is asked for and the command uv python install, read from the recording of s1 t2, and a test holds it"
  - id: d2
    item: "the limits, the control characters and the row for an output that no reader knows are the same as for rust (s4 t3)"
  - id: d3
    item: "the readers take the short summary of pytest and do not need a plugin or a report file"
```

## stories/s6-proof (story.yaml and its task files)

```yaml
# ---- stories/s6-proof/story.yaml
id: s6-proof
title: "Proof: each fixture repository goes from red to green in a real unit; php and java are still refused; the documents"
dependsOn:
  - s4-rust
  - s5-python
# ---- stories/s6-proof/tasks/t1-fixture-repos/task.yaml
id: t1-fixture-repos
title: "Two fixture repositories, each with one planted failing test, checked red and then green by the real check road"
kind: test
complexity: 5
dependsOn: []
parallel: false
security: false
files:
  - src_mcp/tests/fixtures/stacks/rust-fixture/README.md
  - src_mcp/tests/fixtures/stacks/python-fixture/README.md
  - src_mcp/tests/TheStackFixturesGoGreenTests.cs
dod:
  - id: d1
    item: "each fixture is a small repository in the test folder with a lock file and one dependency from the public registry, so that restore is real; the rust one is a workspace of two crates where app depends on lib, and its planted failure is a test of app that fails for a line in lib, so the repair in lib must run the tests of app; the python one is a uv workspace of two members where the tests of app import the package lib, and it keeps pytest in a group of its own"
  - id: d2
    item: "red: with the planted failure the check ends red and the digest names the test; green: with the one-line repair the check of the same job road ends green; both in a real unit with the boundary of s3"
  - id: d3
    item: "the test is skipped with a named reason where the unit or the toolchain is missing, and the skip is counted; it runs on this machine, and its output is quoted in the results file"
  - id: d4
    item: "a fixture never changes between the runs apart from the repair: the test compares the tree hashes"
# ---- stories/s6-proof/tasks/t2-epic-acceptance/task.yaml
id: t2-epic-acceptance
title: "The epic acceptance: a coder job on each fixture ends with a green checks report; the refused stacks are still refused; C# and Node are unchanged"
kind: measure
complexity: 4
dependsOn:
  - t1-fixture-repos
parallel: false
security: false
files:
  - v2/epoch-5/e3-more-adapters/RESULTS_e3_proof.md
dod:
  - id: d1
    item: "one coder role job on the rust fixture and one on the python fixture, each with a task that repairs the planted failure: the envelope of each holds a checks report that is green, with the steps of its stack"
  - id: d2
    item: "a php tree and a java tree are refused by name by the same binary; the file quotes the two sentences"
  - id: d3
    item: "the checks of this repository (C# and Node) by the same binary give the same step list as before the epic"
  - id: d4
    item: "the file records the times of restore, build and test of each fixture, cold and warm, and the cache sizes; it says which lines of the proof CI does not run and why"
  - id: d5
    item: "at most 4 paid coder jobs; the file counts them"
# ---- stories/s6-proof/tasks/t3-docs/task.yaml
id: t3-docs
title: "Docs: the two stacks, what a repository needs to be accepted, the boundary rows, and what moved later"
kind: docs
complexity: 3
dependsOn:
  - t2-epic-acceptance
parallel: false
security: false
files:
  - README.md
  - ARCHITECTURE.md
  - research/module_core.md
  - research/module_runners.md
  - research/module_tests.md
  - v2/architecture/server.md
dod:
  - id: d1
    item: "README.md lists the four built stacks, says what a Rust and a Python repository needs to be accepted (the lock files, pytest in the lock file, the toolchain on the machine) and quotes the refusal sentences"
  - id: d2
    item: "the module documents describe the stack table, the two detectors and the boundary rows; the diagrams render"
  - id: d3
    item: "server.md gets the section \"What epoch 5 E3 decided differently\": two stacks and not four, Python through uv only, no default test selection, and the list of what moved to later work"
  - id: d4
    item: "research/module_tests.md lists the new scenarios and says which of them need a real unit"
```

## From the epoch BUDGET.md: the 50 h fit of E3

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

**The hours of E3** (section 2; a lane is not story work plus the sum where stories run side by side):

| Epic | Stories (hours) | Story work | Tasks |
|---|---|---|---|
| [E3 rust and python](../e3-more-adapters/SPEC.md) | s1-measure 3.75 · s2-stack-table 6.25 · s3-boundary 7.25 · s4-rust 7.25 · s5-python 7.5 · s6-proof 4.5 | 36.5 | 17 |
| **Sum** | 21 stories | **139.0** | **59** |

| Epic | Plan gate | Security verify | Code gate | CI, 2 fix rounds | Full runs behind the lock | Merge | Sum | **Lane** |
|---|---|---|---|---|---|---|---|---|
| E3 | 1 | 1.5 | 2 | 2 | 2.25 | 0.75 | 9.5 | **35.0** |

**The lane of E3** (section 3; the order of the merges into main is E3, E1, E2, E4):

| Lane | Agents | How the hours run |
|---|---|---|
| E3 | 2 | plan gate 0–1 · A: s1 1–4.75 · B: s2 1–7.25 · s3 7.25–14.5 · A: s4 14.5–21.75, B: s5 14.5–22 · s6 22–26.5 · gates, CI, merge 26.5–35.0 |

**The next cut on E3** (section 5 has the four cuts of the epoch in their order; none changes a `doneWhen` line):

| # | Cut | Saves | What is said then |
|---|---|---|---|
| 4 | E3 s6 t2: the warm times of the proof (the second runs) | 0.25 h (E3) | the results name what was not measured |
