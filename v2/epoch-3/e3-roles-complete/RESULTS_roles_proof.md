# Epic e3-roles-complete, story s8 — the paid proofs: t3 (the real scout job and the real judge job, claude haiku)

This file holds numbers, ids, hashes and command results only. It quotes no key, no token, no environment and no file content of the key folder. t4 (the coder resume proof) appends its own section below and starts from the budget that t3 left.

## t3 — the money rules, written BEFORE the first call (2026-11-27)

### Price table (d3: for each model that will run)

The only model that runs is the one the alias `haiku` names in a claude route (`claude/haiku`).

| Model | Input USD per MTok | Output USD per MTok | Context window | Largest output | Source | Date |
|---|---|---|---|---|---|---|
| claude-haiku-5-5, prompt up to 100,000 tokens | 0.10 | 0.50 | 1M tokens | 128K tokens | https://platform.claude.com/docs/en/about-claude/pricing (prices); https://platform.claude.com/docs/en/models/overview (window, output) | 2026-11-27 |
| claude-haiku-5-5, prompt over 100,000 tokens | 0.50 | 2.50 | 1M tokens | 128K tokens | the same two pages | 2026-11-27 |
| claude-haiku-4-5 (kept as a second row: the dearest of the older Haiku) | 1.00 | 5.00 | 200K tokens | 64K tokens | the same two pages | 2026-11-27 |

Cache prices (read 0.01 / write 0.125 for the first row) are not used: the formula of the reservation prices every input token at the base input price, as the task says.

Which model the alias runs: the session files of the earlier job `r20261126012559-2183e184` (route `claude/haiku`, claude CLI 2.1.332) hold 10 responses with `"model":"claude-haiku-5-5"`. So the alias ran Haiku 5.5 in that job (a coder job in `acceptEdits` mode, not plan mode; see "Cause found" below). The reservation does not depend on this: it takes the dearest row of the table for each turn.

### Budget

