# Spec — epoch 5, E3 "rust and python adapters (php and java stay refused by name)"

> Status: **plan only, nothing built, 2026-12-13. Not approved. No plan gate was run yet: the lead runs it.** This spec is written for the scope "Rust and Python" and so changes the doneWhen line of the stub: that needs the owner's yes (question 1 of [BUDGET.md](../BUDGET.md)). Not started: hour 0 is the first code of epoch 5, after epoch 4 E2 closes.
> Scope: `src_mcp/core/Toolchain`, `src_mcp/runners/Toolchain`, `shared/toolchains.json`, test fixtures. No file of `src_vs_code` changes.
> Written by the planner from `v2/` and the code at main `62f7dc2c`, read-only.
> Parent plan: [PLAN.md](../../PLAN.md); budget and the owner questions: [BUDGET.md](../BUDGET.md); architecture: [server.md](../../architecture/server.md) §10; the model: [epoch 3 E4](../../epoch-3/e4-adapters-coder-hardening/SPEC.md).
> Stories and tasks: the YAML tree under `stories/` (6 stories, 17 tasks, complexity sum 83, no task above complexity 7).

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

The other stories read the table "the product may rely on" at the end of that file. Nothing is built on a guess.

## B. The stack table (story 2)

One static table, keyed by the adapter id of `shared/toolchains.json`:

| Member of a row | dotnet | node | rust | python |
|---|---|---|---|---|
| Detector | `DotnetDetector` | `NodeDetector` | `RustDetector` | `PythonDetector` |
| Requires beside the manifest | — | a lock file (as today) | `Cargo.lock` | `uv.lock`, pytest in it |
| Steps | restore, build, test | restore, build, test | restore, build, test | restore, test |
| Failure readers | MSBuild, VSTest, MTP | npm, tsc, jest, vitest, node test | rustc, cargo test | uv, pytest |
| Skipped folders (today one shared list, and every folder whose name starts with a dot) | `bin`, `obj` | `node_modules` | adds `target` | adds `__pycache__` |
| Boundary row (story 3) | none new | none new | toolchain binds, two job folders | uv and interpreter binds, two job folders |

Rules: static functions and data, no interface with one implementation, no reflection. A data row without a table row
(or the other way) fails a test. A refused stack is a first-class case of the golden trees: `composer.json`, `pom.xml`,
`build.gradle.kts`, and a tree that mixes a built stack with a refused one (refused as a whole, like today).

## C. Rust (story 4)

- **Detect**: `Cargo.toml` is read as text by a small reader (package name, workspace members and exclude). No TOML
  package is added and cargo is not started. A workspace root needs `Cargo.lock`; without it the tree is refused and
  the sentence names `cargo generate-lockfile`.
- **Steps** (fixed argv; a package name is one item): `cargo fetch --locked` with the network; `cargo build --locked
  --offline`; `cargo test --locked --offline`, for one package or for the workspace.
- **Read**: a compile error (file, line, message), a failed test (name, first lines), zero tests (its own result, not
  green), a fetch that cannot resolve (a restore failure).
- **A build script (`build.rs`) and a proc macro run code of the repository and of its dependencies at build time.**
  That is the same trust as an npm script or an MSBuild target today: it runs inside the unit, without the network and
  without the home. The detector names a build script as a note in the answer.

## D. Python (story 5)

- **Detect**: `pyproject.toml` with `uv.lock`. A uv workspace is read from the text. The lock file must name pytest.
- **Steps**: `uv sync --locked` with the network, into the environment folder **of the job** (never a `.venv` in the
  checkout, and one that lies there is not used); `uv run --no-sync pytest` without the network. No build step.
- **The interpreter** is the one uv manages and the lock file asks for. One that is not installed is a restore failure
  that names the version. The system Python is never started by a check.
- **Read**: a failed test (id, file, line, the assert), a collection error, zero tests, a lock file that does not match.

## E. The boundary (story 3) and the security judgement

The judgement that the security verify of this epic must confirm, line by line (each has a witness test, s3 t2):

1. A rust check binds read-only **only** the toolchain folders of the measure; a python check only the uv binary and
   the interpreter folder. Never the cargo home, the uv data folder or the home.
2. The login files (the cargo credentials file, the uv and pip configuration files) are not readable in the unit.
3. The registry cache, the target folder, the uv cache and the environment are folders of the job. Two jobs never
   share one. The checkout is never a cache.
4. The environment gets only the measured names, and every value is a path that coai made.
5. Only restore has the network. Build and test run with the offline switches and cannot open a connection.
6. A bind source that is a link, or that resolves outside the measured folder, is refused before the unit starts.
7. A dotnet or node check gets none of the new binds and names (a recording made before the change proves it).

## F. Growth and interruption

| Thing | Size | Kept | Removed by |
|---|---|---|---|
| The registry cache and target folder of a rust job | measured in s1 (a fixture, and the largest Rust repository of this machine) | with the job | the role job retention that removes the NuGet and npm folders today |
| The uv cache and the environment of a python job | measured in s1 | with the job | the same |
| Recorded console output (fixtures) | below 200 KiB together | in the repository | — |

The retention row names the count of kept jobs and the sum in GiB at most (s3 t3). A killed check leaves its folders
to the same retention, like a killed dotnet check today.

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
**smaller**, so they need the owner's yes. With a no, the stub lines come back and this epic is planned again for four
stacks (about 52 hours of story work; it does not fit the epoch with a reserve).
