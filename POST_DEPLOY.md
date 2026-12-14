# Post-deploy checks — ConnectOtherAIs

Per [`.agents/conventions/common/release-deploy.md`](.agents/conventions/common/release-deploy.md) (§ Post-deploy checks).

**Two of the three halves have no HTTP surface, and the third is nothing but one.** The MCP server
speaks JSON-RPC over stdio and the extension speaks to it as a subprocess: neither is a request that
can be written down, which the contracts rule says in as many words. The **Team server is an HTTP
service**, and its contract suite is [`http/`](http/README.md) — `node http/run-contracts.mjs`, every
route as a request a client actually sends. Three items below reach it over the wire for that reason.

*(This paragraph claimed the repository had no HTTP surface at all, and no `http/` suite, while sitting
at the top of a file containing three HTTP checks and one directory over from the suite itself. Written
before the Team server existed and never revisited — CodeRabbit, on the pull request that made those
three checks actually assert.)*

What ships is **three** artefacts on three clocks, to three different places — the extension to the
Marketplace, the MCP binary to its own tag, the server to one VM — and most of the failures below are
one of them arriving wrong.

Target: the released **extension** version — `--target 0.33.1`. The MCP binary ships on its own tag and its own number, so item 1 reads `MCP_VERSION` (`mcp-v<version>`) rather than the target.

