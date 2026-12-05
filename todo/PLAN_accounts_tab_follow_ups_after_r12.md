# PLAN — the accounts tab follows the other window, and the other findings of R12

> Status: **In progress, 2026-12-04 — F1 is SHIPPED in extension 2.3.0 (PR #1085; post-deploy check PASS, the released vsix installed); the owner's two-window check of the release is owed; F2 is parked.** Scope: `src_vs_code` only. Epic F1 makes the "AI accounts and usage" page of every window follow a Stop, a Start, a withdrawal, an Allow or a refusal given in another window: one new pure module, some lines in `remoteSessionHost.ts`, tests, one help sentence. Epic F2 records more findings of R12 for measurement and builds nothing.

Parent plan: [PLAN_the_terminal_panel_shows_the_accounts_and_their_usage.md](../research/PLAN_the_terminal_panel_shows_the_accounts_and_their_usage.md)
(IMPLEMENTED). The findings are from R12, the two-window run on extension 2.2.0:
[RESULTS_accounts_e5_long_runs.md](../research/RESULTS_accounts_e5_long_runs.md), section "R12".
Owner's order, 2026-12-02: fix finding 1 now and release it. Findings 2 to 6 are recorded for later.

All code paths below are in `src_vs_code/src/` unless the path starts with another folder.

## 1. The symptom (finding 1)

Two VS Code windows, A and B, show the tab. The person presses *Start the round* or *Withdraw the permission*
in A. The page of B does not change. B shows "Reading is allowed since …" and the *Start the round* button
until B is reloaded.

The shared records were correct. `refused.json` had no `stop`, and the `withdrawn-N.json` files were there.
B made no ssh login after the withdrawal. So the gate was correct, and only the page of B was old.

Earlier in the same run, *Not this host* in A was shown in B. Section 2 explains the difference.

## 2. The root cause

**A window draws its page only on its own events. No event crosses to another window.**

1. The model of the page is always read fresh from the disk: `remoteAccountsHost.ts:209-224` (`model()`).
   But it is sent to the page in three places only: `openTab` (`:237-239`), `redraw` (`:242-246`) and
   `afterLanded` (`:249-259`).
2. `redraw` runs after a press in this window's own tab (`:97`), and on `sessions.onChanged` (`:278`).
   `afterLanded` runs when this window's own driver says `landed` (`:279`, `:152`).
3. `sessions.onChanged` is an in-process emitter: `remoteSessionHost.ts:491-492`. Only this window's own
   keeper fires it, through its `changed` seam (`remoteKeeper.ts:29`, `:439`, `:471`;
   `remoteKeeperDoor.ts:205`, `:229`, `:250`). A write of another window does not fire it.
4. Nothing watches the `terminal-hosts` folder, and no timer looks at it. The panel listens for page messages
   and for dispose only (`remoteAccountsPanel.ts:75-81`).
5. So the only thing that brings another window's write to B's page is **B's own round**. Each round draws
   the whole model at its start and at its end (`remoteAccountsDriver.ts:300`, `:311`).

**Why *Not this host* reached B.** At that time B's round was running on its 10-minute timer. The refusal was
written at 19:08:30. B's next round started at 19:10 (results, step (b)). That round drew the model, and the
model read the refusal from the file (`remoteKeeper.ts:598-604`). No signal from A was involved.

**Why Start and Withdraw did not.** B learned of the Stop of step (c) in the same way, at its next round. But
that round then cleared B's timer: a stopped round sets no next timer (`remoteAccountsDriver.ts:323-328`,
`remoteAccountsTimer.ts:109-110`). From then on B had no timer, no signal and no watch. Nothing in B could
run any more. The Start and the withdrawal of step (d) came after that.

The same holds after a withdrawal (`remoteAccountsDriver.ts:204-210` clears the timer) and while there is no
permission (`remoteAccountsTimer.ts:25-34`). In these states a window learns nothing until a terminal opens
or closes in it, or the person presses something in it.

**Read in the code, not seen in the run:** in these states B's *round* also does not start again after a
Start or an Allow given in A. The help text says that Start is for "every window of this side"
(`helpContent.ts:627`). This is the same cause, and the same fix repairs it.