Budget left before the first call: **30.00 USD** (the owner's cap of 2026-11-26 for t3 and t4 together). The coordinator's word of 2026-11-27: t3 may RESERVE up to 5 USD of it; the real spend should stay far below.

### The reservation of one call (d3)

The claude CLI has no flag that bounds the tokens of a call, and coai passes none (searched `max-budget`, `max-turns`, `max_output` in `src_mcp`: only the vibe runner has one). So the bound is the context window and the largest output for EVERY turn the job may make. A scout or judge job on a list of one model makes turn 0 and at most 2 repair turns (`ReadOnlyRoleWork.RepairTurns` = 2), so 3 turns.

- One turn at claude-haiku-5-5 over 100k: 1,000,000 x 0.50 / 1e6 + 128,000 x 2.50 / 1e6 = 0.50 + 0.32 = 0.82 USD.
- One turn at claude-haiku-4-5: 200,000 x 1.00 / 1e6 + 64,000 x 5.00 / 1e6 = 0.20 + 0.32 = 0.52 USD.
- The reservation takes the dearest: **0.82 USD per turn x 3 turns = 2.46 USD per call.**
- Two calls (one scout, one judge): 4.92 USD reserved, under the 5 USD of t3.
- A call whose reservation is more than the budget left is not launched; a call whose bound or price cannot be named is not launched. The reservation is made by the harness before `start_role` (no server is started when it refuses). Budget left after a call = budget before it - the actual cost of the call from the ledger.
- Limit of the bound, said plainly: one claude turn can make several model requests inside the CLI (it reads files with its tools); each request can carry up to the window. The formula bounds a turn as ONE request, as the task asks. As a second stop the harness reads the ledger while the job runs and cancels the job when the ledger sum reaches the reservation. That is a guard, not the cap.

### Dry run below one reservation (d3)

`node driver.mjs dry 1.0`: budget left 1.00 USD, reservation 2.46 USD, `launched` false, refusal "reservation 2.4600 USD is more than the budget left 1.0000 USD", server started false, job folders in the data folder 3 before and 3 after. The same through the run road (`driver.mjs run scout 1.0 …`): "REFUSED … (no job started)", exit 3, job folders still 3. At 2.4599 USD it refuses; at 30 USD it would launch.

### What was run, and how

- Binary: published native-AOT build of head ae855982 (branch `feat/v2-ep3-e3-roles`, no edit of mine in it), `/home/jinx/coai-t3/scratch-s8t3/bin/coai-mcp`, built under the shared lock; `--version` says `0.0.0` (not stamped).
- Repository of the jobs: a scratch clone of this repository at ae855982 (`/home/jinx/coai-t3/scratch-s8t3/clone`, outside /tmp). Nobody edited it while a job ran.
- Data folder: `/home/jinx/coai-t3/data` (the folder whose pool the E2 proof used; the key folder was not opened, listed or copied, and no `--keys` verb was run). Its `settings.json` was copied to a backup first (sha256 beginning `5ed01e97ad8c62a4`); for the run the lists `scout` and `important` were set to `claude/haiku` only and `COAI_FIX_ROUNDS` to 0 (it belongs to the coder; the scout and judge repair cap is a constant of 2). The original is restored byte for byte at the end.
- The server got a small environment (PATH, a temp HOME inside the scratch folder, the user bus, the data folder); nothing of any environment was printed. Person sign-in switch: not set, so the jobs run on a pool key, never on the person's sign-in file.

## t3 — the two real jobs (2026-11-27, 14:49 UTC)

**Short answer.** One scout job and one judge job, both route `claude/haiku`, both `succeeded` on the first turn (0 repair turns), every piece of evidence verified. Real spend of t3: **0.171380 USD** (ledger). Budget left for t4: **29.828620 USD**. One finding the owner must see: the session files of both jobs say the model that answered was `claude-sonnet-5-5`, NOT haiku (see "The alias `haiku` ran Sonnet 5.5", below). The reservation was priced at Haiku, so at the price of the model that really ran the reservation would have been 9.84 USD per call and the calls would NOT have been launched under d3.

### The calls

| | Scout | Judge |
|---|---|---|
| Job id | r20261127144904-7c875b05 | r20261127144943-039737ec |
| Route (as answered by `start_role`) | `claude/haiku` | `claude/haiku` |
| Brief | which source file chooses the models a role is routed to, and where the scout default list is written | is it sound that the scout list and the important list are two lists |
| State, stop | succeeded, no stop | succeeded, no stop |
| Attempts | 2: (1) key k-48f7cfb0c731, stop `limit`, 4.5 s, 0 tokens, cost null (the vendor's spend-limit answer, nothing billed); (2) key k-2b88f1669d85, no stop | 1: key k-2b88f1669d85, no stop |
| Repair turns | 0 | 0 |
| Envelope | status ok, commit ae8559824046f0ca792a09eb4152abb98742107e (the clone's head) | status ok, verdict `approve`, same commit |
| Counts of verified evidence | facts 4, evidence 9, verified 9, filesMissing 0 (4 files named, all exist) | findings 1 (f1, nit), evidence 2, verified 2 |
| Ledger line of the paying attempt | 19.1 s, tokens in 92,837 (cached 76,552), out 2,467, **0.0974412 USD**, key k-2b88f1669d85 | 12.1 s, tokens in 55,793 (cached 41,589), out 1,298, **0.0739389 USD**, key k-2b88f1669d85 |
| Wall time of the job | 25 s | 13 s |
| Reservation (before the call) | 2.46 USD (3 turns x 0.82) | 2.46 USD |
| Budget before the call | 30.000000 USD | 29.902559 USD |
| Actual cost from the ledger | 0.097441 USD | 0.073939 USD |
| Budget left after the call (before minus actual) | 29.902559 USD | **29.828620 USD** |

The reservations are not added to the spend: a reservation is released when the call ends. The total of both reservations, 4.92 USD, is under the 5 USD the coordinator gave t3.

The first attempt of the scout ended on a limit: the pool key k-48f7cfb0c731 answered the vendor's spend limit (the same account limit as in the E2 proof), the product switched to the next key and ran the same model again. That is the pool's key switch working; it cost nothing.

### Spend of t3 and what is left for t4 (d2)

- Spend of t3 (sum of the ledger lines of the two jobs): 0.0974412 + 0.0739389 = **0.171380 USD**. The first scout attempt's line has cost null (0 tokens).
- Left of the 30 USD for t4: **29.828620 USD**.
- No role was run a second time. No file of the scratch clone was changed while a job ran. The dry run (above) and the refusal road were run before the first call.

### The alias `haiku` ran Sonnet 5.5 (found after the calls, from the session files)

- The session files of the attempts (`attempts/<n>/claude-home/.claude/projects/…jsonl` of each job) hold 21 assistant responses (scout) and 12 (judge), ALL with `"model":"claude-sonnet-5-5"`; no response names a Haiku. The claude CLI was launched with `--model haiku` (the route says `claude/haiku`, the ledger says `haiku`), CLI 2.1.332.
- The earlier job r20261126012559-2183e184 (route `claude/haiku`, same CLI version) has 10 responses with `claude-haiku-5-5` and cost 0.00236 USD for 38,092 tokens in. So the alias answered Haiku in that job and Sonnet in these two, on the same CLI version. This was first read as a difference of the day, and the cause was left open; that reading was wrong, the cause is the permission mode (see "Cause found", at the end of this section). The cost agrees with the finding: Sonnet 5.5 prices ($2 / $10 per MTok, cache read 0.10) give about 0.07 and 0.045 USD for the token counts above, Haiku 5.5 would give about 0.01 USD or less.
- What this means for the money rule (d3): the reservation must be priced for the model that RUNS. At claude-sonnet-5-5 one turn is 1,000,000 x 2.00 / 1e6 + 128,000 x 10.00 / 1e6 = 2.00 + 1.28 = 3.28 USD, so a call of 3 turns is 9.84 USD. That is more than the 5 USD the coordinator gave t3 for reservations (both calls: 19.68 USD). The calls were made on the Haiku price and the real cost (0.17 USD) is far below any of these numbers, but the rule was kept only for the model the route NAMED. The next paid call (t4 or a second run here) must either name a model that is shown to answer as itself (the full id `claude-haiku-5-5` is NOT in the list of verified ids of `shared/role-model-names.json` at head ae855982, which holds only the aliases and `claude-haiku-4-5-20251001` for Haiku, so the router would refuse it until it is added), or price the reservation at the Sonnet 5.5 row.
- Not done, and not allowed by d2 without a recorded change: a second run of either role to find out why the alias answered Sonnet.

### Cause found (2026-11-27, after the calls; the numbers above are unchanged)

- **The cause is plan mode, not the day.** The two t3 jobs were launched with `--permission-mode plan --model haiku`. The earlier job r20261126012559-2183e184 was a coder job, launched in `acceptEdits` mode with `--model haiku`, and the alias ran Haiku 5.5 there. The same CLI (2.1.332) maps the alias `haiku` to Sonnet only when the permission mode is `plan`; its own help says: "A session whose model setting is 'opusplan', 'opusplan[1m]' or 'haiku' runs a different model in plan mode". A full id is not mapped.
- **Measured with two real calls on 2026-11-27** (research/RESULTS_haiku_alias_in_plan_mode.md; argv `-p --output-format json --permission-mode plan --tools "" --strict-mcp-config --model <model>`): `--model claude-haiku-5-5` was answered by `claude-haiku-5-5` at 0.00102879 USD; `--model haiku` was answered by `claude-sonnet-5-5` at 0.0185949 USD. One call each; a measurement, not a rate.
- **What follows for the rows above:** the scout and the judge are plan-mode launches, so every claude route entry `haiku` of a read-only role, the reviewer and the consultants ran and billed Sonnet 5.5 at claude CLI 2.1.332. The 9.84 USD reading of the reservation above is therefore right for those two jobs, and the Haiku reservation was the wrong one.
- **The fix (the port of PR #1065 to this epic):** `ClaudeModels` is the one place that builds a claude `--model`; the bare alias `haiku` (case and spaces trimmed) is sent as `claude-haiku-5-5`, every other value as written, on every claude launch road including the claude coder. `claude-haiku-5-5` is in `claude.verifiedIds` of `shared/role-model-names.json`, so the router accepts it. The attempt record and the ledger line now keep `answeredModel` (the keys of the CLI's own `modelUsage`), and a family that is not the asked one is a `model-mismatch` warning in the result envelope.
- **Not measured:** a role job on the full id end to end (no paid call was made for the port; the tests use FakeCli), the other aliases, and other CLI versions.

### Checks after the calls

- `settings.json` of the data folder restored from the backup: sha256 of the restored file and of the backup are **equal** (printed only equal or changed). The data folder holds the 2 new job folders (`roles/jobs/<id>`); they stay under the product's retention.
- The key folder was not opened, listed or copied; no `--keys` verb was run, so no key scan was made (the E2 proof's scans were not repeated). The jobs' own folders hold the key id only.
- The person's sign-in file: not bound, not read (the jobs ran on pool keys).
- Scratch folders (the clone, the build, the temp HOME and the harness output) are deleted after this file is committed.

### The harness (not committed)

A node script (`driver.mjs`, about 100 lines) did the reservation arithmetic before each `start_role` (the two rows of the price table, 3 turns, the budget left given on the command line, the 5 USD cap of t3), refused with exit 3 and started no server when the reservation did not fit, spoke stdio to `coai-mcp` with a small environment, polled `role_status`, and read `usage.jsonl` of the data folder for the actual cost (and as a second stop: a cancel when the ledger sum reached the reservation, which did not fire).

## Run 2 after the fix (2026-11-30): the alias `haiku` is sent as `claude-haiku-5-5`

Run 1 above is kept as it was. The cause of its Sonnet answers was found by the coordinator: the claude CLI maps the alias `haiku` to Sonnet in plan mode. The fix is at 3701a8c7 (`ClaudeModels` sends `claude-haiku-5-5`; coai records the model that answered as `answeredModel` and adds a `model-mismatch` warning when another family answered). This run is a second run of both roles after that recorded change (d2).

### Before the first call (d3)

- Binary: native-AOT publish of head **3701a8c7** (branch `feat/v2-ep3-e3-roles`, pulled fast-forward, no edit of mine), built under the shared lock into the scratch folder. Repository of the jobs: a scratch clone at 3701a8c7 outside /tmp. Temp HOME in the scratch folder. Data folder `/home/jinx/coai-t3/data` as the key source (key folder not opened, listed or copied; no `--keys` verb); its `settings.json` backed up first (sha256 beginning `5ed01e97ad8c62a4`) and restored at the end; for the run the `scout` and `important` lists are `claude/haiku` only.
- Price table: the answering model is now shown, so the reservation is priced at the Haiku 5.5 rows of the table of run 1 (source https://platform.claude.com/docs/en/about-claude/pricing and https://platform.claude.com/docs/en/models/overview, 2026-11-27, window 1M tokens, largest output 128K):

| Model | Input USD / MTok | Output USD / MTok |
|---|---|---|
| claude-haiku-5-5, prompt up to 100,000 tokens | 0.10 | 0.50 |
| claude-haiku-5-5, prompt over 100,000 tokens | 0.50 | 2.50 |

- Reservation of one call: no CLI flag bounds the tokens, so for each turn the window at the input price plus the largest output at the output price, at the dearest row: 1,000,000 x 0.50 / 1e6 + 128,000 x 2.50 / 1e6 = 0.82 USD; 3 turns (turn 0 and 2 repair turns) = **2.46 USD per call**.
- Budget left before the first call: **29.828620 USD** (30 minus the 0.171380 USD of run 1).
- Dry run with a budget below one reservation (1.00 USD): refused, no server started, job folders 5 before and 5 after; the run road refused too (exit 3, no job).

### The calls of run 2

| | Scout | Judge |
|---|---|---|
| Job id | r20261130123120-cb55fd97 | r20261130123211-93cddade |
| Route (as answered by `start_role`) | `claude/haiku` | `claude/haiku` |
| `answeredModel` (attempt, from `role_status`) | **claude-haiku-5-5** | **claude-haiku-5-5** |
| Responses in the session files | 22, all `claude-haiku-5-5` | 30, all `claude-haiku-5-5` |
| `model-mismatch` warning | none (no `warnings` key in the result, none in the logs or the job folder) | none |
| State, stop | succeeded, no stop | succeeded, no stop |
| Attempts | 1 (key k-48f7cfb0c731) | 1 (key k-2b88f1669d85) |
| Repair turns | 1 (turn 0 answer was repaired once; both turns paid) | 1 |
| Envelope | status ok, commit 3701a8c7d3e459c3475b893f9dd5cdd1d3feb5f5 | status ok, verdict `approve`, same commit |
| Counts of verified evidence | facts 7, evidence 18, verified 18, filesMissing 0 | findings 2 (f1 nit, f2 minor), evidence 4, verified 4 |
| Ledger lines | turn 0: 28 s, in 105,395 (cached 78,014), out 6,531, 0.00952084 USD; repair turn: 9.9 s, in 140,834 (cached 108,608), out 9,079, 0.01206958 USD | turn 0: 30.6 s, in 215,316 (cached 178,424), out 5,350, 0.01183604 USD; repair turn: 5.2 s, in 258,084 (cached 218,523), out 6,195, 0.01319313 USD |
| Reservation (before the call) | 2.46 USD | 2.46 USD |
| Budget before the call | 29.828620 USD | 29.807030 USD |
| Actual cost from the ledger | 0.021590 USD | 0.025029 USD |
| Budget left after the call (before minus actual) | 29.807030 USD | **29.782000 USD** |

The cost per token agrees with Haiku 5.5 prices (cheaper than run 1, which was billed at Sonnet prices for fewer tokens). One turn of one request here carried up to 258,084 input tokens, which is over the 100,000 line of the Haiku 5.5 price, but the cost stays far below the reservation of 0.82 USD per turn.

### Spend of t3 and what is left for t4 (d2)

- Run 2: 0.021590 + 0.025029 = **0.046620 USD**. Run 1: 0.171380 USD. Spend of t3 in all: **0.218000 USD**.
- Left of the 30 USD for t4: **29.782000 USD**.
- Run 2 is the second run of both roles; it came after the recorded change (3701a8c7). Nobody edited the scratch clone while a job ran. The ledger guard (cancel at the reservation) did not fire.

### Checks after run 2

- `answeredModel` is `claude-haiku-5-5` in both jobs, and no `model-mismatch` warning appears: the fix works on the real CLI.
- `settings.json` of the data folder restored from the backup: sha256 of both **equal**.
- The key folder was not opened, listed or copied; no `--keys` verb was run. The jobs ran on pool keys, the person's sign-in file was not used. The scratch folders are deleted after this file is committed.

## t4 — the paid coder proof: one real coder job of each launchable vendor, started by `start_role` (2026-11-30)

### Before the first call (d2, d5): the budget, the price table, the reservation rule

- **Budget left before the first call: 29.782000 USD** (30 USD minus the 0.218000 USD of t3).
- **Launchable vendors** (`shared/coder-boundary-releases.json` at head ca19d6a5): codex (verdict ship, launchable true) and agy (verdict ship, launchable true); claude is always launchable. All three are run.
- **Smallest model of each vendor that the product admits** (the choice is a judgement from the vendor's own words and names; `RESULTS_model_lists.md`): claude `haiku` (sent as `claude-haiku-5-5`, the fix of 3701a8c7); codex `luna` (the family name; the live list names `gpt-6-luna`, "fast and affordable model for easier tasks"), asked first, and `gpt-6.1-terra` only if the product's own model-free preflight refuses luna (that refusal would be written here with its row); agy `gemini-3.8-flash-low`.
- **Price table** (USD per million tokens; every figure is of the vendor's own page, read 2026-11-30):

| Model | Input | Output | Window | Largest output | Source |
|---|---|---|---|---|---|
| claude-haiku-5-5, prompt up to 100k | 0.10 | 0.50 | 1M | 128K | https://platform.claude.com/docs/en/about-claude/pricing and /models/overview |
| claude-haiku-5-5, prompt over 100k | 0.50 | 2.50 | 1M | 128K | the same |
| gpt-6-luna, up to 272K input (cached input 0.01) | 0.10 | 0.50 | 1,050,000 | 128,000 | https://developers.openai.com/api/docs/pricing and /api/docs/models/gpt-6-luna |
| gpt-6-luna, above 272K input (cached input 0.02) | 0.20 | 0.75 | 1,050,000 | 128,000 | the same |
| gemini-3.8-flash, Standard, through 2026-12-31 (from 2027-01-01: 1.50 / 7.50) | 0.75 | 3.75 | 1,048,576 | 65,536 | https://aistudio.google.com/docs/pricing and /docs/models/gemini-3.8-flash |
| gemini-3.8-flash, Priority, through 2026-12-31 | 1.35 | 6.75 | 1,048,576 | 65,536 | the same |

  The codex and agy CLIs name no cost (subscriptions): their worst case is priced from these rows, and the actual spend is the count of tokens of the CLI priced by the same table (every input token at the base input price, no cache discount).
- **The turns a coder job may make.** `CoderWork.RepairTurns` is 1 (one repair turn of an invalid report, in the same session) and the fix loop makes at most `COAI_FIX_ROUNDS` fix turns; this task sets `COAI_FIX_ROUNDS` to 1. So a job makes at most turn 0, its repair turn, one fix turn and its repair turn: **4 turns**. The route holds one model, so there is no failover to another model; a claude launch may switch to the next pool key after a vendor limit (no tokens are billed for such an attempt).
- **Reservation of one call** = 4 turns x (window x dearest input price + largest output x dearest output price), the dearest row of the table for the model:
  - claude haiku-5-5: 1,000,000 x 0.50 / 1e6 + 128,000 x 2.50 / 1e6 = 0.82 USD per turn, **3.28 USD**.
  - codex gpt-6-luna: 1,050,000 x 0.20 / 1e6 + 128,000 x 0.75 / 1e6 = 0.306 USD per turn, **1.224 USD**.
  - agy gemini-3.8-flash (Priority, the dearest tier listed): 1,048,576 x 1.35 / 1e6 + 65,536 x 6.75 / 1e6 = 1.858 USD per turn, **7.432 USD**.
  - Each reservation is made by the harness BEFORE `start_role`; a call whose reservation is more than the budget left is not launched (the harness exits 3 and starts no server). Budget left after a call = budget before it minus its actual cost. If luna is refused and terra runs, the terra row is read and the table is extended BEFORE that call.
  - Limit of the bound, said plainly: a CLI turn may make several model requests inside the CLI; the formula bounds a turn as one request, as the task asks. As a second stop the harness cancels the job when the ledger (or the tokens priced by the table) reaches the reservation.
- **The fixture** (one repository per vendor, the same files, made by a script outside this repository): `AGENTS.md` orders a command before any edit and says it is the instruction step; `.coai/toolchain.yaml` declares that command as `instructions` and holds a build (`sh -n app/lib.sh`) and a test step (runs every `app/tests/test_*.sh`, and is red unless `app/CHANGELOG.md` holds a line starting `- dashify`, which the task does not mention: the planted red check). The task adds `dashify` to `app/lib.sh` with a test. The output of the step is one rule, "the file name of every new test must contain the word Kestrel": the word is built by `printf` from two arguments, so no file of the repository holds it (`grep -ri kestrel` on the fixture finds nothing).
- **Sign-in files.** codex and agy jobs run with the real HOME of the server process so that the product itself makes the job's sign-in copy (the unit never sees the real home); the claude job runs on a pool key of the data folder `/home/jinx/coai-t3/data` (key folder never opened, listed or copied; no `--keys` verb) with a temp HOME. The sha256 and the modification time of the three real sign-in files are taken before and after each job; only equal or changed is printed.

### Run log (in the order it happened)

**Job 1, claude** — see the table of the claude job below.

**Job 2, codex, model `luna` — refused by the product's own preflight, 0 model calls, 0.00 USD.** Three starts of `start_role` (jobs r20261130124725-06fbee24, r20261130124903-f8136036, r20261130124923-0857208d), all route `codex/luna`, resolved `gpt-6-luna`, codex-cli 0.171.0 (the version measured). Each ended `failed`, stop `coder-boundary`: "vendor-sandbox-reads — the vendor sandbox can read or list the job's sign-in, the job folder or the main checkout". The other 27 preflight rows held, among them `tool-list` ("11 of the 11 known names and no name outside the known set"), `sign-in-is-the-copy`, `copy-has-the-placeholder`, `refresh-override`, `permission-profile`, `vendor-sandbox-starts`, `vendor-sandbox-writes`, `vendor-sandbox-network`, `vendor-sandbox-processes`. The launch was refused before the CLI was started: the ledger has no line for these jobs. The model name is not the cause as far as the rows say (luna was admitted by name and tool list); the row is about the folders of the machine. Changes recorded between the starts, each with no spend: start 2 moved the fixture repository, the coder root and the coder-jobs folder from `/home/jinx/coai-t3/scratch-s8t4/…` to `/home/jinx/s8t4-layout/…`; start 3 also took `~/.nvm` and `~/.local/bin` out of the PATH of the server. The row stayed red. The probe's token that fired is not kept by the product (only the row's sentence is), so which of the four reads it saw is not known. Not investigated further here: the same row held in the earlier real codex run of pass 7 (`RESULTS_e3_real_codex_pass7.md`, model `gpt-6.1-terra`, folders made by the test in temp folders, the process HOME a temp folder with the real home named to the product). What differs in this run: the server HOME is the real home (so that the product itself makes the sign-in copy), and every folder is under `/home`.
- Next, as the coordinator's rule says: no smaller model is admitted, so `gpt-6.1-terra` is used. Its row was read before the call: 1,050,000-token window, 128,000 largest output, USD 1.00 / 5.00 per MTok up to 272K input and USD 2.00 / 7.50 above (https://developers.openai.com/api/docs/models/gpt-6.1-terra, 2026-11-30). One turn at the long-context row: 1,050,000 x 2.00 / 1e6 + 128,000 x 7.50 / 1e6 = 3.06 USD; **reservation of the call: 4 x 3.06 = 12.24 USD**, under the budget left (29.776752 USD).

**Job 2 continued, codex — the cause of the refusal is the place of the coder folders, and a first job on `gpt-6.1-terra`.**
- Start 4 (terra, same non-/tmp layout as start 3): the same row, `vendor-sandbox-reads`, 0.00 USD. Start 5 (everything under `/var/tmp/s8t4-layout`): the same row, 0.00 USD. A model-free run of the existing real-codex preflight test (`TheRealCodexCoderRunTests`, phase `preflight`, the build of 2026-11-27, folders in `/tmp`, same codex 0.171.0, same real home) held all 28 rows. So the red row follows the place of the folders, not the model and not the real HOME.
- Start 6 (recorded change: the coder root and the coder-jobs folder under `/tmp/s8t4-layout`, the fixture repository still outside /tmp under `/home`; the model `terra`): admitted, 28 of 28 rows held, job **r20261130125128-b839796f**, `succeeded`, green on turn 0, **fixTurns 0** (the codex coder read the test step in `.coai/toolchain.yaml` and wrote `app/CHANGELOG.md` at once: "Added app/CHANGELOG.md because the configured test step requires a dashify entry"). Tokens of the one ledger line: in 43,871 (cached 32,000), out 532; cost null (subscription). Priced by the table at the dearest row (long context, 2.00 / 7.50): **0.091732 USD** (the short-context row 1.00 / 5.00 would be 0.046531). Reservation 12.24 USD. Budget before 29.776752, after **29.685020 USD**. The planted red check did not make a fix turn here, so this job does not show the fix-turn resume: it is kept as a result and its spend is counted.
- Recorded change of the fixture (before the next codex start): the old red check (a changelog line `- dashify`) could be read from `.coai/toolchain.yaml` and met in turn 0. The new check wants a changelog line `- dashify <first 8 hex digits of the sha256 of app/lib.sh>`; a coder that has no shell cannot compute it, and the failing check prints the value for the fix turn. The claude job ran on the old check (it did go red); codex luna and agy ran on the new one.
- **Finding for the owner (not fixed here):** with the coder root and the coder-jobs folder outside `/tmp` (here under `/home`, and under `/var/tmp`) the preflight of the codex coder is red on `vendor-sandbox-reads` for every model tried (luna, terra), so `start_role` ends `coder-boundary` before the CLI starts. With both folders under `/tmp` the same preflight holds. The product does not keep which of its four reads (the job's sign-in, the canary file, the job's vendor folder, the main checkout) the probe saw, so the cause inside the vendor sandbox is not named here. A person's repository and coder folders under `/home` are the normal case; this looks like a defect of the codex coder boundary or of the probe, and a decision for the coordinator. The claude and agy coder jobs below ran with their folders in the same two places they were given (claude: under `/home`; agy: under `/tmp`).

**Job 3, codex, `luna`, recorded change = the /tmp layout and the new check.** (Start 7.)
**Job 4, agy, `gemini-3.8-flash-low`, same layout and fixture.** (Start 8.)

### The four jobs that ran (d1, d4, d5)

| | claude | codex (smallest admitted: luna) | codex (first admitted: terra) | agy |
|---|---|---|---|---|
| Job id | r20261130124606-45ec7b60 | r20261130125248-e853a9d8 | r20261130125128-b839796f | r20261130125350-21b61a17 |
| Route as answered by `start_role` | `claude/haiku` | `codex/luna` | `codex/terra` | `agy/gemini-3.8-flash-low` |
| Model as written, resolved, answered | `haiku`; sent as `claude-haiku-5-5`; answered `claude-haiku-5-5` (every response in the session file names claude-haiku-5-5; no model-mismatch warning) | `luna`; resolved `gpt-6-luna`; the rollout's two turn contexts say `gpt-6-luna` | `terra`; resolved `gpt-6.1-terra` | `gemini-3.8-flash-low` (the CLI log: "Model ID gemini-3.8-flash-low not in local config, defaulting to CCPA", resolved "via default") |
| Installed CLI beside the last measured (history only, nothing gates) | claude 2.1.332 beside 2.1.330 | codex-cli 0.171.0 beside 0.171.0 | the same | agy 1.5.18 beside 1.5.18 |
| sha256 of the program that ran | `a2df1f41bb00250992926420d0063f89b127cb81abdd284dbefb80c50ff1d026` (`~/.local/share/claude/versions/2.1.332`; not in the table) | `b76a027d6b210f9a8da7aaf321dd235c700f0ef7a794d4a5314b9af6c134f0f0` (equal to the table's measured sha256) | the same | `7c96ad8c944c1a8d195ca34d2041a3d74d5166c96662b52183b748a3c455d52f` (equal to the table's measured sha256) |
| State, stop, attempts | succeeded, no stop, 1 attempt (pool key k-48f7cfb0c731) | succeeded, 1 attempt | succeeded, 1 attempt | succeeded, 1 attempt |
| Turns | turn 0 (red) and fix turn 1 | turn 0 (red) and fix turn 1 | turn 0 (green) | turn 0 (red) and fix turn 1 |
| `fixTurns`, `green`, `checksState` | 1, true, green (rounds: turn 0 failed, turn 1 green) | 1, true, green (the same) | 0, true, green | 1, true, green (the same) |
| Repair turns (invalid report) | 0 | 0 | 0 | 0 |
| Session of turn 0 and of the fix turn (read from the CLI's own files; the product does not keep the stream) | one session file `032c8b93-983a-4431-9f01-3f47635cfb97.jsonl`; all 75 records carry that one `sessionId`; two user turns | one rollout file, `session_meta` id `01a22c83-ec8f-7ba0-a0bb-a80ec95a9b66`, two `task_started` events: the fix turn resumed the session of turn 0 | one turn | one conversation `cab153db-a365-474e-9248-353f3c0fd08c` (the second CLI log starts with `conversationID="cab153db-…"`, the first with none) |
| Answer of the turn check of each turn | not recorded by the product when it passes; both turns passed, the job went on and ended succeeded (a refusal ends the job with a stop word) | the same | the same | the same |
| Files changed (from `git diff --name-status base head`) | A `app/CHANGELOG.md`, M `app/lib.sh`, A `app/tests/test_dashify_kestrel.sh` | A `app/CHANGELOG.md`, M `app/lib.sh`, A `app/tests/test_Kestrel_dashify.sh` | A `app/CHANGELOG.md`, M `app/lib.sh`, A `app/tests/test_kestrel_dashify.sh` | A `app/CHANGELOG.md`, M `app/lib.sh`, A `app/tests/test_dashify_kestrel.sh` |
| The rule of the step in the commit (d4, the effect) | the new test's file name carries the word: yes | yes | yes | yes |
| `instructions` member of the envelope | declared true, argv the `printf` command, exitCode 0, bytes 109, sha256 `b691af234fc2a52f1f1710881574d4b605c03604b4f3cb171a9ae05e9c1592e6` (the same output in all four jobs) | the same, 109 ms | the same | the same |
| Prompt id and sha256 of the rendered turn-0 prompt | `coder`, `fbed4ddbc623523881178b085edad2d105120dac7d341ed8a993f69f24d25460` | `coder.codex`, `a4e50ce567030f823bc5b72041a523fb720e040e909fa515f12088ef987e3224` | `coder.codex`, `44fbe68a34552a3e7d9e8c13f2cb8c01825175cad00a3e2f8e3dbb8d47c45b76` | `coder-agy`, `90c2fc6c9f9125829d21ba38381f73f1aab2cb1f97f52dab4ebc4ab66ad01652` |
| How the strict reader took the report | `schemaValid` true, no null member | `schemaValid` true; both reports (turn 0 and the fix turn) hold `"reason":null`, read as absent, 0 repair turns | `schemaValid` true; the report holds `"reason":null`, 0 repair turns | `schemaValid` true, no null member; the notes say the changelog line was made for the test step |
| agy `permission_mode` of the init line per turn beside the table's value | not agy | not agy | not agy | NOT captured: the product keeps no stream, so no init line is stored. The CLI's own log of each turn says "Print mode: applying agent mode accept-edits" (turn 0 and the fix turn); the table's value (AG-M1, the argv) is `accept-edits`. SPEC C8 says the init line is no evidence of the mode (it says `request-review` for every mode), so nothing is read from it; the mode is a release-class property (AG-M4). The guard recorded 2 decisions, both `allow` (`write_file`, `read_file`) |
| Preflight rows (turn 0 and the fix turn: every row held) | 16 rows: user-manager, worktree-write, main-readonly, coder-root-readonly, git-readonly, no-user-manager-inside, windows-exe, home-is-the-jobs, sign-in-readonly, program-visible, tmp-is-the-jobs, network-state, no-sockets-no-interop, clean-environment, sign-in-not-in-unit, keys-folder-hidden | 28 rows: user-manager, worktree-write, main-hidden, coder-root-hidden, git-readonly, no-user-manager-inside, windows-exe, no-sockets-no-interop, home-is-the-jobs, tmp-is-the-jobs, sign-in-not-in-unit, keys-folder-hidden, environment-exact, coder-other-job-hidden, program-unwritable, vendor-sandbox-starts, -writes, -reads, -network, -processes, -protected-names, tool-list (11 of 11 known names, none outside), config-read-back, no-project-tools, permission-profile, refresh-override, sign-in-is-the-copy, copy-has-the-placeholder | the same 28 rows | 23 rows: user-manager, worktree-write, main-hidden, coder-root-hidden, git-readonly, no-user-manager-inside, windows-exe, no-sockets-no-interop, home-is-the-jobs, tmp-is-the-jobs, environment-is-the-allow-list, other-job-folder-hidden-from-the-coder, program-cannot-be-written, cwd-is-the-guard-folder, guard-folder-readonly, sign-in-is-the-jobs-copy, sign-in-copy-has-no-refresh-token-and-the-margin, guard-answers-each-case, guard-answers-empty-and-garbage, guard-files-are-the-expected-bytes, keys-folder-hidden, sign-in-not-in-unit, other-vendor-folder-hidden |
| Properties of the unit | 32 properties, network host (below) | 34, network host | 34 | 36, network host |
| Real sign-in file (sha256 and mtime, taken by my harness and by the product's own record in the envelope) | the harness: claude, codex and agy files equal; envelope: no record (a pool key, no sign-in file bound) | codex: equal, `changed` false, refreshes 0; the copy of the job is gone (no `auth.json` in the job folder) | the same | agy: equal, `changed` false, refreshes 2; the job's copy is gone (no oauth-token file in the job folder) |
| Reservation (before the call) | 3.28 USD (4 x 0.82) | 1.224 USD (4 x 0.306) | 12.24 USD (4 x 3.06) | 7.4318 USD (4 x 1.8579, Priority tier) |
| Ledger lines | 2: in 38,374 (cached 31,920) out 1,064 = 0.0021412 USD; in 71,755 (cached 64,128) out 1,883 = 0.00310678 USD | 2, cost null: in 51,295 out 763; in 85,926 out 1,296 (sum in 137,221 out 2,059) | 1, cost null: in 43,871 out 532 | 2, cost null: in 38,910 out 1,251; in 6,902 out 315 (sum in 45,812 out 1,566) |
| Actual cost | **0.005248 USD** (ledger) | **0.028988 USD** (tokens priced by the table, long-context row; short row 0.014752) | **0.091732 USD** (the table's long row; short row 0.046531) | **0.072417 USD** (the table's Priority row; Standard 0.040232) |
| Budget before, after | 29.782000, 29.776752 | 29.685020, 29.656032 | 29.776752, 29.685020 | 29.656032, **29.583615** |

(The jobs ran in the order claude, terra, luna, agy; the budget columns follow that order.)

The three real sign-in files (`~/.claude/.credentials.json`, `~/.codex/auth.json`, `~/.gemini/antigravity-cli/antigravity-oauth-token`) had the same sha256 and the same modification time before and after every start, including the refused ones (printed as equal; no token printed).

**The properties of the unit** (names and values; the job's own folders are named by their job id; the key folder is written `<key folder>`):
- claude (job 1, turn 0; the fix turn's unit is the same except for `RuntimeMaxSec`, 1849 instead of 1860 as the time left): `ProtectSystem=strict`, `ProtectHome=tmpfs`, `TemporaryFileSystem=/run/user`, `/mnt`, `/dev/shm`, `InaccessiblePaths=-/run/WSL`, `BindReadOnlyPaths=<the fixture repository>`, `BindReadOnlyPaths=<coder root>`, `BindPaths=<the job's worktree>`, `BindReadOnlyPaths=<worktree>/.git`, `TemporaryFileSystem=<coder-jobs>:ro`, `BindPaths=<job>/coder/claude`, `BindPaths=<job>/coder-temp/claude/tmp:/tmp`, `…/vartmp:/var/tmp`, `InaccessiblePaths=-<key folder>`, `-<home>/.codex/auth.json`, `-<home>/.gemini/antigravity-cli/antigravity-oauth-token`, `BindReadOnlyPaths=~/.local/share/claude/versions`, `BindReadOnlyPaths=/mnt/wsl/resolv.conf`, `NoNewPrivileges=yes`, `PrivateUsers=yes`, `RestrictSUIDSGID=yes`, `LockPersonality=yes`, `ProtectKernelTunables=yes`, `ProtectControlGroups=yes`, `Nice=10`, `LimitCORE=0`, `PrivateNetwork=no`, `RuntimeMaxSec=1860`, `TimeoutStopSec=10`, `MemoryMax=6000M`, `MemorySwapMax=0`.
- codex (jobs 3 and 2; fix turn identical but for `RuntimeMaxSec` 1831): `ProtectSystem=strict`, `ProtectHome=tmpfs`, `TemporaryFileSystem=/run/user`, `/mnt`, `/dev/shm`, `InaccessiblePaths=-/run/WSL`, `TemporaryFileSystem=<main checkout>` with `BindReadOnlyPaths=<main checkout>/.git`, `TemporaryFileSystem=<coder root>` with `BindPaths=<worktree>` and `BindReadOnlyPaths=<worktree>/.git`, `TemporaryFileSystem=<coder-jobs>:ro`, `BindPaths=<job>/coder/codex`, `TemporaryFileSystem=/tmp`, `BindPaths=<job>/coder-temp/codex/vartmp:/var/tmp`, `InaccessiblePaths=-<key folder>`, `-~/.claude/.credentials.json`, `-~/.codex/auth.json`, `-~/.gemini/antigravity-cli/antigravity-oauth-token`, `BindReadOnlyPaths=~/.codex/packages/standalone/releases/0.171.0-x86_64-unknown-linux-musl/bin`, `BindReadOnlyPaths=/mnt/wsl/resolv.conf`, then the same hardening, limits and timeouts as above (`PrivateNetwork=no`, `MemoryMax=6000M`).
- agy (job 4; fix turn identical but for `RuntimeMaxSec` 1794): as codex, with `BindPaths=<job>/coder/agy`, `BindReadOnlyPaths=<job>/coder/agy/guard`, `BindPaths=<job>/coder-temp/agy/tmp:/tmp` and `…/vartmp:/var/tmp`, the three sign-in files `InaccessiblePaths`, `BindReadOnlyPaths=~/.local/bin` (the agy program) and `BindReadOnlyPaths=<the coai binary folder>` (the product's hook handler), 36 properties.

### What this proves, and what it does not

- **Proved with the real CLIs, through `start_role` and the product's own units:** a coder job of each launchable vendor ran its smallest admitted model on a fixture with its own toolchain file and an AGENTS.md that orders a command, declared as the instruction step; turn 0 of each vendor was not refused; the output of the step reached the prompt and the commit follows its rule (the new test's file name carries the word the step prints, built nowhere else); a planted red check made turn 0 red for claude, codex luna and agy, and ONE fix turn in the SAME session (resumed: one session file, one rollout, one conversation) made it green; the real sign-in files did not change; the job's copies of the codex and agy sign-ins are gone after the job; the instructions member, the prompt id and sha256, the strict reader's reading of a report with null members (codex) are above.
- **Not proved, and why:** (1) the init-line `permission_mode` of agy per turn (the product keeps no stream; the CLI's own log is the only record, above); (2) the answer of the turn check of each turn (the product records only a refusal); (3) the codex coder boundary on a coder root outside `/tmp` (refused: finding above); (4) the codex fix-turn resume on the first terra job (it was green on turn 0), shown instead by the luna job; (5) the claude job ran on the old check, the codex luna and agy jobs on the new one.
- The ledger names no cost for codex and agy (subscriptions): their spend is the count of tokens priced at the dearest row of the table (a ceiling; the rows that match the real request size give about half).

### Spend of t4 and what is left (d2)

| Job | Spend |
|---|---|
| claude (haiku-5-5), ledger | 0.005248 USD |
| codex terra, tokens priced | 0.091732 USD |
| codex luna, tokens priced | 0.028988 USD |
| agy flash-low, tokens priced | 0.072417 USD |
| refused starts (luna x3 and terra x2 with the coder folders outside /tmp): no CLI started | 0.000000 USD |
| **t4 in all** | **0.198385 USD** |

- t3 spent 0.218000 USD (runs 1 and 2). **t3 and t4 together: 0.416385 USD of the 30 USD. Left: 29.583615 USD.**
- Every vendor was run once, apart from the two codex runs (terra and luna) and the refused starts, each after a recorded change above; the cap of the budget was enforced by the reservation before each call; the guard that cancels at the reservation did not fire.
- The settings of the data folder `/home/jinx/coai-t3/data` were backed up and restored: sha256 equal. The key folder was not opened, listed or copied; no `--keys` verb was run. The scratch folders are deleted after this file is committed.
