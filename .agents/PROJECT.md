# Project instructions — ConnectOtherAIs

Local rules live in `.agents/rules/common/`; [review-gate.md](rules/common/review-gate.md) governs how this product's own gate is called — a code round is fed the SCOPE as well as the diff, and the server refuses one without it. [vendor-routing.md](rules/common/vendor-routing.md) fixes which CLI each model runs on — a Claude model goes through the `claude` CLI and never through `agy` or `codex`, which is a rule because breaking it is invisible in the output and cost this project three cells of a measurement.

## What this repository is

**ConnectOtherAIs** — a multi-model review gate. The main AI (Claude Code or Codex) writes the plan and the
code; secondary vendor models (Codex, Gemini, DeepSeek via Codex's custom provider) review both, in
rounds, until the count of blocking+major findings after de-duplication drops under a threshold — or
a human is called. Three parts, each with its own release line (`mcp-v*`, `extension-v*`, `server-v*`):

| Part | Name | Role |
|---|---|---|
| `src_mcp` | `coai-mcp` (client id `coai`) | Native-AOT stdio MCP server: round state machine, CLI fan-out, finding normalisation, verdicts |
| `src_vs_code` | ConnectOtherAIs extension | settings UI, rounds view + log, human-escalation modal, "Install the MCP server…" button |
| `src_server` | `coai-server` (the **Team server**) | Optional, opt-in: an HTTP service a company deploys so reviewers run on one box behind Entra sign-in. Native-AOT binaries **and** a multi-arch image; its deploy is manual (`deploy/README.md`) |

The Team server is optional — nothing needs it — but it is a shipped product, not a sample, so a wire
field added on one side must be measured against the OLD other side before it ships.

**Session start:** read [ARCHITECTURE.md](../ARCHITECTURE.md) first, then the GitHub issue you are working.

## Commands

```bash
# Build everything
dotnet build dew_flow_connect_other_ais.slnx -c Debug -m:4

# Tests — ALWAYS the MTP executable, NEVER `dotnet test` (no VSTest host here; it aborts)
node scripts/low-priority.mjs ./src_mcp/tests/bin/Debug/net10.0/CoaiMcp.Tests.exe

# Extension (once src_vs_code exists)
cd src_vs_code && npm ci && npm test
```

## Non-negotiables inherited from the design

- **stdout carries JSON-RPC — on the PROTOCOL path.** The server's console logging goes to stderr;
  one stray stdout line while serving stdio is a protocol corruption that looks like a protocol bug.
  What is sanctioned is not a fixed list of two flags but a shape: a **one-shot CLI mode**, selected
  by `args[0]` before any transport is opened, that answers and exits and never speaks JSON-RPC at
  all. Those are `--help`, `--version`, `--log`, `--round-counts`, `--round-counts-merged`, `--gate-counts`, `--round-authors`, `--backfill-authors`, `--backup`, `--backup-status`, `--backup-restore`, `--findings`, `--findings-many`, `--ask-local`,
  `--ask-remote`, `--ask-api`, `--probe-api`, `--providers`, `--bugs-json`, `--normalize`, `--outline`, `--collect-bugs`, `--pairs-json`,
  `--pairs-keep`, `--pairs-decide`, `--real-method`, `--file-at`, `--tree-at`, `--trees`, `--tree-remove`, `--upload-pairs`, `--requeue-refused`, `--close-consult`, `--consultants`, `--check-consultant`, `--features`, `--check-model`, `--ask-acp`, `--kimi-clear-marker`, `--host-facts`, `--band-json`, `--prompts-json`, `--commands-json`, `--plan-report`, `--plan-tree`, `--roles`, `--conventions-path`, `--validate-work`, `--role-run`, `--role-delta`, `--keys`, `--validate-toolchain`, `--setup-clients`, `--install`, `--agy-hook`, `--ask-hook`, `--migrate-v2`, `--gates-json`, `--gate-choose`, `--gate-choose-images`, `--gate-page`, `--gate-draw`, `--manual-tests-json`, `--manual-tests-answer` and `--manual-tests-image`,
  and their stdout is their entire interface — `--log` has been read from stdout by
  the panel since the rounds-log page shipped (`roundsDbRead.ts`), `--findings` since the log
  stopped carrying every round's findings in that list (2026-09-09), and `--findings-many` since a
  bulk export stopped being one spawn per round (2026-09-14). That last one is a MODE rather than a
  flag on `--findings` deliberately: a server too old for it must exit **64** so the extension can
  fall back, and a flag on an existing mode would have been accepted and answered **69** — "no such
  round" — which an export would have written down as five hundred clean rounds. The other half of
  that rule: **a binary that KNOWS a one-shot mode must never exit 64**, whatever is wrong with the
  request. `--findings-many` answers a keys file it cannot read with **65 (EX_DATAERR)**, because a
  request fault that presented as an old binary would send the client down the fallback and hide the
  fault behind a successful-looking export. Reviewers read this list literally, and have
  been right to (2026-09-07, 2026-09-15).
  **`--claude-folder` is how a caller outside this side names the data folder** (issues #1217, #1256): the gate modes, `--log --paged`,
  `--findings` and `--findings-many` then read the folder that Claude Code's server uses here (its `coai` entry, then the environment,
  then the default folder), and the answer names it (`dataDir`, or `store` of the log). A read after the log carries `--store <id>`, and a
  folder that is another one by then is **75** before anything is read. 74 is a folder that cannot be known or is not there.
  For the three round modes `--given-folder` in place of it gives the same answer for the folder of the caller's own environment; the gate
  modes do not know it.
  `--log --paged` also takes `--calls-work <key>` and `--calls-step <step>` (issue #1266): they choose the calls its `consultStats` lists, never the counts;
  a flag without its value is **65**, a key the period does not have is an empty list.
  **Adding a one-shot mode means adding it here — in THIS file.** Inside `ServeAsync`
  the rule is unchanged and absolute.

  The rule names **64 and only 64**: a mode whose ARGUMENTS are wrong answers another non-zero
  code (`--upload-pairs` answers 65 for a missing `--server`), because 64 means *never heard of
  that mode* and is how a caller detects an old binary. A 2026-09-16 round read it as banning all
  non-zero codes, and as binding only `coai-mcp`; neither is what it says. It binds **every**
  binary here — that round found `coai-bugs` answering 64 for a missing `--id`, which is the
  defect the rule exists to prevent.

- **Who adds a stage or a tool that a person should see adds its stop to `shared/gate-map.json`** (issue #1274): its tools, its place in Settings and in
  the log, and how `--gate-counts` counts it. Then write the ways by running the tests of `TheMapOfTheGatesIsTheMachineTests` with
  `COAI_WRITE_GATE_MAP=1`, and run `node src_vs_code/scripts/generate-gate-map.mjs`. Give the stop its words in `gateMapWords.ts` and its height in
  `gateMapPage.ts` (neither compiles without), and draw its box and its ways there: `theMapOfTheGates.test.ts` fails on a stop or a way that is not drawn.

- **`coai-bugs` one-shot modes**, same shape, chosen before Kestrel is built: `--issue-key`
  (prints the key once, stores only its hash), `--revoke --id`, `--promote --entry`,
  `--waiting [--limit n] [--skip n]`. Without them a deployment is an empty key table and a
  quarantine nothing leaves. Configured by environment only: `COAI_BUGS_SECRET` (required; 78
  without it), `COAI_BUGS_DATA`, `COAI_BUGS_KEYWORDS`, `COAI_BUGS_RATE_PER_MINUTE` (per KEY, never
  per address) and `COAI_BUGS_ADMIN_RATE_PER_MINUTE` (per ADMINISTRATOR) — both `0` off, 78 past
  `1000`, unset `10` and `120`; `COAI_BUGS_ADMIN_KEYS` (**base64 of a list starting
  `# coai-bugs-admin-keys v1`**; `#` lines ignored, else exit 78. **Absent is legitimate**: 401 to
  every `/admin/*`, and only the startup log says so); the client’s key is `COAI_BUGS_KEY` or
  `--key-file`, **never** `--key`. Details: `deploy/bugs/README.md`.
- **`coai-bugs` has an admin API, and its refusals are deliberately uninformative.** `/admin/keys`,
  `/admin/audit` and `/admin/active` behind a bearer admin key; an absent variable and a wrong
  credential answer identically so the surface is not an oracle for whether administration is
  enabled. Paging is **keyset** (`?limit&before`, `nextBefore` doubles as "there is more") because an
  offset is not insert-stable; an illegal `limit` is a 400 naming what was legal and **`limit=0` is
  refused rather than meaning everything**. Only the single successful issuance ever carries a key.
  **Removing an admin key takes a successful redeploy** — the set is immutable for the process's
  lifetime, which is what makes an administrator's own upload safe without an in-force re-check. A
  `nextBefore` is an **opaque token** a client passes back verbatim, never composes. And a line in
  `COAI_BUGS_ADMIN_KEYS` that is also an issued contributor key makes the server **exit 78**: one
  string cannot be both, or revoking the key would GRANT administration.
- **A webview page is tested by RUNNING it.** A page is assembled as a template literal and
  handed to VS Code as text, so a substring assertion over that text cannot see a control wired to
  the wrong branch — the string contains everything it was supposed to contain. This repository has
  hit that twice: `roundsLog.ts`'s tick-box and Export branches each need an early `return` or the
  control also opens the row it sits in, and no source assertion can see a missing `return`.
  `bundledPage.test.ts` bundles the page, runs its script against a DOM shim and asserts on the
  result. **A new behavioural assertion over page source text is refused** (operator ruling,
  2026-09-14).
  Source assertions stay legitimate where there is no program to run — a nonce, a CSP header, a
  value appearing escaped. And executing is not sufficient on its own: ask what the assertion would
  SEE if the behaviour were deleted, because this rule's own first tests stayed green when it was.
- **Reviewers are read-only and never start in the reviewed branch's own tree.** The server reads from one worktree per round,
  pinned to a SHA, outside the repository, pruned on `open`, removed in `finally`. A reviewer gets an empty folder, or — in the
  full mode and at the gates — a copy of the committed files without the files that configure an AI CLI (issue #1201).
- **A REVIEW tree (`--tree-at`) is a person's, under its own root and `coai-review-` prefix:
  `PruneOursAsync` deletes by prefix on every `open`, and its cap refuses rather than evicts.**
- **No secret ever reaches argv or a log line.** Vendor keys come from one CredsForDevs `config`
  entry, read once at startup: `creds config -`, key on stdin.
- **Logging**: coloured ANSI console (stderr in
  stdio mode) + one file per run under `logs/{yyyy-MM-dd}/`, everything UTC.
- **One source of the gate rules.** `shared/gate-rules/` holds the text of the gate snippet the extension hands to other
  repositories; `src_vs_code/scripts/prepare-gate.mjs` generates the snippet modules from it.