**The gate is not part of the cause.** `may()` reads the disk at every question
(`remoteKeeperDoor.ts:128-130`, `:146-156`). The round asks it before every call. This is why B made no login.

## 3. The fix

**Idea: a write in the folder by any window, and a focus of the window, give the same change signal that a
write of this window gives today.** The listener of that signal exists (`remoteAccountsHost.ts:278`): it calls
`driver.changed()` and `redraw()`. No new logic is needed after the signal.

### 3.1 The pieces

| # | Piece | Where |
|---|---|---|
| 1 | `lookSoon(seams)`: a pure helper with one timer. `nudge()` arms a timer of `LOOK_AFTER_MS = 1000` when none is armed. More nudges during that time do nothing. When the timer fires, it calls `look()` once, and arms ONE more look `LOOK_AGAIN_MS = 5000` later for a copy that came after the first (no third look; a nudge while it waits starts the normal look instead). `cancel()` and `dispose()` clear the timer | new file `remoteHostsLook.ts`, about 100 lines with `touchesRefusals`, no `vscode` import |
| 2 | A watch on the folder: `watchGlob(<parent of the folder>, '<folder name>/*', onFile)` (see 3.6); `onFile` nudges only for `refused.json`, `unsure-*.json` and `withdrawn-*.json` (`touchesRefusals`), never for the lock or the `.tmp` beside-files, which every read of a waiting change makes and removes; the watch starts after the hosts folder is made (`startAfterFolder`, 3.6); starting the watch nudges once. The helper exists, `fileWatch.ts`; its callback now gets the path of the file (the health panel's caller is unchanged) | `bindRemoteSessions`, `remoteSessionHost.ts:489-504` |
| 3 | A focus hook: `vscode.window.onDidChangeWindowState`, and `look.nudge()` when `focused` is true | the same function |
| 4 | `look` is the closure that the keeper's `changed` seam already gets: `setReadsKey(sessions)` and `changes.fire()` (`remoteSessionHost.ts:492`) | the same function |
| 5 | In `ExtensionMode.Test` the watch and the focus hook are off. The test door gets `watchFolder(on)`, `anotherWindow()` (a second keeper over the same profile and folder, its change signal going nowhere) and `removeFolder()` for the scenarios that need the real watch | `remoteSessionHost.ts`, the test door (`:510-547`) |

The driver, the keeper, the door, the round, the panel and the page do not change.

### 3.2 Why 1 second, and why one timer for both

A Stop, a Start and an Allow write the file first and the copy in the state row after it
(`remoteAccountsStateRow.ts:188-202`, `remoteKeeperDoor.ts:198-216`). A lift writes the file first and the
list after it (`remoteKeeper.ts:478-490`). The row and the list are in `globalState`. Another window gets a
new `globalState` value a little later: a stall of about 130 ms was seen, and the real-editor scenarios wait
for 500 ms of quiet (`storeSettle.ts:4-8`, `:21`).

A look that runs inside this lag reads a new file with an old `globalState`. Two things can then go wrong:
- after a Start in A, B still reads "stopped" from the old row (`remoteAccountsStateRow.ts:183-185`);
- after *Read this host again* in A, B's read copies the old "no" row back into the file (the copy-in,
  `remoteKeeper.ts:340-353`; the known cost of a stale window, test A1-T6).

So the look waits 1 second, two times the quiet time of the scenarios. The focus hook uses the same timer,
because a focus can also come inside the lag.

### 3.3 The bound

| Case | What tells the window | Worst-case delay |
|---|---|---|
| The normal case: the OS reports the file change | the folder watch | 1 s after the first file write of the press, plus one read of the folder (some tens of ms) |
| No file event arrives | the focus of the window | 1 s after the window gets the focus |
| The `globalState` copy needs more than 1 s (up to about 6 s) | the second look, 5 s after the first | about 6 s after the first file write or focus |
| Neither: the page is seen without focus, and no file event arrives | the window's own round, as today | about 10 minutes after its last round ended, and only while its round runs |

