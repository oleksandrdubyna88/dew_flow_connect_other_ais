# Budget — coai v2 epoch 4 "Operator": at most 50 hours

> Status: **plan only, 2026-12-02, not approved.** Written by the planner with the five SPECs.
> The owner's limit (2026-12-02): each epoch is at most 50 hours of wall clock, from the first code to the merge into main,
> with the coai gates, the CI fixes and the security verifies inside.
> The hours below are estimates. No hour of this table was measured. Epoch 3 took about 5 days and each of its epics
> needed 1 to 3 CI fix rounds; this plan is smaller on purpose (section 6).

## 1. The result

| | Hours |
|---|---|
| The longest lane (E4), wall clock | 30.5 |
| The merge tail (E5 merges after E4) | 2.0 |
| **Planned end** | **32.5** |
| Reserve for CI and gates, 20% of 50 | 10.0 |
| End with the whole reserve used | 42.5 |
| Not assigned | 7.5 |
| **The owner's limit** | **50.0** |

Work of all agents together: 90 h of story work and 43.25 h of gates, CI and merges, in 5 lanes.

## 2. The hours of each story

| Epic | Stories (hours) | Story work | Tasks |
|---|---|---|---|
| [E1 ask hook](e1-ask-hook/SPEC.md) (MVP) | s1-spike 2.5 · s2-hook-mode 4 · s3-consask-answer 6 · s4-install 3.5 · s5-proof 3 | 19.0 | 14 |
| [E2 sessions](e2-sessions-creds/SPEC.md) (MVP) | s1-spike 3 · s2-client-and-tree 5 · s3-create-attach-reconnect 6 · s4-proof 3 | 17.0 | 11 |
| [E3 Claude mod](e3-claude-mod/SPEC.md) | s1-road-and-skeleton 3.5 · s2-band 5 · s3-install 4 · s4-proof 2 | 14.5 | 9 |
| [E4 local pages](e4-local-pages/SPEC.md) | s1-kit-page-host 5 · s2-prompts-commands-server 4 · s3-prompts-commands-page 6 · s4-notifications-tab 4 · s5-budget-and-docs 2.5 | 21.5 | 13 |
| [E5 Plans page](e5-features-page/SPEC.md) | s1-plan-tree 6 · s2-plans-page 7 · s3-speed-baseline 2.5 · s4-proof 2.5 | 18.0 | 11 |
| **Sum** | 22 stories | **90.0** | **58** |

The hours of a lane outside the stories:

| Epic | Plan gate | Security verify | Code gate | CI, 2 fix rounds | Full runs behind the lock | Merge | Sum | **Lane** |
|---|---|---|---|---|---|---|---|---|
| E1 | 1 | 1.5 | 2 | 2 | 2.25 | 0.75 | 9.5 | **28.5** |
| E2 | 1 | 1 | 2 | 2 | 1.5 | 0.75 | 8.25 | **25.25** |
| E3 | 1 | 1 | 2 | 2 | 2 | 0.75 | 8.75 | **23.25** |
| E4 | 1 | 1.5 | 2 | 2 | 1.75 | 0.75 | 9.0 | **30.5** |
| E5 | 1 | 0 | 2 | 2 | 2 | 0.75 | 7.75 | **25.75** |

One plan gate and one code gate for each epic. One security verify for each epic that has security tasks (E1 8 tasks,
E2 4, E3 2, E4 5); E5 has one such task and the code gate covers it.

## 3. The parallel lanes

Five lanes, one agent for each epic, all from hour 0. A lane does its stories one after the other.

| Lane | Hour 12 | Hour 22 | Ready to merge |
|---|---|---|---|
| E1 | s2 done, s3 in work | all stories done | 27.75 |
| E2 | s2 done, s3 in work | all stories done | 24.5 |
| E3 | s2 done, s3 in work | all stories done | 22.5 |
| E4 | s2 done, s3 in work | s4 done, s5 in work | 29.75 |
| E5 | s1 done, s2 in work | all stories done | 25.0, then it waits for E4 |

