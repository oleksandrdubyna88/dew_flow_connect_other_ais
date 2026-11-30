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