**Named residual.** If the row's copy needs more than about 6 s (the first look at 1 s and the second at 6 s), that window can show *Start the
round* after a Start elsewhere until the next file event or focus. The door is not affected: it stays closed
longer, never open longer.

**Named residual 2 (the plan gate, finding 0).** If the list's copy needs more than 1 s to reach a window, that
window's look can copy a lifted "no" back into the file (the copy-in, residual 4 of E1, test A1-T6). The look
makes this more likely than before, because it comes 1 s after the lift and not at the next round. It is on the
safe side: a refusal comes back, a permission never does, and *Read this host again* lifts it again. Test F1-W9
pins it. A fix needs an edit of the keeper's copy-in, a cornerstone, so it is an item of F2 (finding 7).

**Windows of another side** (a WSL window and a Windows window) have different folders. A withdrawal reaches
the other side through the state row, with no file event. There the focus hook is the bound. This plan does
no more for it.

### 3.4 What a look does in the other window (all existing code)

`driver.changed()` is `remoteAccountsDriver.ts:351-366`.

| Given in A | What B does at the look |
|---|---|
| Stop | draws "stopped"; clears its timer (`:364`, `remoteAccountsTimer.ts:25-31`) |
| Start | draws "running"; arms its first round 30 s later (`FIRST_DELAY_MS`) |
| Withdraw | bumps the generation, clears the timer and the memory, draws "no permission" (`:187-210`) |
| Allow | draws "allowed"; starts one round at once, unless stopped or no terminal is eligible (`:250-257`) |
| *Not this host* | bumps the generation; the host's block says "refused" (`:353-358`) |

**The look makes no ssh call.** It reads the folder and `globalState` only. But note the two rounds in the
table: after a Start or an Allow in A, B reads its own hosts sooner than today. This is no new rule. Today B
starts the same rounds when a terminal opens or closes in it (`rearm`, `:259-266`), the person ordered them
with Start or Allow, and each round asks the door before every call. The alternative, a look that only
redraws, was not chosen: after a withdrawal it leaves B's memory and timer as they were, and the page would
show readings under "no permission".

### 3.5 Cost and growth

Nothing that grows is added: no file, no table, no process. Each window gets one watch and one timer.
A window looks in bursts, and only after a file event of a file that carries a decision, a focus, or the start of the watch (so each window looks twice at activation). A burst is two looks, 1 s and 6 s after its first nudge. One look is about 14
reads of the folder (`setReadsKey`, `changed()` and two `model()` calls), so a burst is about 28. A read that finds nothing to save
writes nothing to the folder, so two windows cannot wake each other for ever (test F1-W7). The lock and the beside-files that every read of a waiting change makes and removes do not nudge (`touchesRefusals`, test F1-W7b); without that filter a change that cannot land would wake every window each second for ever. A window's own
press also arrives through the watch, 1 s later, and gives two looks. They draw the same model again.

### 3.6 The folder, and the folder above it (decided in the build)