Where the lanes meet:

1. **E5 s2 needs E4 s1** (the pages module, the chips, the test harness). E4 s1 ends at about hour 6; E5 s1 ends at
   about hour 7, so E5 does not wait. The E5 branch takes the E4 s1 commits from the E4 branch. **E5 merges after E4.**
2. **Shared files.** `InstallTargets.For` (E1, E3); the mode list of `.agents/PROJECT.md` and `Program.cs` (E1, E4, E5);
   `package.json`, `shell/ids.ts`, `scripts/bundle-entries.json` (E2, E4, E5); `BandJsonMode.cs` (E3 only). Each lane adds
   lines and removes none. The later merge takes main and adds its lines again.
3. **Merges are serial**, in this order: E3, E2, E1, E4, E5. Each merge is at least 2 hours after the one before it, so
   no merge waits for another, except E5.
4. **The build lock.** At most 3 planned full runs for each epic: one before the code gate, one after its fixes, one
   after the last CI fix. 15 runs of about 25 minutes are about 6 hours of lock time in 30 hours. A lane runs the narrow
   tests of its task while it works.

## 4. The critical path

`E4 plan gate → E4 s1 → s2 → s3 → s4 → s5 → security verify → code gate → CI → merge (hour 30.5) → E5 takes main, one CI run, merge (hour 32.5)`.

What makes it longer, and what the plan does:

- **CI cannot read the kit package** (E4 s1 t1). It stops E4 and E5 s2. The owner gives the access before hour 0 (section 7).
- **The start budget fails on Windows CI** (E4 s5). The fix is in the entry or the sidebar bundle; it uses the reserve.
- **E4 is late.** E5 can merge first when its page does not need a later E4 commit; then E4 s1 goes to main as its own
  small pull request under the E4 plan gate. The lead decides at hour 22.

## 5. The reserve, the checkpoints and the next cuts

The reserve is 10 hours (20% of 50). It is for a third CI fix round, a second gate round, a long lock queue and the two
flaky tests named in section 8. It is not for new scope.

| Checkpoint | A lane is late when | Then |
|---|---|---|
| Hour 12 | it is behind its row of section 3 | the lead reads why; no cut yet |
| Hour 22 | its stories are not done (E4: s4 not done) | the next cut of the list below, for that lane |
| Hour 32 | it is not in the merge queue | the next cut; the reserve starts |
| Hour 42.5 | it is not merged | it is not merged in this epoch; its branch stays, the lead writes a todo |

The next cuts, in this order. Each one is said to the owner when it is made.

1. E3 s3 (the installer of the mod, 4 h): the mod is installed by hand with the lines of the README.
2. E5 s3 (the speed baseline, 2.5 h): it goes back to `todo/PLAN_claude_writes_code_faster.md`.
3. E4 s3 t2 (the override editor): the page shows every text and a button that opens the override file.
4. E2 s3 t2 (the reconnect backoff): the tree node gets the reattach action only.
5. E3 whole: epoch 5.
6. E5 whole: epoch 5.

Never cut by this list: E1; the tree and the attach of E2; the page and the notifications tab of E4; the start measure.

## 6. Cut to fit: what is not in epoch 4, and why

