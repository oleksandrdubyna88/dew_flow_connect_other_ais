# Changelog

> The next release of the extension is 2.0.0, requested by hand with a `Release-As: 2.0.0` footer: the v1 data migration runs only from major version 2 (v2 epoch 1, E5).
> What changes for a person is in `RELEASE_NOTES_2.0.md` at the repository root.

## [3.7.1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v3.7.0...extension-v3.7.1) (2027-01-02)


### Bug Fixes

* a local model without an address reaches vLLM, and the round limit counts a model's own limit ([#1289](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1289)) ([1e59abf](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/1e59abfbd97453f53a89f104182f90b3d8000cea))
* **extension:** the old data folder of another machine is not offered for deletion ([#1299](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1299)) ([e3fcd35](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e3fcd357ab0de8198e0b7ad33fd2858efb0c4ab7))
* **extension:** the Review rounds page opens at once and fills in later ([#1301](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1301)) ([5094157](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/5094157fc4e77e23c8928214f44181c79bc80e35))
* **extension:** the settings and the sidebar open at once and fill in later ([#1300](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1300)) ([f780064](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f780064a547a6094a79f8a062160408607742bdb))

## [3.7.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v3.6.0...extension-v3.7.0) (2027-01-02)


### Features

* **cons:** other models are asked at fixed steps of a work, and the log counts it ([#1283](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1283)) ([a4e785b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a4e785bc3c6674b5fd3945c4cda62fc8528803cf))
* **extension:** the map of the gates ([#1279](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1279)) ([13f76d2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/13f76d20a7e12fc6fcca0e5823ea73af16fc0699))
* **help:** every feature in five languages with pictures, and a tool that answers an AI ([#1284](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1284)) ([67507e0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/67507e04197a7cae2ecc646d2b51e9a407797330))
* **manual-tests:** a list of the checks that only a person can do, in rounds ([#1278](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1278)) ([af13ba4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/af13ba445abde2f220b1b12aef8de83957fda6a0))


### Bug Fixes

* **backup:** the folder a person chooses is the one the backup goes to ([#1282](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1282)) ([b8f72e1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b8f72e19d39736ae12a8498601961c8be161618b))
* **extension:** words that were untrue, a prompt the export lost, and a refresh that said nothing ([#1287](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1287)) ([61be0d7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/61be0d78ba10c4b86f28c0f526db18d35adf7e9f))

## [3.6.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v3.5.0...extension-v3.6.0) (2027-01-01)


### Features

* **gates:** larger texts, a wide view, and a gear that keeps how a gate page opens ([#1267](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1267)) ([81b64e8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/81b64e84c6aca0a784593ef7915c06add3f3a13b))
* **gates:** paste screenshots into the note of a gate, each with its own words ([#1268](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1268)) ([cd19e51](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/cd19e51c1ced91d4bb072b9c55456f7fe2a101a4))
* **rounds:** the Review rounds page says whose rounds it shows, and Setup names every data folder ([#1270](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1270)) ([eb2f264](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/eb2f264c3b39e67a6de69de33153adc32873c7b9))
* **sessions:** the chosen workspace comes back when VS Code starts ([#1269](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1269)) ([7b5c339](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7b5c339395b60dcacd4d99b3d31dade6785516e8))

## [3.5.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v3.4.0...extension-v3.5.0) (2027-01-01)


### Features

* **gates:** show which agent asks, go to its terminal, and say the problem first ([#1257](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1257)) ([1ea83c7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/1ea83c7fabd61889cef53e50a6f87405bac94d78))


### Bug Fixes

* **settings:** show the Backup block when its tab is chosen ([#1259](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1259)) ([4df21a2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4df21a210e9468f61c8d3f53d1a4c532cc0f39a8))

## [3.4.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v3.3.1...extension-v3.4.0) (2026-12-31)


### Features

* one compact page for both gates, in five languages ([#1249](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1249)) ([c201684](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/c201684a3c614c600658d018bd07d6c21727c3e6))

## [3.3.1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v3.3.0...extension-v3.3.1) (2026-12-31)


### Bug Fixes

* **accounts:** the AI accounts page reads the hosts of open saved sessions ([#1246](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1246)) ([c630a50](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/c630a5023823b93ac5202e239e5a4d2fa12e7013))
* **gates:** a decided design gate file opens on the chosen variant ([#1242](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1242)) ([68081c1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/68081c17395eb5575b4646381209a5319fe890b2))
* **sessions:** a session command starts CredsForDevs when it sleeps in the window ([#1244](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1244)) ([4c81778](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4c81778152933af1570c8b827b11f6580b54019f))

## [3.3.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v3.2.0...extension-v3.3.0) (2026-12-31)


### Features

* **gates:** the refresh icon also reads the servers that are open in this window's terminals ([#1226](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1226)) ([42e8b9c](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/42e8b9c935aa993d2bccf5f0121dcf48dcba6f9b))
* **gates:** the sidebar shows only the gate files that wait, the log page shows what was decided ([#1231](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1231)) ([f1fd5dc](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f1fd5dcfd260d04ca19ed5d41c2639af9166162b))


### Bug Fixes

* **gates:** the cards of the architecture gate panel show Good in green and Bad in red ([#1237](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1237)) ([f7a5abc](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f7a5abc609311d7975a52f186e02e7820135df3c)), closes [#1236](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1236)
* **sessions:** Resume of a local session continues the conversation that really ran in it ([#1234](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1234)) ([1478633](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/1478633a7b3c760fd87397795e2b32e0fd796606))
* **sessions:** SSH session tabs come back when the window starts ([#1229](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1229)) ([bb009ee](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/bb009ee6e6204595f608ae92cc49abe036ae8329))
* **sessions:** WSL sessions show their user name by themselves ([#1232](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1232)) ([06542c8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/06542c887f7f696f4fa6a732ec1ed58018023f23))

## [3.2.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v3.1.0...extension-v3.2.0) (2026-12-30)


### Features

* **gates:** a Windows window lists and decides the gate files of its WSL sides ([#1223](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1223)) ([b15a2d6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b15a2d6c86fc9064871c773ddc06d20fb29892fc))
* **sessions:** SSH sessions come back after a reload or a restart of the window ([#1224](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1224)) ([cd2aca6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/cd2aca689869a4a01b44f4638768784693bb5009))


### Bug Fixes

* **rounds:** in the full-project mode every reviewer reads a sanitised copy ([#1212](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1212)) ([a2b9b3d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a2b9b3de98a93fa098447eab487cbda2a340c81f))
* **sessions:** a local saved session stands under its real OS user ([#1213](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1213)) ([9a02156](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9a02156bf7161076ca2c873bb72749a2731dce4b))

## [3.1.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v3.0.0...extension-v3.1.0) (2026-12-30)


### Features

* **gates:** the design and architecture gate stages, their three tools and the model pick ([#1179](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1179)) ([6e496a8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6e496a8de1bcab5d23b0002ca4f3141208e843d1))
* **gates:** the reviewers of both gates see the project's committed code by default ([#1203](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1203)) ([2ffc7dd](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/2ffc7ddc124eb3c0b2b1b1b140cdc4acb6c7ddc0))
* **gates:** the sidebar lists the design and architecture gate files, a panel takes the person's choice ([#1184](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1184)) ([82b5ad7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/82b5ad7395b7e19159ab89f1bbf1c2e8f3e839f2))
* **sessions:** paste a clipboard image into the Claude session of the active terminal ([#1190](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1190)) ([f438e0a](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f438e0a6610a1431318d6e060196635999fa9d24))


### Bug Fixes

* **agy:** the Antigravity default is Gemini Neon (low), and a refused model name says so ([#1200](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1200)) ([b84b580](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b84b58052b3c69aa29e4b72730319c0acc92d533)), closes [#1194](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1194)
* **gates:** review a redraw; show gate drawings whole, centred and readable ([#1195](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1195)) ([0c819c7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0c819c7f311a323f842656ff400ed4b53684b871))

## [3.0.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v2.7.0...extension-v3.0.0) (2026-12-29)


### ⚠ BREAKING CHANGES

* **work:** a story is the last level of a work plan ([#1169](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1169))

### Features

* **gates:** the variants file, the allow-list rebuild and the gate page builder with its viewer kit ([#1176](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1176)) ([43b1d06](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/43b1d06fe529e3d9c92052c6b6d13a751bd1473e))
* **roles:** stop injecting the role table into the main AI; keep it as coai's own job settings ([#1164](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1164)) ([db5dfde](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/db5dfdebd0f4f2c34fc4fb6f3690a105b94f02ca))
* **sessions:** a new saved session asks creds for the first message (start.greet) when creds-mcp declares it ([#1172](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1172)) ([ede0afb](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ede0afb1bc010ff6ee5563c2aa9548118dc6fecc))
* **sessions:** local targets (WSL distros, this machine) beside the creds hosts, and adopt a running tmux session ([#1173](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1173)) ([7f23d1b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7f23d1bc596e0e861689560ddd0c7df90e22a4da))
* shared conventions without pins — coai keeps the copy, a short v21 snippet points at it ([#1162](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1162)) ([904b934](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/904b9344ffc1bb81a4d4ae8fd32edde81d6a7ae4))
* **work:** a story is the last level of a work plan ([#1169](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1169)) ([9c9b6f6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9c9b6f63f34d04436f8f2675143ab14b6420fc53)), closes [#1161](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1161)


### Bug Fixes

* **extension:** Setup › MCP server is drawn at the same size as every other Settings place ([#1158](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1158)) ([bafb28a](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/bafb28ab04352173a85ab233b4c2f9a2b62a1609))
* **sessions:** a session opened on an older creds-mcp names that program's version and says how to make it resumable ([#1159](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1159)) ([5258f48](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/5258f48c7824c5777aff8cd518c711b455e86267))
* **sessions:** main builds again after [#1172](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1172) met [#1173](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1173) (max-lines, greet on the local road) ([#1182](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1182)) ([2789629](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/2789629445687b65edabe65e39a0ab4c38465642))

## [2.7.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v2.6.0...extension-v2.7.0) (2026-12-29)


### Features

* **consult:** a session may make 100 cons calls a day by default (was 10) ([#1151](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1151)) ([d0411f5](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d0411f569d4f8294b0dc6981169a7174188c31da))
* **gates:** new conventions and architecture reviewer prompts — measured better on 8 past changes ([#1152](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1152)) ([dea1283](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/dea1283ec3abeae3c05997225f3ee7ef769689af))
* **gates:** review_tests — the tests gate after the code stage, the count rule checked by the server ([#1137](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1137)) ([5c28d12](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/5c28d12dbdf9e1756f0490d7320e2b6c4d9d6991))
* **sessions:** epoch 4 E2 — tmux sessions through creds, saved records in coai ([#1116](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1116)) ([b2e6edd](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b2e6edd7a2571b65be53f7537835ab60426b39be))
* **sessions:** resume all, exclude from resume all, end tmux, remove ends tmux, several at once, named Claude start ([#1143](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1143)) ([0235ccf](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0235ccf2a81d7388603e3c8294bdf1514ea4afc9))

## [2.6.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v2.5.0...extension-v2.6.0) (2026-12-25)


### Features

* **backup:** back up and restore the coai data folder, with a Backup block in Settings ([#1118](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1118)) ([b9613b0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b9613b0e5737557f5dbab5ff5abd4f5d0f53b928))
* **chat:** a fresh install starts with a real default prompt ([#1127](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1127)) ([396e9c9](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/396e9c9763be96084c1dac243f1cc236f43a284d))
* **settings:** Prompts & Commands and Plans move into Settings as tabs ([#1117](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1117)) ([79e6fae](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/79e6faee2a7877710a89a6f557a520e49bc7e6dd))


### Bug Fixes

* **deps:** clear 7 dev-only Dependabot alerts in src_vs_code (cross-spawn, minimatch, glob) ([#1124](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1124)) ([0bede08](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0bede08135eeeb6c57607d416935c9dfc5913569))
* **extension:** the launcher kills the whole process tree off Windows too ([#1105](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1105)) ([f8c2f91](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f8c2f9184ab90f2944d802f7d28bdb53289290f9))
* **settings:** a repaint no longer replaces text while a person types it ([#1128](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1128)) ([0f21033](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0f2103350f05277415470636dafeacd026860e7d))

## [2.5.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v2.4.0...extension-v2.5.0) (2026-12-12)


### Features

* **cons:** ask several consultants at once — a caller's first plus up to two more, as one group ([#1109](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1109)) ([69a6dd3](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/69a6dd329c44fa0e96faca59cb1a09466fdb79b5))

## [2.4.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v2.3.0...extension-v2.4.0) (2026-12-11)


### Features

* a Claude Code hook lets the consultants answer the first question of a session; every other case fails open to the widget (v2 epoch 4 E1) ([#1095](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1095)) ([ca072d4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ca072d49c630dbe614b4fde76feb14195f18f6ab))
* Claude Code mod coai-band shows phrases, open failures and running consultations (v2 epoch 4 E3) ([#1094](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1094)) ([0a0d582](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0a0d58221b5903a19d0f896ea8d552edd85fa851))
* **extension:** local pages — the Prompts & Commands page on the UI kit, the server reader modes and the Secret findings tab (v2 epoch 4 E4) ([#1097](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1097)) ([9a9b3ab](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9a9b3ab28862463dace5d53de97b7b4f03cab880))
* **v2:** epoch 4 E5, the Plans page: plan tree with gate coverage per task, stale-safe polling, bounded page harness ([#1102](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1102)) ([967121b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/967121bad71a1c0a2cf26fb7e8623605fffd51c7))

## [2.3.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v2.2.0...extension-v2.3.0) (2026-12-03)


### Features

* **mcp:** v2 epoch 3 E2 — the coder: one task to green in a boundary unit, its key pool, the nested-repository and main-checkout guards ([#1054](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1054)) ([82b37bd](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/82b37bdf66b3b32212330c35dee70dbbed8deec1))
* **mcp:** v2 epoch 3 E3 — roles complete: scout, judge, codex and agy coders, failover, sign-in copies ([#1071](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1071)) ([89d1719](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/89d171909238e0dac1986ae5b21659e58b369f26))
* **mcp:** v2 epoch 3 E4 — adapters dotnet + node, coder hardening ([#1080](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1080)) ([48ff5c6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/48ff5c604ff3cdd1ece808ac6cb4805cdb78b8e0))
* **mcp:** v2 epoch-3 E1 — external-role jobs, router + failover, work-plan schema, BA role (draft) ([#1037](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1037)) ([afa7c81](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/afa7c8190e51e01f99f95125d80ac2610d1e16e9))


### Bug Fixes

* **extension:** another window's accounts page follows a Stop, Start, withdrawal or Allow (F1) ([#1085](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1085)) ([67f678f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/67f678f5a17f17d820efdaac98c2bd6c642a17aa))
* **extension:** the accounts feature review — root bootstrap tools from system folders only, the new-grant question names Codex, five reliability fixes, Codex version ([#1072](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1072)) ([4e8a088](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4e8a0880dcc1b39cd66d7455c4b9a02126db7ff0))
* **extension:** the accounts feature review, round 2 — root warning kept on redacted rows, agy block kept apart from a redacted email, first-call duration; long test files split ([#1083](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1083)) ([a7cde76](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a7cde76d4e312b78ed7dc0e9d96baab101c4785d))

## [2.2.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v2.1.1...extension-v2.2.0) (2026-11-27)


### Features

* **extension:** the accounts tab reads Codex's account, plan and limits and Antigravity's quota and account just now; emails in one colour each ([#1066](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1066)) ([32d9f78](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/32d9f780cff5d5f8a62ea6bfded696138646d188))

## [2.1.1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v2.1.0...extension-v2.1.1) (2026-11-27)


### Bug Fixes

* **extension:** while the round is at a place, its Claude usage cell says the usage is being read now, not that it was not asked ([#1061](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1061)) ([cdcfa0b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/cdcfa0b97d5e6da6d498734303dd82a32ddd319f))

## [2.1.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v2.0.0...extension-v2.1.0) (2026-11-27)


### Features

* **extension:** one permission for every host, a tab grouped by server, Claude account or user, WSL on this PC and the Claude usage (accounts E2–E4) ([#1055](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1055)) ([da9760f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/da9760feb23b1e60256d69ec76e8b9e03530bd0a))
* **extension:** the terminal panel shows the AI accounts and their usage (E1, read-only, usage off) ([#1047](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1047)) ([d0241e4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d0241e459ce58339859e050104fe7fa3ff7d0165))


### Bug Fixes

* **extension:** the accounts round reads no host until the one permission of the next build ([#1051](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1051)) ([b1ec467](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b1ec467c0f3440d04b4515e62cd4093c7ee27ccc))

## [2.0.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.89.2...extension-v2.0.0) (2026-11-24)


### Miscellaneous Chores

* **release:** coai v2.0 integration ([#1036](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1036)) ([0ccaed6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0ccaed6d7965ca5863b8f96994c555af442d510c))

## [0.89.2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.89.1...extension-v0.89.2) (2026-11-19)


### Miscellaneous Chores

* **extension:** release the v20 snippet (coai-feature v5) as extension 0.89.2 ([#1029](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1029)) ([55ab555](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/55ab5557991d90deb1de599ea18acc290d7e5bcc))

## [0.89.1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.89.0...extension-v0.89.1) (2026-11-19)


### Bug Fixes

* **extension:** the CLAUDE.md snippet speaks policy auto — not_reviewed, consult_first, call_human as the operator's choice (v19; E3 of the auto plan) ([#1024](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1024)) ([4ec6cf3](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4ec6cf3d9e84959c1b959d8217c017e85bf34226))

## [0.89.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.88.0...extension-v0.89.0) (2026-11-18)


### Features

* **extension:** policy Auto is the default — the one-time reset, what the server is sent, and what a person reads (E2 of the auto plan) ([#1018](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1018)) ([a5855ec](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a5855ec1c06d24bd3f70af96ec2f47a65fc7ad22))

## [0.88.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.87.0...extension-v0.88.0) (2026-11-17)


### Features

* **extension:** the chat finds its terminal again, go-to from a terminal, skip-shell health (E3 of the terminal door) ([#1015](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1015)) ([b3abb79](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b3abb7916fa076f2f255c33c5161240f8dc95f00))
* policy auto — the server never asks a person when the rounds run out (E1 of the auto plan) ([#1011](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1011)) ([92f1fa8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/92f1fa8f07940d3e4740fb22bfdd1bb3a4591f82))


### Bug Fixes

* **extension:** the title fallback asks when its scan did not read every session; R8, R10, R11 recorded ([#1019](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/1019)) ([b717335](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b717335975041d47fe4dd55a14c75968fefed82c))

## [0.87.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.86.0...extension-v0.87.0) (2026-11-12)


### Features

* **chat:** the chat reads the remote Claude session — E2, a Creds terminal takes the question and Asked over one read-only ssh call ([#982](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/982)) ([e060d77](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e060d77e54c0483798ab79dcba77b1cee9a0a4e0))

## [0.86.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.85.0...extension-v0.86.0) (2026-11-11)


### Features

* **chat:** the chat opens from a terminal — E1, the terminal door ("Ask other AI" button, Ctrl+Alt+A, a terminal conversation source) ([#971](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/971)) ([0851f07](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0851f074665e4097c39a527eeeb8b0cb04ce24c6))

## [0.85.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.84.0...extension-v0.85.0) (2026-11-07)


### Features

* **tests:** E5 producer — owner-form run folders, the sweep, the Node wrap, and the guards and audit that keep them (S3, S2-B, S4, S5, S6) ([#945](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/945)) ([825504e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/825504ebda8f1fa9ddf497d2fa2df35271a4d702))

## [0.84.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.83.0...extension-v0.84.0) (2026-11-06)


### Features

* **commands:** a plan of more than 3 epics builds a core, then a proof, and keeps the rest as candidates ([#952](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/952)) ([da21361](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/da213614ce6356cd80b5ef9674829d5782dd9697))
* **kimi:** Kimi Code as a consultant and a question-consultant row (S5) ([#839](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/839)) ([e1ed0ed](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e1ed0ed6c98674b29212135fedd995b1dddf52e9))
* **ledger:** the round-counter tail's plan, and E3 — every ledger line says what it ran with, why it was cancelled, and money per consultation ([#904](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/904)) ([eb85d5f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/eb85d5f69f07a5a1f80a663d9993196f762bd564))
* **rounds:** both stores counted, and launches per round (round-counter tail E6) ([#918](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/918)) ([770abbc](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/770abbc679e6aafc6ef6a26921e6bbd32c766613))
* **tests:** E5 stage A — the age-only coai- test sweep is retired; a one-off clean-up removes only what a person picks ([#940](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/940)) ([d02ed40](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d02ed40e643ec61cd48142ca1427a175d7054a39))


### Bug Fixes

* **agy:** the Antigravity default is a model agy offers ([#911](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/911)) ([7d691fe](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7d691feec1fbaaca7623e5e8cc1045ac19c4b30c))
* **deps:** update npm lockfiles to close Dependabot security alerts ([#934](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/934)) ([b8de780](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b8de780f399ab812697a038120b42036f6d989f8))
* **gate:** only an answer on the notice card releases a held gate (security) ([#920](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/920)) ([4f13772](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4f13772d87780ff1dc646eb37343f20a0a4a06d4))
* **mcp:** the spent-quota plan's last tails — stderr evidence in every note, no parenthesis of ours, Moonshot ids masked whole ([#921](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/921)) ([5d226b3](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/5d226b387d055b0fa20613c411831838a3ab14a3))

## [0.83.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.82.0...extension-v0.83.0) (2026-10-21)


### Features

* **authors:** E5 — the round stores who wrote the code ([#863](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/863)) ([bc5b367](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/bc5b367df5c80144c0db094c00fab3faa7a12a23))


### Bug Fixes

* **kimi:** a spent Kimi quota is not reported as a lost sign-in ([#900](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/900)) ([4dbfba4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4dbfba4d97ae68d022fac4cfd3ab5047fac71699))
* **rounds:** the Rounds labels say what they count ([#891](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/891)) ([8c9c32d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/8c9c32df722970b3ce386ec8300592c9b5c636c2))

## [0.82.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.81.0...extension-v0.82.0) (2026-10-19)


### Features

* **consult:** a Vibe disk row reads a folder of repositories ([#887](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/887)) ([38ecd4e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/38ecd4e114f8cdb0ba145b39b936e87e3463dbc2))

## [0.81.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.80.2...extension-v0.81.0) (2026-10-19)


### Features

* **kimi:** Kimi Code on a WSL2 host ([#879](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/879)) ([cb9ec8b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/cb9ec8b652ec86afda7eac875ba80193eaf7a494))

## [0.80.2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.80.1...extension-v0.80.2) (2026-10-19)


### Bug Fixes

* **ledger:** a local review line carries its round ([#877](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/877)) ([bb279e3](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/bb279e3dbd7bdeaa49a2aa9d8ba6038415867f0b))

## [0.80.1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.80.0...extension-v0.80.1) (2026-10-18)


### Bug Fixes

* **round-counter:** rounds per 1 % keeps a plateau's rounds and is pooled (story 6.2b) ([#860](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/860)) ([ca9b7c1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ca9b7c1ec5ae706ab10e7d81cb01b4ef25e51d70))

## [0.80.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.79.0...extension-v0.80.0) (2026-10-18)


### Features

* **rounds:** a reviewer is not sent more than it can read ([#856](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/856)) ([2b302c6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/2b302c65e833a1df3a382fb8991fe89149713951))

## [0.79.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.78.0...extension-v0.79.0) (2026-10-17)


### Features

* **vibe:** Vibe on WSL2 — the sign-in link, host admission, extension texts ([#842](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/842)) ([30bdc7c](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/30bdc7cc54ab34d7787d0de3d0aea229af480be8))

## [0.78.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.77.0...extension-v0.78.0) (2026-10-16)


### Features

* **plan-gate:** the round history, --log and the Rounds page say what each plan round reviewed ([#841](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/841)) ([095ebd6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/095ebd6d4ef843d3b1088b5eae275a8fcfd6539b))

## [0.77.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.76.0...extension-v0.77.0) (2026-10-16)


### Features

* **kimi:** Kimi Code as a coai reviewer, on the person's live sign-in, never endangering it ([#817](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/817)) ([45decee](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/45decee37251f83f0f6910b9632f0e63b40fabfb))

## [0.76.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.75.0...extension-v0.76.0) (2026-10-15)


### Features

* **e2:** every code round records the size of its change, and each reviewer's effort ([#829](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/829)) ([4baba7b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4baba7b217910a63d5b296b98208a98b8ba46ab4))


### Bug Fixes

* **vibe:** a Vibe home stays under MAX_PATH, survives its second turn, says what refused it, and lives in a private folder ([#823](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/823)) ([5d8a24d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/5d8a24da559024fa5c18d5289ac3956cf8fb9afd))

## [0.75.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.74.0...extension-v0.75.0) (2026-10-15)


### Features

* the Team server reads each vendor's quota gauge under the slot's lease, and the extension shows it and when the quota comes back (round counter E6) ([#790](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/790)) ([e68dd2e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e68dd2e370213d64f5bca62e95263bdfd484ee63))

## [0.74.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.73.0...extension-v0.74.0) (2026-10-14)


### Features

* Mistral Vibe as a consultant and a question-consultant row; consultant homes have a bounded life; the live round's two defects fixed ([#811](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/811)) ([ea86af7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ea86af70f2fa4f6b64ff5d37829da8df44d908bb))

## [0.73.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.72.1...extension-v0.73.0) (2026-10-13)


### Features

* Mistral Vibe as a coai reviewer — the owned home, the round's snapshot, one-press install per OS; Kimi measured and re-planned ([#803](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/803)) ([0312d06](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0312d0637991ff65a42096c97f9c490fe11b1c7d))

## [0.72.1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.72.0...extension-v0.72.1) (2026-10-13)


### Bug Fixes

* every local launch is told the panel's effort, and a cut answer is named ([8d1af40](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/8d1af40f31f084393033e547e098e14f4479d873))

## [0.72.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.71.0...extension-v0.72.0) (2026-10-13)


### Features

* the split order follows the subagent model tiers — Fable splits epics and specs cornerstones, Opus judges, Sonnet writes ([#792](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/792)) ([d9a8cda](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d9a8cda7ab0ad368609a8e59f18f40933b08a0ba))

## [0.71.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.70.0...extension-v0.71.0) (2026-10-12)


### Features

* the Security lane names its reviewers, the server words a stranded pick, and no mode creates a missing named data folder ([76e393f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/76e393ffab52c1047cc1d575dd8e18ffc49eb5a9))

## [0.70.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.69.0...extension-v0.70.0) (2026-10-12)


### Features

* a round has an identity across the wire, and no job starts without budget (round counter E4) ([#766](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/766)) ([722fc59](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/722fc5975b4b203250e10c1cd01ebc2c19e88ccd))
* the Team server counts rounds per vendor and window, and a stated reset is read, shown and never waited out (round counter E5) ([#773](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/773)) ([bb95c1c](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/bb95c1c4074a9e3d09d09412e8d4674f09bb9438))


### Bug Fixes

* **http:** a failed contract assertion is a regression (exit 1), not a misconfigured suite (exit 4) ([#771](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/771)) ([8e60622](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/8e60622c48411e3eaecc45dfe61532e74d967920))

## [0.69.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.68.0...extension-v0.69.0) (2026-10-11)


### Features

* **extension:** a CLI path per side — stored, resolved, and offered back when an older save drops it (paths per side E3) ([234d954](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/234d954356fe5503bbe02b39400997e994d38e9b))
* **extension:** two path fields — Windows and WSL — on the Settings page once both sides are known (paths per side E4) ([822fc4d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/822fc4d1e850624637facbba0b1ddb781069c6bc))
* **tests:** local test runs take at most 8 workers, at lowered CPU priority ([#757](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/757)) ([328703f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/328703faf67d84ebb55944922215925157dc85aa))
* the ledger tells the truth — whole usage, end causes, one line per paid launch, what each ran with (round counter E3) ([#761](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/761)) ([8d086c5](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/8d086c510518de52e7786f0d0b8ebd7f9a323a64))

## [0.68.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.67.0...extension-v0.68.0) (2026-10-11)


### Features

* a missing path of this OS is said at every start and marked bright on the Settings page (paths per side E5) ([#752](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/752)) ([a33edd7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a33edd7ef895e8d6b1ec96fc8dcbcea1ffa678bd))
* every round is counted — the local counter, the Rounds block and the card line (epic 2) ([#750](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/750)) ([132acd1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/132acd18457fbd55661bd8b5a6bb5becbe2ff2dc))
* **extension:** the sides this profile was used on — recorded, listed, forgettable (paths per side E2) ([#751](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/751)) ([3ebf208](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/3ebf208c55c591103140cd2f3148c4869e14ff7b))

## [0.67.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.66.0...extension-v0.67.0) (2026-10-10)


### Features

* every path in the settings follows the other-side rule (CLI paths, watched folders, the shared data directory) ([1f2c866](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/1f2c866f81393b2c2758c073852d6ef6bd64a718))
* **extension:** Settings tabs lay out in two columns on a wide editor ([#724](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/724)) ([bd11f64](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/bd11f64a8bab3f1da3d6ffbf076cd4a44e630e77))
* the Team server tab — who on the team spent what, for an admin ([#737](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/737)) ([3ed2f15](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/3ed2f1538bf6285ece2869e8be5711b5e685f899))


### Bug Fixes

* a question-consultant root of the other OS is skipped on this side, not refused ([#733](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/733)) ([928ba95](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/928ba95af253bf08c1cc1d4971d87c09fc2d6aa5))
* **extension:** every Models card shows the catalog price of its own row ([#723](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/723)) ([b299bf8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b299bf8ea796cc9deb122206f6b2aea30f2e21ee))
* **extension:** the Settings page says why — a locked card, a model's name, an unpicked consultant, a removed pick ([#748](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/748)) ([31819ab](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/31819ab613452669995aecff08ad02ac86cd75e7))

## [0.66.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.65.0...extension-v0.66.0) (2026-10-10)


### Features

* **extension:** the snippet's feature half is the shared conventions rule (S3.5) ([#730](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/730)) ([3360e9b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/3360e9b25cd2fb91d81f5349fedd01e767eaf3de))
* **extension:** the snippet's sixth half — ask the consultants before the person (v17) ([#728](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/728)) ([b69a58d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b69a58d1714d83daf575c2c351cdd951e8b7c905))


### Bug Fixes

* **extension:** the catalog migration waits for the window's settings instead of failing ([#722](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/722)) ([a5a8eeb](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a5a8eebe96cc8c038c00c7e24069e3a1be0801b3))

## [0.65.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.64.0...extension-v0.65.0) (2026-10-09)


### Features

* a fresh install starts with seven useful phrases ([#710](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/710)) ([9f87dad](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9f87dade8cdf405c88ff263aeb62e1bde437caf0))
* **api:** api rows can stream their answer, switched per row on the new model card ([#689](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/689)) ([0f4efc7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0f4efc754eab1e334601ac17cff5775b62c3f8c8))
* **extension:** an older build’s edit after the catalog move is a conflict shown on Chat, never a second row (R7) ([#707](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/707)) ([4d4b0c6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4d4b0c6ea5d19f0e7fd19d486bfac926ba569fd6))
* **extension:** catalog E5.1a — the new page jumps, the Bugz picker reads the ticked rows, tests read the new page ([#709](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/709)) ([82b9bc4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/82b9bc413bed48fa2453b898caaf6f437296c482))
* **extension:** catalog E5.1b — consultant health on the new tab, one ON rule for roles, Setup page tests ([#711](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/711)) ([8dca6ec](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/8dca6ec75205703ed47b7670540a0707f3f92dd9))
* **extension:** catalog E5.1c — the three editing tabs and the old Settings page are gone ([#713](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/713)) ([efb6cf2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/efb6cf266ff714ec91ae5a00e428b68c0cf4c4b8))
* **extension:** catalog E5.2 — the help, tooltips and docs say the one Settings page ([#714](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/714)) ([7541155](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7541155251f4cd12491680d3810b27e26af643aa))
* **extension:** the reviewer list grows into the model catalog (epic 1 of 5) ([#681](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/681)) ([cb465a0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/cb465a0ef4d1b2a39e499c0d41139e39ed6b6548))
* model catalog epic 2, part 1 — runtime-true resolution, --features, Bugz by runtime ([#686](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/686)) ([ef2a391](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ef2a39199c558cdcf67e8bd2031d8436c04b8eec))
* model catalog epic 3 — the new Settings page (preview): shell and Models ([#687](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/687)) ([a3ac5b0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a3ac5b01bb150a9605d84dcc6c2fc3b4b6ef2b37))
* model catalog epic 4 — the feature tabs and the chat use the catalog ([#688](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/688)) ([c3c0d52](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/c3c0d52236f1c716aaeee442cae887ffc1217cc0))
* per-model fast mode — Off by default, On, or as the CLI is set (new Settings page) ([#693](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/693)) ([bfcc1ba](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/bfcc1ba05bd1daa3c7715b9e65ded5bd8541a805))


### Bug Fixes

* **extension:** a Bugz key is filed under the server that issued it ([#683](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/683)) ([322c85a](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/322c85ab28d701c004584b6cbbd5227984853799))
* **extension:** the sidebar reads and writes this side's settings ([#682](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/682)) ([031cdbb](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/031cdbb9f29aa217f4bd636c57df45b129ad0673))
* **fast-mode:** codex 0.110–0.130 are never told the standard tier they refuse ([#702](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/702)) ([652b127](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/652b127016f499e3f349b7a8f1d330a9ed5d4195))
* the Question consultant section resolved its rows against the current ([c3c0d52](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/c3c0d52236f1c716aaeee442cae887ffc1217cc0))

## [0.64.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.63.0...extension-v0.64.0) (2026-10-04)


### Features

* **extension:** the Security lane tab reads at a glance ([f8e9bfc](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f8e9bfc914a68c1b17151824e8a0a142dfc0ed79))
* **security:** redteam-general is a shipped "always" prompt, first in the catalogue ([15bf55a](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/15bf55afa87c8e5686f1c6272da24a91f05207f3))
* **security:** the card model, the prompt files and a lane that stores only what changed ([4fa0cb0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4fa0cb0391797541aaa85ce2ded77ae834075b67))


### Bug Fixes

* **extension:** the placeholder check states the first marker without an index ([663da48](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/663da48b486a7bb095f5d3591f8e3ca4643a08f8))
* **security:** the prompt-text reading and its seam, as the PR review asked ([3bf52c2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/3bf52c26bb5038bb8af6cc1f074f3782321fb714))

## [0.63.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.62.1...extension-v0.63.0) (2026-10-04)


### Features

* **consult:** the consultant works on every vendor, and says why when it cannot ([#662](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/662)) ([d8116bb](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d8116bbdbaf94c563d069b80dd9f65bfa1206ae9))


### Bug Fixes

* **extension:** canonical() sorts keys by code unit, never by locale ([#670](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/670)) ([2bccad4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/2bccad450916153e3b6606bec3f109a67da8deee))

## [0.62.1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.62.0...extension-v0.62.1) (2026-10-03)


### Bug Fixes

* **extension:** the card says who wrote it; the AI's own questions leave the panel ([b17cabf](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b17cabf92378fc46e8598b010f8f0993787458a2))
* **mcp:** ask_human cards only the gate's question; the AI's own questions go back to its chat ([07d20c3](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/07d20c34530860234607e562053e856d1f48abf3))

## [0.62.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.61.2...extension-v0.62.0) (2026-10-03)


### Features

* **extension:** Active questions in the sidebar; the three watchers debounced, the poll only for remote folders ([01f5442](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/01f5442b2f741d2e9aecb369110ba4700e67fb3f))
* **extension:** every webview that does slow work shows the busy mark ([#653](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/653)) ([02db516](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/02db51685f4defc19e7f54a29f0d859ec9834afe))
* **extension:** the Logs page's Questions tab — one row per question, its models on expand ([7933c81](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7933c816be71f52a7ab08821bf483b864aaa6bb6))
* **extension:** the Question consultant settings tab — rows, prompts, folders, mode and limits ([6002fc1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6002fc118f20062f81424a5f7a097aac41373409))
* **extension:** the question consultant's eight settings, mirrored from the server and declared ([d43b2a5](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d43b2a578c7e5904287fdb6aa0867af5eb6e37d5))
* **question-consultant:** S1 — capabilities as data, one confinement planner, the sanitisers, the api answering runtime ([f8aaf26](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f8aaf2662a47f786b27067d124e396e99da3676e))
* **question-consultant:** S2 — ask_consultants, the fan-out, its record store, the twelfth tool ([f69e3ee](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f69e3ee687ed7f5d67c26bf2576a2e850a061eee))
* **question-consultant:** S3 — the door to the person: the phase-aware gate, the 15-minute wait, escalation retention, the autonomy order ([a53c1bc](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a53c1bc1789a7f96e8fdbb1c72bb09b69117eeb7))
* **security:** add twelve conditional review modules alongside the gate ([100b4b6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/100b4b675cc4f19a813f5c29e91f6c5713194870))


### Bug Fixes

* **extension:** the Question consultant tab's prompts wait for the person through askPerson ([c5f21c9](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/c5f21c9f6f5cd165a55e94a554ef0cbb34cea267))
* **extension:** validate security lane pairs and name the malformed setting truthfully ([37688aa](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/37688aa8146c27161af234e0e481f9b961b60a9d))
* **question-consultant:** a Codex row needs no acknowledgement — the flag is enough ([0d99477](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0d99477f88cac7c3a3209298313547520cd6eb11))
* **question-consultant:** S4b correctness — one wait, held cards kept, the proof spent once, nothing consults for ever ([4c04ed4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4c04ed4c762ca444962ffba5f04e0a3314fd5ed9))
* **question-consultant:** S4b security — the question is secret-checked, roots are judged at their target, advice is redacted ([4c03ab5](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4c03ab56d78c630bc6d21e43ee4e309e02d922f4))
* **security:** prioritize source and require concrete audit evidence ([4c905da](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4c905da1d8e179e20fd6447c649aff2ec92b3813))


### Performance Improvements

* **question-consultant:** S4b performance and reuse — the outline only for an api row, one record-directory helper, one prompt-id rule ([a4284cf](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a4284cf81281dc89e1981f2ed415b4f221ebf516))

## [0.61.2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.61.1...extension-v0.61.2) (2026-10-03)


### Bug Fixes

* **extension:** ⟳ updates Codex with codex update, and the help names each CLI's own update ([#647](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/647)) ([575b212](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/575b2127ba0bfcf6ba1ce3e2838a14a103e4aa01))

## [0.61.1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.61.0...extension-v0.61.1) (2026-10-02)


### Bug Fixes

* **extension:** the busy mark does not count the time you spend answering VS Code ([#643](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/643)) ([94ee572](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/94ee5728866c746a8b6769ed1d78fe575880962c))

## [0.61.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.60.2...extension-v0.61.0) (2026-10-02)


### Features

* **extension:** a long list has a search box that ranks and narrows it ([ce34440](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ce344404ad80985c363a4f3185906781bb05df39))
* **extension:** a panel action that takes time shows a progress bar, settled by the host ([efbab19](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/efbab19f1e4df83a70d56d77bbcdd073d7fc96c4))


### Bug Fixes

* **extension:** a switched-off row is told its key's own name, and Enter in an IME composition picks nothing ([33fd5e2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/33fd5e2bf86fb243893b3bb9a43eb10f4f4492d2))
* **extension:** an endpoint row with no model says so, and Vendor keys names every endpoint row ([5997e28](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/5997e28e6fd5b441c13a76a1edc60831c2d492a3))

## [0.60.2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.60.1...extension-v0.60.2) (2026-10-01)


### Bug Fixes

* **extension:** a reviewer on another endpoint is offered that endpoint's models, never the Codex cache ([632dc3c](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/632dc3c098fb4eb1a05e360c2c81332e59f992b5))
* **extension:** the endpoint ask cannot stick on a failed render; captions named, not positional ([1bf3453](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/1bf3453856cb73b0e9a8d34ad9b97bbab7594e5f))

## [0.60.1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.60.0...extension-v0.60.1) (2026-09-29)


### Bug Fixes

* **extension:** the MCP server tab is one and a half times the size, not twice ([5c1d6e2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/5c1d6e22e6783f02ba3637fa9413a2f971c34e07))

## [0.60.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.59.0...extension-v0.60.0) (2026-09-29)


### Features

* **extension:** a review waiting on you reads as a list ([8583cf1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/8583cf1fdf80253e3990f5ae9ea7bc5b80c8e917))
* **extension:** every page carries the text size AND tone controls (S1) ([1169125](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/11691250cbb6c1dd06ebb1bcc45bc2b32a98c1ef))
* **extension:** Gate commands and Review roles take the Chat presets column and look (S3) ([6324ed6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6324ed609d49aa092dd4157985ad1fa807cbab31))
* **extension:** the consultation cadence has a sidebar section of its own ([d3ba30b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d3ba30bac8134790a47f19403afadcb1b0626ee9))
* **extension:** the Settings tab's text all follows its size control; the MCP server tab is twice the size (S2) ([6d93681](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6d9368135dbec76e264e8e001494459f626b1ad0))
* **extension:** the sidebar's Active rounds is two sections - Active gates and Active consultations (S4) ([ad148f7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ad148f711bf8b21d7670e86983c0edee832f91de))


### Bug Fixes

* **extension:** a step of nothing is not a press ([b502082](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b5020821ef518bc64f6b1b92df7f42f38e2fb4e7))
* **extension:** the empty cadence section says a true thing; stale wording follows the new section ([3df0aed](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/3df0aed9b92cca11a7f533f1062e91fd75bb4ba1))
* **extension:** the question card decodes a vendor's JSON message and keeps an odd list plain ([de969ee](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/de969ee46c4382f27ebe462f7e9ad3e64229ee00))
* **extension:** the question card reads an escaped vendor message whole, and is tested on the running page ([b4dedfb](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b4dedfb1108d815f6b4da11d1124284ccb8ee5b9))
* **extension:** two quick presses on a text control are two steps ([710cd88](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/710cd88b0815c7569ec2ffd95741ab9a295500a2))
* **extension:** what the code review found the first cut still missing ([348ff90](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/348ff90e2699808aa3631c7b0df5ed19aa326f66))

## [0.59.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.58.0...extension-v0.59.0) (2026-09-29)


### Features

* **extension:** the gear opens a Settings tab; the sidebar keeps what is happening now (S3) ([57b6889](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/57b6889e469387bd3e404834157cff5c115e4bc3))


### Bug Fixes

* **extension:** the code round's fixes; the Settings-page plan is promoted ([e91b207](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e91b2078d8863e3d9592cc60d8fe41dbbe5d31d8))
* **extension:** the panel's paint key is what it draws, so a late probe reaches the screen (S1) ([5e5c55d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/5e5c55dafeec6dfed18ab158026fda7aab9515ce))


### Documentation

* **changelog:** Extension 0.59.0 · Server 0.40.3 ([a4def27](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a4def2724a85a3b2bb07cea12411a800380ec1b6))


### Miscellaneous Chores

* **mcp:** mcp-v0.40.0 never shipped, 0.40.1 carries the same code ([#599](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/599)) ([cc85282](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/cc8528238ff3d4c4b3a9bde695b68d09abf2a42e))

## [0.58.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.57.0...extension-v0.58.0) (2026-09-28)


### Features

* **api:** each API vendor calibrated and a module of its own — the measured dialects, the 20-minute cap, per-model settings ([6c7571f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6c7571f36e96d2a9fb074164a58025aa001df3c5))
* **extension:** an api reviewer's thinking, effort and review limit on its card (S3.8) ([6958b1f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6958b1f78adc98d8f74a3d8850f0b87c4dcff969))
* the feature review, epic 3 — source on demand, the second round only when needed, the person's side ([9cb01a2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9cb01a2bf17fa5ca72cc59050427bf989bdf96e3))


### Bug Fixes

* **api:** a call that ends before the vendor reports usage is "usage not captured", never 0 tokens or $0 ([95a38a4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/95a38a4ab79b5ce7a4b26f5a078234b813712dc5))
* **feature:** the head reviewed is the checkout's, and a submodule is not a deletion (§9.30, §9.31) ([#596](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/596)) ([d936653](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d936653983f1fe9277b71e11365d5ddb18fe5fdb))

## [0.57.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.56.3...extension-v0.57.0) (2026-09-26)


### Features

* **consult:** every surface says the consultation's kind ([261f08c](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/261f08c1598b30302d59fdadeda79d2ea9b80931))
* **panel:** a "?" on every consultant and cadence setting, and the docs name the kinds ([98c60e6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/98c60e624e33474ddcc6a830adc024ccdfee4321))
* the feature review, epic 2 — review_feature, the hybrid pack, the gate's history ([726943b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/726943b57d6be506c9c69cf4ac38b69e58b75992))


### Bug Fixes

* **consult:** an idle consultation closes while the server runs, and every limit is pinned ([fcf5a56](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fcf5a561e2bb5194140fced32a6efe85750b5202))
* **consult:** expiry decides under the lock too; the ? click is measured in a real browser ([8f3f259](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/8f3f259e05d18d3a4715d79d7efa1afd9860883a))
* **consult:** the sweep decides under the lock on a fresh read; a checkbox's ? sits outside its label ([231bfc6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/231bfc69eefe63d0df5a044c960e170fb196813b))
* **panel:** no checkbox's ? sits inside its label any more ([7ef1765](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7ef176554ae2786a09de967f48db55673dcd6fd1))

## [0.56.3](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.56.2...extension-v0.56.3) (2026-09-26)


### Bug Fixes

* **chat:** the button says Re-ask only over an empty box, and Send once a question is typed ([#576](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/576)) ([936cd7f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/936cd7fdaf87f2bc2ba425bc34d7a5a1fc827de4))

## [0.56.2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.56.1...extension-v0.56.2) (2026-09-26)


### Bug Fixes

* **panel:** a refused write no longer freezes the panel, and a refused dropdown snaps back too ([#568](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/568)) ([47c3a8e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/47c3a8eceb9466f0058219906fe035ffb6e6569c))
* **panel:** the consultation line labels its branch ([f9bfcf4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f9bfcf4c9a5f975573d6d66098eb777c9c8e59da))

## [0.56.1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.56.0...extension-v0.56.1) (2026-09-26)


### Bug Fixes

* **panel:** a refused switch snaps back, and the stand-down switch says it waits for the next round ([#561](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/561)) ([24eb045](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/24eb04512ca105f1cb41b09fc165bc9828a72911))

## [0.56.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.55.0...extension-v0.56.0) (2026-09-26)


### Features

* **log:** a consultation says in the log what it was for — epic 4 story 4.2, the log half ([1fe661c](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/1fe661c8e040deb23955f7c050e2fe13073a9fdf))
* **panel:** the consultation cadence's four settings — epic 4 story 4.1 ([10dea44](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/10dea44242b507adf454266402866545bfaf8a35))
* **sidebar:** Active rounds says where each recent plan's consultation cadence stands — epic 4 story 4.2 ([0e87167](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0e871674afa27aac9e13c855374b982ec704c897))
* **snippet:** the consultant half is read from the conventions mount — epic 5 story 5.2 ([13ebd82](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/13ebd823a96cbf00b98222610498c3e1c2c87b21))


### Bug Fixes

* **log:** roundsDb.ts back under the 800-line ceiling after the rebase onto main ([b5887f4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b5887f48f6ed768265b39f5665f0345fb6754401))
* **sidebar:** a probe a forget overtook asks for the render that fetches the fresh answer (PR [#556](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/556)) ([21094a6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/21094a6f0ece8c52b1e52e60c6d30e7368d1792d))
* **sidebar:** epic 4's code round — a future stamp, a long history, a paint per answer ([de6bdb3](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/de6bdb3fd7fdc9c7bedc5366eda0cc2e8efdcfa2))
* **sidebar:** PR [#556](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/556)'s review — an in-flight answer never outlives a forget; the line is tested on the running page ([74205f4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/74205f448427b7b0496628d78f00163ad563d24d))

## [0.55.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.54.0...extension-v0.55.0) (2026-09-25)


### Features

* **consult:** a consultation says what it is for, and the gate can tell whether a group had one — epic 2 ([367f868](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/367f8685a8112b081d25028049f7df75acc723a2))
* **log:** a period switch on Conversations, Consultations and What it keeps missing ([e46af4a](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e46af4a52fb8ab82bc2469e25add808fbb77fa41))
* the feature review, epic 1 — honest stages, an api runtime, a seven-language outline ([d8c0bca](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d8c0bcaada76949a24d4ce94b1c6e5e32467872f))


### Bug Fixes

* **log:** one period rule for page and host, and no counts under another period (code round) ([6cba81e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6cba81e6d5bbe49e938971890ebc7231193d2d94))

## [0.54.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.53.1...extension-v0.54.0) (2026-09-25)


### Features

* **gate:** the consultant's cadence is counted, ordered and sized — epic 1, pure core ([7e5e399](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7e5e399c575bc33e295f96e0455bdb6cc9ba7d7c))


### Bug Fixes

* **chat:** a code block in an answer wraps instead of scrolling sideways ([9bb14a2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9bb14a27f40061c82f0b3301fbfae8d69dad75b3)), closes [#537](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/537)
* **chat:** a paste that begins with the current question is adopted, not rewritten ([#538](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/538), code round) ([daa5798](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/daa5798113a5fcdd00a0a558bca6732e7b4bda0f))
* **chat:** a prompt button applies its question to text the person pasted ([90086d1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/90086d196c0a03d14edba7e265e53247be065581)), closes [#538](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/538)
* **chat:** the cascade check sees every override of the code block's wrap ([#537](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/537), code round) ([24c6abd](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/24c6abd83d796ca7072a594146f3651dd3a6f531))
* **chat:** the code-block measurement builds its page instead of filtering HTML ([#537](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/537), CodeQL) ([58d010d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/58d010d8c4502e0244fdcbfd81d2a51becb1ec66))
* **log:** a fold reads every line break, skips a blank first line, and keeps its key set immutable (code round) ([1ceb4b5](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/1ceb4b50a561f32a3137081e80adc6e5729be56d))
* **log:** the Consultations tab folds each long problem and advice ([001c0ad](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/001c0adf1cd756bdfffafc6f0c3a77369bdb1711))

## [0.53.1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.53.0...extension-v0.53.1) (2026-09-25)


### Bug Fixes

* **server:** a signal ends the server cleanly; reviewers start no MCP servers ([#514](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/514)) ([89b4986](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/89b49860d4c810efb1c81a7a46a09c8034749d51))
* **server:** continue an auto-denied agy reviewer in its own conversation ([bb66973](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/bb66973d7c677181924d74ae8d285625eb4a97c0)), closes [#515](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/515)

## [0.53.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.52.0...extension-v0.53.0) (2026-09-24)


### Features

* **bugz:** CoAI: choose on every bug puts the pair into a chat ([#487](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/487)) ([f058e02](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f058e027913a6249217e4eac4b1da6eac20dfa91))
* **bugz:** every diff line carries its number ([#488](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/488), stories 2 and 3a) ([9d417b7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9d417b7e07afc38ad129d447e91e7b7d5f954edc))
* **bugz:** the real method is numbered as the file is; choose sits by the name ([#488](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/488), story 3) ([2bbd14f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/2bbd14f84a50b5b97150811912c54a2588addb50))
* **gate:** the local reviewer stands down when the cloud reviewers found almost nothing ([#485](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/485)) ([b30bba7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b30bba7e9a942b9fe481cad71b53fc955ccf4ddd))


### Bug Fixes

* **bugz:** a bug's chat is found by its id after a rekey; a failed press is said ([#487](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/487)) ([7a85084](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7a850844dffa5a5ea8c49ab21e5db736642d8a02))
* **bugz:** a first line that is no line number counts from 1 ([#488](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/488), code round) ([94698be](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/94698beb5a4eb5af8a16258d2c1017c567e8f0e6))
* **bugz:** no blank row after every diff line ([#488](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/488), story 1) ([06090bc](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/06090bc3c4d395cdbea3c87928a4f41e5e425806))
* **chat:** the spending line and the Re-ask caption follow the conversation ([#492](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/492)) ([68f680f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/68f680f1c0b55df90f8f86cd39407ef1639dae71))
* **gate:** count a cloud outcome before reporting it; the stop-local switch is not an order ([#485](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/485)) ([0872768](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/0872768b4fa8041db84d526be242dc19e4a377bd))
* **reviewers:** an agy reviewer whose command was auto-denied is asked again in the same conversation ([#504](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/504)) ([9406838](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9406838f8af21e427e9c26336a6550b2e2970a52))

## [0.52.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.51.0...extension-v0.52.0) (2026-09-24)


### Features

* **chat:** a local chat can act on the machine, when the person ticks it ([#289](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/289)) ([82d07eb](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/82d07ebe8df745ed4b0c93f71f50c13663bc1b2c))
* **chat:** the chat goes back to where it came from ([#314](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/314)) ([bd67032](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/bd67032a0d727c50db0979039f5589bd95dc3a34))
* **extension:** an Edit commands page for the gate's orders and a person's own commands ([#467](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/467), Epic B) ([8b175a8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/8b175a82c5eb9730f42689a23ff376a0c281eddd))
* **extension:** Export config and Import config ([#467](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/467), Epic C) ([9a56511](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9a565110e084164bd51117c1e1e51f2bd386e9a8))
* **gate:** the split is sized honestly, gated once per epic or per task, and written down ([#131](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/131)) ([f84280c](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f84280c1ba058f14bbf7737c09e0969011cdf4d8))
* **gate:** the split order names the caller's own strongest model ([#117](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/117)) ([fdaec38](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fdaec389c040225cfb41da5bd2df9e513a6f93e9))
* **server:** a run that dies is recorded, and a crash is written down (S8 epic 3) ([#471](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/471)) ([f82566f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f82566fad8da89e698a8695cb3b9de96e007a445))
* **server:** the gate's orders are data a person can reword, and a person can add their own ([#467](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/467), Epic A) ([30bd43b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/30bd43b93525bc04cefb3d91984ba6efff7415ba))


### Bug Fixes

* **chat:** agent mode closes the workspace shim hole and the stuck tick ([#289](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/289)) ([d3d641a](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d3d641aa3059c32bbe0774d043f9d8cb98a0cf08))
* **chat:** the way back survives a moved tab, a stale id and a gone buffer ([#314](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/314)) ([ec687d4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ec687d4b3a45a7bbcd93b40550f38fae330219fb))
* **chat:** Try again sits outside the red box, and the failure wraps ([#346](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/346)) ([09ed37e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/09ed37e62f0061d0fb3f9c97cbafc0312f1885e2))
* **consult:** a sibling's git bookkeeping no longer withholds a consultation ([#376](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/376)) ([947bc54](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/947bc549d978becc343626e6d2c784e3684a193e))
* **extension:** the config import never applies a path, and says every failure ([#467](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/467)) ([fb7d067](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fb7d067531fb9c5951fe8e91b2d6c29505b4dbb7))
* **extension:** the config lists sort by localeCompare, as every other ordering here ([#467](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/467)) ([a8d1c44](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a8d1c44c4ff30b025a68965a8b9c747944be08c4))
* **gate:** the code review of [#117](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/117) — a picker choice reaches the setting, two spellings of a kind do not throw ([471357d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/471357deb63bc1b61d63f40aa2f7e6fa6b47017e))
* **gate:** the code review of [#131](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/131) — orders survive a tick, phases count, every size is recognised ([56ae55d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/56ae55d542c10d9c2780bb6f6537f84c522262c3))
* **log:** an unpriced consultation no longer silences the date switch and the blind-spot tab ([c837410](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/c837410c7a0d39b3e573504e455d7c6ac95f4d4f))
* **panel:** a split-order model picker gets its focus back after a repaint ([28d511f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/28d511fb0d65a48a13ac06b7d80d53cdb51966db))
* **roles:** a role is not switched on without a question to ask ([#338](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/338)) ([dfb4479](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/dfb4479688c422281658696c2b12c931e67a6f03))
* **roles:** the page mark says which rounds skip the role, and the doc says where the name goes ([#338](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/338)) ([94da78b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/94da78bd12cb35be84992ab5cd9a9ce1412080b0))
* **roles:** the refusal says what to do, and one press is one command ([#338](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/338)) ([ac554d2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ac554d2360e15b6b41b607d5549654e927fa5014))

## [0.51.0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/compare/extension-v0.50.0...extension-v0.51.0) (2026-09-23)


### Features

* a person's comment on a review pair reaches the corpus (epic 4, stories 4.2a and 4.2b) ([#466](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/466)) ([e68de91](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e68de9191815edc57f5e7e8fb23257a7fa420c9b))
* **bugz:** a row says where it came from, what the reviewers said, and how complex it is ([1e146dd](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/1e146ddb7fd05666e0907d4f0b0c0a9fc8898e5f))
* **bugz:** the extension can send, and a send is something the database remembers ([47ed9e9](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/47ed9e98ae945999a559811015ad38216550e5c6))
* **bugz:** the review page colours its code, with VS Code's own grammars ([c49b99f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/c49b99f6c0027688afea3b596356fa1e8911c14a))
* **bugz:** the review page marks what differs, the way git does ([332eba8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/332eba8a6a9709e9244f15b409bdf255ef0cdcb5))
* **bugz:** the review page opens collapsed, and can be sized ([641e93d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/641e93d89edce703426b0d44d3e2e2ab97c99603))
* **bugz:** the Users tab — who holds a key, and the one button that ends it ([bba8a47](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/bba8a47031770b54dbb0384b2961e9ed7e2fc083))
* **chat:** a question waits its turn, and taking it back cancels it ([86d13ab](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/86d13abb2f4ad978513f50303c91cfc23cc0c1eb))
* **chat:** the composer is live while an answer is running ([48812d3](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/48812d37023828b1ac7577d5f9185225c65d47e0))
* **chat:** the queue decisions, where a test can reach them ([f1f1191](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f1f1191777a0e1ffaf38495ee181d95651cafd0a))
* **ci:** release-please for the four lines, option A, on a button ([81337d1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/81337d144beab55a948e126cba9233a427afbc9e))
* **consult:** a consultation ends with an outcome, and its tokens have a price ([f766ebc](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f766ebc93f308959d2a6a808b67db979ec0da855))
* **notices:** a real refusal over stdio lands with its secret taken out, asserted on the bytes ([#465](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/465)) ([acbe3d1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/acbe3d1391d888511caeb80145cddf4b9b00e70d))
* **notices:** one credential word list, embedded into both halves, and neither starts without it ([42fe478](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/42fe4787b4dcae1cf0e95bbdff4b0e3189d7b1f3))
* **notices:** the server's notice line is the extension's, held by running both ([1c67982](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/1c679820d4d6076aec983d5e4238deecb5b164ab))
* **notifications:** a row is a group, and the numbers on it are ones somebody will act on ([f797bf8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f797bf8c9f4df81bc29bbd141f06a75787d3ee32))
* **notifications:** all of extension.ts through the funnel, ratchet 82 to 71 ([d5da114](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d5da114919c7b5e477ba3fd16e77368c4531ad97))
* **notifications:** all seventeen data-directory messages, ratchet 71 to 54 ([1f589d2](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/1f589d21c071b372f8fff808bf750c13be1d2b48))
* **notifications:** all twenty-two chat messages, ratchet 54 to 32 ([2eb4827](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/2eb48278e9661656cee080ffe0f7a80176d5ec87))
* **notifications:** records come back knowing where they are, and four decisions ([9b4f4c6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9b4f4c6dc57b70ddf7650d23c2070688889bff62))
* **notifications:** the funnel, three doors, and a ratchet that only falls ([fc09b60](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fc09b60c26cd43d96976cdac0325a8c74b108680))
* **notifications:** the hole the ledger could not keep is written into the ledger ([8b8389e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/8b8389eb745699d47297e7fa736c3fa7c1080eb0))
* **notifications:** the panel says how many, and the page says what they were ([a14e05e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a14e05eb48a24c4648ebdc8e15a8af8f00f68127))
* **notifications:** the panel's thirty-one messages, ratchet 32 to 1 ([285d275](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/285d27538e80da2ec0a66b611c39f6c2b8f4f996))
* **notifications:** the picker and the roles page, ratchet 93 to 82 ([abd47c1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/abd47c15f11d99ea60978922a2c5881d4569ecba))
* **notifications:** the rebase re-opened the hole, and the ratchet said so ([ec4b15b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ec4b15be381f00286d49f0213cdc38c60b7b24a6))
* **notifications:** the record, the two ledgers, and a site count that cannot drift ([23e7c95](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/23e7c952e0fd3fe5c6a17c511851117e55458d40))
* **notifications:** the server's own complaints stop being dropped on the floor ([a98c8ab](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a98c8abadc802819e164abf385eb5daf7dc3b9e7))
* **notifications:** twelve more call sites through the funnel, ratchet 105 to 93 ([039031f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/039031ff40d4382d2f92e0a0ffe407469e72779a))
* **notifications:** what has been read, as intervals, and a count that costs nothing ([d5cc877](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d5cc87716a24f582a4c88721536091f7bbd2238d))
* **notifications:** what one run may write down, and the alert when it tries to write everything ([781030b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/781030bee798d76e1a13278345d17f67f1d46d46))
* **panel:** a consultation can be ended by hand ([3927854](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/392785436a1bb98f9142010a85e4d32ecebb83ce))
* **release:** a release says what it shipped, and the ratchet closes backwards ([4cf773d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4cf773dce30bfc910f72fdb0f471d01a78566b99))
* **review:** a checkout can be given back, one at a time, and never with work in it ([dd7c520](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/dd7c520883833763561996a8d8bb7bae1960a0d2))
* **review:** a press says it is working, and every ending replaces that ([4625f1c](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4625f1c61e6dc434a1adf6025ef198e5b93410aa))
* **review:** a Real code toggle shows the methods un-anonymised -- a view over what the rows hold ([2815b41](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/2815b4166dcc9f2d59bf4151ed054d3be84ff96a))
* **review:** Open at &lt;sha&gt; and Open CURRENT - two actions, two guards, one probe per repository ([c2efada](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/c2efada6be0a6b3e7f63a5941b3df5be859283a8))
* **review:** tabs by project and by language, and the one tab strip ([62ad21d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/62ad21d2197f11a04a819c0e7861bdc17a97b80b))
* **review:** the commit checked out in a window of its own, where the gate cannot reach it ([066f54b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/066f54b0a54215a848bad32bd0b36baef21c4434))
* **review:** who calls this, and what it calls -- honestly about which checkout ([9afa99d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9afa99d3377b2c9f629200cc5cc6cdbeef1ba0f5))
* **roles:** a deleted role keeps its text until the server has lost it ([669d37e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/669d37e22b85474eb63fc6c6b8f53c2637f67611))
* **roles:** the deletion waits for the mirror, and the sweep finishes it ([fbf1639](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fbf1639b6ce771a1e120dc599de107fe72909cf3))
* **rounds log:** the sections are derived, and the search reaches what a row says ([9ddc89f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9ddc89feb13f1e86e762816c289548c6e864a73d))
* **test:** a real editor runs the extension, for the first time ([7d903b1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7d903b1a597b34843d3973854259ebd091f828e5))


### Bug Fixes

* **bugz:** a mechanism nothing calls, and a number that counted what had gone ([023855e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/023855e73d5d69281d864a2de60cdc500bf05b87))
* **bugz:** the code round — every way the Users tab could lose a key ([734e01c](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/734e01cb048eac932ca1307b2f38739a35dd9989))
* **bugz:** the lease is taken, not asked for, and one predicate says what is sendable ([d34cbf4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d34cbf463cfaf71e99ac17fcd79737c77661a93d))
* **bugz:** the Users tab could be left with every control dead ([ad28be8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ad28be88230f450362585d79a6774fee327be6a8))
* **bugz:** what the code round found about the collapsed review page ([89d82b8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/89d82b82ece0efecc80e66db099cfeef2e30a63b))
* **bugz:** what the code round found about the diff ([486533c](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/486533cf22ba544a9809c69fcf9415d7974d866a))
* **bugz:** what the code round found about the highlighter ([da489dd](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/da489dd0c966421882fc0355f8b3636777ea9efb))
* **bugz:** what the code round found about the wider projection ([47e1a41](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/47e1a41dfe0f19fb247d3283171b785e7b637993))
* **bugz:** what the plan round found about the diff ([6f39f0a](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6f39f0a57e42e3973c430515fe82211f072d654e))
* **bugz:** what the plan round found about the highlighter ([91221b6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/91221b60d897ace9feb2bbddf8b27902c9482f6b))
* **changelog:** the backfill counted one heading shape of three, and five entries were wrong ([6d32dee](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6d32deea3a9886bd30e41073580fef51eaca9bb9))
* **chat:** a discarded turn and a stale write both reached the conversation that replaced them ([e4c4ef1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e4c4ef12d9deacc82c28bf034208ad97534cb731))
* **chat:** a disposal that threw took the directory release down with it ([d97be2b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d97be2b36ab70038a71d91ed4a8f78bb80765a1d))
* **chat:** a link in an answer could open a file outside the workspace ([3dfd413](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/3dfd41395656f8a0d3f2811467322c14d7a918a9))
* **chat:** following a rename told nobody anything ([6911527](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6911527b8847d113043550a7084d34a41203ff25))
* **chat:** replacing an attached picture destroyed the one that was there ([feaddf8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/feaddf8192a68673a598b76f15d43a02703c07d6))
* **chat:** the code round — a re-ask sets the carry for its OWN turn ([a83f1b3](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a83f1b3e6c13a2b7abbfa7e5699ca4de9b785055))
* **chat:** the one Sonar issue that was mine, and why three others stay ([96c9b63](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/96c9b63e728872abfde3af4a1ad3d2f4906a2507))
* **chat:** the refusal told the person to reload a page that is already live ([#391](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/391)) ([d2246ec](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d2246ec5e72b052cc67f567a7f0c5befa5897fc6))
* **chat:** the reset drain the re-home dropped, and work that is the turn own ([8b47535](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/8b47535fef564759cac197391a1406d6b08eaa59))
* **chat:** the reset went quiet mid-way, and a second press started a second capture ([b589b6e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b589b6e13ebfe6ebe775b176e5ab7730486fc560))
* **ci:** a regex escape reached eight files as a raw byte, and one of them was ci.yml ([415de55](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/415de55075d995c91beb777755f46453739d2ef2))
* **ci:** the phantom-tag case could not run where it was enforced ([1bc644e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/1bc644efa9056b160cd111fd1abe5712f8f1d0fa))
* **ci:** the rebase moved the files this branch had measured ([4086b5d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4086b5d4100812a73931e3a65872e9a199e73770))
* **ci:** the streak counter retries a 502 and reports UNKNOWN instead of failing the job ([#464](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/464)) ([d5c9d37](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d5c9d37b7f63649b184218c4555d8b9911e8d606))
* **ci:** three paths named a pair nobody asked about ([7574dec](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7574deccbd810b660d08701494ab2fc6f428c8b2))
* **ci:** TypeScript 6.0.3, because the 5.9.3 measurement was overtaken within hours ([e846acb](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e846acb970ee0f38d68e798c774a05e62cdf0d21))
* **consult:** the code round — an outcome has an author, and the log survives an older database ([e81339e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e81339ed116bdad58ccede891c08b298ff6592df))
* **consult:** the review pass — the cost column was never actually wired ([9bd04df](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9bd04dff275e8e6a16e159bf3ca33e4787df881c))
* **host:** the two scenario files met in a rebase ([a72dd40](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a72dd40ea317ed54270ae20cee7673c47813ef13))
* **notices:** CodeRabbit's five, and the one that was a real hole in the contract ([c0c7c3d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/c0c7c3d8ef85f6c6d931eeedd52b175b95ebbab9))
* **notices:** one deadline for the whole call, and a code is a catalog entry ([268b729](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/268b72955fe0609d7ba59e80e4b6e113decae479))
* **notices:** the code round, and the separator blind spot it found ([b280760](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/b2807605703cc5a66dc7b198523f019ca09b8a5d))
* **notices:** the code round's thirteen, and the asymmetry that mattered ([7383170](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7383170c3649dae66deb483b5c56b348152df1dd))
* **notices:** the other two credentials Sonar reads as real ones ([e17498a](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e17498ae906a17e8fb68de7922920329028041c6))
* **notices:** the redactor's own corpus read as a hardcoded password ([ebb37c8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ebb37c8682c4b92a0499b29c728d59be271b3e74))
* **notifications:** one catalog, one ceiling, and offsets that know their file ([c78fb75](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/c78fb757033343a6de187c03eed0025afaf0bc03))
* **notifications:** the code round, eighteen accepted and eighteen refused ([fbbfdd8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fbbfdd854ee28d7d059c2e2973564c1caa9d3d8f))
* **notifications:** the CodeRabbit round, and a scan that collected five languages ([3dc803b](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/3dc803b661d8c3ec37c8841c34ac03f37e46efeb))
* **notifications:** the drift guard compares numbers, which is what it is for ([d31a097](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d31a0977c400ce43574d9473386f3104b5fdd5ee))
* **notifications:** the funnel kept no promise it could not deliver ([524ebc6](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/524ebc6d47d356b36dcb9c7b3bd2801b33dcffba))
* **notifications:** the last gate round, and one accepted finding that was wrong ([781a4f7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/781a4f79c22e60075b704542e5d322e96ee7e9e5))
* **notifications:** the page says it was shown, and the host believes only that ([8fb9b90](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/8fb9b90ed5d99c36823c8ea58eb8268b111fc538))
* **notifications:** the PAGE's reader was the one that still answered a clean zero ([c0142e7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/c0142e791b3e5e4139929cc608cc85df7dd0fe76))
* **notifications:** the sort was decorative, and three offsets could drift ([9b6e7ca](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9b6e7ca657660d339888a244884e931c444a65ad))
* **notifications:** the source facet was ordered by code point, not by name ([812e1d8](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/812e1d85f2ccb831ca15c99b675e34812fed3c88))
* **notifications:** what the PR's own checks found ([f8bf461](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f8bf461215fe15f5549e7122a07f8e95313e6393))
* **pages:** asInstant said var and isNaN, and its fix said it with backticks ([154528d](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/154528d69586c00adf989c2a601414483f3290e1))
* **prove-move:** a class extraction is a move, and the prover said it was not ([#401](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/401)) ([64fe3a3](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/64fe3a330f5f6a7869b216c855042c78814be998))
* **release:** round two — a truncated baseline would have disarmed the ratchet ([d004cd7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/d004cd7433908a9f0f7cc53bf25badf9825f8cb1))
* **release:** what CodeRabbit found — two of them were the same class the gate had already caught ([c8e8dde](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/c8e8dde3acad47b684139c0e5484f78df363ef23))
* **release:** what the code round found — 27 accepted, and one of them was mine ([1bff1a7](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/1bff1a7d5c0a073e424473f43cb7a99d27e2458c))
* **review:** a failed read is not a missing file, and three identities were short ([a86da35](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/a86da35385074cb37d6bfe611a962ff8e268e1db))
* **review:** a symbol and its handle as one value, and a collapse that repaints ([f93f891](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/f93f891e2ffff6621ef509c1ddf8b5011ba12bd7))
* **review:** one mount discovery, one root, and no git on an unverified record ([377ba5e](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/377ba5e96fe90c4e9f6c8761eea61d9164d67b71))
* **review:** only the KEY is folded, not the path a person copies ([fc77c14](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/fc77c1412d91fedd10d5eb2f8a21d139665e4ac7))
* **review:** the case fold was applied before the filesystem, not after ([cba48d1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/cba48d16152cb339c34c322cd2dcfe4e22106980))
* **review:** the code round found the hole the whole story is about ([9527b4f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/9527b4f6cb89a4fc63e9f94db0ad54d502205c93))
* **review:** the code round found three real defects in the identity rule ([ccb7431](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/ccb74310020f3a6afee445c501be76de5a7f2a94))
* **review:** the code round's seven real findings, and the eighth that was not ([5aa3fb4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/5aa3fb4d8f977d0f63fb83bb6d1821f6d154329f))
* **review:** the code round's thirty, and the two that only a test could settle ([924d869](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/924d8692f59b60e895278069945f18d9f7911c3e))
* **review:** the five the code round got right, of thirty-three ([eebb872](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/eebb872d7cf46268dd36ade00c3904fb9c430a83))
* **review:** the four CodeRabbit named, each with the test that proves it ([cf93f9a](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/cf93f9a509469e287aa60aacca3bb28986305110))
* **review:** the handle beside the item that matched, and a collapse that forgets ([6faf811](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6faf8118bbe971e20931fdc92f41aade138f3c08))
* **review:** the seams the round named, and two gates that meant nothing ([240e580](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/240e5802557bdff8549d7c00ad7ee9146e774d2d))
* **review:** the second round, and the half about never getting wedged ([12ee636](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/12ee63672b73bf317df2b1e5e5b5db3ce110c307))
* **roles:** the nonce comes from randomBytes, and eight smells with it ([886a874](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/886a874f28cf2166ecac9e3dde44c5288293f01e))
* **roles:** what the code round found, and four of them were correctness ([3a26acd](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/3a26acdde5c9bdaaf8764bb910446b1ef9cf2be0))
* **rounds log:** the code round, and the test that proves the marker drives anything ([2d5da54](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/2d5da5470acd806e5bfabd16518540e8485bb96b))
* **scripts:** what SonarCloud found, and one of them was a real weakening ([1025019](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/1025019b807111dd8e1d787ec5af82b7aaff3bbf))
* **settings:** the adoption tells somebody, and the race test reaches the race ([8f231fb](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/8f231fb7f361b2b3714ef8944ae72e7ba79ba753))
* **settings:** the mirror disowns a superseded attempt, and a stand-down is not a write ([50d4a05](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/50d4a057021733b43ae77611e92b60b594f94ece))
* **settings:** the mirror says when it did not write, and keeps trying ([7eec4d1](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/7eec4d1cafffe1cd765307d93baeec98aebf6a68))
* **settings:** the settings file and the logs move with the side ([075a8b0](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/075a8b062a003e0f9f00b5da806ba4002e365710))
* **sonar:** "cannot load without an editor" is a transitive question ([88ca777](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/88ca7770175c59cfa17b50ac2b1adbd3aa2ad93f))
* **test:** draft-release.sh is a BASH script, and CI is where that became visible ([e58bc93](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/e58bc93fc4803483d0ca393c5fe60aa3b7a1c2a9))
* **tests:** the review-tree fixture tore itself down in the wrong order ([537eb7f](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/537eb7f71e93098ffae6738fa98fc5b7e852cac0))
* **test:** the absence scenario shared a clipboard with the whole machine ([#408](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues/408)) ([cfa2f27](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/cfa2f27b7163f2eca88225f4c58590d14e21ea6b))
* **test:** the bundle test was rewriting the tree the others were reading ([6a79354](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/6a793541d18c21b3b14c9c66d07becf52c912190))
* **test:** the isolation guard could pass having asserted nothing ([5906bea](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/5906beab3c670dd7de4d5c9a46290549d94bde7e))
* **test:** the two assertions that pinned a message the script now carries ([5aad275](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/5aad275bcaff0304642e22591185c7c2960b38d6))


### Performance Improvements

* **chat:** a rename followed conversations strictly one at a time ([4a938de](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/4a938de5620dc01b5e1e2b2c09088c97d4c3a526))
* **chat:** the transcript was copied on every successful save ([8a6bdd4](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/commit/8a6bdd48b3b99c7932d748c5189209e1802b34a7))