The hosts folder is made at the first write (`remoteRefusalsDisk.ts`), so it can be absent when the watch
starts. The product has this case already: `consultantHealthPanel.ts` watches the PARENT folder with
a glob, because its sub-folder "may not exist until the first write". F1 does the same: the base is the
parent of the hosts folder (the extension's own storage folder) and the glob is `<folder name>/*`.

**The storage folder above it is not guaranteed.** VS Code does not promise that `globalStorageUri` exists, and
the code does not make it at activation: `register.ts` only joins the path (`terminal-hosts`), and the one
`createDirectory` of the storage folder is in the installer (`installer.ts`), which runs only when the binary is
downloaded. So a watch could start over a base that is not there, and what the editor then reports is not known.
F1-H2 removes only the hosts folder, so it cannot answer this. Chosen: **(b)**. `bindRemoteSessions` makes the hosts
folder before the real watch starts (`startAfterFolder` in `remoteHostsLook.ts`, with `hostsFolderMade` of
`remoteRefusalsDisk.ts`, which is its one maker, so no new directory writer appears in `test/dataDirWriters.ts`).
The maker makes the storage folder above it as well, and a named data root that is gone stays absent (the maker
answers a value, and the watch starts anyway). Tests F1-L6 (the order, and a folder that cannot be made) and F1-L7 (a
disk with neither folder). The test door's `watchFolder(true)` still starts the raw watch, so F1-H2 keeps its meaning:
it measures the watch over a folder made later, which the glob covers.

## 4. What does not change

- `may()` and every read of the keeper. The door stays closed in every window after a Stop or a withdrawal,
  with or without the look, as R12 showed.
- No timer is added to `remoteAccountsHost.ts` or to the driver (scan A3-T27,
  `test/remoteAccountsHostScan.test.ts:42-44`). No `setInterval` is added (scan A1-T18,
  `test/remoteHostsWiring.test.ts:197`). The new timer is in `remoteHostsLook.ts`, behind a seam.

## 5. Test plan

Three layers. Each says what would go red if the fix were removed.

**Layer 1, the helper** — new `test/remoteHostsLook.test.ts`, fake timers.

| Test | It asserts |
|---|---|
| F1-L1 | One burst of nudges (one, then ten more) arms one timer of 1 000 ms. When it fires, `look` ran once, and ONE more look is armed 5 000 ms later. When that fires, `look` ran a second time and no timer is armed. Red if the helper never looks |
| F1-L2 | A nudge after the burst arms a new burst: the look at 1 s and the one more at 6 s again |
| F1-L2b | A nudge while the second look waits clears it and starts the normal look, which has its own second look |
| F1-L3 | After `dispose()` the timer is cleared, a later nudge runs no look, and a look in flight arms no second one |
| F1-L4 | `cancel()` clears what waits, and a later nudge starts a burst again |
| F1-L5 | `touchesRefusals` (the allow-list): the refusals file, a marker and a withdrawal file are news; the lock and the beside-files are not, with their names made by `lockName` and `besideName` and not typed |
| F1-L6 | `startAfterFolder`: the watch starts after the folder is made, and also when the folder cannot be made, and what the maker threw is said through the host's `said` seam (3.6) |
| F1-L7 | `hostsFolderMade` on a disk with neither the storage folder nor the hosts folder makes both (3.6) |

**Layer 2, two windows on fakes** — new `test/remoteAccountsTwoWindows.test.ts`. Two windows over ONE
`Backing` and ONE `FakeDisk` (`windowOver`, `test/hostsFakes.ts:276-293`). Each window has an
`AccountsDriver` over its own keeper, bound as `remoteAccountsHost.ts:127-159` binds it, with the fake timers
of `test/remoteAccountsDriver.test.ts:36-93`, and a page model built as `model()` builds it. `FakeDisk` gets
one new hook, `onChange`, called by every call that changes a file. The hook nudges the real `lookSoon` of
each window. B's view of `globalState` is stale until the test calls its `sync()`
(`test/hostsFakes.ts:35-70`): that is the row's copy arriving. Each test first asserts the OLD page before
the fake clock moves (the R12 symptom), then moves the clock 1 000 ms and asserts the new page. Without the
look the second assertion is red.

| Test | Press in A | B after 1 000 ms |
|---|---|---|
| F1-W1 | Stop; B has a live timer | `toolbar.stopped` is true; B has no live timer; B made 0 calls |
| F1-W2 | Start; B saw the Stop before and has NO timer (the R12 state); B's view is synced | `toolbar.stopped` is false; B has one timer of 30 000 ms; when it fires, B calls only its own hosts and asked the door before each. A second case with no `sync()` before the first look pins the residual of 3.3: B still says "stopped", has no timer and makes 0 calls; then `sync()` and the second look, 5 s later, make B show running and arm its timer |
| F1-W3 | Withdraw; B has readings and a live timer | before the look B's door already answers `no-permission`; after it the page says `none`, `memory()` is empty, no live timer, 0 calls |
| F1-W4 | Withdraw; B is stopped and has no timer (R12 step (d)) | the page says `none`. The test first asserts that B has no timer, so only the look can tell it |
| F1-W5 | Allow; B has no permission | the page says `given`; B runs one round and asked the door before each call. With B stopped: no round and no timer |
| F1-W6 | *Not this host* for a host that B is calling now (the call is held open) | the block of that host says "refused" before the round ends; the held result is not in B's memory |
| F1-W7 | nothing; a look over a quiet folder | `disk.calls` holds no `replace`, `withdrawn:`, `unwithdraw:`, `unmark:` and no `claim`; the burst is the look and ONE more, and nothing is pending after it |
| F1-W7b | A's refusal cannot land (the disk refuses the replace), so it waits as a marker | after the first burst, 60 s of fake time add no look in either window although every read claims and releases the lock; a `withdrawn-*` write still nudges. Red when the lock nudges |
| F1-W8 | *Read this host again*; B's view is synced before the look | the host is not in `disk.refusedHosts()`: the look did not carry the refusal back |
| F1-W9 | *Read this host again*; B's view stays stale past the 1 000 ms | the residual of 3.3 pinned: whatever B's look does, no host becomes allowed that the file refused, and the door of every window answers `refused` or `yes` only as the file says after B's write |

**Layer 3, the wiring.** `remoteSessionHost.ts` imports `vscode`, so no unit test loads it.

| Test | It asserts |
|---|---|
| F1-S1 (scan, in `test/remoteHostsWiring.test.ts`) | The host has exactly one `watchGlob(` and one `onDidChangeWindowState(`. The watch is filtered (`onFile` and `touchesRefusals`), starts after `hostsFolderMade` and nudges once; both call `nudge`. The `look` of `lookSoon` is the closure given to the keeper as `changed`. Neither is started in test mode. A companion proves the scan finds what it scans for, over one line and over several |
| F1-H1 (real editor, in `test/host/terminalAccountsScenario.ts`) | The tab is open and the watch is on (`watchFolder(true)`). Another window, `anotherWindow()` (a second keeper over the same profile and folder whose change signal goes nowhere), calls `withdraw()`: the product's own code writes the `withdrawn-<n>.json`, so no file format is copied. The watch is turned on and the scenario waits 7.5 s, until both looks of the start have run (the door's counter of looks proves it), so that no look but the one after the file event can show the change; only then the other window writes. Within 3 s `lastModel().permission.kind` is `none`, a look was counted after the write, and `armed()` is false; `armed()` is asserted true before. The watch is turned off before the restore. Red without the watch |
| F1-H2 (the same file) | The measurement of 3.6: the hosts folder is removed (`removeFolder()`) before the watch starts, and the change is an Allow from the other window (with the folder gone the grant is gone too), which makes the folder again. The same wait for the two looks of the start. Within 3 s the tab says `given` and a look was counted after the write |