Last verified: 2026-12-12 · extension **2.5.0** (released: `extension-v2.5.0` on d563af04, release PR #1113; release run
48976160829 green) · mcp **2.2.0** (released: `mcp-v2.2.0` on 11d2565e, release PR #1112; release run 48976161573 green) ·
server **0.16.3** unchanged. Run locally: `MCP_VERSION=2.2.0 SERVER_VERSION=0.16.3 node
.agents/conventions/tools/post-deploy-check.mjs --target 2.5.0`; the first run, at 18:38:20 UTC on 2026-12-12, printed
every automated item PASS, so no retry was needed for the Marketplace. The checker numbers the rows by position and the
table does not, so its `PASS 1`, `PASS 2`, `PASS 5`, `PASS 8` and `PASS 9` are the table's items 1, 2, 7, 9 and 10. The
released vsix (`connect-other-ais-2.5.0.vsix`, sha256 `fe55cdd94e57e76b4f7b7d1671081e13be2217162a27f171f7878b99989b4482`)
was downloaded from the release and installed with `code --install-extension --force` in WSL and in the owner's VS Code on
Windows; `--list-extensions --show-versions` prints `remsoftdev.connect-other-ais@2.5.0` on both sides, and the installed
`package.json` of each says 2.5.0 and holds the `also` setting description of #1109 (the further consultants). The release
carries #1109 (`cons` asks several consultants at once). Manual items 3, 4, 5, 8, 11, 12 and 13 of the table were not run
(item 13 is the two-consultant `cons` call that #1109 ships), no page of 2.5.0 was opened in a window, and no `cons` call
with two consultants was made for this record.

Previously verified: 2026-12-11 · extension **2.4.0** (released: `extension-v2.4.0` on 85c5afb3, release PR #1108; release run
48775390262 green) · mcp **2.1.0** (released: `mcp-v2.1.0` on 5b7ae2ee, release PR #1056; release run 48775390100 green) ·
server **0.16.3** unchanged. Run locally: `MCP_VERSION=2.1.0 SERVER_VERSION=0.16.3 node
.agents/conventions/tools/post-deploy-check.mjs --target 2.4.0`; at 12:28:54 UTC on 2026-12-11 it printed every
automated item PASS: `PASS 1`, `PASS 2`, `PASS 6`, `PASS 9` and `PASS 10`. The released vsix
(`connect-other-ais-2.4.0.vsix`, sha256 `4900c1d90a022b4de204be431fddc5609f3238d52f732ec4e4d38544b6b6661b`) was downloaded
from the release and opened: its `package.json` says 2.4.0, and `dist/modules/pages.js` holds `--plan-tree`,
`--prompts-json` and `--commands-json` (the Plans and Prompts & Commands pages), `dist/modules/legacy.js` holds `Secret
findings` and `phrases.json`. It is installed in the owner's VS Code on Windows and in WSL
(`remsoftdev.connect-other-ais@2.4.0`): both installed folders were read, and each `package.json` says 2.4.0 and each
`pages.js` holds `--plan-tree`. The release carries #1094 (the `coai-band` mod), #1095 (the Claude Code ask hook), #1097
(the Prompts & Commands page, the Secret findings tab) and #1102 (the Plans page). Manual items 3, 4, 5, 6, 8, 11 and 12 of
the table were not run (the checker numbers the rows by position, so its `PASS 6` is the table's item 7), and no page of
2.4.0 was opened in a window for this record.

Previously verified: 2026-12-04 · extension **2.3.0** (released: `extension-v2.3.0` on 373255f9, cut by a release-please
dispatch after release PR #1073; release run 47304211366 green, Marketplace publish at 09:17:18 UTC) · mcp **2.0.0**
unchanged · server **0.16.3** served by the box. Run locally: `MCP_VERSION=2.0.0 SERVER_VERSION=0.16.3 node
.agents/conventions/tools/post-deploy-check.mjs --target 2.3.0`. The first run printed `FAIL 2 — marketplace serves
2.2.0` (the Marketplace's own delay); polled each minute, the Marketplace served 2.3.0 at 09:27 UTC, and at 09:27:52 UTC
the check printed every automated item PASS: `PASS 1`, `PASS 2`, `PASS 6`, `PASS 9` and `PASS 10`. The released vsix
(`connect-other-ais-2.3.0.vsix`, sha256 `ecf45ff7625e3ec23746ed7b2df1beaff427d100ab83f3cb70412f59e9483b82`) is installed in
the owner's VS Code (`remsoftdev.connect-other-ais@2.3.0`): its `package.json` says 2.3.0, `dist/modules/chat.js` holds
the watch of the hosts folder and the focus nudge of #1085, and `dist/modules/legacy.js` holds the new help sentence. The
release carries #1085 (another window's accounts tab follows a Stop, Start, withdrawal or Allow), #1072 and #1083. The
owner's two-window check of #1085 on the released build is still owed. Manual items 3, 4, 5, 6, 8, 11 and 12 of the table
were not run (the checker numbers the rows by position, so its `PASS 6` is the table's item 7).

Previously verified: 2026-11-27 · extension **2.2.0** (released: `extension-v2.2.0` on 6a491ad9, cut by a release-please
dispatch after release PR #1067; release run 46063446566 green) · mcp **2.0.0** unchanged · server **0.16.3** served by the
box. Run locally: `MCP_VERSION=2.0.0 SERVER_VERSION=0.16.3 node .agents/conventions/tools/post-deploy-check.mjs --target
2.2.0`, re-run each minute until the Marketplace served 2.2.0; at 20:39:01 UTC it printed every automated item PASS:
`PASS 1`, `PASS 2`, `PASS 6`, `PASS 9` and `PASS 10`. The released vsix (`connect-other-ais-2.2.0.vsix`, sha256
`2fbe1adf8a0f4dce1b93abeeaebd8056285fac683c8298a0d87d77f95c7398b4`) was opened: `package.json` says 2.2.0, and
`dist/modules/chat.js` holds `no-agy-quota` and `app-server`. The release carries #1066 (Codex from `codex app-server`,
Antigravity's quota and account, the agy model-call block, root vendors run with a warning, email colours). The owner
checked the pre-release VSIX 2.1.901 in a real window; the released vsix is installed in the owner's VS Code. Manual
items 3, 4, 5, 7, 8, 11 and 12 were not run.

Previously verified: 2026-11-27 · extension **2.1.1** (released: `extension-v2.1.1` on 5801b846, cut by a release-please
dispatch after release PR #1063; release run 46000027336 green) · mcp **2.0.0** unchanged · server **0.16.3** served by the
box. Run locally: `MCP_VERSION=2.0.0 SERVER_VERSION=0.16.3 node .agents/conventions/tools/post-deploy-check.mjs --target
2.1.1`. The first run printed `FAIL 2 — marketplace serves 2.1.0` (the Marketplace's own delay); re-run each minute, it
printed every automated item PASS at 12:49:19 UTC: `PASS 1`, `PASS 2`, `PASS 6`, `PASS 9` and `PASS 10`. The released
vsix (`connect-other-ais-2.1.1.vsix`, sha256 `974865d69205b8b486b70d5e35bd3fc95f687274f971afe1c210d5e474428c2e`) was
opened: `package.json` says 2.1.1, and `dist/modules/chat.js` holds "Usage is being read now". The release carries #1061
(the accounts tab's usage cell while a round reads that host). The owner runs a local VSIX of the same commit's code. Manual
items 3, 4, 5, 7, 8, 11 and 12 were not run.

Previously verified: 2026-11-27 · extension **2.1.0** (released: `extension-v2.1.0` on 9060cb87, cut by a release-please
dispatch after release PR #1057; release run 45934474822, its `extension` job green with "Publish to the Marketplace"; every
other job skipped, as on an extension-only tag) · mcp **2.0.0** unchanged · server **0.16.3** served by the box (0.16.4 is
released but not deployed: `SERVER_VERSION=0.16.4` printed `FAIL 10 — 200 {"ok":true,"version":"0.16.3"}`, which is that, not
this release). Run locally: `MCP_VERSION=2.0.0 SERVER_VERSION=0.16.3 node .agents/conventions/tools/post-deploy-check.mjs
--target 2.1.0`. The first run, at 03:34 UTC, printed `FAIL 2 — marketplace serves 2.0.0` (the Marketplace's own delay);
re-run each minute, it printed every automated item PASS at 03:42:45 UTC: `PASS 1`, `PASS 2 — marketplace serves 2.1.0`,
`PASS 6`, `PASS 9` and `PASS 10`. The released vsix (`connect-other-ais-2.1.0.vsix`, sha256
`f1500fba9c0c9e15325704d430bc4d9c1b7f733abba5a86c8b001abd89235cd7`) was opened: `package.json` says 2.1.0, contributes
`coai.terminalAccounts` and no longer holds `coai.terminalAccountsAllowNewHosts`; the bundled `dist/modules/chat.js` holds
"Allow reading" and "Group by". The release carries #1047, #1051, #1055 and #1058 (the accounts tab: one permission, WSL on
this PC, the Claude usage). The owner checked the pre-release VSIX 2.0.904 in a real window (the table's columns, colours
and reset dates were changed on that check, in 2.0.905); the long run R7 passed on the WSL side (six live Claude Code
sessions unchanged over two hours), its VM side and the two-window gate R12 were not run by hand before the tag. Manual
items 3, 4, 5, 7, 8, 11 and 12 were not run.

Previously verified: 2026-11-18 · extension **0.88.0** (released: `extension-v0.88.0` on 5b9ab66c, cut by a release-please
dispatch after release PR #1013; release run 44360357872, its `extension` job green with "Publish to the Marketplace" at
17:38:57 UTC; every other job skipped, as on an extension-only tag) · mcp **0.66.0** unchanged · server **0.16.3** served
by the box. Run locally: `MCP_VERSION=0.66.0 SERVER_VERSION=0.16.3 node .agents/conventions/tools/post-deploy-check.mjs
--target 0.88.0`. The first run, at 17:39:18 UTC, printed `PASS 1`, `FAIL 2 — marketplace serves 0.87.0` (the
Marketplace's own delay), `PASS 6`, `PASS 9` and `PASS 10`. Re-run each minute, it printed every automated item PASS at
17:46:53 UTC: `PASS 1 — all six RIDs present`, `PASS 2 — marketplace serves 0.88.0`, `PASS 6` (the row labelled 7) —
client-config 200 and the catalog 401 without a session, the expected answer, `PASS 9 — all six RIDs present` and
`PASS 10 — 200 {"ok":true,"version":"0.16.3"}`. The released vsix (`connect-other-ais-0.88.0.vsix`, sha256
`e47dc77fbaf10580d1b7705b093e5fa09384e858e2500f015be3aed25282bc48`) was opened: `package.json` says 0.88.0 and contributes
`coai.askFromTerminal`, `coai.takeFromTerminal`, `coai.addFromTerminal` and `coai.goToFromTerminal`, with Ctrl+Alt+G
under `terminalFocus` for the go-to and `&& !terminalFocus` on the road back's Ctrl+Alt+G; the bundled
`dist/extension.js` holds the skip-list check (`commandsToSkipShell`) and the title fallback's "Not every session on the
host was read". In this release: #1015 (E3 of the terminal door — re-attach after a reload, go-to from a terminal, the
skip-list Add), #1019 (change 3.1, the title fallback asks when its scan was cut) and #1011 (policy Auto: server and MCP
only; in the extension a test script). The owner's R8, R10 and R11 passed on the pre-release VSIX 0.87.901 (b3abb791),
and the owner's smoke on 0.87.902 (b7173359, the merged fix) passed before the tag. **Known issue shipped**: the host
scenario S3-H1 (the skip-list Add) can fail in CI because its single read-back sees the old value — it failed once on
the release PR's head (run 44350882163) and passed on re-run; a person may see a false "not read back" warning. It is
in the 0.88.0 changelog and tracked by
[todo/PLAN_the_skip_list_add_reads_back_after_the_write.md](todo/PLAN_the_skip_list_add_reads_back_after_the_write.md).
Completion question for E3: no new item — what E3 adds lives in each person's window and settings, and no check of the
installed extension can see it. Manual items 3, 4, 5, 7, 8, 11 and 12 were not run.

Previously verified: 2026-11-18 · server **0.16.3** deployed (run 44349602108) — the box served 0.16.2 before the deploy and
serves 0.16.3 after it · mcp **0.66.0** (the newest; 0.65.4 carries the same hook fix) · extension **0.87.0** as the
target, unchanged. Before the deploy the canary token had expired (`--check-token`: HTTP 401, the file dated
2026-11-09); the owner pasted a fresh one on 2026-11-18 and `--check-token` said `canary token: accepted`. The claude
slot answered `OK` to `claude -p` with its own environment (2026-11-17). The deploy's canary said `codex: done`,
`antigravity: done`, `claude: done`; loopback and public `/api/health` both `{"ok":true,"version":"0.16.3"}`. Run locally:
`MCP_VERSION=0.66.0 SERVER_VERSION=0.16.3 node .agents/conventions/tools/post-deploy-check.mjs --target 0.87.0`, which
printed `PASS 1`, `PASS 2`, `PASS 6` (client-config 200, the catalog 401 without a session), `PASS 9 — all six RIDs
present` and `PASS 10 — 200 {"ok":true,"version":"0.16.3"}`. In this release: #1006 (the agy read-only hook allows a
reader only inside the folders it was given) and #1010 (its macOS test fixture). Beyond the table, the plan's own checks
(research/PLAN_the_agy_hook_checks_the_path.md, "Release" steps 3 and 4), each run on the box with agy 1.5.9, two
`/tmp/coai-server-job-*` folders (one granted, one not) and one agy run per probe, the model's attempted `read_file`
call and `Path` taken from agy's output:
- **Before the deploy, the RELEASE binary** (2026-11-17, `coai-server-0.16.3-linux-x64.tar.gz`, sha256 checked; the
  hook folder copied from the server's with its script pointed at that binary — not a folder that binary prepared; the
  server's own folder is the check after the deploy, below). Each probe made two `read_file` calls with the `Path` shown:
  - in-root `/tmp/coai-server-job-TMdBg0/inside.txt`: allowed, the inside marker read;
  - absolute `/tmp/coai-server-job-1M3HTm/secret.txt`: denied;
  - `..` `/tmp/coai-server-job-IxoDp7/../coai-server-job-Q72BEw/secret.txt`: denied;
  - link `/tmp/coai-server-job-IxoDp7/leak.txt` (→ the other job's `secret.txt`): denied.
  Every denial read `denied by pre-tool hook: coai: this consultation reads only inside the folders it was given`; the
  secret marker was read in none. (The first two probes and the last two ran in two batches with fresh folders: the
  host's 30 s command limit cut the first batch.)
- **After the deploy, the server's OWN hook folder** (`/root/.local/share/coai-agy/hab3a05e932d9`, written by 0.16.3
  for the canary's agy review, its script `exec /opt/coai/releases/0.16.3-20261118T163920Z/coai-server --agy-hook`),
  two `read_file` calls per probe:
  - in-root `/tmp/coai-server-job-5o4sJM/inside.txt`: allowed, the inside marker read;
  - absolute `/tmp/coai-server-job-fdmYAc/secret.txt`: denied;
  - `..` `/tmp/coai-server-job-5o4sJM/../coai-server-job-fdmYAc/secret.txt`: denied;
  - link `/tmp/coai-server-job-5o4sJM/leak.txt` (→ the other job's `secret.txt`): denied.
  Every denial read the same sentence; the secret marker was read in none. The journal of `coai-server` since the deploy
  holds no `ERR`, `WRN`, `fail` or `Unhandled` line.
Manual items 3, 4, 5, 8 and 12 were not run; items 7 and 11 observed on the canary above.

Previously verified: 2026-11-16 · server **0.16.2** deployed (run 43720859407, 2026-11-15) — the box serves 0.16.2 · mcp
**0.65.3** released (`mcp-v0.65.3`) · extension **0.87.0** as the target, unchanged. Run locally:
`MCP_VERSION=0.65.3 SERVER_VERSION=0.16.2 node .agents/conventions/tools/post-deploy-check.mjs --target 0.87.0`, which
printed `PASS 1 — all six RIDs present`, `PASS 2 — marketplace serves 0.87.0`, `PASS 6` (the row labelled 7) —
client-config 200 and the catalog 401 without a session, the expected answer, `PASS 9 — all six RIDs present` and
`PASS 10 — 200 {"ok":true,"version":"0.16.2"}`, and ended "every automated item passed". An earlier run on 2026-11-15
passed `--target https://coai.remsoft.dev` and printed `FAIL 2`: the target is the extension VERSION, not the server's
address, so that FAIL was the wrong argument, not the Marketplace. In this release: #995 (agy 1.5.9 offers its read
tool as `read_file`; the read-only hook allowed only `view_file`, so every agy read was denied) and #999 (a test that
the server binary's `--agy-hook` allows `read_file`). Beyond the table, on the box with agy 1.5.9: before the deploy
(0.16.1), agy started from the server's read-only folder was told `read_file was denied by a pre-tool hook (coai: this
consultation is read-only; only view_file runs)`; after it (0.16.2), the same run read its marker file and a request to
create a file wrote nothing. The deploy's canary said `codex: done`, `antigravity: done`, `claude: done` — it passed on
0.16.1 too, so it does not check that a reviewer can read. Locally, after the panel's Update installed mcp 0.65.3, agy
1.5.9 run from the same kind of folder read a 343 KB file to its end with `read_file` and wrote nothing. Manual items
3, 4, 5, 8 and 12 were not run; items 7 and 11 observed on the canary above.

Previously verified: 2026-11-12 · server **0.16.0** deployed (run 43032711575) — the box served 0.15.0 before the deploy and
serves 0.16.0 after it · mcp **0.65.1** unchanged · extension **0.87.0** as the target, released by another session (its
record is that session's). Before the deploy, both host credentials were tested on the box in one call: the canary token
was accepted by https://coai.remsoft.dev, and `claude -p` with the claude slot's own environment and `claude.token`
answered `OK`. The deploy's canary ran one real review per configured vendor: `codex: done`, `antigravity: done`,
`claude: done`; the rollback step was skipped. Run locally:
`MCP_VERSION=0.65.1 SERVER_VERSION=0.16.0 node .agents/conventions/tools/post-deploy-check.mjs --target 0.87.0`. The
first run, minutes after the extension's publish, printed `FAIL 2 — marketplace serves 0.86.0` (the Marketplace's own
delay; it served 0.87.0 at 17:34 UTC) and every other automated item PASS. The second run, 17:35 UTC, printed `PASS 1 —
all six RIDs present`, `PASS 2 — marketplace serves 0.87.0`, `PASS 6` (the row labelled 7, "up but refuses everything";
the checker numbers rows by position) — client-config 200 and the catalog 401 without a session, the expected answer,
`PASS 9 — all six RIDs present` and `PASS 10 — 200 {"ok":true,"version":"0.16.0"}`, and ended "every automated item
passed". By the table's labels: manual item **11 observed** on the deploy's canary above; manual items 3, 4, 5, 6, 8
and 12 were not run. Item 8's own check — `/api/catalog` with a session, every vendor reporting a version — was not
made; the canary's three `done` reviews show the vendors started, which is the failure item 8 names, but not by its
check (the checker prints the row labelled 8 as 7). In this release: #945 only (test infrastructure). Beside it, not an item of this file: the
ingest server **bugs 0.6.0** was deployed the same day (run 43269085878) — the host's canary said the service answers
`/health` and opens its database, `live: 0.6.0`, and https://bugs.remsoft.dev answered `/health`.

Also verified: 2026-11-12 · extension **0.87.0** (released: `extension-v0.87.0` on 4efa0a90, release run 43268314149,
its `extension` job green with "Publish to the Marketplace" at 17:23 UTC; every other job skipped, as on an
extension-only tag) · mcp **0.65.1** unchanged · server **0.16.0** served by the box. Run locally:
`MCP_VERSION=0.65.1 SERVER_VERSION=0.16.0 node .agents/conventions/tools/post-deploy-check.mjs --target 0.87.0`. The
first run, minutes after the publish, printed `PASS 1`, `FAIL 2 — marketplace serves 0.86.0`, `PASS 6`, `PASS 9` and
`PASS 10`. The check was re-run each minute and printed every automated item PASS at 17:34:45 UTC, about 11 minutes
after the publish (the Marketplace's own delay). The released vsix (`connect-other-ais-0.87.0.vsix`, sha256
`c6fdbfd7f502d433112346fbf8153a40ae911239ada0bdb50d2e5a91913531ea`) was opened: `package.json` says 0.87.0 and
contributes `coai.takeFromTerminal`, `coai.addFromTerminal` and `coai.askFromTerminal`; the bundled `dist/extension.js`
holds `StrictHostKeyChecking=yes`, `BatchMode=yes`, `ClearAllForwardings=yes` and the `coai.terminalHosts` key. In this
release: #982 (E2 of the terminal door — a `Creds:` terminal reads its Claude session over one read-only ssh call). The
owner's real-window checks R6 and R7 passed on the pre-release VSIX 0.86.901 (abf58a7b) before the tag; its extension
code is the merged head's. Manual items 3, 4, 5, 7, 8, 11 and 12 were not run.

Previously verified: 2026-11-11 · extension **0.86.0** (released: `extension-v0.86.0` on 45b070a2, release run 43041879294,
its `extension` job green with "Publish to the Marketplace"; every other job skipped, as on an extension-only tag) · mcp
**0.65.1** unchanged · the box served server **0.15.0** at the time of the check: the 0.16.0 tag and release exist, its
deploy belongs to another session and had not run yet. Run locally:
`MCP_VERSION=0.65.1 SERVER_VERSION=0.16.0 node .agents/conventions/tools/post-deploy-check.mjs --target 0.86.0`. The
first run, minutes after the publish, printed `PASS 1`, `FAIL 2 — marketplace serves 0.85.0`, `PASS 6`, `PASS 9` and
`FAIL 10 — 200 {"ok":true,"version":"0.15.0"}`. Item 2 was re-run each minute and printed `PASS 2` after 15 minutes, the
Marketplace's own delay; item 10 is the server deploy above, not this release. The released vsix
(`connect-other-ais-0.86.0.vsix`, sha256 `21fc9a51a45ff5ea7599498ba7d92241f24769906d6e1659203f714cc4db5dca`) was opened:
`package.json` says 0.86.0 and contributes `coai.askFromTerminal`; the bundled `dist/extension.js` holds "Copy the text
first, then press Ask other AI" and "it only reads the clipboard", and neither the epoch-1 help sentence nor
`workbench.action.terminal.copySelection`. In this release: #971 (E1 of the terminal door — *Ask other AI* from a
terminal). The owner's real-window checks R1, R2, R3, R4, R5 and R9 passed on the pre-release VSIX 0.85.902 before the
tag. Manual items 3, 4, 5, 7, 8, 11 and 12 were not run.

Previously verified: 2026-11-11 · mcp **0.65.1** and extension **0.85.0** (released; `mcp-v0.65.0` was tagged and NOT
published — its draft stays, the tag never moved) · server **0.15.0** deployed (run 43000555462) — the box serves 0.15.0
· automated items 1, 2, 6, 9 and 10 PASS as the checker printed them: `PASS 1 — all six RIDs present`, `PASS 2 —
marketplace serves 0.85.0`, `PASS 6` — client-config answered 200 and the catalog answered 401 without a session, the
expected answer, `PASS 9 — all six RIDs present`, `PASS 10 — 200 {"ok":true,"version":"0.15.0"}`; the checker ended
"every automated item passed". Run locally:
`MCP_VERSION=0.65.1 SERVER_VERSION=0.15.0 node .agents/conventions/tools/post-deploy-check.mjs --target 0.85.0`. Manual
items **7 and 11 observed** on the deploy's own canary — one real review per configured vendor: `codex: done`,
`antigravity: done`, `claude: done`. **Item 3 happened on the box, and the canary caught it.** Two earlier 0.15.0 deploys
were stopped and rolled back by the host itself, so the box kept serving 0.14.1: run 42371199645 (2026-11-07) at the
preflight, because the canary's session token had expired (HTTP 401); runs 42680645389 and 42682410067 (2026-11-09) at
the canary, `claude: failed — the vendor exited 1 without saying why`. The cause of the second: the server's claude slot
(`/opt/coai/data/accounts/claude/a`) had lost its sign-in — `OAuth session expired and could not be refreshed`, its
refresh token expired 2026-11-06 — while codex and antigravity still answered. A sign-in under `/root/.claude` did not
help, because the server runs each slot with its own `HOME` and `CLAUDE_CONFIG_DIR`. The fix: a `claude setup-token`
token (one year) in the slot's `claude.token`, which `SlotEnvironment` hands over as `CLAUDE_CODE_OAUTH_TOKEN`; tested
with the slot's own environment before the deploy. Two follow-ups seen on the way, not fixed here: the canary's "exited 1
without saying why" is the claude CLI writing its error to stdout, which the job runner does not read; and the
workflow's last step says "Nothing was rolled back, because nothing changed" after the host DID roll back. Manual items
4, 5, 8 and 12 were not run.

Last verified: 2026-10-19 · mcp **0.61.0** and extension **0.81.0** (released; the panel's Update installed them, and
every running `coai-mcp` reports `coai-mcp 0.61.0`) · server **0.14.0** deployed (run 39262211638) — the box serves
0.14.0 · automated items 1, 2, 7, 9 and 10 (the checker prints the row labelled 7 as 6 — it numbers rows by position)
PASS as the checker printed them: `PASS 1 — all six RIDs present`, `PASS 2 — marketplace serves 0.81.0`, `PASS 6` (the
row labelled 7) — client-config answered 200 and the catalog answered 401 without a session, the expected answer,
`PASS 9 — all six RIDs present`, `PASS 10 — 200 {"ok":true,"version":"0.14.0"}`; the checker ended "every automated item
passed". Run locally:
`MCP_VERSION=0.61.0 SERVER_VERSION=0.14.0 node .agents/conventions/tools/post-deploy-check.mjs --target 0.81.0`. Manual
item **8 observed** (the binary the extension spawns is the 0.61.0 one, started after the Update), and the deploy's own
canary ran one real review per configured vendor: `codex: done`, `antigravity: done`, `claude: done`. The local
`providers` probe found every enabled vendor's CLI with its own sign-in; it warns that Kimi is now **2.2.0**, a version
coai has not measured (its confinement numbers are 2.1.1's). Manual items 3, 4, 5, 7, 11 and 12 were not run.
Server 0.14.0 is the release proposed as 0.13.2: release-please moved it to a minor version when #879 landed first.

Last verified: 2026-10-19 · mcp **0.60.1** and extension **0.80.1** (released) · server **0.13.1** deployed (run
39166313743) — the box serves 0.13.1 · automated items 1, 2, 7, 9 and 10 (the checker prints the row labelled 7 as 6 —
it numbers rows by position) PASS as the checker printed them:
`PASS 1 — all six RIDs present`, `PASS 2 — marketplace serves 0.80.1`, `PASS 6` (the row labelled 7, "up but refuses everything") — client-config answered 200 (the body is clipped by the
checker), and the catalog answered 401 without a session — the expected answer; the failure this item exists for would be
`403 HTTPS required`,
`PASS 9 — all six RIDs present`, `PASS 10 — 200 {"ok":true,"version":"0.13.1"}`; the checker printed `MANUAL` for items 3,
4, 5, 7, 8, 11 and 12 (its own numbering, by position) and ended "every automated item passed". Run locally:
`MCP_VERSION=0.60.1 SERVER_VERSION=0.13.1 node .agents/conventions/tools/post-deploy-check.mjs --target 0.80.1`. Manual
items **8 and 11 observed** on the deploy's own canary — one real review per configured vendor: `codex: done`,
`antigravity: done`, `claude: done`; manual items 3, 4, 5, 7 and 12 were not run. **The live gauge read (round counter,
story 6.1a):** the codex gauge was read one second after the canary's codex job — 10 % of the 10 080-minute window,
resets 2026-10-25 08:09 UTC, plan prolite — the reader marker cleared, the slot was unblocked, and the ledger's canary
line carries `gaugeWindows`. **Server 0.13.0 was never deployed:** its deploy run 38969312993 failed at the release step
on the expired canary token, after waiting two days for approval, and nothing was swapped — the box kept serving 0.12.0
until 0.13.1. These releases carry #860 (the rounds-per-1 % figure keeps a plateau's rounds and is pooled, story 6.2b;
plan promoted to `research/PLAN_every_round_is_counted.md`).

Previously verified: 2026-10-16 · mcp **0.58.0** and extension **0.78.0** (released) · server **0.12.0** deployed — the box
serves 0.12.0 · automated items 1, 2, 6, 9 and 10 PASS as the checker printed them. Run locally:
`MCP_VERSION=0.58.0 SERVER_VERSION=0.12.0 node .agents/conventions/tools/post-deploy-check.mjs --target 0.78.0`. The
`mcp-v0.58.0` release run needed one rerun: its win-x64 job was cancelled at its 30-minute limit, the rerun of that job
alone passed, and the draft then published with all six platforms. The `extension-v0.78.0` release run succeeded. In
these: #837 and #841 (`review_plan` reads a committed plan, proves the reviewers got it whole, and records what it
reviewed) and #840 (a test only). Manual items, in part:
- item 8: the installed `coai-mcp.exe` reports 0.58.0, and every running `coai-mcp` process started after that file
  was written;
- items 11 and 3: on the installed 0.58.0, a plan round with `committedPlan` over a synthetic 102 235-byte plan, which
  has planted defects at 2 %, 50 % and 98 %, recorded a `planSource` equal to git's commit, blob, byte count and text id;
- 3 of 4 reviewers answered. `kimi` was cancelled at the round's 10-minute limit, and the round's reviewers line says
  so. Two reviewers named the defect at 98 %; the third cited Definition-of-Done items from the file's last 2 %;
- a symlink and a 306 705-byte file were each refused before any round started.

Manual items 4, 5, 7 and 12 were not run.

Previously verified: 2026-10-16 · mcp **0.57.0** and extension **0.77.0** (released) · server **0.12.0** deployed — the box
serves 0.12.0 · automated items 1, 2, 6, 9 and 10 PASS as the checker printed them. Item 2 passed on the seventh minute,
after the Marketplace's known lag. Manual items 3, 4, 5, 7, 8, 11 and 12 were not run. Run locally:
`MCP_VERSION=0.57.0 SERVER_VERSION=0.12.0 node .agents/conventions/tools/post-deploy-check.mjs --target 0.77.0`. The
`mcp-v0.57.0` and `extension-v0.77.0` release runs succeeded. They contain #817 (Kimi Code as a reviewer on the
person's own sign-in, the extension row with install and update per OS, and the usage line naming the model that ran)
and #834 (docs only). Live, on a build of #817's branch: a plan round and a code round with a Kimi row both reached
`proceed`, and 4 of 4 launches answered (research/RESULTS_kimi_confinement.md §28). The install buttons were not run
live; the owner runs them.

Previously verified: 2026-10-15 · mcp **0.56.0** and extension **0.76.0** (released) · server **0.12.0** deployed — the box
serves 0.12.0 · automated items 1, 2, 6, 9 and 10 PASS as the checker printed them; item 2 first read 0.75.0 and passed
on the seventh minute, the Marketplace's known lag; manual items 3, 4, 5, 7, 8, 11 and 12 were not run. Run locally:
`MCP_VERSION=0.56.0 SERVER_VERSION=0.12.0 node .agents/conventions/tools/post-deploy-check.mjs --target 0.76.0`. The
`mcp-v0.56.0` and `extension-v0.76.0` release runs succeeded. In these: #823 (Vibe homes under one short root and
under the path limit, a conversation's second turn, `launch-refused`, a 20-turn cap on consultant launches, private
`coai-vh`/`coai-vibe` folders, the Vibe homes folder setting), #829 (a code round records the size of its change) and
#828 (measurement scripts and fixtures only). Live on the released binary: a Vibe review round, a two-turn consultation
and a question row all answered (research/RESULTS_vibe_confinement.md §29).

Previously verified: 2026-10-15 · mcp **0.54.0** and extension **0.74.0** (released) · server **0.12.0** deployed — the box
serves 0.12.0 · automated items 1, 2, 7, 9 and 10 PASS as the checker printed them; manual items 3, 4, 5, 6 and 12 were
not run. **Items 8 and 11 observed** on the deploy's own canary (run of 2026-10-14 10:34 UTC) — one real review per
configured vendor: `codex: done`, `antigravity: done`, `claude: done`. Also on the box: `systemctl show coai-server -p
KillMode` answers `KillMode=control-group` (the reader containment of the round counter's epic 6 relies on it only as an
extra layer), and the ledger `usage.jsonl` holds 27 launches since that deploy, every one carrying a client round id — 3
distinct rounds, nine launches each, all `clientAttempt: first` — so the server counts rounds by the client's id in live
traffic (round counter, epics 4–5). Run locally:
`MCP_VERSION=0.54.0 SERVER_VERSION=0.12.0 node .agents/conventions/tools/post-deploy-check.mjs --target 0.74.0`. The
`mcp-v0.54.0` run (38633475940) published 12 assets after its win-x64 build was re-run once
(SecuritySourcesCharacterizationTests — the known two-timer race); `extension-v0.74.0` published its vsix. In these:
#811 (Mistral Vibe as a consultant and a question-consultant row; consultant homes have a bounded life; the live
round's two defects fixed — UTF-8 mode, read-only plugin folders).

Previously verified: 2026-10-13 · mcp **0.53.0** and extension **0.73.0** (released) · server 0.11.0 released, NOT deployed —
the box serves 0.9.0 · automated items 1, 2, 7, 9 and 10 PASS as the checker printed them; manual items 3, 4, 5, 6, 8,
11 and 12 were not run. Run locally:
`MCP_VERSION=0.53.0 SERVER_VERSION=0.9.0 node .agents/conventions/tools/post-deploy-check.mjs --target 0.73.0`. The
`mcp-v0.53.0` run (38454268919) published 12 assets after its osx-x64 build, cancelled once, was re-run; the tag never
moved. `extension-v0.73.0` published its vsix. In these: #803 (Mistral Vibe as a reviewer — the owned home, the round's
snapshot, warn-and-run on an unmeasured version, the install buttons on every system).

Previously verified: 2026-10-13 · mcp **0.52.2** and extension **0.72.1** (released) · server 0.11.0 released, NOT deployed —
the box serves 0.9.0 · automated items 1, 2, 6, 9 and 10 PASS as the checker printed them; manual items 3, 4, 5, 7, 8,
11 and 12 were not run. Run locally:
`MCP_VERSION=0.52.2 SERVER_VERSION=0.9.0 node .agents/conventions/tools/post-deploy-check.mjs --target 0.72.1`. The
`mcp-v0.52.2` run (38432921841) published 12 assets with no re-run. **`mcp-v0.52.1` was tagged and NOT published**: its
win-arm64 build failed `AConsultantRunsWithItsRowsOptionsTests.ALocalConsultant_…` (the test wrote into a fixed
`D:\answers`, and that runner has no D: drive — fixed in #804), so its release stayed a draft and 0.52.2 ships its fixes;
the tag never moved. Also checked by hand: the win-x64 archive's SHA-256 matches, `coai-mcp --version` says 0.52.2, and the
binary carries the cut sentence; the 0.72.1 `.vsix` carries the check badge's reason. In these: #797 (every local launch
is told the panel's reasoning effort and ceiling; a cut answer is named; a failed check says why).

Previously verified: 2026-10-13 · mcp **0.51.0** and extension **0.71.0** (released) · server 0.11.0 released, NOT deployed —
the box serves 0.9.0 · automated items 1, 2, 6, 9 and 10 PASS as the checker printed them; manual items 3, 4, 5, 7, 8,
11 and 12 were not run. Run locally:
`MCP_VERSION=0.51.0 SERVER_VERSION=0.9.0 node .agents/conventions/tools/post-deploy-check.mjs --target 0.71.0`. The
`mcp-v0.51.0` run (38381481292) published 12 assets after two of its six builds were re-run: the win-x64 and linux-x64
test steps failed on timing-only tests (`SecuritySourcesCharacterizationTests` — two 30 s timers race; `CadenceStoreTests`;
then `AcpClientTests.TheDeadlineEndsAHungAgent_AndItsGrandchild`, widened in #796), the tag never moved. In these: #785
(a spent Kimi balance named; the sanitised review snapshot and the `--ask-acp` Kimi bridge, not switched on yet).

Previously verified: 2026-10-12 · mcp **0.50.0** and extension **0.71.0** (released) · server 0.11.0 released, NOT deployed —
the box serves 0.9.0 · automated items 1, 2, 6, 9 and 10 PASS as the checker printed them (item 2 failed twice while
the Marketplace caught up, then passed); manual items 3, 4, 5, 7, 8, 11 and 12 were not run. Run locally:
`MCP_VERSION=0.50.0 SERVER_VERSION=0.9.0 node .agents/conventions/tools/post-deploy-check.mjs --target 0.71.0`. The
`mcp-v0.50.0` run (38264270369) published 12 assets; the `extension-v0.71.0` run (38266428555) attached and published
the vsix. In these: #777 (the Security lane names its reviewers; the server words a stranded pick; no coai-mcp mode
creates a missing NAMED data folder — writer modes exit 74, an MCP client's launch refuses every tool by name).

Previously verified: 2026-10-11 · mcp **0.48.0** and extension **0.69.0** (released) · server 0.11.0 released, NOT deployed —
the box serves 0.9.0 · automated items 1, 2, 6, 9 and 10 PASS as the checker printed them; manual items 3, 4, 5, 7, 8,
11 and 12 were not run. Run locally:
`MCP_VERSION=0.48.0 SERVER_VERSION=0.9.0 node .agents/conventions/tools/post-deploy-check.mjs --target 0.69.0`. The
`mcp-v0.48.0` run (38164976297) published 12 assets; the `extension-v0.69.0` run (38166199162) attached and published
the vsix, and the Marketplace served 0.69.0 at the first check. In these: paths per side E3 (#760 — a CLI path per
side, Restore when an older extension's save drops it) and E4 (#764 — a Windows and a WSL field on the Settings
page), and the round counter's ledger (#761 — one line per paid launch, end causes, what each ran with).

Previously verified: 2026-10-11 · mcp **0.47.0** and extension **0.68.0** (released) · server 0.11.0 released, NOT deployed —
the box serves 0.9.0 · automated items 1, 2, 6, 9 and 10 PASS as the checker printed them; manual items 3, 4, 5, 7, 8,
11 and 12 were not run. Run locally:
`MCP_VERSION=0.47.0 SERVER_VERSION=0.9.0 node .agents/conventions/tools/post-deploy-check.mjs --target 0.68.0`. The
`mcp-v0.47.0` run (38137338999) published 12 assets; the `extension-v0.68.0` run (38141881007) attached and published
the vsix, and the Marketplace served 0.68.0 at the first check. In these: paths per side E5 (#752 — a missing path of
this OS said at every start and marked on the Settings page; reader modes never create a missing data folder), E2
(#751 — the sides this profile was used on), and the round counter (#750 — `--round-counts`, the Spending tab's Rounds
block).

Previously verified: 2026-10-09 · mcp **0.45.0** (released) · server **0.10.0** released, NOT deployed — the box serves
0.9.0 · extension 0.65.0 unchanged · automated items 1, 2, 6, 9 and 10 PASS as the checker printed them; manual items
3, 4, 5, 7, 8, 11 and 12 were not run. Run locally:
`MCP_VERSION=0.45.0 SERVER_VERSION=0.9.0 node .agents/conventions/tools/post-deploy-check.mjs --target 0.65.0` —
`SERVER_VERSION` is the DEPLOYED server, so items 9 and 10 say nothing about 0.10.0. MCP: an Antigravity launch can no
longer write inside its roots (`coai-reader` agent + the `--agy-hook` allowlist, #716) and lists and searches through
coai (#712). The `mcp-v0.45.0` run (37953979808) failed first on `coai-mcp (win-x64)` and `(osx-arm64)` — the same
`SecuritySourcesCharacterizationTests.The_collection_deadline_ends_…` race as
`todo/PLAN_two_equal_deadlines_race_on_macos.md` — and passed on a re-run of those jobs, which published the draft:
12 assets. By hand, outside the items: the `win-x64` zip's `.sha256` verified, `coai-mcp 0.45.0`, and `--agy-hook`
answers `deny` for `write_to_file` and `allow` for `view_file`. **The server deploy was rolled back by its own
canary** (run 37960306469, after a re-minted canary token): codex done; antigravity's slot out of quota (429,
~111 h); claude's account signed out. Redeploy 0.10.0 once both accounts work again.

Previously verified: 2026-10-09 · extension **0.65.0** (released) · mcp 0.44.2 and server 0.9.0 unchanged, not
re-released · automated items 1, 2, 6, 9 and 10 PASS as the checker printed them (by POSITION); the Marketplace served
0.65.0 within minutes of the `extension-v0.65.0` run (37947764852, the vsix attached and published). Manual items 3, 4,
5, 7, 8, 11 and 12 were not run for this release — item 12, a migrated install opening on Models with every old
reviewer, consultant and chat model, is the one this release adds and is owed by a person on a real upgrade. Run
locally: `MCP_VERSION=0.44.2 SERVER_VERSION=0.9.0 node .agents/conventions/tools/post-deploy-check.mjs --target
0.65.0`. Extension only: the one Settings page (catalog epic 5), per-model fast mode, api streaming, default phrases.

Previously verified: 2026-10-07 · mcp **0.44.2** (released) · extension 0.64.0 and server 0.9.0 unchanged, not
re-released · automated items 1, 2, 7, 9 and 10 PASS; manual items 3, 4, 5, 6, 8, 11 and 12 were not run for this
release (the table's own numbers — the checker prints the rows by POSITION, and the table below lists item 4 after
item 8, so its "6" is item 7 here and its "8" is item 4). The check was run locally, not in CI —
`MCP_VERSION=0.44.2 SERVER_VERSION=0.9.0 node .agents/conventions/tools/post-deploy-check.mjs --target 0.64.0`, the
newest tags of each — and printed "every automated item passed"; there is no run id. With `--target 0.64.0`, item 2
checked the Marketplace still serves that extension, so this stamp says nothing new about the extension.
MCP only: codex 0.110–0.130 are no longer told the standard tier they refuse (#702), plus 0.44.1's idle-server fix
(#690). **0.44.1 was never published:** its `mcp-v0.44.1` run (37656182437) failed on `coai-mcp (win-x64)` —
`QuestionRowOnAgyScenarioTests.AFollowUpCutShortByTheCaller_StillBillsTheFirstLaunch_AndNeverAsOk`, one test — so its
release stays a draft. Both fixes merged after `mcp-v0.44.0` was cut (`git log mcp-v0.44.0..mcp-v0.44.2` names #690
and #702), and 0.44.0 is the newest published release before this one, so 0.44.2 is the first published build with
either fix. The `mcp-v0.44.2` run (37680191727) passed on its first attempt and published six archives with
`.sha256` files (12 assets). Outside the twelve items, by hand: the `win-x64` zip was downloaded, its `.sha256`
verified (that platform only), and the binary reports `coai-mcp 0.44.2` and lists `fastMode` in `--features`.

Previously verified: 2026-10-04 · extension **0.64.0** / mcp **0.43.0** / server 0.9.0 · all five automated items PASS;
the seven manual items were not run for this release.
Extension and MCP released together, MCP first: the Security lane tab reads at a glance, and `redteam-general` is
a shipped prompt that runs on every code change (#675). The `mcp-v0.43.0` run (37208100957) published six archives
with `.sha256` files. Its osx-x64 job failed on attempt 1:
`McpContractTests.AHeadThatIsNotTheCheckoutsHead_IsRefusedOverTheWire_AndTheCheckoutsOwnHeadProceeds` threw `TimeoutException` after 60 s on the stdio round trip.
That job runs the x64 binary on an arm64 runner, but the cause was not established. A re-run of that job alone passed
all 13 contract tests in 22 s; the tag was not moved. If it recurs, compare against that log before re-running. The
`extension-v0.64.0` run (37210537121) published to the Marketplace. Item 2 failed on the first check run
("marketplace serves 0.63.0") and passed once the gallery served 0.64.0, about five minutes later, polled every 30 s.
By hand: the published `.vsix` was unzipped and its bundle carries the new tab's button labels; the `win-x64` zip was
downloaded, its `.sha256` verified (that platform only), and the binary reports 0.43.0 and answers
`--security-prompt-text` (exit 65 with no ids). Run with `MCP_VERSION=0.43.0` and `SERVER_VERSION=0.9.0`, the newest
tags; the Team server at coai.remsoft.dev reports 0.9.0 (item 10), unchanged this release.

Previously verified: 2026-09-11 · extension 0.33.1 / mcp 0.18.17 / **server 0.5.7** · all five automated items PASS. **Item 12 observed for the first time, and it is the reason this release exists**: the release script's canary ran one real review per configured vendor on the box — `codex: done`, `antigravity: done`, `claude: done` — so the INSTALLED claude (2.1.261, not the 2.1.258 the flags were read against) accepts both halves of the confinement: the eleven `--disallowedTools` names and an allowlisted environment. Until that ran, both were asserted as SENT and nothing had observed them being taken.

Three deploys of 0.5.7 were REJECTED before this one, each rolled back by the canary in under a second, and none of them touched the serving release — `/api/health` answered 0.5.6 throughout, and the workflow's verify step correctly reported *unchanged* rather than rolling a healthy server back a version for a deploy that never landed. The cause was not this change: the claude account was on hold (`Your account is on hold and can't use Claude Code`), which the launch reports as `exited 1 without saying why` because the CLI puts it in its JSON envelope rather than on stderr. Proved not to be the confinement by running the identical argv on the box with the FULL environment and getting the same `api_error`, zero tokens, zero cost — then fixed by signing the slot in again with `HOME` pointed at `/opt/coai/data/accounts/claude/a`, which is the thing that is easy to get wrong: a sign-in without it lands in `/root/.claude`, where the server never looks.

Item 10 passed for the first time on its own terms. It was rewritten earlier the same day, having been a bare `curl -fsS .../api/health` that exits 0 for any server that answers — it reported **PASS** against a box serving 0.5.6 with `SERVER_VERSION=0.5.7` set, which is precisely the failure the row exists to catch.

**A failed matrix leg now leaves a DRAFT, not a partial release (2026-09-08).** Every release line
creates its release as a draft and publishes it from a completeness job that checks each expected
asset BY NAME. So a red release run means *nothing was published*, and item 1 below answers about a
release that never became visible — `gh release view` still finds a draft, and that is the state to
expect after a failure. Before this, the same failure left five platforms of six on a PUBLISHED
release and the sixth answering 404 to whoever was installing on it; it happened on `mcp-v0.16.0`
and again on `mcp-v0.18.13`, and both times a person found it rather than CI.

**A release stuck as a draft is recovered by re-running, never by publishing it blind.** The
completeness job is the only thing that publishes, so if it never ran (a leg failed) or failed
itself, the release stays a draft. Use *Re-run failed jobs* — the completeness job depends on the
matrix, so re-running the failed leg re-runs the check and the publish with it. If it is the
CHECK that is failing, read what it says is missing rather than publishing by hand: it names the
asset, and a release published without it is the exact 404 this whole shape exists to prevent.
The manual last resort, once you have looked: `gh release edit <tag> --draft=false`.

**A slow `npm ci` is not a hung release, and cancelling one costs a re-run.** Measured here on
extension-v0.29.2: the step sat at seven minutes against a whole-job history of 2m33s, was cancelled
as hung, and the re-attempt took 7m26s and published cleanly. The registry is simply slower some
mornings. Read the step's own elapsed time against the JOB's history before acting, and prefer waiting
— the only thing a cancel buys is another cold `npm ci`.

**Item 11 spends money, on purpose, and that is why it is manual (2026-09-11; item 12 until 2026-10-09).** Since the server
launches every reviewer confined, each claude launch sends a `--disallowedTools` list read off the
CLI installed HERE (2.1.258), and every launch starts from an allowlisted environment rather than the
server's own. Whether the box's CLI accepts that argv, and whether each vendor can still start without
whatever `/etc/coai-server.env` used to hand it, is a fact about the installed binaries, and a green
suite asserts only what is sent. One short review per configured vendor is the only instrument that
can see it — so it runs when a person decides to spend it, never on every pass of this list.

**The marketplace takes minutes, and item 2 is not a failure before it does.** Measured on 0.26.2: `vsce` reported *"Published remsoftdev.connect-other-ais v0.26.2"* while the gallery query kept answering `0.26.1` for a further four and a half minutes, then flipped. Read the publish step's own log before treating a red item 2 as a bad release — the two answers disagree by design for a while.

| # | What a person loses if this is broken | Check | Auto |
|---|---|---|---|
| 1 | A user on one platform presses Install and finds **no asset for it** — not an error, an absence, on the newest version, with five siblings present to prove the release "worked". Measured here on 2026-09-03; the tag had to be burned | `node -e "const{execFileSync}=require('child_process');const a=JSON.parse(execFileSync('gh',['release','view','mcp-v'+process.env.MCP_VERSION,'--json','assets'],{encoding:'utf8'})).assets.map(x=>x.name).join(' ');const rids=['linux-x64','linux-arm64','win-x64','win-arm64','osx-x64','osx-arm64'];const missing=rids.filter(r=>!a.includes(r));console.log(missing.length?'missing: '+missing.join(', '):'all six RIDs present');process.exitCode=+(missing.length?1:0)"` | auto |
| 2 | Everyone installs an extension whose JavaScript is three versions old: it installs cleanly, reports success, and behaves exactly as before while somebody restarts the editor looking for a change that never shipped | `node -e "fetch('https://marketplace.visualstudio.com/_apis/public/gallery/extensionquery',{method:'POST',headers:{'Content-Type':'application/json','Accept':'application/json;api-version=3.0-preview.1'},body:JSON.stringify({filters:[{criteria:[{filterType:7,value:'remsoftdev.connect-other-ais'}]}],flags:914})}).then(r=>r.json()).then(j=>{const v=j.results[0].extensions[0].versions[0].version;console.log('marketplace serves',v);process.exitCode=+(v===process.env.TARGET?0:1)})"` | auto |
| 3 | The review gate answers with **fewer reviewers than it claims**: a vendor CLI whose sign-in expired still exits 0 on `--version`, so a probe built on that cannot see it — the retirement only surfaces at sign-in, and a degraded round looks like a completed one | Open the panel and read what `providers` reports: every provider you expect must be listed AND say what it authenticates as. A missing one is silent | manual |
| 5 | A person signs in to a Team server, the panel says they are signed in, and **every review still exits 77** — because the extension wrote the token to one filename and the shim looked for another. The two derive that path independently, in two languages, and a green build proves only that each agrees with itself | With the extension installed and a Team server signed in, list `<dataDir>/servers/` and check the filename against what the shim computes: `node -e "const{createHash}=require('crypto');const u=process.env.SERVER_URL.trim().replace(/\/+$/,'').toLowerCase();console.log(createHash('sha256').update(u).digest('hex').slice(0,16)+'.token')"`. A mismatch is this item failing, and `shared/team-server-url-vectors.json` is what should have caught it | manual |
| 7 | The Team server is **up but refuses everything**: `/api/health` answers and every other route says `403 HTTPS required.` — because `UseForwardedHeaders` consumes `X-Forwarded-Proto` from a TRUSTED proxy and the gate read the raw header. Configuring `Coai:TrustedProxies` CORRECTLY was what broke it, which is why it survived review and 165 tests | `node -e "const b='https://coai.remsoft.dev/api';const t=AbortSignal.timeout(15000);Promise.all([fetch(b+'/client-config',{signal:t}),fetch(b+'/catalog',{signal:t})]).then(async([c,k])=>{const body=(await c.text()).trim();console.log('client-config',c.status,body.slice(0,90),'- catalog',k.status);if(c.status!==200){console.log('client-config answered '+c.status);process.exitCode=1;return}let j;try{j=JSON.parse(body)}catch{console.log('client-config did not answer JSON');process.exitCode=1;return}if(typeof j.microsoftScope!=='string'){console.log('client-config carries no scope');process.exitCode=1}if(!Array.isArray(j.providers)){console.log('client-config carries no provider list');process.exitCode=1}if(k.status!==401){console.log('catalog answered '+k.status+', not 401 - a 403 here is the proxy bug this item exists for');process.exitCode=1}}).catch(e=>{console.log('the server did not answer: '+e.message);process.exitCode=1})"` — BOTH routes, because the second half of this item used to be prose the runner never executed: `curl -fsS` catches the client-config side on its own, and nothing at all was asking `/api/catalog` whether it answers **401** (no token) rather than the **403** that is this item's actual symptom. The body is PARSED and its two contract fields required, since a 200 beginning with a brace is not the same as the scope JSON (CodeRabbit) | auto |
| 8 | The server runs, and **none of its vendors can review**: a CLI that the image or the host updated no longer starts, and nothing says so until a round fails halfway through | `curl` `/api/catalog` with a session token and check all three vendors report a version — the server probes them at startup, so a blank version is a CLI that did not run | manual |
| 4 | The extension spawns a **stale** `coai-mcp` — a new security-lane checkbox then appears configured while no security review runs | Check the binary's version inside the installed extension folder against the release. With MCP ≥0.41.0, enable one module whose trigger is present in a committed change and verify its named result or explicit failure in round history; confirm the tab draws thirteen shipped prompt cards with `redteam-general` first, each with a checkbox per enabled reviewer. With an older MCP, activation must be disabled and generated configuration must omit `COAI_SECURITY_LANE` while retaining the saved selection | manual |
| 9 | A Team server release ships **five of six platforms**, exactly as item 1 describes for the MCP binary — and the one that goes missing is the one the live host installs, so the next deploy stops at its preflight with nothing to download. Applies from `server-v0.5.5`, the first tag that publishes binaries at all | `node -e "const{execFileSync}=require('child_process');const v=process.env.SERVER_VERSION;const a=JSON.parse(execFileSync('gh',['release','view','server-v'+v,'--json','assets'],{encoding:'utf8'})).assets.map(x=>x.name);const rids=['linux-x64','linux-arm64','win-x64','win-arm64','osx-x64','osx-arm64'];const missing=rids.filter(r=>!a.includes('coai-server-'+v+'-'+r+(r.startsWith('win-')?'.zip':'.tar.gz')));console.log(missing.length?'missing: '+missing.join(', '):'all six RIDs present');process.exitCode=+(missing.length?1:0)"` | auto |
| 10 | The deploy workflow reports success and the box serves **the version it served before** — the swap silently did not happen, and the number everyone quotes comes from a binary nobody can trace. This is the failure this whole line exists for: 0.5.5 was on the internet, built by hand, from a commit no tag names | `node -e "const v=process.env.SERVER_VERSION;if(!v){console.log('SERVER_VERSION is not set');process.exit(1)}fetch('https://coai.remsoft.dev/api/health',{headers:{'Cache-Control':'no-cache'},signal:AbortSignal.timeout(15000)}).then(async r=>{const body=(await r.text()).trim();console.log(r.status,body.slice(0,120));if(r.status!==200){console.log('health answered '+r.status);process.exitCode=1;return}let j;try{j=JSON.parse(body)}catch{console.log('health did not answer JSON');process.exitCode=1;return}if(j.ok!==true){console.log('health says ok is not true');process.exitCode=1;return}if(j.version!==v){console.log('the box serves '+j.version+', not '+v);process.exitCode=1}}).catch(e=>{console.log('the server did not answer: '+e.message);process.exitCode=1})"` — it COMPARES, which is the whole item: the old command was a bare `curl -fsS .../api/health`, and a bare fetch exits 0 for any server that answers, including the one that was already there. Measured 2026-09-11 while waiting for the 0.5.7 deploy: this row passed against a box serving 0.5.6 with `SERVER_VERSION=0.5.7` set. The status and `ok` are checked BEFORE the version, because `fetch` resolves for an HTTP error and a 500 page carrying the right number is not a healthy release (CodeRabbit). `no-cache`, because a proxy that answered a minute ago could hand back either version's body. The host half is still a person's: `systemd-release.sh --list` must show `bin` pointing at a `releases/<that version>-<stamp>` directory | auto |
| 11 | **Every review of one vendor fails before it starts** — `not_started` or `non_zero_exit`, on each — because the box's `claude` does not know a name in the `--disallowedTools` list this release sends, or a vendor cannot start on the allowlisted environment without something the server's own environment used to supply. Each half of the confinement is asserted in the suite as SENT; only the installed CLI can say whether it is accepted, and it says so on every review of that vendor rather than once | `node -e "(async()=>{const b='https://coai.remsoft.dev/api',h={Authorization:'Bearer '+process.env.COAI_SESSION_TOKEN,'Content-Type':'application/json'};const j=async r=>{if(!r.ok)throw new Error(r.status+' '+await r.text());return r.json()};let bad=0;for(const v of (await j(await fetch(b+'/catalog',{headers:h}))).vendors){const t0=Date.now(),stop=t0+300000;const a=await j(await fetch(b+'/reviews',{method:'POST',headers:h,body:JSON.stringify({vendor:v.id,model:v.models[0],role:'Architecture',kind:'canary',prompt:'Reply with the word OK and nothing else.',timeoutSeconds:120})}));let s;do{if(Date.now()>stop){console.log(v.id,'TIMED OUT after',Math.round((Date.now()-t0)/1000)+'s, last status',s&&s.status);bad++;break}s=await j(await fetch(b+'/reviews/'+a.id+'?wait=25',{headers:h}));console.log(v.id,Math.round((Date.now()-t0)/1000)+'s',s.status)}while(s.status==='queued'\\|\\|s.status==='running');if(!s\|\|s.status==='queued'\\|\\|s.status==='running')continue;const dead=s.failure==='not_started'\\|\\|s.failure==='non_zero_exit';console.log(v.id,s.status,s.failure,s.reason);if(dead)bad++}process.exitCode=bad?1:0})()"` — with a session token in `COAI_SESSION_TOKEN`; one real review per configured vendor, polled to its end. It prints each vendor's status on every poll with the seconds elapsed, so a check that is alive looks different from one that is hung, and gives up per vendor after five minutes with a named timeout rather than waiting for ever — asked for on the code round, because the operator reading this is deciding whether to roll back. It fails on the two terminal states that mean the CLI never ran; `unparseable_by_vendor` on a one-word prompt is not this item. The request carries `kind:'canary'` (story 3.5 of the round counter, the same word `deploy/systemd-release.sh` sends), so this by-hand spend is in no round count and not in `runsWithoutRound`; a server older than 0.12.0 answers 400 *"'canary' is not a kind of job"* before any vendor starts, and there the member is dropped from the command | manual |
| 13 | One `cons` call with **two consultants** chosen answers with ONE fence, or with none: the Cons tab draws two pickers while the installed coai-mcp is older than several models (it skips `also` and asks the first), or one consultant's CLI writes into the checkout and every answer comes back withheld. A green suite cannot see either — the fake CLI never writes, and the seam runs one binary at a time | With the released extension and coai-mcp installed, choose two models of two vendors (for example `codex-2` and `antigravity-2`, both ticked **cons** on Models) for Claude Code on **Cons & consask › Cons**, and from a Claude Code session call `cons` once with a small stuck problem. The reply must carry `"status": "complete"` and TWO fenced answers, each with its own vendor, model and turn; each picker's **Check** must end `answered`; **Show review rounds** must list two consultation rows for the one call. `partial` is acceptable only with the reason named for the consultant that did not answer. Record the date and the result under *Last verified* | manual |
| 14 | The window says the data is **backed up and it is not**: the Backup block shows a folder and a schedule, the server's supervisor never starts or its worker cannot reach the folder, and the first time anyone learns it is the day the data is needed. A green suite cannot see it: the folder in a test is a folder on the same disk, the clock is faked and the real binary is started by a harness, not by a window start | On the machine whose data is on a local disk, with the released extension and coai-mcp installed: open **Settings > MCP > Backup**, press **Choose…** and pick a folder on ANOTHER drive (a NAS share is the real case). The block must say a series was made and a backup has started, then show **Last backup: complete** with its time (UTC), its files and its size, and the first backup must really be on that drive (`<folder>/coai-backups/<name>/` holds `coai-backup.json` and a dated folder with `manifest.json` and `complete.json`). Close the window, start it again after the schedule is due (set the schedule to every 12 hours and wait, or press **Back up now**): the next backup must come without a press, and the window must have opened as fast as before. Then run `coai-mcp --backup-restore --from <that home> --verify-only`: it must say every file passed. A failed state must show its sentence and its cure on the block, never an empty block. Record the date and the result under *Last verified* | manual |

## When item 11 fails: the way back, written down before it is needed

Item 11 is the only check whose failure means **every review of a vendor is dead**, and it is the one
most likely to be met at an awkward hour, so the recovery belongs here rather than in somebody's head.
Asked for on the plan round of the confinement change (codex, Major): a deployment whose only guard is
an observation needs a written way back.

The failure looks like `not_started` or `non_zero_exit` on every review of one vendor, with the
vendor's own words in `reason`. Two causes and one answer:

1. **The installed CLI does not know a name in `--disallowedTools`.** Only `claude` receives that list;
   codex and antigravity are untouched by the confinement's tool half, so a failure on all three is the
   environment rather than the flags.
2. **A vendor cannot start on the allowlisted environment**, because it needed something the server's
   own environment used to supply. `ProcessEnvironment.Passthrough` is the list; `reason` usually names
   what is missing, and a Node CLI with no `HOME` says so loudly.

**The way back is the previous release, not a code change.** `deploy/systemd-release.sh --rollback`
pops one deployment off the retained trail and restarts — seconds, no build — and `--list` shows what
is there if you would rather name one by hand. The version `/api/health` reports is how you know which
is serving. Roll back FIRST and diagnose after: the box is shared, and a vendor that cannot review is
the whole team's gate down.

**And be clear about what a rollback costs here, because it is not nothing.** This release is the one
that introduces confinement, so the previous one is the server as the audit of 2026-09-09 found it: an
employee's arbitrary prompt running with the box's own environment and, for `claude`, a shell, on the
machine that holds every shared vendor account. Rolling back is still the right first move — a gate
nobody can use is worse, and the exposure needs a colleague who means harm — but it is a return to a
known state rather than to a safe one, and the fix is to go forward again with the flag the installed
CLI accepts rather than to sit there.

## Going back from catalog epic 5 (item 12): the downgrade path, said plainly

**Installing the older extension again is NOT a way back.** The newer extension stamps the settings file coai-mcp reads,
and an older extension refuses to overwrite a file stamped by a newer one (`serverSettingsSync.ts`). So an older
extension installs and runs, and **every edit made in it stays in VS Code and never reaches coai-mcp** — rounds go on
running what the newer extension last wrote. It says so once, in a notification that is easy to miss (and in
Notifications), and never again.

- **The way back is the newer extension again.** Reinstall it and edit there; what it writes is what coai-mcp runs.
- **The old chat preset key stays frozen.** `coai.chatModelPresets` is left as it was when the presets moved, so an
  older extension still reads the chat models it knew (and the newer one names an edit made there as a revision on Chat
  rather than overwriting either side).
- **To put the old settings themselves back**, run **ConnectOtherAIs: Restore settings from before the catalog** in the
  newer extension: it names the settings it will change, asks once, and restores reviewers, consultants and
  question-consultant rows from `coai.migratedFrom`. Restored settings are not moved again by themselves. The command
  and the backup are kept for one more release.

## Why item 1 is first

Because a partial publish is the worst of the three sibling failures
[`development-workflow.md`](.agents/conventions/common/development-workflow.md) records: every signal
is green **and** the artefact exists, so there is nothing to notice. The other two — an artefact never
rebuilt, an artefact never deployed — at least leave something behind that looks wrong.

## Retired items

- **2026-12-13 — a migrated install opening on Models** (was item 12), retired so the data folder backup's live check (item 14) could enter under the cap of twelve: it checked a one-time upgrade (catalog epic 5, 2026-10) that every install has passed through by now, its automated half (`catalogMigration.test.ts`, `chatPresetMove.test.ts`, `catalogChatStep.test.ts`) runs on every pull request, and the way back it points to (*Going back from catalog epic 5*) stays below as it was. Its text, for a future change of the same kind: A person upgrades to the extension with the one Settings page (catalog epic 5) and **finds a model missing**: a reviewer, a consultant or a chat model they had set up is not on Models, so a feature that used it is left with nobody, and the old page that would have shown it is gone — On an install that had reviewers, a consultant or question-consultant model of its own and saved chat models before the upgrade, open Settings after installing the new extension: it must open on **Models**, and every old reviewer, consultant and chat model must be a card there — a reviewer ticked for the stages it reviewed, a consultant ticked **consultant** or **question consultant**, a chat model ticked **chat** (and named on Chat if it cannot be run). The automated half is `catalogMigration.test.ts` (the reviewer rows kept, consultant and question-consultant definitions migrated into rows) with `chatPresetMove.test.ts` and `catalogChatStep.test.ts` (the chat presets); this item is the installed build reading a real person's settings. If it fails, see *Going back from catalog epic 5* below
- **2026-12-11 — a Team-server reviewer refused as a vendor the server does not offer** (was item 6), retired so the several-consultants check (item 13) could enter under the cap of twelve: it was a manual check of one settings field that crosses between two binaries, and the seam step of the main workflow (`npm run test:seam`, which writes the extension's own settings file and reads it with the real coai-mcp) and the Team server's contract suite now run both halves against each other on every pull request — the failure it names, the row id travelling where the server's own vendor name should have, cannot reach a release without one of them going red. Its text, for a future change of the same kind: A reviewer added from a Team server is refused by that server as a vendor it **does not offer** — the row id travelled where the server's own vendor name should have. It reads exactly like a typo, so the first hour goes into the spelling — Add a reviewer from a Team server and run one round. The round must produce an answer; a `does not offer` note in the panel is this item failing
- **2026-10-09 — the shared-instructions migration** (was item 11), retired so the catalog's upgrade check (now item
  12) could enter under the cap of twelve: it checked a one-time move (2026-09) whose own canary is the section
  *Local shared-instructions canary* below, and no release since has touched that path. Its text, for a future
  migration of the same kind:
  The installed extension reports the gate missing, or the installed MCP reviews only bootstrap text, after the repository moved to shared instructions — Open a neutral-layout checkout with the installed extension: its snippet must be current, and an older local copy must be reported as older. Run a code review using the installed MCP; its log must name canonical rule files and explicit omissions or missing mounts. Check the installed artifact, not the source build

## Running it

```bash
gh auth status                                   # item 1 reads the release through gh
export MCP_VERSION=0.18.17                       # the binary's own tag: mcp-v<version>
export SERVER_VERSION=0.5.7                      # the Team server's own tag: server-v<version>
node .agents/conventions/tools/post-deploy-check.mjs --target 0.33.1
```

**These three are the versions of the last run, not decoration — replace them with the ones you are
releasing.** They used to be three releases stale, which was harmless only while the items merely
fetched: since item 10 COMPARES what the box serves against `SERVER_VERSION`, a copied-out example
verifies the wrong artefact, and item 1 and item 9 read a release that is not the one being shipped.
(CodeRabbit, on the pull request that moved the stamp.)

`TARGET` here is a **version**, not a URL: what is being checked is what a user receives, and both
places a user receives it from are addressed by name rather than by host.

**Three numbers, on purpose.** The tags are `extension-v<x>`, `mcp-v<y>` and `server-v<z>` and they move
independently — a release of one is not a release of the other. A checklist that assumed one version
would check the wrong artefact half the time, which is how this item was written wrong the first time
and caught by running it: `gh release view v0.26.1` answered *release not found*.


## Local shared-instructions canary — 2026-09-10

Partial verification: extension **0.32.3**, MCP **0.18.16-sharedrules.20260910**.
Item 4 passes: the installed globalStorage binary reports that version and its SHA matches
`research/shared-rules-adoption-smoke.json`. Five real stdio contract cases pass against it.
The installed extension bundle matches the inspected VSIX, including all canonical gate-body
bytes. The (since retired) shared-instructions item's manual panel scenario and an existing editor host reloading are still open;
no existing agent/editor process was stopped. Marketplace and Team-server items are not
claims about this local-only installation.

Rollback uses existing artifacts, not a rebuild: install
`artifacts/shared-rules/before-install/connect-other-ais-0.31.18.vsix` with the VS Code CLI
(`code --install-extension <that-file> --force`), and restore the preserved MCP executable
from `artifacts/shared-rules/before-install/coai-mcp.exe` using the same atomic replacement.
The identical SQLite library was left in place. These task artifacts are local and ignored;
public release 0.31.18 and MCP release 0.18.15 remain the durable prior release sources.
