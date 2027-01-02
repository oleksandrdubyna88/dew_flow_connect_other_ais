# Changelog

> The next release of coai-mcp is 2.0.0, requested by hand with a `Release-As: 2.0.0` footer: the v1 data migration runs only from major version 2 (v2 epoch 1, E5).
> What changes for a person is in `RELEASE_NOTES_2.0.md` at the repository root.

## [3.7.1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v3.7.0...mcp-v3.7.1) (2027-01-02)


### Bug Fixes

* a local model without an address reaches vLLM, and the round limit counts a model's own limit ([#1289](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1289)) ([1e59abf](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/1e59abfbd97453f53a89f104182f90b3d8000cea))
* **mcp:** a work run clears the old green records of its repository ([#1290](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1290)) ([254d516](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/254d5162f7bc9df7600c5baa997782824953d858))

## [3.7.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v3.6.0...mcp-v3.7.0) (2027-01-02)


### Features

* **cons:** other models are asked at fixed steps of a work, and the log counts it ([#1283](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1283)) ([a4e785b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a4e785bc3c6674b5fd3945c4cda62fc8528803cf))
* **extension:** the map of the gates ([#1279](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1279)) ([13f76d2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/13f76d20a7e12fc6fcca0e5823ea73af16fc0699))
* **help:** every feature in five languages with pictures, and a tool that answers an AI ([#1284](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1284)) ([67507e0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/67507e04197a7cae2ecc646d2b51e9a407797330))
* **manual-tests:** a list of the checks that only a person can do, in rounds ([#1278](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1278)) ([af13ba4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/af13ba445abde2f220b1b12aef8de83957fda6a0))


### Bug Fixes

* **backup:** the folder a person chooses is the one the backup goes to ([#1282](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1282)) ([b8f72e1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b8f72e19d39736ae12a8498601961c8be161618b))
* **extension:** words that were untrue, a prompt the export lost, and a refresh that said nothing ([#1287](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1287)) ([61be0d7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/61be0d78ba10c4b86f28c0f526db18d35adf7e9f))

## [3.6.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v3.5.0...mcp-v3.6.0) (2027-01-01)


### Features

* **gates:** larger texts, a wide view, and a gear that keeps how a gate page opens ([#1267](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1267)) ([81b64e8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/81b64e84c6aca0a784593ef7915c06add3f3a13b))
* **gates:** paste screenshots into the note of a gate, each with its own words ([#1268](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1268)) ([cd19e51](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/cd19e51c1ced91d4bb072b9c55456f7fe2a101a4))
* **rounds:** the Review rounds page says whose rounds it shows, and Setup names every data folder ([#1270](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1270)) ([eb2f264](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/eb2f264c3b39e67a6de69de33153adc32873c7b9))

## [3.5.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v3.4.0...mcp-v3.5.0) (2027-01-01)


### Features

* **gates:** show which agent asks, go to its terminal, and say the problem first ([#1257](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1257)) ([1ea83c7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/1ea83c7fabd61889cef53e50a6f87405bac94d78))

## [3.4.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v3.3.0...mcp-v3.4.0) (2026-12-31)


### Features

* one compact page for both gates, in five languages ([#1249](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1249)) ([c201684](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/c201684a3c614c600658d018bd07d6c21727c3e6))

## [3.3.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v3.2.0...mcp-v3.3.0) (2026-12-31)


### Features

* **gates:** gate files and their decisions are kept in the database ([#1230](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1230)) ([0556844](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0556844ee7d53cd25c2a49b4a95a2cf1f27fe85a))
* **gates:** the sidebar shows only the gate files that wait, the log page shows what was decided ([#1231](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1231)) ([f1fd5dc](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f1fd5dcfd260d04ca19ed5d41c2639af9166162b))

## [3.2.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v3.1.1...mcp-v3.2.0) (2026-12-30)


### Features

* **gates:** a Windows window lists and decides the gate files of its WSL sides ([#1223](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1223)) ([b15a2d6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b15a2d6c86fc9064871c773ddc06d20fb29892fc))


### Bug Fixes

* **release:** the git-LFS tests give the same answer from Git Bash and from PowerShell on Windows ([#1220](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1220)) ([d4d3fa2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d4d3fa280f82b0fb6bd3c0193afb35c640ac7e76))

## [3.1.1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v3.1.0...mcp-v3.1.1) (2026-12-30)


### Bug Fixes

* **hooks:** the question hook and the band read the data folder that coai uses ([#1208](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1208)) ([ee0dbff](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ee0dbffc0423c90397571c47b8fddbfdb9752f75))
* **launch:** on Windows the programs coai-mcp starts leave the current folder out when they look for a program by name ([#1214](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1214)) ([67b1683](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/67b1683822bd1bafadb26348ff164c82047846f6))
* **rounds:** in the full-project mode every reviewer reads a sanitised copy ([#1212](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1212)) ([a2b9b3d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a2b9b3de98a93fa098447eab487cbda2a340c81f))
* **rounds:** no git hook or filter of the reviewed branch runs while its review tree is made or removed ([#1207](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1207)) ([24ef74b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/24ef74b657bb7bb06cc391b098b71c512d32a050))
* **rounds:** on Windows git-LFS leaves no hook files in coai's trees, and the suite is green there ([#1216](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1216)) ([323b22a](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/323b22abe1dbe12ba05f95b9b47934ad3c2754f8)), closes [#1201](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1201)

## [3.1.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v3.0.0...mcp-v3.1.0) (2026-12-30)


### Features

* **gates:** the design and architecture gate stages, their three tools and the model pick ([#1179](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1179)) ([6e496a8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6e496a8de1bcab5d23b0002ca4f3141208e843d1))
* **gates:** the reviewers of both gates see the project's committed code by default ([#1203](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1203)) ([2ffc7dd](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/2ffc7ddc124eb3c0b2b1b1b140cdc4acb6c7ddc0))


### Bug Fixes

* **agy:** the Antigravity default is Gemini Neon (low), and a refused model name says so ([#1200](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1200)) ([b84b580](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b84b58052b3c69aa29e4b72730319c0acc92d533)), closes [#1194](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1194)
* **gates:** review a redraw; show gate drawings whole, centred and readable ([#1195](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1195)) ([0c819c7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0c819c7f311a323f842656ff400ed4b53684b871))

## [3.0.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v2.4.1...mcp-v3.0.0) (2026-12-29)


### ⚠ BREAKING CHANGES

* **work:** a story is the last level of a work plan ([#1169](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1169))

### Features

* **gates:** the variants file, the allow-list rebuild and the gate page builder with its viewer kit ([#1176](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1176)) ([43b1d06](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/43b1d06fe529e3d9c92052c6b6d13a751bd1473e))
* **roles:** stop injecting the role table into the main AI; keep it as coai's own job settings ([#1164](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1164)) ([db5dfde](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/db5dfdebd0f4f2c34fc4fb6f3690a105b94f02ca))
* shared conventions without pins — coai keeps the copy, a short v21 snippet points at it ([#1162](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1162)) ([904b934](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/904b9344ffc1bb81a4d4ae8fd32edde81d6a7ae4))
* **work:** a story is the last level of a work plan ([#1169](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1169)) ([9c9b6f6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9c9b6f63f34d04436f8f2675143ab14b6420fc53)), closes [#1161](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1161)

## [2.4.1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v2.4.0...mcp-v2.4.1) (2026-12-29)


### Documentation

* **mcp:** 2.4.0 was tagged but never released; the same changes ship as 2.4.1 ([#1166](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1166)) ([507af97](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/507af978d172d30b6d9438284ea6acde904f705b))

## [2.4.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v2.3.0...mcp-v2.4.0) (2026-12-29)

> 2.4.0 was tagged but never released: its changelog entry was missing, and a tag is never moved. The same changes ship as 2.4.1.


### Features

* **consult:** a session may make 100 cons calls a day by default (was 10) ([#1151](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1151)) ([d0411f5](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d0411f569d4f8294b0dc6981169a7174188c31da))
* **gates:** new conventions and architecture reviewer prompts — measured better on 8 past changes ([#1152](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1152)) ([dea1283](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/dea1283ec3abeae3c05997225f3ee7ef769689af))
* **gates:** review_tests — the tests gate after the code stage, the count rule checked by the server ([#1137](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1137)) ([5c28d12](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/5c28d12dbdf9e1756f0490d7320e2b6c4d9d6991))


### Bug Fixes

* **mcp:** the server names the settings file it read — in providers and in the cons/consask cap refusals ([#1156](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1156)) ([c589db9](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/c589db985166295bfc87548e4e2050682bd4ece6)), closes [#1153](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1153)

## [2.3.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v2.2.0...mcp-v2.3.0) (2026-12-25)


### Features

* **backup:** back up and restore the coai data folder, with a Backup block in Settings ([#1118](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1118)) ([b9613b0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b9613b0e5737557f5dbab5ff5abd4f5d0f53b928))
* **settings:** Prompts & Commands and Plans move into Settings as tabs ([#1117](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1117)) ([79e6fae](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/79e6faee2a7877710a89a6f557a520e49bc7e6dd))


### Bug Fixes

* **agy:** agy finds a sign-in made in an SSH terminal: its launches carry SSH_CONNECTION and SSH_CLIENT ([#1130](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1130)) ([fdc6054](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fdc6054f9565a4152e51a0eb2299eb3e287f4ce6))
* **backup:** a worker waits for a state file it cannot read, instead of ending superseded ([#1125](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1125)) ([71a565d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/71a565df5a4eee0337b191f7103353029d84a0f6))

## [2.2.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v2.1.0...mcp-v2.2.0) (2026-12-12)


### Features

* **cons:** ask several consultants at once — a caller's first plus up to two more, as one group ([#1109](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1109)) ([69a6dd3](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/69a6dd329c44fa0e96faca59cb1a09466fdb79b5))

## [2.1.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v2.0.0...mcp-v2.1.0) (2026-12-11)


### Features

* a Claude Code hook lets the consultants answer the first question of a session; every other case fails open to the widget (v2 epoch 4 E1) ([#1095](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1095)) ([ca072d4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ca072d49c630dbe614b4fde76feb14195f18f6ab))
* Claude Code mod coai-band shows phrases, open failures and running consultations (v2 epoch 4 E3) ([#1094](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1094)) ([0a0d582](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0a0d58221b5903a19d0f896ea8d552edd85fa851))
* **extension:** local pages — the Prompts & Commands page on the UI kit, the server reader modes and the Secret findings tab (v2 epoch 4 E4) ([#1097](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1097)) ([9a9b3ab](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9a9b3ab28862463dace5d53de97b7b4f03cab880))
* **mcp:** v2 epoch 3 E2 — the coder: one task to green in a boundary unit, its key pool, the nested-repository and main-checkout guards ([#1054](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1054)) ([82b37bd](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/82b37bdf66b3b32212330c35dee70dbbed8deec1))
* **mcp:** v2 epoch 3 E3 — roles complete: scout, judge, codex and agy coders, failover, sign-in copies ([#1071](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1071)) ([89d1719](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/89d171909238e0dac1986ae5b21659e58b369f26))
* **mcp:** v2 epoch 3 E4 — adapters dotnet + node, coder hardening ([#1080](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1080)) ([48ff5c6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/48ff5c604ff3cdd1ece808ac6cb4805cdb78b8e0))
* **mcp:** v2 epoch 3 E5 — the parallel work scheduler: slots, candidate merge, gate and resolver, work runs ([#1081](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1081)) ([efe589e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/efe589e46681a4b86be61b13f058354aa064263b))
* **mcp:** v2 epoch-3 E1 — external-role jobs, router + failover, work-plan schema, BA role (draft) ([#1037](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1037)) ([afa7c81](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/afa7c8190e51e01f99f95125d80ac2610d1e16e9))
* **v2:** epoch 4 E5, the Plans page: plan tree with gate coverage per task, stale-safe polling, bounded page harness ([#1102](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1102)) ([967121b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/967121bad71a1c0a2cf26fb7e8623605fffd51c7))


### Bug Fixes

* **mcp:** the claude alias haiku is sent as its full id in plan mode, where the CLI runs Sonnet for it ([#1065](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1065)) ([7bd713e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7bd713e744fe2d4a6cc74172159338ab3b1dcc66))
* **mcp:** WorktreePaths.Same compares two real paths with the case rule of the operating system (Ordinal on Linux) ([#1053](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1053)) ([401bbf0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/401bbf0a3b3ae399715848008e7dac12964ed721))

## [2.0.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.66.1...mcp-v2.0.0) (2026-11-24)


### Miscellaneous Chores

* **release:** coai v2.0 integration ([#1036](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1036)) ([0ccaed6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0ccaed6d7965ca5863b8f96994c555af442d510c))

## [0.66.1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.66.0...mcp-v0.66.1) (2026-11-24)


### Bug Fixes

* **mcp:** the agy hook knows its own folder, looks only at local paths, and refuses a spelling Windows reads elsewhere ([#1023](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1023)) ([9721a7f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9721a7fef02f758ed165df42e0a9f85f084b5ce9))

## [0.66.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.65.4...mcp-v0.66.0) (2026-11-17)


### Features

* policy auto — the server never asks a person when the rounds run out (E1 of the auto plan) ([#1011](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1011)) ([92f1fa8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/92f1fa8f07940d3e4740fb22bfdd1bb3a4591f82))

## [0.65.4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.65.3...mcp-v0.65.4) (2026-11-16)


### Bug Fixes

* **mcp:** the agy read-only hook allows a reader only inside the folders it was given ([#1006](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1006)) ([2c84a46](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/2c84a462415ad091f18a2e70581056e6eaf12cdf))

## [0.65.3](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.65.2...mcp-v0.65.3) (2026-11-15)


### Bug Fixes

* the agy read-only hook allows read_file, agy 1.5.9's name for view_file ([#995](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/995)) ([4b7b051](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4b7b051da6b873cd5d8913871b74bb13b1561601))

## [0.65.2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.65.1...mcp-v0.65.2) (2026-11-13)


### Bug Fixes

* **antigravity:** read the review answer from structured_output, not the concatenated response ([#990](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/990)) ([539863e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/539863e2acf51062372580e0dedd5578e2eb7874))

## [0.65.1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.65.0...mcp-v0.65.1) (2026-11-07)


### Bug Fixes

* **tests:** the elevated-Windows pin reads who owns a new file, not whether the process is elevated ([#962](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/962)) ([72adc50](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/72adc50cc314f2c34e08d3f21ef32c9946093696))

## [0.65.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.64.0...mcp-v0.65.0) (2026-11-07)


### Features

* **tests:** E5 producer — owner-form run folders, the sweep, the Node wrap, and the guards and audit that keep them (S3, S2-B, S4, S5, S6) ([#945](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/945)) ([825504e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/825504ebda8f1fa9ddf497d2fa2df35271a4d702))

## [0.64.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.63.0...mcp-v0.64.0) (2026-11-06)


### Features

* **commands:** a plan of more than 3 epics builds a core, then a proof, and keeps the rest as candidates ([#952](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/952)) ([da21361](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/da213614ce6356cd80b5ef9674829d5782dd9697))
* **kimi:** Kimi Code as a consultant and a question-consultant row (S5) ([#839](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/839)) ([e1ed0ed](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e1ed0ed6c98674b29212135fedd995b1dddf52e9))
* **ledger:** the round-counter tail's plan, and E3 — every ledger line says what it ran with, why it was cancelled, and money per consultation ([#904](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/904)) ([eb85d5f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/eb85d5f69f07a5a1f80a663d9993196f762bd564))
* **native-linux:** E1 — trusted measurement instruments, and the admission's shared plumbing (no runtime admitted yet) ([#914](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/914)) ([3fc30be](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/3fc30be3b3abdc1f89713d9a0aa85e61d525e564))
* **rounds:** both stores counted, and launches per round (round-counter tail E6) ([#918](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/918)) ([770abbc](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/770abbc679e6aafc6ef6a26921e6bbd32c766613))
* **tests:** E5 stage A — the age-only coai- test sweep is retired; a one-off clean-up removes only what a person picks ([#940](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/940)) ([d02ed40](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d02ed40e643ec61cd48142ca1427a175d7054a39))


### Bug Fixes

* **agy:** the Antigravity default is a model agy offers ([#911](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/911)) ([7d691fe](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7d691feec1fbaaca7623e5e8cc1045ac19c4b30c))
* **gate:** only an answer on the notice card releases a held gate (security) ([#920](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/920)) ([4f13772](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4f13772d87780ff1dc646eb37343f20a0a4a06d4))
* **mcp:** a spent MONTHLY Kimi quota reads as a spent quota (story 5) ([#915](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/915)) ([25db741](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/25db741c50a8b507622b5fa1da4a1f7e641adfdb))
* **mcp:** the quoted stderr line is redacted whole before it is windowed, and a spent quota stays hopeless ([#917](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/917)) ([151cc65](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/151cc652602a996098dc1083bba3c4efaf61576d))
* **mcp:** the spent-quota plan's last tails — stderr evidence in every note, no parenthesis of ours, Moonshot ids masked whole ([#921](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/921)) ([5d226b3](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/5d226b387d055b0fa20613c411831838a3ab14a3))
* **security:** a link's target path is resolved root-down — the document reader, the worktree guard and the read root no longer pass a chained link out of the root ([#938](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/938)) ([83f4052](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/83f40529b4430f6d4959b69b89a609a8c3b6b1ba))
* **server:** E3 — atomic record and session writes, a busy settings reload keeps the last good, rounds remove their empty folders ([#913](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/913)) ([0426984](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0426984a1b7004d7ab11e614ba8a85c7fa082ba4))
* **storage:** busy_timeout before journal_mode=WAL — the switch waits inside SQLite instead of being retried by the provider ([#948](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/948)) ([ae52bd5](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ae52bd55f7406d60c1905063d123946fc2cca59f))

## [0.63.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.62.0...mcp-v0.63.0) (2026-10-21)


### Features

* **authors:** E3 — the caller's transcript is read, counted and never leaves as text ([#867](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/867)) ([66801bd](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/66801bddadb40d1e41b0b8cefe55574f0a1b6633))
* **authors:** E4 — attribution: who owns each message and write ([#862](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/862)) ([2e47d99](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/2e47d990bd3a863c4c8b7f435f58db82e027c2f7))
* **authors:** E5 — the round stores who wrote the code ([#863](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/863)) ([bc5b367](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/bc5b367df5c80144c0db094c00fab3faa7a12a23))
* **authors:** E6 — the authors report ([#864](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/864)) ([20c35f0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/20c35f0264d5d866c92730ec12e12778b3a60289))
* **authors:** E7 — the backfill, backup first ([#865](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/865)) ([42eb3a9](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/42eb3a95a670a7ad4cf1349ec9f4bbbde9e7e934))


### Bug Fixes

* **kimi:** a spent Kimi quota is not reported as a lost sign-in ([#900](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/900)) ([4dbfba4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4dbfba4d97ae68d022fac4cfd3ab5047fac71699))
* **launcher:** a fast macOS child is not 'not started', and no test run sees another ([#893](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/893)) ([e86fe17](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e86fe17f86bfad9e154237141e3c0d4a1819e78b))
* **report:** --table prints no control character from an --add file ([#896](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/896)) ([9134099](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9134099c02b20d855b8bee2183e8756aed9c4ba7))
* **store:** a session file keeps what a newer server wrote ([#868](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/868)) ([fbf98e2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fbf98e2a822ec7c9e29b2e8176790901df412e3a))

## [0.62.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.61.0...mcp-v0.62.0) (2026-10-19)


### Features

* **consult:** a Vibe disk row reads a folder of repositories ([#887](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/887)) ([38ecd4e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/38ecd4e114f8cdb0ba145b39b936e87e3463dbc2))

## [0.61.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.60.2...mcp-v0.61.0) (2026-10-19)


### Features

* **kimi:** Kimi Code on a WSL2 host ([#879](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/879)) ([cb9ec8b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/cb9ec8b652ec86afda7eac875ba80193eaf7a494))

## [0.60.2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.60.1...mcp-v0.60.2) (2026-10-19)


### Bug Fixes

* **ledger:** a local review line carries its round ([#877](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/877)) ([bb279e3](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/bb279e3dbd7bdeaa49a2aa9d8ba6038415867f0b))
* **settings:** one bad field in a reviewer row costs that row only ([#866](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/866)) ([6c3d913](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6c3d913ad8959937d80aa8531c6672ade2e8d829))

## [0.60.1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.60.0...mcp-v0.60.1) (2026-10-18)


### Bug Fixes

* **round-counter:** rounds per 1 % keeps a plateau's rounds and is pooled (story 6.2b) ([#860](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/860)) ([ca9b7c1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ca9b7c1ec5ae706ab10e7d81cb01b4ef25e51d70))

## [0.60.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.59.0...mcp-v0.60.0) (2026-10-18)


### Features

* **rounds:** a reviewer is not sent more than it can read ([#856](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/856)) ([2b302c6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/2b302c65e833a1df3a382fb8991fe89149713951))


### Bug Fixes

* **review-trees:** round and review trees survive a tracked path longer than Windows' MAX_PATH ([#852](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/852)) ([820a742](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/820a7429b0c7a42ef3deb86ddbd7d127b3021aca))

## [0.59.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.58.0...mcp-v0.59.0) (2026-10-17)


### Features

* **rules:** raise the reviewer-rules budget to 90 KB ([#848](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/848)) ([37084e6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/37084e672b91456052cf92404fad3d55bc76e4ae))
* **vibe:** Vibe on WSL2 — the sign-in link, host admission, extension texts ([#842](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/842)) ([30bdc7c](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/30bdc7cc54ab34d7787d0de3d0aea229af480be8))

## [0.58.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.57.0...mcp-v0.58.0) (2026-10-16)


### Features

* **plan-gate:** review_plan reads the committed plan itself and proves the reviewers got it whole ([#837](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/837)) ([03ec1c1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/03ec1c1a56d3a6457f278140c46e3e1d04241b9e))
* **plan-gate:** the round history, --log and the Rounds page say what each plan round reviewed ([#841](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/841)) ([095ebd6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/095ebd6d4ef843d3b1088b5eae275a8fcfd6539b))

## [0.57.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.56.0...mcp-v0.57.0) (2026-10-16)


### Features

* **kimi:** Kimi Code as a coai reviewer, on the person's live sign-in, never endangering it ([#817](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/817)) ([45decee](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/45decee37251f83f0f6910b9632f0e63b40fabfb))

## [0.56.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.55.0...mcp-v0.56.0) (2026-10-15)


### Features

* **e1:** caller transcripts measured on both sides, sanitised fixtures and their guard ([#828](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/828)) ([509b9b0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/509b9b007a0fd32e949f81add323a218229447c6))
* **e2:** every code round records the size of its change, and each reviewer's effort ([#829](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/829)) ([4baba7b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4baba7b217910a63d5b296b98208a98b8ba46ab4))


### Bug Fixes

* **vibe:** a Vibe home stays under MAX_PATH, survives its second turn, says what refused it, and lives in a private folder ([#823](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/823)) ([5d8a24d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/5d8a24da559024fa5c18d5289ac3956cf8fb9afd))

## [0.55.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.54.0...mcp-v0.55.0) (2026-10-15)


### Features

* the Team server reads each vendor's quota gauge under the slot's lease, and the extension shows it and when the quota comes back (round counter E6) ([#790](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/790)) ([e68dd2e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e68dd2e370213d64f5bca62e95263bdfd484ee63))

## [0.54.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.53.0...mcp-v0.54.0) (2026-10-14)


### Features

* Mistral Vibe as a consultant and a question-consultant row; consultant homes have a bounded life; the live round's two defects fixed ([#811](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/811)) ([ea86af7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ea86af70f2fa4f6b64ff5d37829da8df44d908bb))

## [0.53.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.52.2...mcp-v0.53.0) (2026-10-13)


### Features

* Mistral Vibe as a coai reviewer — the owned home, the round's snapshot, one-press install per OS; Kimi measured and re-planned ([#803](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/803)) ([0312d06](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0312d0637991ff65a42096c97f9c490fe11b1c7d))

## [0.52.2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.52.1...mcp-v0.52.2) (2026-10-13)


### Bug Fixes

* the local consultant test owns its answers directory ([b984f98](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b984f986d8b60296e0ae22b451d4cccadd7f4696))

## [0.52.1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.52.0...mcp-v0.52.1) (2026-10-13)


### Bug Fixes

* every local launch is told the panel's effort, and a cut answer is named ([8d1af40](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/8d1af40f31f084393033e547e098e14f4479d873))

## [0.52.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.51.0...mcp-v0.52.0) (2026-10-13)


### Features

* the split order follows the subagent model tiers — Fable splits epics and specs cornerstones, Opus judges, Sonnet writes ([#792](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/792)) ([d9a8cda](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d9a8cda7ab0ad368609a8e59f18f40933b08a0ba))

## [0.51.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.50.0...mcp-v0.51.0) (2026-10-13)


### Features

* **server:** the ground for Vibe and Kimi — a sanitised review snapshot, the Kimi ACP bridge, a spent balance named ([#785](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/785)) ([289fdfe](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/289fdfe58343ddeb01669065d950bcfd26b16513))

## [0.50.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.49.0...mcp-v0.50.0) (2026-10-12)


### Features

* the Security lane names its reviewers, the server words a stranded pick, and no mode creates a missing named data folder ([76e393f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/76e393ffab52c1047cc1d575dd8e18ffc49eb5a9))

## [0.49.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.48.0...mcp-v0.49.0) (2026-10-12)


### Features

* a round has an identity across the wire, and no job starts without budget (round counter E4) ([#766](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/766)) ([722fc59](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/722fc5975b4b203250e10c1cd01ebc2c19e88ccd))
* the Team server counts rounds per vendor and window, and a stated reset is read, shown and never waited out (round counter E5) ([#773](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/773)) ([bb95c1c](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/bb95c1c4074a9e3d09d09412e8d4674f09bb9438))

## [0.48.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.47.0...mcp-v0.48.0) (2026-10-11)


### Features

* **tests:** local test runs take at most 8 workers, at lowered CPU priority ([#757](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/757)) ([328703f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/328703faf67d84ebb55944922215925157dc85aa))
* the ledger tells the truth — whole usage, end causes, one line per paid launch, what each ran with (round counter E3) ([#761](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/761)) ([8d086c5](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/8d086c510518de52e7786f0d0b8ebd7f9a323a64))

## [0.47.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.46.0...mcp-v0.47.0) (2026-10-11)


### Features

* a missing path of this OS is said at every start and marked bright on the Settings page (paths per side E5) ([#752](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/752)) ([a33edd7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a33edd7ef895e8d6b1ec96fc8dcbcea1ffa678bd))
* every round is counted — the local counter, the Rounds block and the card line (epic 2) ([#750](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/750)) ([132acd1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/132acd18457fbd55661bd8b5a6bb5becbe2ff2dc))

## [0.46.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.45.1...mcp-v0.46.0) (2026-10-10)


### Features

* every path in the settings follows the other-side rule (CLI paths, watched folders, the shared data directory) ([1f2c866](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/1f2c866f81393b2c2758c073852d6ef6bd64a718))

## [0.45.1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.45.0...mcp-v0.45.1) (2026-10-10)


### Bug Fixes

* a question-consultant root of the other OS is skipped on this side, not refused ([#733](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/733)) ([928ba95](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/928ba95af253bf08c1cc1d4971d87c09fc2d6aa5))
* **mcp:** the vault key reaches creds on stdin, never on its command line ([#736](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/736)) ([21b959f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/21b959fb279ef800df7621f171a2a5ddfeae95a8))

## [0.45.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.44.2...mcp-v0.45.0) (2026-10-09)


### Features

* an antigravity consultant searches through coai (list and search, read-only, same conversation) ([#712](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/712)) ([6c8bdef](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6c8bdefab795f2c57808c3bc8846e24ea79e639c))


### Bug Fixes

* an agy launch cannot write inside its roots — a reader agent and an allowlist hook ([#716](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/716)) ([ec1c912](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ec1c9122b00b85782e803278da108b008622c652))

## [0.44.2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.44.1...mcp-v0.44.2) (2026-10-07)


### Bug Fixes

* **fast-mode:** codex 0.110–0.130 are never told the standard tier they refuse ([#702](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/702)) ([652b127](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/652b127016f499e3f349b7a8f1d330a9ed5d4195))

## [0.44.1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.44.0...mcp-v0.44.1) (2026-10-07)


### Bug Fixes

* **mcp:** an idle server reads nothing, and initialize is answered at once ([#690](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/690)) ([293f55f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/293f55f718ba89093241be12fabf6fff0cba48e2))

## [0.44.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.43.0...mcp-v0.44.0) (2026-10-07)


### Features

* **api:** api rows can stream their answer, switched per row on the new model card ([#689](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/689)) ([0f4efc7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0f4efc754eab1e334601ac17cff5775b62c3f8c8))
* **extension:** the reviewer list grows into the model catalog (epic 1 of 5) ([#681](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/681)) ([cb465a0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/cb465a0ef4d1b2a39e499c0d41139e39ed6b6548))
* model catalog epic 2, part 1 — runtime-true resolution, --features, Bugz by runtime ([#686](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/686)) ([ef2a391](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ef2a39199c558cdcf67e8bd2031d8436c04b8eec))
* model catalog epic 3 — the new Settings page (preview): shell and Models ([#687](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/687)) ([a3ac5b0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a3ac5b01bb150a9605d84dcc6c2fc3b4b6ef2b37))
* model catalog epic 4 — the feature tabs and the chat use the catalog ([#688](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/688)) ([c3c0d52](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/c3c0d52236f1c716aaeee442cae887ffc1217cc0))
* per-model fast mode — Off by default, On, or as the CLI is set (new Settings page) ([#693](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/693)) ([bfcc1ba](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/bfcc1ba05bd1daa3c7715b9e65ded5bd8541a805))


### Bug Fixes

* **mcp:** a silent antigravity question row is continued once, as a consultation is ([#692](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/692)) ([b243b3d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b243b3d7ea6da6ebf023e5302245f326c47ddbca))
* the Question consultant section resolved its rows against the current ([c3c0d52](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/c3c0d52236f1c716aaeee442cae887ffc1217cc0))

## [0.43.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.42.1...mcp-v0.43.0) (2026-10-04)


### Features

* **security:** redteam-general is a shipped "always" prompt, first in the catalogue ([15bf55a](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/15bf55afa87c8e5686f1c6272da24a91f05207f3))
* **security:** the card model, the prompt files and a lane that stores only what changed ([4fa0cb0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4fa0cb0391797541aaa85ce2ded77ae834075b67))


### Bug Fixes

* **security:** the prompt-text reading and its seam, as the PR review asked ([3bf52c2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/3bf52c26bb5038bb8af6cc1f074f3782321fb714))

## [0.42.1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.42.0...mcp-v0.42.1) (2026-10-04)


### Bug Fixes

* **release:** the mcp release builds on its Windows runners ([#667](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/667)) ([ab193f9](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ab193f98b8e1cda4410a55bf4e62684fdc5cd64a))

## [0.42.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.41.1...mcp-v0.42.0) (2026-10-03)


### Features

* **consult:** the consultant works on every vendor, and says why when it cannot ([#662](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/662)) ([d8116bb](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d8116bbdbaf94c563d069b80dd9f65bfa1206ae9))

## [0.41.1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.41.0...mcp-v0.41.1) (2026-10-03)


### Bug Fixes

* **extension:** the card says who wrote it; the AI's own questions leave the panel ([b17cabf](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b17cabf92378fc46e8598b010f8f0993787458a2))
* **mcp:** ask_human cards only the gate's question; the AI's own questions go back to its chat ([07d20c3](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/07d20c34530860234607e562053e856d1f48abf3))

## [0.41.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.40.5...mcp-v0.41.0) (2026-10-03)


### Features

* **question-consultant:** --log carries the questions, for the Logs page's Questions tab ([fb284d1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fb284d1c3c971b1f09df979f5205fb5eca8192d2))
* **question-consultant:** S1 — capabilities as data, one confinement planner, the sanitisers, the api answering runtime ([f8aaf26](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f8aaf2662a47f786b27067d124e396e99da3676e))
* **question-consultant:** S2 — ask_consultants, the fan-out, its record store, the twelfth tool ([f69e3ee](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f69e3ee687ed7f5d67c26bf2576a2e850a061eee))
* **question-consultant:** S3 — the door to the person: the phase-aware gate, the 15-minute wait, escalation retention, the autonomy order ([a53c1bc](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a53c1bc1789a7f96e8fdbb1c72bb09b69117eeb7))
* **security:** add twelve conditional review modules alongside the gate ([100b4b6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/100b4b675cc4f19a813f5c29e91f6c5713194870))


### Bug Fixes

* a port somebody else holds ends both HTTP hosts with exit 75 and one line, never a crash ([8cc4f49](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/8cc4f49216f8e33da5b1fc4e8f5744ce36d524a5))
* **mcp:** a round refuses a codex row on an endpoint that names no model ([#655](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/655)) ([391c6f3](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/391c6f3606da36d3c1422668bf13bdf0ff12da49))
* **question-consultant:** a Codex row needs no acknowledgement — the flag is enough ([0d99477](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0d99477f88cac7c3a3209298313547520cd6eb11))
* **question-consultant:** a production-risk question past 4 KB still runs the consultants beside the card ([1bc1513](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/1bc1513f73cdd32743864b997077eef2294dbf27))
* **question-consultant:** S4b correctness — one wait, held cards kept, the proof spent once, nothing consults for ever ([4c04ed4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4c04ed4c762ca444962ffba5f04e0a3314fd5ed9))
* **question-consultant:** S4b security — the question is secret-checked, roots are judged at their target, advice is redacted ([4c03ab5](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4c03ab56d78c630bc6d21e43ee4e309e02d922f4))
* **question-consultant:** the retention count on an unordered listing, DOTNET_ROOT on the Unix list ([04126cc](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/04126cc6eb2e77b1146dcd597f137c03d1746d49))
* **security:** a lane-only round needs the lane's budget, and only two stages have a lane name ([6e615ce](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6e615ce76793c10b02636522ee4a2781bc18989f))
* **security:** align the local response schema and clarify evidence scope ([9ebfe7d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9ebfe7d6d1a18902e45d1fc5caa42d9ac4c70a82))
* **security:** isolate the audit target and require usable local replies ([a6215bd](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a6215bd91eddff3b1964436b0797f2df80675011))
* **security:** preserve pre-lane findings when resuming sessions ([795c8dc](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/795c8dc6f4952ac589bc36783e9e44017cccba15))
* **security:** prioritize source and require concrete audit evidence ([4c905da](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4c905da1d8e179e20fd6447c649aff2ec92b3813))
* **security:** prompt overrides, pairing refusals, source reads and boundaries ([9cda932](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9cda9322a9a2c0d4ba981c5a2daa772287aa796b))
* **security:** report uninspected trigger coverage and honor cancellation ([86fb6fb](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/86fb6fb7bc85d2101926335d87d8641e685118b5))
* **security:** require SQL shapes instead of generic database prose ([fb3964f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fb3964ffdcd81fcafb0bc4352770a63299a293b4))
* **security:** route audits from code signals instead of prose ([681eee4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/681eee4572e40dc6910e93dd9e3df6f8aba5f471))
* **security:** the lane's budget never extends the ordinary roles' ([5b00a18](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/5b00a18dd70ffe41101c59d70c5cd3b750ee32d4))
* **store:** the evidence column is schema step 18, and a preview database that numbered it 17 still opens ([dd6c51a](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/dd6c51a4da77eba64f29aa276f9c8e84692f3f2a))
* the bind-failure line is one ASCII line on stderr, with no stack and no dropped log call ([e21d4bc](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e21d4bc57d0515c82e706e9d769e81f265631b00))


### Performance Improvements

* **question-consultant:** S4b performance and reuse — the outline only for an api row, one record-directory helper, one prompt-id rule ([a4284cf](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a4284cf81281dc89e1981f2ed415b4f221ebf516))

## [0.40.5](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.40.4...mcp-v0.40.5) (2026-10-01)


### Bug Fixes

* **mcp:** read the vault key from the settings file the panel writes ([3b7faa0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/3b7faa0bc9dfc864d99cf355781421bd978779d7))

## [0.40.4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.40.3...mcp-v0.40.4) (2026-09-30)


### Bug Fixes

* **mcp:** a failing Claude CLI reviewer says why — the reason in its JSON envelope ([fc129a1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fc129a188be62373e8ec4438658c701c6b162d8d))

## [0.40.3](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.40.2...mcp-v0.40.3) (2026-09-29)


### Bug Fixes

* **extension:** the code round's fixes; the Settings-page plan is promoted ([e91b207](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e91b2078d8863e3d9592cc60d8fe41dbbe5d31d8))
* **mcp,server:** messages name ConnectOtherAIs &gt; Team servers / Consultant / MCP server (S4, part 1) ([7310aff](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7310affe3f45749e1def7d03a20c8d18611cf7b3))

## [0.40.2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.40.1...mcp-v0.40.2) (2026-09-28)


### Miscellaneous Chores

* **mcp:** mcp-v0.40.1 never shipped, 0.40.2 carries the same code ([#605](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/605)) ([c4286fa](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/c4286faaa0ab6395f0a5075b3e126314558619f1))

## [0.40.1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.40.0...mcp-v0.40.1) (2026-09-28)

> Never shipped — both Windows builds passed their tests and then ran out of the 15-minute build limit (now
> 30) before uploading. 0.40.2 carries the same code.


### Miscellaneous Chores

* **mcp:** mcp-v0.40.0 never shipped, 0.40.1 carries the same code ([#599](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/599)) ([cc85282](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/cc8528238ff3d4c4b3a9bde695b68d09abf2a42e))

## [0.40.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.39.0...mcp-v0.40.0) (2026-09-28)

> Never shipped — the tag was cut before its changelog note, and the release guard refused it with nothing
> built. 0.40.1 carries the same code.


### Features

* **api:** each API vendor calibrated and a module of its own — the measured dialects, the 20-minute cap, per-model settings ([6c7571f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6c7571f36e96d2a9fb074164a58025aa001df3c5))
* the feature review, epic 3 — source on demand, the second round only when needed, the person's side ([9cb01a2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9cb01a2bf17fa5ca72cc59050427bf989bdf96e3))


### Bug Fixes

* **api:** a call that ends before the vendor reports usage is "usage not captured", never 0 tokens or $0 ([95a38a4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/95a38a4ab79b5ce7a4b26f5a078234b813712dc5))
* **api:** the code round — a malformed completion keeps its usage, an unreported usage is unknown, the environment's effort keeps its meaning ([60f5c15](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/60f5c1548e66c43d82f75a660ff81e7300123a21))
* **consult:** a turn that never returns ends, and its record can be closed ([e757d67](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e757d672a7369c125903b678e887491293e4614d))
* **feature:** the head reviewed is the checkout's, and a submodule is not a deletion (§9.30, §9.31) ([#596](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/596)) ([d936653](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d936653983f1fe9277b71e11365d5ddb18fe5fdb))

## [0.39.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.38.0...mcp-v0.39.0) (2026-09-26)


### Features

* **consult:** every surface says the consultation's kind ([261f08c](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/261f08c1598b30302d59fdadeda79d2ea9b80931))
* **panel:** a "?" on every consultant and cadence setting, and the docs name the kinds ([98c60e6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/98c60e624e33474ddcc6a830adc024ccdfee4321))
* the feature review, epic 2 — review_feature, the hybrid pack, the gate's history ([726943b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/726943b57d6be506c9c69cf4ac38b69e58b75992))


### Bug Fixes

* **consult:** an idle consultation closes while the server runs, and every limit is pinned ([fcf5a56](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fcf5a561e2bb5194140fced32a6efe85750b5202))
* **consult:** expiry decides under the lock too; the ? click is measured in a real browser ([8f3f259](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/8f3f259e05d18d3a4715d79d7efa1afd9860883a))
* **consult:** the sweep decides under the lock on a fresh read; a checkbox's ? sits outside its label ([231bfc6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/231bfc69eefe63d0df5a044c960e170fb196813b))
* **server:** a repository reached through a link is its own top level; two Sonar findings ([119028c](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/119028c48c000dedd627e884d7d0e0162d002f36))

## [0.38.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.37.0...mcp-v0.38.0) (2026-09-26)


### Features

* **cadence:** a --cadence one-shot answers what status answers, for the sidebar — epic 4 story 4.2 ([128a51c](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/128a51cf5433c28c14bcee259a93c152ad205520))
* **consult:** a consultation says what it is for, and the gate can tell whether a group had one — epic 2 ([367f868](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/367f8685a8112b081d25028049f7df75acc723a2))
* **gate:** a code review can be run again for new commits, and a lost reply read back (S3, [#490](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/490)) ([aa4b0a6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/aa4b0a6ab01957686655bd6ad2d454fcc4816db4))
* **gate:** nothing to review is said, never passed (S1) ([61c22f2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/61c22f2c969686fea722845bf54dac99d31221be))
* **gate:** one mutating call per session (S4) ([4181cdb](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4181cdbfaca8e4b4b9add5ceb51e2bf7d5f4fd65))
* **gate:** the consultant's cadence is counted, ordered and sized — epic 1, pure core ([7e5e399](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7e5e399c575bc33e295f96e0455bdb6cc9ba7d7c))
* **gate:** the consultation cadence reaches every review reply and, in require, refuses — epic 3 ([b1bc8a3](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b1bc8a3cf7cee9c288ead6dc71a9d24419f22119))
* **gate:** the local reviewer stands down when the cloud reviewers found almost nothing ([#485](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/485)) ([b30bba7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b30bba7e9a942b9fe481cad71b53fc955ccf4ddd))
* **gate:** the split is sized honestly, gated once per epic or per task, and written down ([#131](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/131)) ([f84280c](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f84280c1ba058f14bbf7737c09e0969011cdf4d8))
* **gate:** the split order names the caller's own strongest model ([#117](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/117)) ([fdaec38](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fdaec389c040225cfb41da5bd2df9e513a6f93e9))
* **log:** a consultation says in the log what it was for — epic 4 story 4.2, the log half ([1fe661c](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/1fe661c8e040deb23955f7c050e2fe13073a9fdf))
* **log:** a period switch on Conversations, Consultations and What it keeps missing ([e46af4a](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e46af4a52fb8ab82bc2469e25add808fbb77fa41))
* **scheduler:** local reviewers get their own lane, so the next one starts when the last one ends ([7383800](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7383800434c9307ce8b38199c3e4e2e9162adff7))
* **server:** a run that dies is recorded, and a crash is written down (S8 epic 3) ([#471](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/471)) ([f82566f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f82566fad8da89e698a8695cb3b9de96e007a445))
* **server:** the gate's orders are data a person can reword, and a person can add their own ([#467](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/467), Epic A) ([30bd43b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/30bd43b93525bc04cefb3d91984ba6efff7415ba))
* **snippet:** the consultant half is read from the conventions mount — epic 5 story 5.2 ([13ebd82](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/13ebd823a96cbf00b98222610498c3e1c2c87b21))
* the feature review, epic 1 — honest stages, an api runtime, a seven-language outline ([d8c0bca](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d8c0bcaada76949a24d4ce94b1c6e5e32467872f))


### Bug Fixes

* **cadence:** a risk story is stored as consult keys it; the desk within the complexity ceiling (PR [#549](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/549)) ([3c03704](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/3c037048961010daf686da5a3aed800ce1ef9d77))
* **cadence:** the one-shot's silent noticing is composed in Program, as every other one-shot's is ([7c52f21](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7c52f21818fe1f0b09d0aa55bb1e007bf8ad92b1))
* **consult:** a sibling's git bookkeeping no longer withholds a consultation ([#376](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/376)) ([947bc54](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/947bc549d978becc343626e6d2c784e3684a193e))
* **consult:** config.worktree is watched, and a value's order still counts ([#376](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/376)) ([ed8d191](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ed8d19114aefd1025c8c6341af092289150a42b1))
* **gate:** a stood-down local row does not spend its lens ([#485](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/485)) ([09b38f3](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/09b38f3f22328bda0934a0f91c62eff090412219))
* **gate:** count a cloud outcome before reporting it; the stop-local switch is not an order ([#485](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/485)) ([0872768](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0872768b4fa8041db84d526be242dc19e4a377bd))
* **gate:** the code review of [#117](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/117) — a picker choice reaches the setting, two spellings of a kind do not throw ([471357d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/471357deb63bc1b61d63f40aa2f7e6fa6b47017e))
* **gate:** the code review of [#131](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/131) — orders survive a tick, phases count, every size is recognised ([56ae55d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/56ae55d542c10d9c2780bb6f6537f84c522262c3))
* **gate:** the code round's five — an unread checkout is said, and `again` reads under the claim ([ce16489](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ce16489808f8e80690c6e2026d4c56fcc8f7c7ab))
* **log:** one period rule for page and host, and no counts under another period (code round) ([6cba81e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6cba81e6d5bbe49e938971890ebc7231193d2d94))
* **remote:** a claim another process holds for an instant is still read ([#462](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/462)) ([48e8344](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/48e834483c5425bdfee460cbc9042bcfa6cf6d53))
* **remote:** the claim doc states the 50 ms hold, and the refusal test is its own predicate ([#462](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/462)) ([a8140ab](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a8140ab1a38cc4835923774da745c5390d403d07))
* **review:** a review tree behind a link is still ours ([#470](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/470)) ([7739069](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7739069571c8384e9f780e48599c8f71358fd5b6))
* **reviewers:** an agy reviewer whose command was auto-denied is asked again in the same conversation ([#504](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/504)) ([9406838](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9406838f8af21e427e9c26336a6550b2e2970a52))
* **roles:** a role is not switched on without a question to ask ([#338](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/338)) ([dfb4479](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/dfb4479688c422281658696c2b12c931e67a6f03))
* **roles:** the refusal says what to do, and one press is one command ([#338](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/338)) ([ac554d2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ac554d2360e15b6b41b607d5549654e927fa5014))
* **runners:** the MCP-server reader's patterns are generated and time-bounded ([#514](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/514), Sonar) ([9851b3a](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9851b3af66990916353e3600344fbe1b2ab350ec))
* **server:** a signal ends the server cleanly; reviewers start no MCP servers ([#514](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/514)) ([89b4986](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/89b49860d4c810efb1c81a7a46a09c8034749d51))
* **server:** the stop really takes the ordinary road; the codex reader never invents a name ([#514](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/514), code round) ([b35c580](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b35c580b12b0d96cf59f77f422e8882f0ce73bfe))
* **tests:** a counted retry counts only what it was told to lose ([#520](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/520)) ([ee35420](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ee3542062dff0d8f70eead9b36466e7d1731e3d0))
* **tests:** a poll waits out a notices file a live server holds ([#512](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/512)) ([057ccd4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/057ccd4a0731e25010e7276f7d776e35c7b5143a))
* **tests:** the new case pins the FIRST loss, not the only one ([#520](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/520), code round) ([3a683e5](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/3a683e50239e8d0e4bb0dc920cc189afa279d301))
* **tests:** the notice reader is its own helper; an empty line fails too ([#512](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/512)) ([7725ba4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7725ba408c705efa149ba83acc7fcaf7efacc166))
* **tests:** the shim tests' stub survives a bad request and says what it saw ([#462](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/462)) ([fc12afd](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fc12afd3b1e3c7b60a25d4ab36a7d9698b53c60b))
* **tests:** the write-failure test breaks a real write; any accept failure is journalled ([#462](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/462), code round) ([fd8c0f0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fd8c0f0f4adb3a4b8ce84cc7ebdaab9a936a61f0))
* **worktrees:** a failed round's tree never blocks the next attempt, and never masks a verdict (S2) ([e86dcf7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e86dcf7a7895efc97203001444332dde30ca387e))
* **worktrees:** a link's target is resolved again, so no link on the way is missed ([99ba9f8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/99ba9f82f6562f2acfc8b77a61d9b6e0ce32e9bb))
* **worktrees:** split and trim paths on this OS's separators only ([ff295bd](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ff295bdae19d090495d336a20f5a159c4eee0b5d))
* **worktrees:** the sweep knows its root by any name, and the held-tree paths run on every OS ([fcc58e7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fcc58e7161eb759f3e2596fbb58abedf9c641f33))

## [0.37.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.36.0...mcp-v0.37.0) (2026-09-25)


### Features

* **consult:** a consultation says what it is for, and the gate can tell whether a group had one — epic 2 ([367f868](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/367f8685a8112b081d25028049f7df75acc723a2))
* **gate:** a code review can be run again for new commits, and a lost reply read back (S3, [#490](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/490)) ([aa4b0a6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/aa4b0a6ab01957686655bd6ad2d454fcc4816db4))
* **gate:** nothing to review is said, never passed (S1) ([61c22f2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/61c22f2c969686fea722845bf54dac99d31221be))
* **gate:** one mutating call per session (S4) ([4181cdb](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4181cdbfaca8e4b4b9add5ceb51e2bf7d5f4fd65))
* **gate:** the consultant's cadence is counted, ordered and sized — epic 1, pure core ([7e5e399](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7e5e399c575bc33e295f96e0455bdb6cc9ba7d7c))
* **gate:** the local reviewer stands down when the cloud reviewers found almost nothing ([#485](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/485)) ([b30bba7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b30bba7e9a942b9fe481cad71b53fc955ccf4ddd))
* **gate:** the split is sized honestly, gated once per epic or per task, and written down ([#131](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/131)) ([f84280c](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f84280c1ba058f14bbf7737c09e0969011cdf4d8))
* **gate:** the split order names the caller's own strongest model ([#117](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/117)) ([fdaec38](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fdaec389c040225cfb41da5bd2df9e513a6f93e9))
* **log:** a period switch on Conversations, Consultations and What it keeps missing ([e46af4a](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e46af4a52fb8ab82bc2469e25add808fbb77fa41))
* **scheduler:** local reviewers get their own lane, so the next one starts when the last one ends ([7383800](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7383800434c9307ce8b38199c3e4e2e9162adff7))
* **server:** a run that dies is recorded, and a crash is written down (S8 epic 3) ([#471](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/471)) ([f82566f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f82566fad8da89e698a8695cb3b9de96e007a445))
* **server:** the gate's orders are data a person can reword, and a person can add their own ([#467](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/467), Epic A) ([30bd43b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/30bd43b93525bc04cefb3d91984ba6efff7415ba))
* the feature review, epic 1 — honest stages, an api runtime, a seven-language outline ([d8c0bca](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d8c0bcaada76949a24d4ce94b1c6e5e32467872f))


### Bug Fixes

* **consult:** a sibling's git bookkeeping no longer withholds a consultation ([#376](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/376)) ([947bc54](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/947bc549d978becc343626e6d2c784e3684a193e))
* **consult:** config.worktree is watched, and a value's order still counts ([#376](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/376)) ([ed8d191](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ed8d19114aefd1025c8c6341af092289150a42b1))
* **gate:** a stood-down local row does not spend its lens ([#485](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/485)) ([09b38f3](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/09b38f3f22328bda0934a0f91c62eff090412219))
* **gate:** count a cloud outcome before reporting it; the stop-local switch is not an order ([#485](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/485)) ([0872768](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0872768b4fa8041db84d526be242dc19e4a377bd))
* **gate:** the code review of [#117](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/117) — a picker choice reaches the setting, two spellings of a kind do not throw ([471357d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/471357deb63bc1b61d63f40aa2f7e6fa6b47017e))
* **gate:** the code review of [#131](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/131) — orders survive a tick, phases count, every size is recognised ([56ae55d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/56ae55d542c10d9c2780bb6f6537f84c522262c3))
* **gate:** the code round's five — an unread checkout is said, and `again` reads under the claim ([ce16489](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ce16489808f8e80690c6e2026d4c56fcc8f7c7ab))
* **log:** one period rule for page and host, and no counts under another period (code round) ([6cba81e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6cba81e6d5bbe49e938971890ebc7231193d2d94))
* **panel:** a split-order model picker gets its focus back after a repaint ([28d511f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/28d511fb0d65a48a13ac06b7d80d53cdb51966db))
* **remote:** a claim another process holds for an instant is still read ([#462](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/462)) ([48e8344](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/48e834483c5425bdfee460cbc9042bcfa6cf6d53))
* **remote:** the claim doc states the 50 ms hold, and the refusal test is its own predicate ([#462](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/462)) ([a8140ab](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a8140ab1a38cc4835923774da745c5390d403d07))
* **review:** a review tree behind a link is still ours ([#470](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/470)) ([7739069](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7739069571c8384e9f780e48599c8f71358fd5b6))
* **reviewers:** an agy reviewer whose command was auto-denied is asked again in the same conversation ([#504](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/504)) ([9406838](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9406838f8af21e427e9c26336a6550b2e2970a52))
* **roles:** a role is not switched on without a question to ask ([#338](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/338)) ([dfb4479](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/dfb4479688c422281658696c2b12c931e67a6f03))
* **roles:** the refusal says what to do, and one press is one command ([#338](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/338)) ([ac554d2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ac554d2360e15b6b41b607d5549654e927fa5014))
* **runners:** the MCP-server reader's patterns are generated and time-bounded ([#514](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/514), Sonar) ([9851b3a](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9851b3af66990916353e3600344fbe1b2ab350ec))
* **server:** a signal ends the server cleanly; reviewers start no MCP servers ([#514](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/514)) ([89b4986](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/89b49860d4c810efb1c81a7a46a09c8034749d51))
* **server:** the stop really takes the ordinary road; the codex reader never invents a name ([#514](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/514), code round) ([b35c580](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b35c580b12b0d96cf59f77f422e8882f0ce73bfe))
* **tests:** a counted retry counts only what it was told to lose ([#520](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/520)) ([ee35420](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ee3542062dff0d8f70eead9b36466e7d1731e3d0))
* **tests:** a poll waits out a notices file a live server holds ([#512](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/512)) ([057ccd4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/057ccd4a0731e25010e7276f7d776e35c7b5143a))
* **tests:** the new case pins the FIRST loss, not the only one ([#520](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/520), code round) ([3a683e5](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/3a683e50239e8d0e4bb0dc920cc189afa279d301))
* **tests:** the notice reader is its own helper; an empty line fails too ([#512](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/512)) ([7725ba4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7725ba408c705efa149ba83acc7fcaf7efacc166))
* **tests:** the shim tests' stub survives a bad request and says what it saw ([#462](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/462)) ([fc12afd](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fc12afd3b1e3c7b60a25d4ab36a7d9698b53c60b))
* **tests:** the write-failure test breaks a real write; any accept failure is journalled ([#462](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/462), code round) ([fd8c0f0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fd8c0f0f4adb3a4b8ce84cc7ebdaab9a936a61f0))
* **worktrees:** a failed round's tree never blocks the next attempt, and never masks a verdict (S2) ([e86dcf7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e86dcf7a7895efc97203001444332dde30ca387e))
* **worktrees:** a link's target is resolved again, so no link on the way is missed ([99ba9f8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/99ba9f82f6562f2acfc8b77a61d9b6e0ce32e9bb))
* **worktrees:** split and trim paths on this OS's separators only ([ff295bd](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ff295bdae19d090495d336a20f5a159c4eee0b5d))
* **worktrees:** the sweep knows its root by any name, and the held-tree paths run on every OS ([fcc58e7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fcc58e7161eb759f3e2596fbb58abedf9c641f33))

## [0.36.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.35.0...mcp-v0.36.0) (2026-09-25)


### Features

* **gate:** a code review can be run again for new commits, and a lost reply read back (S3, [#490](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/490)) ([aa4b0a6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/aa4b0a6ab01957686655bd6ad2d454fcc4816db4))
* **gate:** nothing to review is said, never passed (S1) ([61c22f2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/61c22f2c969686fea722845bf54dac99d31221be))
* **gate:** one mutating call per session (S4) ([4181cdb](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4181cdbfaca8e4b4b9add5ceb51e2bf7d5f4fd65))
* **gate:** the consultant's cadence is counted, ordered and sized — epic 1, pure core ([7e5e399](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7e5e399c575bc33e295f96e0455bdb6cc9ba7d7c))
* **gate:** the local reviewer stands down when the cloud reviewers found almost nothing ([#485](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/485)) ([b30bba7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b30bba7e9a942b9fe481cad71b53fc955ccf4ddd))
* **gate:** the split is sized honestly, gated once per epic or per task, and written down ([#131](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/131)) ([f84280c](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f84280c1ba058f14bbf7737c09e0969011cdf4d8))
* **gate:** the split order names the caller's own strongest model ([#117](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/117)) ([fdaec38](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fdaec389c040225cfb41da5bd2df9e513a6f93e9))
* **scheduler:** local reviewers get their own lane, so the next one starts when the last one ends ([7383800](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7383800434c9307ce8b38199c3e4e2e9162adff7))
* **server:** a run that dies is recorded, and a crash is written down (S8 epic 3) ([#471](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/471)) ([f82566f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f82566fad8da89e698a8695cb3b9de96e007a445))
* **server:** the gate's orders are data a person can reword, and a person can add their own ([#467](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/467), Epic A) ([30bd43b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/30bd43b93525bc04cefb3d91984ba6efff7415ba))


### Bug Fixes

* **consult:** a sibling's git bookkeeping no longer withholds a consultation ([#376](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/376)) ([947bc54](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/947bc549d978becc343626e6d2c784e3684a193e))
* **consult:** config.worktree is watched, and a value's order still counts ([#376](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/376)) ([ed8d191](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ed8d19114aefd1025c8c6341af092289150a42b1))
* **gate:** a stood-down local row does not spend its lens ([#485](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/485)) ([09b38f3](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/09b38f3f22328bda0934a0f91c62eff090412219))
* **gate:** count a cloud outcome before reporting it; the stop-local switch is not an order ([#485](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/485)) ([0872768](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0872768b4fa8041db84d526be242dc19e4a377bd))
* **gate:** the code review of [#117](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/117) — a picker choice reaches the setting, two spellings of a kind do not throw ([471357d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/471357deb63bc1b61d63f40aa2f7e6fa6b47017e))
* **gate:** the code review of [#131](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/131) — orders survive a tick, phases count, every size is recognised ([56ae55d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/56ae55d542c10d9c2780bb6f6537f84c522262c3))
* **gate:** the code round's five — an unread checkout is said, and `again` reads under the claim ([ce16489](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ce16489808f8e80690c6e2026d4c56fcc8f7c7ab))
* **remote:** a claim another process holds for an instant is still read ([#462](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/462)) ([48e8344](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/48e834483c5425bdfee460cbc9042bcfa6cf6d53))
* **remote:** the claim doc states the 50 ms hold, and the refusal test is its own predicate ([#462](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/462)) ([a8140ab](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a8140ab1a38cc4835923774da745c5390d403d07))
* **review:** a review tree behind a link is still ours ([#470](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/470)) ([7739069](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7739069571c8384e9f780e48599c8f71358fd5b6))
* **reviewers:** an agy reviewer whose command was auto-denied is asked again in the same conversation ([#504](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/504)) ([9406838](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9406838f8af21e427e9c26336a6550b2e2970a52))
* **roles:** a role is not switched on without a question to ask ([#338](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/338)) ([dfb4479](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/dfb4479688c422281658696c2b12c931e67a6f03))
* **roles:** the refusal says what to do, and one press is one command ([#338](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/338)) ([ac554d2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ac554d2360e15b6b41b607d5549654e927fa5014))
* **runners:** the MCP-server reader's patterns are generated and time-bounded ([#514](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/514), Sonar) ([9851b3a](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9851b3af66990916353e3600344fbe1b2ab350ec))
* **server:** a signal ends the server cleanly; reviewers start no MCP servers ([#514](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/514)) ([89b4986](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/89b49860d4c810efb1c81a7a46a09c8034749d51))
* **server:** the stop really takes the ordinary road; the codex reader never invents a name ([#514](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/514), code round) ([b35c580](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b35c580b12b0d96cf59f77f422e8882f0ce73bfe))
* **tests:** a counted retry counts only what it was told to lose ([#520](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/520)) ([ee35420](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ee3542062dff0d8f70eead9b36466e7d1731e3d0))
* **tests:** a poll waits out a notices file a live server holds ([#512](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/512)) ([057ccd4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/057ccd4a0731e25010e7276f7d776e35c7b5143a))
* **tests:** the new case pins the FIRST loss, not the only one ([#520](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/520), code round) ([3a683e5](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/3a683e50239e8d0e4bb0dc920cc189afa279d301))
* **tests:** the notice reader is its own helper; an empty line fails too ([#512](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/512)) ([7725ba4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7725ba408c705efa149ba83acc7fcaf7efacc166))
* **tests:** the shim tests' stub survives a bad request and says what it saw ([#462](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/462)) ([fc12afd](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fc12afd3b1e3c7b60a25d4ab36a7d9698b53c60b))
* **tests:** the write-failure test breaks a real write; any accept failure is journalled ([#462](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/462), code round) ([fd8c0f0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fd8c0f0f4adb3a4b8ce84cc7ebdaab9a936a61f0))
* **worktrees:** a failed round's tree never blocks the next attempt, and never masks a verdict (S2) ([e86dcf7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e86dcf7a7895efc97203001444332dde30ca387e))
* **worktrees:** a link's target is resolved again, so no link on the way is missed ([99ba9f8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/99ba9f82f6562f2acfc8b77a61d9b6e0ce32e9bb))
* **worktrees:** split and trim paths on this OS's separators only ([ff295bd](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ff295bdae19d090495d336a20f5a159c4eee0b5d))
* **worktrees:** the sweep knows its root by any name, and the held-tree paths run on every OS ([fcc58e7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fcc58e7161eb759f3e2596fbb58abedf9c641f33))

## [0.35.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.34.0...mcp-v0.35.0) (2026-09-25)


### Features

* a person's comment on a review pair reaches the corpus (epic 4, stories 4.2a and 4.2b) ([#466](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/466)) ([e68de91](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e68de9191815edc57f5e7e8fb23257a7fa420c9b))
* **bugs:** a comment reaches the server on a route an old binary does not have ([#453](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/453)) ([059b30d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/059b30d90c2c544317a87eddd1213edde86b13f1))
* **bugz:** a row says where it came from, what the reviewers said, and how complex it is ([1e146dd](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/1e146ddb7fd05666e0907d4f0b0c0a9fc8898e5f))
* **bugz:** the extension can send, and a send is something the database remembers ([47ed9e9](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/47ed9e98ae945999a559811015ad38216550e5c6))
* **ci:** release-please for the four lines, option A, on a button ([81337d1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/81337d144beab55a948e126cba9233a427afbc9e))
* **consult:** --close-consult, the door the panel can actually knock on ([9479b49](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9479b49113aebf80f878f81c1f8b1a94334d8352))
* **consult:** a consultation ends with an outcome, and its tokens have a price ([f766ebc](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f766ebc93f308959d2a6a808b67db979ec0da855))
* **consult:** close_consult — the tenth tool, and the outcome on the wire ([003049d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/003049d0df0bce62a2aa4907f15fe66f58f54d84))
* **gate:** a code review can be run again for new commits, and a lost reply read back (S3, [#490](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/490)) ([aa4b0a6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/aa4b0a6ab01957686655bd6ad2d454fcc4816db4))
* **gate:** nothing to review is said, never passed (S1) ([61c22f2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/61c22f2c969686fea722845bf54dac99d31221be))
* **gate:** one mutating call per session (S4) ([4181cdb](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4181cdbfaca8e4b4b9add5ceb51e2bf7d5f4fd65))
* **gate:** the local reviewer stands down when the cloud reviewers found almost nothing ([#485](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/485)) ([b30bba7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b30bba7e9a942b9fe481cad71b53fc955ccf4ddd))
* **gate:** the split is sized honestly, gated once per epic or per task, and written down ([#131](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/131)) ([f84280c](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f84280c1ba058f14bbf7737c09e0969011cdf4d8))
* **gate:** the split order names the caller's own strongest model ([#117](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/117)) ([fdaec38](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fdaec389c040225cfb41da5bd2df9e513a6f93e9))
* **mcp:** the consultant proves its case, and takes no orders from what it is shown ([8972180](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/897218003c346ad2af7a5afa3952a2c6e420c161))
* **mcp:** the gate says at the tool when to call the consultant ([0b95c62](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0b95c62edf0ffd8a6035033e1517e035c739f90a))
* **notices:** a real refusal over stdio lands with its secret taken out, asserted on the bytes ([#465](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/465)) ([acbe3d1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/acbe3d1391d888511caeb80145cddf4b9b00e70d))
* **notices:** a run says what it could not read, and what surprised it on the disk ([#461](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/461)) ([de761cf](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/de761cfe54f154e6c5eae40e7d9d5e7d0952bb80))
* **notices:** every refusal is written down, and no notice can cost one ([#452](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/452)) ([840737b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/840737b6bb21ebdcb185bb43336a5a03f77c48d9))
* **notices:** every refusal leaves by one road, and a census says so ([#449](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/449)) ([64fd649](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/64fd649d3bd32d64ddf2b3f0e3dd96988ae06383))
* **notices:** every reviewer failure is written down, once ([#456](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/456)) ([a8d375e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a8d375efd499dc36617e3720942464238f06e50b))
* **notices:** one credential word list, embedded into both halves, and neither starts without it ([42fe478](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/42fe4787b4dcae1cf0e95bbdff4b0e3189d7b1f3))
* **notices:** the server's notice line is the extension's, held by running both ([1c67982](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/1c679820d4d6076aec983d5e4238deecb5b164ab))
* **notices:** the writer drains before the process leaves ([#454](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/454)) ([f5db8ed](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f5db8ed983551bc8f32371d52cad969e72b5cf67))
* **review:** --real-method reads one pair's method back out of git, un-anonymised, with its class ([d68e502](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d68e502c83f7633f816144656ea7232372c84fb0))
* **review:** a checkout can be given back, one at a time, and never with work in it ([dd7c520](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/dd7c520883833763561996a8d8bb7bae1960a0d2))
* **review:** a press says it is working, and every ending replaces that ([4625f1c](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4625f1c61e6dc434a1adf6025ef198e5b93410aa))
* **review:** the commit checked out in a window of its own, where the gate cannot reach it ([066f54b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/066f54b0a54215a848bad32bd0b36baef21c4434))
* **scheduler:** local reviewers get their own lane, so the next one starts when the last one ends ([7383800](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7383800434c9307ce8b38199c3e4e2e9162adff7))
* **server:** --file-at reads one pair's file at the commit the reviewers read ([3923a03](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/3923a0397c68028566faa6a522df4c0fb5443014))
* **server:** a run that dies is recorded, and a crash is written down (S8 epic 3) ([#471](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/471)) ([f82566f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f82566fad8da89e698a8695cb3b9de96e007a445))
* **server:** the gate's orders are data a person can reword, and a person can add their own ([#467](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/467), Epic A) ([30bd43b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/30bd43b93525bc04cefb3d91984ba6efff7415ba))


### Bug Fixes

* **bugs:** the promise was false, so the data changed and not the wording ([c73e01a](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/c73e01a17eb9d1d029859f4ff62e58d00eec4fe8))
* **bugz:** a mechanism nothing calls, and a number that counted what had gone ([023855e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/023855e73d5d69281d864a2de60cdc500bf05b87))
* **bugz:** the lease is taken, not asked for, and one predicate says what is sendable ([d34cbf4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d34cbf463cfaf71e99ac17fcd79737c77661a93d))
* **bugz:** what the code round found about the wider projection ([47e1a41](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/47e1a41dfe0f19fb247d3283171b785e7b637993))
* **ci:** a regex escape reached eight files as a raw byte, and one of them was ci.yml ([415de55](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/415de55075d995c91beb777755f46453739d2ef2))
* **consult:** a sibling's git bookkeeping no longer withholds a consultation ([#376](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/376)) ([947bc54](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/947bc549d978becc343626e6d2c784e3684a193e))
* **consult:** config.worktree is watched, and a value's order still counts ([#376](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/376)) ([ed8d191](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ed8d19114aefd1025c8c6341af092289150a42b1))
* **consult:** the close reads the record before it takes a lock ([40c114d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/40c114de958bf8c81b97e25b17237734de64dde1))
* **consult:** the code round — an outcome has an author, and the log survives an older database ([e81339e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e81339ed116bdad58ccede891c08b298ff6592df))
* **consult:** the review pass — the cost column was never actually wired ([9bd04df](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9bd04dff275e8e6a16e159bf3ca33e4787df881c))
* **format:** the one .cs file committed with CRLF, and the rule that stops the next one ([71f6807](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/71f6807434c80c113d9042cb3b535dfd091064ba))
* **gate:** a stood-down local row does not spend its lens ([#485](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/485)) ([09b38f3](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/09b38f3f22328bda0934a0f91c62eff090412219))
* **gate:** count a cloud outcome before reporting it; the stop-local switch is not an order ([#485](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/485)) ([0872768](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0872768b4fa8041db84d526be242dc19e4a377bd))
* **gate:** the code review of [#117](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/117) — a picker choice reaches the setting, two spellings of a kind do not throw ([471357d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/471357deb63bc1b61d63f40aa2f7e6fa6b47017e))
* **gate:** the code review of [#131](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/131) — orders survive a tick, phases count, every size is recognised ([56ae55d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/56ae55d542c10d9c2780bb6f6537f84c522262c3))
* **gate:** the code round's five — an unread checkout is said, and `again` reads under the claim ([ce16489](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ce16489808f8e80690c6e2026d4c56fcc8f7c7ab))
* **mcp:** a quoted secret is not an instruction either, and the test follows the production path ([6a8a8b4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6a8a8b4c22e04a589922666b496089bc326d7a9b))
* **mcp:** the verdict list is derived, the pointer is pinned whole, and the scan proves it still scans ([6973771](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6973771504b4e064ef98ba11ecc6b0f5a9bdc7c1))
* **notices:** a ceiling on the three backtracking patterns, and a timeout fails CLOSED ([6883b7f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6883b7fd29f426033a532ee99a160dc359ebe8ee))
* **notices:** CodeRabbit's five, and the one that was a real hole in the contract ([c0c7c3d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/c0c7c3d8ef85f6c6d931eeedd52b175b95ebbab9))
* **notices:** one deadline for the whole call, and a code is a catalog entry ([268b729](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/268b72955fe0609d7ba59e80e4b6e113decae479))
* **notices:** the code round, and the separator blind spot it found ([b280760](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b2807605703cc5a66dc7b198523f019ca09b8a5d))
* **notices:** the code round's thirteen, and the asymmetry that mattered ([7383170](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7383170c3649dae66deb483b5c56b348152df1dd))
* **notices:** the other two credentials Sonar reads as real ones ([e17498a](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e17498ae906a17e8fb68de7922920329028041c6))
* **notices:** the redactor's own corpus read as a hardcoded password ([ebb37c8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ebb37c8682c4b92a0499b29c728d59be271b3e74))
* **notices:** three source files were binary to git, and the third time is a test ([461dd6f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/461dd6f3154d75dd36ca0a51dffff58263d6c0de))
* **remote:** a claim another process holds for an instant is still read ([#462](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/462)) ([48e8344](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/48e834483c5425bdfee460cbc9042bcfa6cf6d53))
* **remote:** the claim doc states the 50 ms hold, and the refusal test is its own predicate ([#462](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/462)) ([a8140ab](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a8140ab1a38cc4835923774da745c5390d403d07))
* **review:** a failed read is not a missing file, and three identities were short ([a86da35](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a86da35385074cb37d6bfe611a962ff8e268e1db))
* **review:** a review tree behind a link is still ours ([#470](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/470)) ([7739069](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7739069571c8384e9f780e48599c8f71358fd5b6))
* **reviewers:** an agy reviewer whose command was auto-denied is asked again in the same conversation ([#504](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/504)) ([9406838](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9406838f8af21e427e9c26336a6550b2e2970a52))
* **review:** one mount discovery, one root, and no git on an unverified record ([377ba5e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/377ba5e96fe90c4e9f6c8761eea61d9164d67b71))
* **review:** the code round found the hole the whole story is about ([9527b4f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9527b4f6cb89a4fc63e9f94db0ad54d502205c93))
* **review:** the code round's seven real findings, and the eighth that was not ([5aa3fb4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/5aa3fb4d8f977d0f63fb83bb6d1821f6d154329f))
* **review:** the code round's thirty, and the two that only a test could settle ([924d869](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/924d8692f59b60e895278069945f18d9f7911c3e))
* **review:** the second round, and the half about never getting wedged ([12ee636](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/12ee63672b73bf317df2b1e5e5b5db3ce110c307))
* **roles:** a role is not switched on without a question to ask ([#338](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/338)) ([dfb4479](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/dfb4479688c422281658696c2b12c931e67a6f03))
* **roles:** the refusal says what to do, and one press is one command ([#338](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/338)) ([ac554d2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ac554d2360e15b6b41b607d5549654e927fa5014))
* **rules:** the budget stopped being spent on carriage returns ([852c9a2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/852c9a2305bd2f7d2fd2428d6e8e7dd97c1b1cf3))
* **runners:** a spent allowance is not a throttle, and the terminal line decides ([2629332](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/26293320567c29bf6e630407c5619e9d19963dee))
* **runners:** the MCP-server reader's patterns are generated and time-bounded ([#514](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/514), Sonar) ([9851b3a](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9851b3af66990916353e3600344fbe1b2ab350ec))
* **runners:** the one assumption this rests on is now enforced by a test ([99d6378](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/99d637889f80aedb4677fb8eb766c9285d8d6477))
* **server:** a signal ends the server cleanly; reviewers start no MCP servers ([#514](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/514)) ([89b4986](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/89b49860d4c810efb1c81a7a46a09c8034749d51))
* **server:** the stop really takes the ordinary road; the codex reader never invents a name ([#514](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/514), code round) ([b35c580](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b35c580b12b0d96cf59f77f422e8882f0ce73bfe))
* **settings:** the adoption tells somebody, and the race test reaches the race ([8f231fb](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/8f231fb7f361b2b3714ef8944ae72e7ba79ba753))
* **settings:** the settings file and the logs move with the side ([075a8b0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/075a8b062a003e0f9f00b5da806ba4002e365710))
* **tests:** a counted retry counts only what it was told to lose ([#520](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/520)) ([ee35420](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ee3542062dff0d8f70eead9b36466e7d1731e3d0))
* **tests:** a poll waits out a notices file a live server holds ([#512](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/512)) ([057ccd4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/057ccd4a0731e25010e7276f7d776e35c7b5143a))
* **tests:** the new case pins the FIRST loss, not the only one ([#520](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/520), code round) ([3a683e5](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/3a683e50239e8d0e4bb0dc920cc189afa279d301))
* **tests:** the notice reader is its own helper; an empty line fails too ([#512](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/512)) ([7725ba4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7725ba408c705efa149ba83acc7fcaf7efacc166))
* **tests:** the review-tree fixture tore itself down in the wrong order ([537eb7f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/537eb7f71e93098ffae6738fa98fc5b7e852cac0))
* **tests:** the shim tests' stub survives a bad request and says what it saw ([#462](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/462)) ([fc12afd](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fc12afd3b1e3c7b60a25d4ab36a7d9698b53c60b))
* **tests:** the write-failure test breaks a real write; any accept failure is journalled ([#462](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/462), code round) ([fd8c0f0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fd8c0f0f4adb3a4b8ce84cc7ebdaab9a936a61f0))
* **worktrees:** a failed round's tree never blocks the next attempt, and never masks a verdict (S2) ([e86dcf7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e86dcf7a7895efc97203001444332dde30ca387e))
* **worktrees:** a link's target is resolved again, so no link on the way is missed ([99ba9f8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/99ba9f82f6562f2acfc8b77a61d9b6e0ce32e9bb))
* **worktrees:** split and trim paths on this OS's separators only ([ff295bd](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ff295bdae19d090495d336a20f5a159c4eee0b5d))
* **worktrees:** the sweep knows its root by any name, and the held-tree paths run on every OS ([fcc58e7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fcc58e7161eb759f3e2596fbb58abedf9c641f33))

## [0.34.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.33.0...mcp-v0.34.0) (2026-09-24)


### Features

* a person's comment on a review pair reaches the corpus (epic 4, stories 4.2a and 4.2b) ([#466](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/466)) ([e68de91](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e68de9191815edc57f5e7e8fb23257a7fa420c9b))
* **bugs:** a comment reaches the server on a route an old binary does not have ([#453](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/453)) ([059b30d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/059b30d90c2c544317a87eddd1213edde86b13f1))
* **bugz:** a row says where it came from, what the reviewers said, and how complex it is ([1e146dd](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/1e146ddb7fd05666e0907d4f0b0c0a9fc8898e5f))
* **bugz:** the extension can send, and a send is something the database remembers ([47ed9e9](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/47ed9e98ae945999a559811015ad38216550e5c6))
* **ci:** release-please for the four lines, option A, on a button ([81337d1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/81337d144beab55a948e126cba9233a427afbc9e))
* **consult:** --close-consult, the door the panel can actually knock on ([9479b49](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9479b49113aebf80f878f81c1f8b1a94334d8352))
* **consult:** a consultation ends with an outcome, and its tokens have a price ([f766ebc](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f766ebc93f308959d2a6a808b67db979ec0da855))
* **consult:** close_consult — the tenth tool, and the outcome on the wire ([003049d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/003049d0df0bce62a2aa4907f15fe66f58f54d84))
* **gate:** a code review can be run again for new commits, and a lost reply read back (S3, [#490](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/490)) ([aa4b0a6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/aa4b0a6ab01957686655bd6ad2d454fcc4816db4))
* **gate:** nothing to review is said, never passed (S1) ([61c22f2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/61c22f2c969686fea722845bf54dac99d31221be))
* **gate:** one mutating call per session (S4) ([4181cdb](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4181cdbfaca8e4b4b9add5ceb51e2bf7d5f4fd65))
* **gate:** the local reviewer stands down when the cloud reviewers found almost nothing ([#485](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/485)) ([b30bba7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b30bba7e9a942b9fe481cad71b53fc955ccf4ddd))
* **gate:** the split is sized honestly, gated once per epic or per task, and written down ([#131](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/131)) ([f84280c](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f84280c1ba058f14bbf7737c09e0969011cdf4d8))
* **gate:** the split order names the caller's own strongest model ([#117](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/117)) ([fdaec38](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fdaec389c040225cfb41da5bd2df9e513a6f93e9))
* **mcp:** the consultant proves its case, and takes no orders from what it is shown ([8972180](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/897218003c346ad2af7a5afa3952a2c6e420c161))
* **mcp:** the gate says at the tool when to call the consultant ([0b95c62](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0b95c62edf0ffd8a6035033e1517e035c739f90a))
* **notices:** a real refusal over stdio lands with its secret taken out, asserted on the bytes ([#465](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/465)) ([acbe3d1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/acbe3d1391d888511caeb80145cddf4b9b00e70d))
* **notices:** a run says what it could not read, and what surprised it on the disk ([#461](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/461)) ([de761cf](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/de761cfe54f154e6c5eae40e7d9d5e7d0952bb80))
* **notices:** every refusal is written down, and no notice can cost one ([#452](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/452)) ([840737b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/840737b6bb21ebdcb185bb43336a5a03f77c48d9))
* **notices:** every refusal leaves by one road, and a census says so ([#449](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/449)) ([64fd649](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/64fd649d3bd32d64ddf2b3f0e3dd96988ae06383))
* **notices:** every reviewer failure is written down, once ([#456](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/456)) ([a8d375e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a8d375efd499dc36617e3720942464238f06e50b))
* **notices:** one credential word list, embedded into both halves, and neither starts without it ([42fe478](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/42fe4787b4dcae1cf0e95bbdff4b0e3189d7b1f3))
* **notices:** the server's notice line is the extension's, held by running both ([1c67982](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/1c679820d4d6076aec983d5e4238deecb5b164ab))
* **notices:** the writer drains before the process leaves ([#454](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/454)) ([f5db8ed](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f5db8ed983551bc8f32371d52cad969e72b5cf67))
* **review:** --real-method reads one pair's method back out of git, un-anonymised, with its class ([d68e502](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d68e502c83f7633f816144656ea7232372c84fb0))
* **review:** a checkout can be given back, one at a time, and never with work in it ([dd7c520](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/dd7c520883833763561996a8d8bb7bae1960a0d2))
* **review:** a press says it is working, and every ending replaces that ([4625f1c](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4625f1c61e6dc434a1adf6025ef198e5b93410aa))
* **review:** the commit checked out in a window of its own, where the gate cannot reach it ([066f54b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/066f54b0a54215a848bad32bd0b36baef21c4434))
* **scheduler:** local reviewers get their own lane, so the next one starts when the last one ends ([7383800](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7383800434c9307ce8b38199c3e4e2e9162adff7))
* **server:** --file-at reads one pair's file at the commit the reviewers read ([3923a03](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/3923a0397c68028566faa6a522df4c0fb5443014))
* **server:** a run that dies is recorded, and a crash is written down (S8 epic 3) ([#471](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/471)) ([f82566f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f82566fad8da89e698a8695cb3b9de96e007a445))
* **server:** the gate's orders are data a person can reword, and a person can add their own ([#467](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/467), Epic A) ([30bd43b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/30bd43b93525bc04cefb3d91984ba6efff7415ba))


### Bug Fixes

* **bugs:** the promise was false, so the data changed and not the wording ([c73e01a](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/c73e01a17eb9d1d029859f4ff62e58d00eec4fe8))
* **bugz:** a mechanism nothing calls, and a number that counted what had gone ([023855e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/023855e73d5d69281d864a2de60cdc500bf05b87))
* **bugz:** the lease is taken, not asked for, and one predicate says what is sendable ([d34cbf4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d34cbf463cfaf71e99ac17fcd79737c77661a93d))
* **bugz:** what the code round found about the wider projection ([47e1a41](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/47e1a41dfe0f19fb247d3283171b785e7b637993))
* **ci:** a regex escape reached eight files as a raw byte, and one of them was ci.yml ([415de55](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/415de55075d995c91beb777755f46453739d2ef2))
* **consult:** a sibling's git bookkeeping no longer withholds a consultation ([#376](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/376)) ([947bc54](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/947bc549d978becc343626e6d2c784e3684a193e))
* **consult:** config.worktree is watched, and a value's order still counts ([#376](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/376)) ([ed8d191](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ed8d19114aefd1025c8c6341af092289150a42b1))
* **consult:** the close reads the record before it takes a lock ([40c114d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/40c114de958bf8c81b97e25b17237734de64dde1))
* **consult:** the code round — an outcome has an author, and the log survives an older database ([e81339e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e81339ed116bdad58ccede891c08b298ff6592df))
* **consult:** the review pass — the cost column was never actually wired ([9bd04df](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9bd04dff275e8e6a16e159bf3ca33e4787df881c))
* **format:** the one .cs file committed with CRLF, and the rule that stops the next one ([71f6807](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/71f6807434c80c113d9042cb3b535dfd091064ba))
* **gate:** a stood-down local row does not spend its lens ([#485](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/485)) ([09b38f3](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/09b38f3f22328bda0934a0f91c62eff090412219))
* **gate:** count a cloud outcome before reporting it; the stop-local switch is not an order ([#485](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/485)) ([0872768](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0872768b4fa8041db84d526be242dc19e4a377bd))
* **gate:** the code review of [#117](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/117) — a picker choice reaches the setting, two spellings of a kind do not throw ([471357d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/471357deb63bc1b61d63f40aa2f7e6fa6b47017e))
* **gate:** the code review of [#131](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/131) — orders survive a tick, phases count, every size is recognised ([56ae55d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/56ae55d542c10d9c2780bb6f6537f84c522262c3))
* **gate:** the code round's five — an unread checkout is said, and `again` reads under the claim ([ce16489](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ce16489808f8e80690c6e2026d4c56fcc8f7c7ab))
* **mcp:** a quoted secret is not an instruction either, and the test follows the production path ([6a8a8b4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6a8a8b4c22e04a589922666b496089bc326d7a9b))
* **mcp:** the verdict list is derived, the pointer is pinned whole, and the scan proves it still scans ([6973771](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6973771504b4e064ef98ba11ecc6b0f5a9bdc7c1))
* **notices:** a ceiling on the three backtracking patterns, and a timeout fails CLOSED ([6883b7f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6883b7fd29f426033a532ee99a160dc359ebe8ee))
* **notices:** CodeRabbit's five, and the one that was a real hole in the contract ([c0c7c3d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/c0c7c3d8ef85f6c6d931eeedd52b175b95ebbab9))
* **notices:** one deadline for the whole call, and a code is a catalog entry ([268b729](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/268b72955fe0609d7ba59e80e4b6e113decae479))
* **notices:** the code round, and the separator blind spot it found ([b280760](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b2807605703cc5a66dc7b198523f019ca09b8a5d))
* **notices:** the code round's thirteen, and the asymmetry that mattered ([7383170](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7383170c3649dae66deb483b5c56b348152df1dd))
* **notices:** the other two credentials Sonar reads as real ones ([e17498a](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e17498ae906a17e8fb68de7922920329028041c6))
* **notices:** the redactor's own corpus read as a hardcoded password ([ebb37c8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ebb37c8682c4b92a0499b29c728d59be271b3e74))
* **notices:** three source files were binary to git, and the third time is a test ([461dd6f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/461dd6f3154d75dd36ca0a51dffff58263d6c0de))
* **remote:** a claim another process holds for an instant is still read ([#462](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/462)) ([48e8344](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/48e834483c5425bdfee460cbc9042bcfa6cf6d53))
* **remote:** the claim doc states the 50 ms hold, and the refusal test is its own predicate ([#462](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/462)) ([a8140ab](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a8140ab1a38cc4835923774da745c5390d403d07))
* **review:** a failed read is not a missing file, and three identities were short ([a86da35](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a86da35385074cb37d6bfe611a962ff8e268e1db))
* **review:** a review tree behind a link is still ours ([#470](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/470)) ([7739069](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7739069571c8384e9f780e48599c8f71358fd5b6))
* **reviewers:** an agy reviewer whose command was auto-denied is asked again in the same conversation ([#504](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/504)) ([9406838](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9406838f8af21e427e9c26336a6550b2e2970a52))
* **review:** one mount discovery, one root, and no git on an unverified record ([377ba5e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/377ba5e96fe90c4e9f6c8761eea61d9164d67b71))
* **review:** the code round found the hole the whole story is about ([9527b4f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9527b4f6cb89a4fc63e9f94db0ad54d502205c93))
* **review:** the code round's seven real findings, and the eighth that was not ([5aa3fb4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/5aa3fb4d8f977d0f63fb83bb6d1821f6d154329f))
* **review:** the code round's thirty, and the two that only a test could settle ([924d869](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/924d8692f59b60e895278069945f18d9f7911c3e))
* **review:** the second round, and the half about never getting wedged ([12ee636](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/12ee63672b73bf317df2b1e5e5b5db3ce110c307))
* **roles:** a role is not switched on without a question to ask ([#338](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/338)) ([dfb4479](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/dfb4479688c422281658696c2b12c931e67a6f03))
* **roles:** the refusal says what to do, and one press is one command ([#338](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/338)) ([ac554d2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ac554d2360e15b6b41b607d5549654e927fa5014))
* **rules:** the budget stopped being spent on carriage returns ([852c9a2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/852c9a2305bd2f7d2fd2428d6e8e7dd97c1b1cf3))
* **runners:** a spent allowance is not a throttle, and the terminal line decides ([2629332](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/26293320567c29bf6e630407c5619e9d19963dee))
* **runners:** the one assumption this rests on is now enforced by a test ([99d6378](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/99d637889f80aedb4677fb8eb766c9285d8d6477))
* **settings:** the adoption tells somebody, and the race test reaches the race ([8f231fb](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/8f231fb7f361b2b3714ef8944ae72e7ba79ba753))
* **settings:** the settings file and the logs move with the side ([075a8b0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/075a8b062a003e0f9f00b5da806ba4002e365710))
* **tests:** a counted retry counts only what it was told to lose ([#520](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/520)) ([ee35420](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ee3542062dff0d8f70eead9b36466e7d1731e3d0))
* **tests:** a poll waits out a notices file a live server holds ([#512](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/512)) ([057ccd4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/057ccd4a0731e25010e7276f7d776e35c7b5143a))
* **tests:** the new case pins the FIRST loss, not the only one ([#520](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/520), code round) ([3a683e5](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/3a683e50239e8d0e4bb0dc920cc189afa279d301))
* **tests:** the notice reader is its own helper; an empty line fails too ([#512](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/512)) ([7725ba4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7725ba408c705efa149ba83acc7fcaf7efacc166))
* **tests:** the review-tree fixture tore itself down in the wrong order ([537eb7f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/537eb7f71e93098ffae6738fa98fc5b7e852cac0))
* **worktrees:** a failed round's tree never blocks the next attempt, and never masks a verdict (S2) ([e86dcf7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e86dcf7a7895efc97203001444332dde30ca387e))
* **worktrees:** a link's target is resolved again, so no link on the way is missed ([99ba9f8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/99ba9f82f6562f2acfc8b77a61d9b6e0ce32e9bb))
* **worktrees:** split and trim paths on this OS's separators only ([ff295bd](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ff295bdae19d090495d336a20f5a159c4eee0b5d))
* **worktrees:** the sweep knows its root by any name, and the held-tree paths run on every OS ([fcc58e7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fcc58e7161eb759f3e2596fbb58abedf9c641f33))

## [0.33.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.32.0...mcp-v0.33.0) (2026-09-24)


### Features

* a person's comment on a review pair reaches the corpus (epic 4, stories 4.2a and 4.2b) ([#466](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/466)) ([e68de91](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e68de9191815edc57f5e7e8fb23257a7fa420c9b))
* **bugs:** a comment reaches the server on a route an old binary does not have ([#453](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/453)) ([059b30d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/059b30d90c2c544317a87eddd1213edde86b13f1))
* **bugz:** a row says where it came from, what the reviewers said, and how complex it is ([1e146dd](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/1e146ddb7fd05666e0907d4f0b0c0a9fc8898e5f))
* **bugz:** the extension can send, and a send is something the database remembers ([47ed9e9](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/47ed9e98ae945999a559811015ad38216550e5c6))
* **ci:** release-please for the four lines, option A, on a button ([81337d1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/81337d144beab55a948e126cba9233a427afbc9e))
* **consult:** --close-consult, the door the panel can actually knock on ([9479b49](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9479b49113aebf80f878f81c1f8b1a94334d8352))
* **consult:** a consultation ends with an outcome, and its tokens have a price ([f766ebc](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f766ebc93f308959d2a6a808b67db979ec0da855))
* **consult:** close_consult — the tenth tool, and the outcome on the wire ([003049d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/003049d0df0bce62a2aa4907f15fe66f58f54d84))
* **gate:** a code review can be run again for new commits, and a lost reply read back (S3, [#490](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/490)) ([aa4b0a6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/aa4b0a6ab01957686655bd6ad2d454fcc4816db4))
* **gate:** nothing to review is said, never passed (S1) ([61c22f2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/61c22f2c969686fea722845bf54dac99d31221be))
* **gate:** one mutating call per session (S4) ([4181cdb](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4181cdbfaca8e4b4b9add5ceb51e2bf7d5f4fd65))
* **gate:** the split is sized honestly, gated once per epic or per task, and written down ([#131](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/131)) ([f84280c](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f84280c1ba058f14bbf7737c09e0969011cdf4d8))
* **gate:** the split order names the caller's own strongest model ([#117](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/117)) ([fdaec38](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fdaec389c040225cfb41da5bd2df9e513a6f93e9))
* **mcp:** the consultant proves its case, and takes no orders from what it is shown ([8972180](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/897218003c346ad2af7a5afa3952a2c6e420c161))
* **mcp:** the gate says at the tool when to call the consultant ([0b95c62](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0b95c62edf0ffd8a6035033e1517e035c739f90a))
* **notices:** a real refusal over stdio lands with its secret taken out, asserted on the bytes ([#465](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/465)) ([acbe3d1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/acbe3d1391d888511caeb80145cddf4b9b00e70d))
* **notices:** a run says what it could not read, and what surprised it on the disk ([#461](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/461)) ([de761cf](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/de761cfe54f154e6c5eae40e7d9d5e7d0952bb80))
* **notices:** every refusal is written down, and no notice can cost one ([#452](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/452)) ([840737b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/840737b6bb21ebdcb185bb43336a5a03f77c48d9))
* **notices:** every refusal leaves by one road, and a census says so ([#449](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/449)) ([64fd649](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/64fd649d3bd32d64ddf2b3f0e3dd96988ae06383))
* **notices:** every reviewer failure is written down, once ([#456](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/456)) ([a8d375e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a8d375efd499dc36617e3720942464238f06e50b))
* **notices:** one credential word list, embedded into both halves, and neither starts without it ([42fe478](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/42fe4787b4dcae1cf0e95bbdff4b0e3189d7b1f3))
* **notices:** the server's notice line is the extension's, held by running both ([1c67982](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/1c679820d4d6076aec983d5e4238deecb5b164ab))
* **notices:** the writer drains before the process leaves ([#454](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/454)) ([f5db8ed](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f5db8ed983551bc8f32371d52cad969e72b5cf67))
* **review:** --real-method reads one pair's method back out of git, un-anonymised, with its class ([d68e502](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d68e502c83f7633f816144656ea7232372c84fb0))
* **review:** a checkout can be given back, one at a time, and never with work in it ([dd7c520](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/dd7c520883833763561996a8d8bb7bae1960a0d2))
* **review:** a press says it is working, and every ending replaces that ([4625f1c](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4625f1c61e6dc434a1adf6025ef198e5b93410aa))
* **review:** the commit checked out in a window of its own, where the gate cannot reach it ([066f54b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/066f54b0a54215a848bad32bd0b36baef21c4434))
* **scheduler:** local reviewers get their own lane, so the next one starts when the last one ends ([7383800](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7383800434c9307ce8b38199c3e4e2e9162adff7))
* **server:** --file-at reads one pair's file at the commit the reviewers read ([3923a03](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/3923a0397c68028566faa6a522df4c0fb5443014))
* **server:** a run that dies is recorded, and a crash is written down (S8 epic 3) ([#471](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/471)) ([f82566f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f82566fad8da89e698a8695cb3b9de96e007a445))
* **server:** the gate's orders are data a person can reword, and a person can add their own ([#467](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/467), Epic A) ([30bd43b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/30bd43b93525bc04cefb3d91984ba6efff7415ba))


### Bug Fixes

* **bugs:** the promise was false, so the data changed and not the wording ([c73e01a](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/c73e01a17eb9d1d029859f4ff62e58d00eec4fe8))
* **bugz:** a mechanism nothing calls, and a number that counted what had gone ([023855e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/023855e73d5d69281d864a2de60cdc500bf05b87))
* **bugz:** the lease is taken, not asked for, and one predicate says what is sendable ([d34cbf4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d34cbf463cfaf71e99ac17fcd79737c77661a93d))
* **bugz:** what the code round found about the wider projection ([47e1a41](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/47e1a41dfe0f19fb247d3283171b785e7b637993))
* **ci:** a regex escape reached eight files as a raw byte, and one of them was ci.yml ([415de55](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/415de55075d995c91beb777755f46453739d2ef2))
* **consult:** a sibling's git bookkeeping no longer withholds a consultation ([#376](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/376)) ([947bc54](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/947bc549d978becc343626e6d2c784e3684a193e))
* **consult:** config.worktree is watched, and a value's order still counts ([#376](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/376)) ([ed8d191](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ed8d19114aefd1025c8c6341af092289150a42b1))
* **consult:** the close reads the record before it takes a lock ([40c114d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/40c114de958bf8c81b97e25b17237734de64dde1))
* **consult:** the code round — an outcome has an author, and the log survives an older database ([e81339e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e81339ed116bdad58ccede891c08b298ff6592df))
* **consult:** the review pass — the cost column was never actually wired ([9bd04df](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9bd04dff275e8e6a16e159bf3ca33e4787df881c))
* **format:** the one .cs file committed with CRLF, and the rule that stops the next one ([71f6807](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/71f6807434c80c113d9042cb3b535dfd091064ba))
* **gate:** the code review of [#117](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/117) — a picker choice reaches the setting, two spellings of a kind do not throw ([471357d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/471357deb63bc1b61d63f40aa2f7e6fa6b47017e))
* **gate:** the code review of [#131](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/131) — orders survive a tick, phases count, every size is recognised ([56ae55d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/56ae55d542c10d9c2780bb6f6537f84c522262c3))
* **gate:** the code round's five — an unread checkout is said, and `again` reads under the claim ([ce16489](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ce16489808f8e80690c6e2026d4c56fcc8f7c7ab))
* **mcp:** a quoted secret is not an instruction either, and the test follows the production path ([6a8a8b4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6a8a8b4c22e04a589922666b496089bc326d7a9b))
* **mcp:** the verdict list is derived, the pointer is pinned whole, and the scan proves it still scans ([6973771](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6973771504b4e064ef98ba11ecc6b0f5a9bdc7c1))
* **notices:** a ceiling on the three backtracking patterns, and a timeout fails CLOSED ([6883b7f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6883b7fd29f426033a532ee99a160dc359ebe8ee))
* **notices:** CodeRabbit's five, and the one that was a real hole in the contract ([c0c7c3d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/c0c7c3d8ef85f6c6d931eeedd52b175b95ebbab9))
* **notices:** one deadline for the whole call, and a code is a catalog entry ([268b729](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/268b72955fe0609d7ba59e80e4b6e113decae479))
* **notices:** the code round, and the separator blind spot it found ([b280760](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b2807605703cc5a66dc7b198523f019ca09b8a5d))
* **notices:** the code round's thirteen, and the asymmetry that mattered ([7383170](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7383170c3649dae66deb483b5c56b348152df1dd))
* **notices:** the other two credentials Sonar reads as real ones ([e17498a](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e17498ae906a17e8fb68de7922920329028041c6))
* **notices:** the redactor's own corpus read as a hardcoded password ([ebb37c8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ebb37c8682c4b92a0499b29c728d59be271b3e74))
* **notices:** three source files were binary to git, and the third time is a test ([461dd6f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/461dd6f3154d75dd36ca0a51dffff58263d6c0de))
* **remote:** a claim another process holds for an instant is still read ([#462](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/462)) ([48e8344](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/48e834483c5425bdfee460cbc9042bcfa6cf6d53))
* **remote:** the claim doc states the 50 ms hold, and the refusal test is its own predicate ([#462](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/462)) ([a8140ab](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a8140ab1a38cc4835923774da745c5390d403d07))
* **review:** a failed read is not a missing file, and three identities were short ([a86da35](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a86da35385074cb37d6bfe611a962ff8e268e1db))
* **review:** a review tree behind a link is still ours ([#470](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/470)) ([7739069](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7739069571c8384e9f780e48599c8f71358fd5b6))
* **review:** one mount discovery, one root, and no git on an unverified record ([377ba5e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/377ba5e96fe90c4e9f6c8761eea61d9164d67b71))
* **review:** the code round found the hole the whole story is about ([9527b4f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9527b4f6cb89a4fc63e9f94db0ad54d502205c93))
* **review:** the code round's seven real findings, and the eighth that was not ([5aa3fb4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/5aa3fb4d8f977d0f63fb83bb6d1821f6d154329f))
* **review:** the code round's thirty, and the two that only a test could settle ([924d869](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/924d8692f59b60e895278069945f18d9f7911c3e))
* **review:** the second round, and the half about never getting wedged ([12ee636](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/12ee63672b73bf317df2b1e5e5b5db3ce110c307))
* **roles:** a role is not switched on without a question to ask ([#338](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/338)) ([dfb4479](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/dfb4479688c422281658696c2b12c931e67a6f03))
* **roles:** the refusal says what to do, and one press is one command ([#338](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/338)) ([ac554d2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ac554d2360e15b6b41b607d5549654e927fa5014))
* **rules:** the budget stopped being spent on carriage returns ([852c9a2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/852c9a2305bd2f7d2fd2428d6e8e7dd97c1b1cf3))
* **runners:** a spent allowance is not a throttle, and the terminal line decides ([2629332](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/26293320567c29bf6e630407c5619e9d19963dee))
* **runners:** the one assumption this rests on is now enforced by a test ([99d6378](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/99d637889f80aedb4677fb8eb766c9285d8d6477))
* **settings:** the adoption tells somebody, and the race test reaches the race ([8f231fb](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/8f231fb7f361b2b3714ef8944ae72e7ba79ba753))
* **settings:** the settings file and the logs move with the side ([075a8b0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/075a8b062a003e0f9f00b5da806ba4002e365710))
* **tests:** the review-tree fixture tore itself down in the wrong order ([537eb7f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/537eb7f71e93098ffae6738fa98fc5b7e852cac0))
* **worktrees:** a failed round's tree never blocks the next attempt, and never masks a verdict (S2) ([e86dcf7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e86dcf7a7895efc97203001444332dde30ca387e))
* **worktrees:** a link's target is resolved again, so no link on the way is missed ([99ba9f8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/99ba9f82f6562f2acfc8b77a61d9b6e0ce32e9bb))
* **worktrees:** split and trim paths on this OS's separators only ([ff295bd](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ff295bdae19d090495d336a20f5a159c4eee0b5d))
* **worktrees:** the sweep knows its root by any name, and the held-tree paths run on every OS ([fcc58e7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fcc58e7161eb759f3e2596fbb58abedf9c641f33))

## [0.32.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.31.0...mcp-v0.32.0) (2026-09-23)


### Features

* **server:** a run that dies is recorded, and a crash is written down (S8 epic 3) ([#471](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/471)) ([f82566f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f82566fad8da89e698a8695cb3b9de96e007a445))

## [0.31.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/mcp-v0.30.0...mcp-v0.31.0) (2026-09-23)


### Features

* a person's comment on a review pair reaches the corpus (epic 4, stories 4.2a and 4.2b) ([#466](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/466)) ([e68de91](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e68de9191815edc57f5e7e8fb23257a7fa420c9b))
* **bugs:** a comment reaches the server on a route an old binary does not have ([#453](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/453)) ([059b30d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/059b30d90c2c544317a87eddd1213edde86b13f1))
* **bugz:** a row says where it came from, what the reviewers said, and how complex it is ([1e146dd](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/1e146ddb7fd05666e0907d4f0b0c0a9fc8898e5f))
* **bugz:** the extension can send, and a send is something the database remembers ([47ed9e9](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/47ed9e98ae945999a559811015ad38216550e5c6))
* **ci:** release-please for the four lines, option A, on a button ([81337d1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/81337d144beab55a948e126cba9233a427afbc9e))
* **consult:** --close-consult, the door the panel can actually knock on ([9479b49](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9479b49113aebf80f878f81c1f8b1a94334d8352))
* **consult:** a consultation ends with an outcome, and its tokens have a price ([f766ebc](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f766ebc93f308959d2a6a808b67db979ec0da855))
* **consult:** close_consult — the tenth tool, and the outcome on the wire ([003049d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/003049d0df0bce62a2aa4907f15fe66f58f54d84))
* **mcp:** the consultant proves its case, and takes no orders from what it is shown ([8972180](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/897218003c346ad2af7a5afa3952a2c6e420c161))
* **mcp:** the gate says at the tool when to call the consultant ([0b95c62](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0b95c62edf0ffd8a6035033e1517e035c739f90a))
* **notices:** a real refusal over stdio lands with its secret taken out, asserted on the bytes ([#465](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/465)) ([acbe3d1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/acbe3d1391d888511caeb80145cddf4b9b00e70d))
* **notices:** a run says what it could not read, and what surprised it on the disk ([#461](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/461)) ([de761cf](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/de761cfe54f154e6c5eae40e7d9d5e7d0952bb80))
* **notices:** every refusal is written down, and no notice can cost one ([#452](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/452)) ([840737b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/840737b6bb21ebdcb185bb43336a5a03f77c48d9))
* **notices:** every refusal leaves by one road, and a census says so ([#449](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/449)) ([64fd649](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/64fd649d3bd32d64ddf2b3f0e3dd96988ae06383))
* **notices:** every reviewer failure is written down, once ([#456](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/456)) ([a8d375e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a8d375efd499dc36617e3720942464238f06e50b))
* **notices:** one credential word list, embedded into both halves, and neither starts without it ([42fe478](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/42fe4787b4dcae1cf0e95bbdff4b0e3189d7b1f3))
* **notices:** the server's notice line is the extension's, held by running both ([1c67982](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/1c679820d4d6076aec983d5e4238deecb5b164ab))
* **notices:** the writer drains before the process leaves ([#454](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/454)) ([f5db8ed](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f5db8ed983551bc8f32371d52cad969e72b5cf67))
* **review:** --real-method reads one pair's method back out of git, un-anonymised, with its class ([d68e502](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d68e502c83f7633f816144656ea7232372c84fb0))
* **review:** a checkout can be given back, one at a time, and never with work in it ([dd7c520](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/dd7c520883833763561996a8d8bb7bae1960a0d2))
* **review:** a press says it is working, and every ending replaces that ([4625f1c](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4625f1c61e6dc434a1adf6025ef198e5b93410aa))
* **review:** the commit checked out in a window of its own, where the gate cannot reach it ([066f54b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/066f54b0a54215a848bad32bd0b36baef21c4434))
* **server:** --file-at reads one pair's file at the commit the reviewers read ([3923a03](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/3923a0397c68028566faa6a522df4c0fb5443014))


### Bug Fixes

* **bugs:** the promise was false, so the data changed and not the wording ([c73e01a](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/c73e01a17eb9d1d029859f4ff62e58d00eec4fe8))
* **bugz:** a mechanism nothing calls, and a number that counted what had gone ([023855e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/023855e73d5d69281d864a2de60cdc500bf05b87))
* **bugz:** the lease is taken, not asked for, and one predicate says what is sendable ([d34cbf4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d34cbf463cfaf71e99ac17fcd79737c77661a93d))
* **bugz:** what the code round found about the wider projection ([47e1a41](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/47e1a41dfe0f19fb247d3283171b785e7b637993))
* **ci:** a regex escape reached eight files as a raw byte, and one of them was ci.yml ([415de55](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/415de55075d995c91beb777755f46453739d2ef2))
* **consult:** the close reads the record before it takes a lock ([40c114d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/40c114de958bf8c81b97e25b17237734de64dde1))
* **consult:** the code round — an outcome has an author, and the log survives an older database ([e81339e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e81339ed116bdad58ccede891c08b298ff6592df))
* **consult:** the review pass — the cost column was never actually wired ([9bd04df](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9bd04dff275e8e6a16e159bf3ca33e4787df881c))
* **format:** the one .cs file committed with CRLF, and the rule that stops the next one ([71f6807](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/71f6807434c80c113d9042cb3b535dfd091064ba))
* **mcp:** a quoted secret is not an instruction either, and the test follows the production path ([6a8a8b4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6a8a8b4c22e04a589922666b496089bc326d7a9b))
* **mcp:** the verdict list is derived, the pointer is pinned whole, and the scan proves it still scans ([6973771](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6973771504b4e064ef98ba11ecc6b0f5a9bdc7c1))
* **notices:** a ceiling on the three backtracking patterns, and a timeout fails CLOSED ([6883b7f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6883b7fd29f426033a532ee99a160dc359ebe8ee))
* **notices:** CodeRabbit's five, and the one that was a real hole in the contract ([c0c7c3d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/c0c7c3d8ef85f6c6d931eeedd52b175b95ebbab9))
* **notices:** one deadline for the whole call, and a code is a catalog entry ([268b729](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/268b72955fe0609d7ba59e80e4b6e113decae479))
* **notices:** the code round, and the separator blind spot it found ([b280760](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b2807605703cc5a66dc7b198523f019ca09b8a5d))
* **notices:** the code round's thirteen, and the asymmetry that mattered ([7383170](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7383170c3649dae66deb483b5c56b348152df1dd))
* **notices:** the other two credentials Sonar reads as real ones ([e17498a](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e17498ae906a17e8fb68de7922920329028041c6))
* **notices:** the redactor's own corpus read as a hardcoded password ([ebb37c8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ebb37c8682c4b92a0499b29c728d59be271b3e74))
* **notices:** three source files were binary to git, and the third time is a test ([461dd6f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/461dd6f3154d75dd36ca0a51dffff58263d6c0de))
* **review:** a failed read is not a missing file, and three identities were short ([a86da35](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a86da35385074cb37d6bfe611a962ff8e268e1db))
* **review:** one mount discovery, one root, and no git on an unverified record ([377ba5e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/377ba5e96fe90c4e9f6c8761eea61d9164d67b71))
* **review:** the code round found the hole the whole story is about ([9527b4f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9527b4f6cb89a4fc63e9f94db0ad54d502205c93))
* **review:** the code round's seven real findings, and the eighth that was not ([5aa3fb4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/5aa3fb4d8f977d0f63fb83bb6d1821f6d154329f))
* **review:** the code round's thirty, and the two that only a test could settle ([924d869](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/924d8692f59b60e895278069945f18d9f7911c3e))
* **review:** the second round, and the half about never getting wedged ([12ee636](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/12ee63672b73bf317df2b1e5e5b5db3ce110c307))
* **rules:** the budget stopped being spent on carriage returns ([852c9a2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/852c9a2305bd2f7d2fd2428d6e8e7dd97c1b1cf3))
* **runners:** a spent allowance is not a throttle, and the terminal line decides ([2629332](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/26293320567c29bf6e630407c5619e9d19963dee))
* **runners:** the one assumption this rests on is now enforced by a test ([99d6378](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/99d637889f80aedb4677fb8eb766c9285d8d6477))
* **settings:** the adoption tells somebody, and the race test reaches the race ([8f231fb](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/8f231fb7f361b2b3714ef8944ae72e7ba79ba753))
* **settings:** the settings file and the logs move with the side ([075a8b0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/075a8b062a003e0f9f00b5da806ba4002e365710))
* **tests:** the review-tree fixture tore itself down in the wrong order ([537eb7f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/537eb7f71e93098ffae6738fa98fc5b7e852cac0))