Existing tests that must stay green without an edit: A3-T27, A1-T18's `setInterval` line,
`remoteExportGuard.test.ts`, E2S4-T1 to T8, A3-T29, A3-T30.

## 6. Build order

1. **S1** — `remoteHostsLook.ts` and F1-L1 to L7.
2. **S2** — `FakeDisk.onChange` (with the file name), the two-window rig, F1-W1 to W9 (W7b with the filter). Write them first without the hook wired and
   see the second assertions red: that is the root cause shown by a test.
3. **S3** — the wiring in `bindRemoteSessions`, the test door's `watchFolder`, F1-S1.
4. **S4** — F1-H1 and F1-H2; apply the rule of 3.6.
5. **S5** — the help sentence, the CHANGELOG entry in the release PR; the review gates; the release.

## 7. Help text and CHANGELOG

- **Help**, article `ai-accounts-and-usage`, field `usage` (`helpContent.ts:627`), one sentence after the
  Stop sentence: "Another window of this side shows a Stop, a Start, a withdrawal or a new permission about a
  second later, or a few seconds later when the editor shares its state late; when it shares it later still, that window shows it when you return to it." The same sentence goes into `helpDe.ts`,
  `helpEs.ts`, `helpRu.ts` and `helpUk.ts`.
- **CHANGELOG**, an entry in the release PR (release-please makes it 2.3.0, because main has a feat; this is not a 2.2.1 bump, and `CHANGELOG.md` and `package.json` are not edited by hand): "**The accounts tab of another window follows.** When you stop or
  start the round, withdraw or give the permission, or refuse a host in one window, the tab of every other
  window of the same side shows it about a second later, or a few seconds later when the editor shares its state late; when it shares it later still, that window shows it when you return to it. Before, it showed the old state until a reload; the reads were already stopped in every window." No sentence of the page changes. After *Start the round* or *Allow reading* in one window, the other windows also start to read again, with the same delay.