| What | Where it goes | Why |
|---|---|---|
| Kit 0.3.0 (K1 to K6) and its release | epoch 2 E5, where it is planned | a second repository with its own release; the page needs only `Tabs` and `DataTable` of 0.2.0 |
| The phrases page and the rounds page built again on the kit; the notifications page on the kit | todo | they work today; the two notification lines are met on the page that exists |
| Prompt overrides in the device document and their sync | epoch 2 | no device document exists |
| The override of a command; editing a chat preset on the new page | todo | a command is a tool description in the binary; the presets have their editor |
| The image paste command `coai.pasteImageToSession` | todo | `doneWhen` asks for the PNG round trip in the spike only |
| A live `tmux list-sessions` in the tree | todo | one consent dialog for each VM at each open |
| Any change of the creds repository | a plan of that repository, if the spike asks for it | another repository and another release |
| The mod on native Windows; the mod in the marketplace `dew-flow-mods`; phrase editing in the band | todo | each is a second platform or a second release gate |
| "A remote-only plan through the hub" (E5 `doneWhen` line 3, second half) | the hub pages of epoch 2 | the hub is not built |
| The status written into the YAML files | not built | computed on read gives the same answer with no second writer |
| The kit tree component; the columns model and parallel lane of the Plans page | todo | kit 0.3.0; the scheduler of epoch 3 E5 is not on main |
| Speed plan item 1, second half: a shorter default for each long prompt | todo, after the baseline | it needs a paid before-and-after measure for each prompt |
| Speed plan item 2: rules loaded by need | todo | the loader is the conventions repository; it needs a quality measure over many tasks |
| Speed plan item 3: prompt cache and lighter models | todo | a paid measure for each role |
| Speed plan item 4: the end-to-end gain of the scheduler | after epoch 3 E5 is on main | its code is not on main |
| Speed plan item 5: one global build lock | **recommended to the lead as a step before hour 0, outside the 50 h** | it is our dev setup, not the product; it makes section 3 point 4 cheaper |
| Epoch 3 E4 todo: a solution owns only the projects it names | epoch 5 E3 (adapters), with a plan entry | detection work of the adapters |
| Epoch 3 E4 todo: a node project for `src_vs_code` in `.coai/toolchain.yaml` | todo | waits for the owner's answer on this repository's own steps |
| Epoch 3 E3 s7 todo: the codex and agy main-AI rows | stays there | the owner's answer is missing |
| Epoch 3 E3 s7 and s8, E4 s2, s3 and s5 TODO files: the open "should" items of the security verifies | stay there | boundary and detection work, not operator work |

Folded in, not cut:

| What | Where |
|---|---|
| The speed plan "measure first" | E5 s3 (the baseline) |
| Speed plan item 1, first half: the size and token estimate of every prompt and command, the long ones marked | E4 s2 and s3 |
| Ledger entries 1.5 and 2.1: the tab for `instructions-secret`, the row of `coder-tool-unknown` | E4 s4 |
| Epoch 3 E4 todo: the sentence on `COAI_ROLES_MODELS` | E5 s4 t2 |

No epic was removed. Three `doneWhen` lines were changed (E1 line 4, E3 line 1, E5 line 3) and one epic title (E4); each
SPEC has the table "Changes to doneWhen". The lead decides how they go into the plan ledger.

## 7. Before hour 0

The owner:

1. gives this repository read access to the package `@oleksandrdubyna88/vscode-webview-kit` on GitHub Packages (E4, E5);
2. opens in creds one host entry and one sessions folder to agents, with the right to create (E2);
3. names an hour for the E2 spike and an hour for the E2 real pass, about 30 minutes each at the Windows window;
4. answers the questions of the SPECs (E1 J2, E2 J3, E3 I2, E4 I2, E5 H2).

A wait for the owner is not work time, but it is wall clock. When the owner is not there, E2 does s2 t1 (the module and
the view, which need no spike fact) and then waits. A wait of more than 2 hours is taken from the reserve and is said in
the report of the epoch.

The lead: every gate, `cons` and `consask` call of epoch 4 names its `workItem`, and a task that ends gets
`status: done` in its `task.yaml`. Without this the Plans page and the baseline of E5 have no data of this epoch.

## 8. Risks that the budget does not remove

1. Two known flaky tests (`ACheckBoundaryPreflightTests`, row `windows-exe`; `HeldFileInheritableOnLinuxTests`) can make
   a CI run red. A re-run is from the reserve.
2. E1 s5 t2 makes at most 6 paid model calls. Nothing else in the epoch calls a paid model, outside the gates.
3. Three spikes (E1 s1, E2 s1, E3 s1) can end with "stop". Each SPEC says what is then built and what is reported as
   not met. A stop makes the epoch shorter, not longer.