## 8. Definition of Done (F1)

- F1-L, F1-W, F1-S1 and F1-H1 are green in CI on every OS of the host job. F1-H2 has an answer, and the rule
  of 3.6 is applied.
- The existing tests of section 5 are green with no edit.
- No `.ts` file passes the repository's line limit.
- The help sentence is in the five help files, and the CHANGELOG entry is in the release PR.
- The plan gate and the code gate are resolved. The release is published.
- **The owner's check after the release** (by hand, two windows side by side, B not focused): Stop, Start,
  Withdraw and Allow in A each change B's page within about 6 s. After Stop and after Withdraw the sshd
  journal shows 0 logins of the tab, as in R12.

## 9. Findings 2 to 6 (recorded only, epic F2)

**Finding 2 — two withdrawal files for one press.** `withdrawn-3.json` and `withdrawn-4.json`, 3 ms apart.
The cause is in the code, and `test/host/terminalHostsScenario.ts:160-161` already names it as by design.
`Door.withdraw` counts the press (`remoteKeeperDoor.ts:223`) and fires the change signal (`:229`) BEFORE it
queues its own work (`:231`). The listeners of the signal read the store at once
(`remoteSessionHost.ts:434`, `:492`; `remoteAccountsDriver.ts:352`). That read is queued first. It runs
`landUnsaved` (`remoteKeeperDoor.ts:152`, `:256-265`), finds a press that has not landed, and writes a file
itself. The stamp is taken in `remoteRefusalsPermit.ts:450`: one above the highest it sees. Then the press's
own work runs (`remoteKeeperDoor.ts:234`), sees that file, and writes the next stamp. Both files withdraw;
the higher one counts; the next Allow leaves only its floor file. The cost is 2 of the 8 kept files for each
press. The unit fakes do not show it: their `changed` only counts (`test/hostsFakes.ts:287`). *For F2:*
confirm with a unit test whose `changed` seam calls `keeper.standings()`, then decide: leave it, or queue the
press's work before the signal. F1 adds no third file: its look reads 1 s later, after the press has landed.

**Finding 3 — SSH Connect terminals are not read.** The tab reads only `Creds: <host> / <session>`
(`credsSession.ts:21`, `:36`). `Creds SSH: <folder> / <entry>` and `Creds SSH: <entry>` do not start with
`Creds: `, so they are "other" (`:71`). They name a vault entry, not a host, and the name does not hold the
host. *For F2:* an owner decision. To read them, creds must give the host of an entry, which is a change in
the creds repository too.

**Finding 4 — Antigravity 1.5.22: "the quota command … ended with an error"** on three VM users, and a
correct read on one. `failed error` is the catch-all of the script (`remoteAccountsScript.ts:463-478`): every
reply that is not a timeout, a model call or a read. *Measure on one failing host:* the exit code of
`agy -p /quota --output-format json` under `timeout 4`, and the key names of its JSON (no values); compare
with the user where it reads.

**Finding 5 — Codex "account not known" with plan `prolite`** for the WSL default user. The account line is
printed only when `result.account.email` of the `account/read` reply is a string
(`remoteAccountsScript.ts:201`), and it is kept only when it matches the mail pattern (`:163`, `:454`). The
plan comes from another field (`:203`). *Measure on that place:* the key names and the value types of
`result.account` in the `account/read` reply of `codex app-server` (no values).

**Finding 6 — step (a) did not catch the race in flight.** Automated tests cover it on fakes: A3-T30 "a
refusal while a call is held open publishes nothing" (`test/remoteAccountsRound.test.ts:506`), A3-T13 "the
door is asked before EVERY call" (`:95`), and A3-T29 (T3) and (CR) for a Stop saved in another window
(`:716`, `:623`). F1-W6 adds the page of the other window. No automated test has two real windows with real
ssh. A by-hand rerun is optional. It must check the PAGE of B (no new reading for the refused host), not the
sshd journal: the tests show that the result of a call in flight is dropped, not that the call is ended.

## Changes

- 1 · 2026-12-02 · plan gate (codex) · tests, residuals — finding 0 accepted: residual 2 named in 3.3, test F1-W9, finding 7 in F2; finding 2 accepted: the CHANGELOG names the focus fallback; finding 1 (two real windows before the release) rejected: the owner allowed the release tonight, the door is unchanged, R12 proved it
- 2 · 2026-12-02 · code review (Opus, coai) · 3.1, 3.3 — the glob also matched the lock and the beside-files, which every read of a waiting change makes and removes, so the windows would look for ever: only the refusals file, markers and withdrawal files nudge (test F1-W7b); a second look 5 s after the first (the copy can be later than 1 s); starting the watch nudges once; the scan and the rig of the tests made firmer
- 3 · 2026-12-02 · build · 3.1, 5, Epics — F1-H1 uses `anotherWindow()` (a second keeper over the same folder) and its `withdraw()`, not a raw write; F1-H2 uses an Allow from the other window and `removeFolder()`; `watchGlob`'s callback now gets the path (a shared helper; the health panel's caller is unchanged); the scope also touches `fileWatch.ts`, `test/shellHarness.ts`, `test/host/scenarios.ts` and the chat bundle budget (+10 KiB); `remoteHostsLook.ts` is about 115 lines; 3.6 decided on option (b): the real watch starts after `hostsFolderMade` (`startAfterFolder`, tests F1-L6 and F1-L7), because nothing makes the storage folder at activation (the installer does, only when it downloads the binary), and F1-H2 stays as it is; the help sentence and the CHANGELOG text promise a few seconds when the editor shares its state late, and the CHANGELOG entry goes into the release PR (2.3.0), not a 2.2.1 bump
- re-reviewed 2026-12-02
- 4 · 2026-12-02 · code gate · 3.6, 5 — F1-H1 and F1-H2 wait until both looks of the start have run before the other window writes, then expect the change within 3 s with a look counted after the write (the door has `looks()`), so a broken watcher cannot pass on the look of the start; the folder maker's error is said through the host's `tell` (a seam of `startAfterFolder`)

## Epics

### F1 — every window's page follows the shared state (build now)

- **Goal:** a Stop, a Start, a withdrawal, an Allow or a refusal given in one window is shown by the tab of
  every other window of the side within the bound of 3.3, and that window's round follows it too.
- **Scope:** sections 3 to 8. `remoteHostsLook.ts` (new), `remoteSessionHost.ts`, `fileWatch.ts`, `test/hostsFakes.ts`,
  `test/shellHarness.ts`, three test files, `test/host/terminalAccountsScenario.ts` and `test/host/scenarios.ts`, the five help files, the chat bundle budget (+10 KiB in `scripts/bundle-entries.json`), the CHANGELOG entry in the release PR.
- **Depends on:** nothing. Extension 2.2.0 is released.
- **Cornerstones:** the door (`remoteKeeperDoor.ts`) and the keeper (`remoteKeeper.ts`). F1 does not edit
  them. A change that needs an edit there is a plan change, with a line in `## Changes`.
- **Done when:** section 8 holds. The stories S1 to S5 of section 6 are small and stay in this document.

### F2 — measure first (parked)

- **Finding 7 (from the plan gate):** a window whose `globalState` copy is older than its look can copy a lifted
  refusal back into the file (3.3, residual 2). Measure how long the copy takes in a real editor; a fix is a
  change of the keeper's copy-in.
- **Goal:** each of the findings 2 to 7 has a measurement or an owner decision, and then its own plan or a
  "no change" line here.
- **Scope:** section 9. Nothing is built in F2.
- **Depends on:** finding 3 needs the owner. Findings 4 and 5 need access to a failing place.
- **Done when:** section 9 holds, for each finding, the measured values or the decision, and a link to the
  plan that builds it, if one is needed.
