# PLAN — the data folder is backed up on a schedule

> Status: **plan only, nothing implemented yet, 2026-12-11.** Scope: `src_mcp` (three new one-shot modes, a background
> scheduler after the start, the backup run, its state and notices), `src_vs_code` (two settings, the Backup block on
> Setup › MCP server, three commands, one offer in the move), `shared/data-inventory.json`, the documents. Not in
> scope: the Team server, the hub (epoch 2), an operating-system scheduled task, making the start itself fast on a
> slow data folder.
>
> Related docs: [PLAN_paths_per_side.md](../research/PLAN_paths_per_side.md),
> [module_extension.md](../research/module_extension.md), [module_server.md](../research/module_server.md),
> [module_tests.md](../research/module_tests.md),
> [PLAN_an_idle_server_is_idle_and_starts_at_once.md](PLAN_an_idle_server_is_idle_and_starts_at_once.md),
> [PLAN_a_named_root_that_goes_away_while_serving.md](PLAN_a_named_root_that_goes_away_while_serving.md).

## 1. Why

The owner, 2026-12-11:

- The data folder (`coai.dataDirectory`, today `/mnt/v/connectOtherAis` with side `wsl-ubuntu`) was put on a NAS
  drive (V:) so the history survives an operating-system reinstall.
- Today V: gives about 0.2 MB/s. coai-mcp needed 135 s to start. Claude Code gives an MCP server 30 s, so coai could
  not be used.
- The owner's choice: the data lives on the fast local disk, and a backup goes to the NAS.
- The owner's words: "backup — add a new item in the settings if there is none, and give a choice: in the morning at
  start, or every 12 h".

The goal: a person names a backup folder and a schedule. coai copies the data folder there in the background, proves
every copied file by its SHA-256, and marks the backup complete only then. A slow or missing folder makes the backup
slow or failed. It never makes the start slow.

## 2. What exists (verified at origin/main `967121ba`, 2026-12-11)

| Fact | Where |
|---|---|
| The live folder, measured today: `coai.db` 63.6 MB (WAL); `sessions/` 1,574 files, 24.9 MB; `logs/` 1,060 files, 8.4 MB; `documents/` 7.4 MB; `usage.jsonl` 6.3 MB; about 113 MB and 3,800 files in all. `empty/` is not measured: its listing did not finish in 50 s. Listing `sessions/` took between 12 and 50 s, so metadata is slow too | `/mnt/v/connectOtherAis/wsl-ubuntu` |
| The database is SQLite in WAL mode | `src_mcp/storage/SqliteMigrator.cs:80-81` |
| The server already makes an online backup: `BackupDatabase`, then `journal_mode = DELETE` on the copy, then `integrity_check` and `user_version` | `src_mcp/src/Server/Backfill/BackfillBackup.cs:185-196`, `:244-257` |
| A file is read with sharing a live writer allows | `BackfillBackup.cs:218-225` |
| Every entry of the data folder has a recorded fate. `keys/`: "a backup of it is a copy of every key" | `shared/data-inventory.json` |
| The extension's list of what a move copies is held level with that file by a test | `src_vs_code/src/dataDir.ts:515`, `src/test/theInventoryIsComplete.test.ts` |
| The start answers `initialize` before the slow half: the vault and the service are built in the background | `src_mcp/src/Program.cs:2334`, `src_mcp/src/Server/StartingHost.cs` |
| Background jobs begin after the start is `Ready` | `Program.cs:2400-2407`, `src_mcp/src/Server/Consultation/ConsultationSweeper.cs` |
| Before the transport the start still writes in the data folder: the log file, the run marker, the v2 migration, the settings file, the key pool | `Program.cs:2257-2317` |
| A program that must outlive its starter: `systemd-run`, `setsid`, `nohup`, Windows | `src_mcp/runners/Detach/DetachedLauncher.cs`, used at `src_mcp/src/Server/RoleJobs/RoleJobService.cs:187` |
| A lock the kernel releases when its holder dies: a file held open with `FileShare.None` | `src_mcp/src/Server/SessionClaim.cs:25` |
| A one-shot mode is chosen by `args[0]`; adding one means adding it to the project file | `Program.cs:439-488`, `.agents/PROJECT.md` |
| The server tells the person through a ledger the extension reads | `src_mcp/src/Server/ServerNotices.cs`, `src_mcp/core/Notices/ServerNoticeCodes.cs` |
| The extension gates a new field on `--features` | `src_mcp/src/Server/FeaturesMode.cs:19` |
| Path settings are a registry; a test fails on a `*Directory` setting that is not in it | `src_vs_code/src/pathSettings.ts:116-128` |
| `dataDirectory` and `dataSide` are always kept per side | `src_vs_code/src/settingsShape.ts:285` |
| A setting reaches the server through the settings file in the data folder | `src_vs_code/src/settingsShape.ts:471-472` |
| A path is never exported | `src_vs_code/src/configTransfer.ts:29-40` |
| The move copies, checks the counts, then points the window; the delete is a second command gated on the move's record | `src_vs_code/src/dataCommands.ts:407`, `:650`, `:392` |
| The move already ends with an offer on a notice | `dataCommands.ts:596-613` |
| The data block of the settings page | `src_vs_code/src/panelView.ts:1867-1902` |
| Commands are listed in the shell; `activate` only registers | `src_vs_code/shell/ids.ts:102-104`, `src_vs_code/shell/entry.ts` |
| The start limits: `activate` at most 100 ms, the real menu at most 2000 ms (3000 ms on Windows) | `src_vs_code/scripts/coldstart-lib.mjs:44` |
| The extension starts the server binary for a read in one place; the panel owns no SQLite | `src_vs_code/src/roundsDbRead.ts:329` |

## 3. Decisions

### D1. coai-mcp makes the backup, as a detached one-shot

- The backup is `coai-mcp --backup`, a process of its own, started through `DetachedLauncher`.
- The serving process only decides "is one due" and starts that process. It never opens the backup folder.
- The extension only shows the state and asks for a run.
- Why the server: it owns `coai.db` and the SQLite library. The extension has no SQLite, and its `activate` may do
  nothing.
- Why detached: a stdio server ends with its Claude session. At 0.2 MB/s the first backup takes about 20 minutes.
  A backup tied to a session would rarely finish.

### D2. Two settings

| Setting | Values | Default | Wire key |
|---|---|---|---|
| `coai.backupSchedule` | `off`, `daily` (the first start of the day), `every12h` | `daily` | `COAI_BACKUP_SCHEDULE` |
| `coai.backupDirectory` | a folder path | empty | `COAI_BACKUP_DIR` |

- With no folder nothing is backed up, whatever the schedule says. The page says so in one quiet line. Nothing asks.
- `coai.backupDirectory` is kept per side, exactly like `coai.dataDirectory`: it joins `ALWAYS_PER_SIDE`. Each side
  has its own data folder, so each has its own backup folder. A value typed into the shared `settings.json` is used
  only by a side that has none of its own, and only when it is spelled for that side's operating system (the rule of
  `chooseStorage`, `dataDir.ts:176`).
- When both sides are known, the page shows the other side's folder read-only, as it does for the data folder.
- It joins `PATH_SETTINGS`: `kind: 'folder'`, `mustExist: true`, `saidBy: 'server'`, `place: 'setup/mcp'`,
  `wireKey: 'COAI_BACKUP_DIR'`, `asksDisk: false`. It joins `NEVER_TRANSFERRED` ("a path on this machine").
- One deliberate difference from the per-side plan: this folder is **not** checked at every start. A check of a NAS
  can hang, and the start has a limit. The finding comes from the last backup attempt (D14) and is marked on the page
  from that.
- `coai.backupSchedule` is one shared value. A side with no folder makes no backup.
- One more key, environment only: `COAI_BACKUP_MAX_KBPS` (0 = no limit, the default). It caps the copy speed. The
  tests use it to make a slow folder.

### D3. The backup folder

- coai never creates the folder a person named. It creates only its own folders inside it. So an unmounted drive is
  "missing", never a silent backup onto the local disk.
- The backup home is `<backupDirectory>/coai-backups/<name>/`. `<name>` is the data side when one is set, else
  `default`. So the old data on the NAS and the backups never mix.
- The home holds `coai-backup.json`: a format number and the id of the installation it belongs to. The id is made
  once and kept in `<data>/backup/identity.json`.
- A home with another id is refused (`other-installation`). The page then offers "Continue this series here", which
  adopts the id. That press is also the last step of a restore by hand.
- A root that exists while the home that local state remembers is gone is refused (`home-vanished`: a drive that is
  not mounted). The page offers "Start a new series here".
- Missing: the run asks for the folder with a 15-second limit, ends `folder-missing`, creates nothing.
- Slow: there is no speed requirement. The run fails `stalled` after 10 minutes without one byte written, and
  `too-long` after 6 hours.

### D4. The schedule, exactly

- The backup day of a moment is the local calendar date of that moment minus 5 hours. The time zone is the
  process's own.
- `daily` is due when the last successful backup started on an earlier backup day. So it is the first check after
  05:00 local time.
- `every12h` is due when the last successful backup started 12 hours ago or more, or there is none.
- After a failed attempt nothing is due for 1 hour.
- A check happens: 2 to 3 minutes after a coai-mcp start is `Ready`; then every 30 minutes while that server lives;
  and once per window start in the extension, after its install step (E4.S5).
- Nothing runs at a fixed clock time. With no coai process alive there is no backup; the next start makes it.
- The check is one pure function over the schedule, the state file and a `TimeProvider`.

### D5. One backup at a time

- The run holds `<data>/backup/lease` open with `FileShare.None` for its whole life. The kernel releases it when the
  process dies. It is on the local disk, where a file lock can be trusted.
- A second run exits 75 at once and writes nothing. That is not a failure and makes no notice.
- Seven sessions that start together make at most a few processes that leave at once: each check waits a random
  0 to 60 s more, and skips when the state file shows a live run.
- Two sides have two data folders, so two leases and two homes. They may run at the same time.

### D6. The backup never delays the start

- Server: nothing is added before the transport. One background job is added beside `sweepingRoles`
  (`Program.cs:2407`). It waits for `source.Ready`, then for the delay of D4. It reads one small local file and may
  start one process.
- Extension: `activate` and the menu path are not touched. The new command ids are thunks in `shell/ids.ts`. The
  one new action at start is one process spawn in the install module, after the first `menuReady`. Nothing waits
  for it.

### D7. What is copied

- Every entry of `shared/data-inventory.json` gets a third field, `backup`: `true`, `false` or `"snapshot"`.
- `coai.db` is `"snapshot"`. `coai.db-wal` and `coai.db-shm` are `false`: the snapshot holds their rows.
- Everything with `move: true` is `backup: true`. `roles/jobs/` keeps its `only: finished` and `leave` rule.
- `keys/` and `servers/` are `false`: a backup on a share must not hold a key or a sign-in.
- The new `backup/` folder (lease, state, identity, staging, manifest copies) is a new entry: `move: false`,
  `backup: false`.
- The server's list is code, held level with the file by a test, as the extension's is today.

### D8. The database: an online backup into a local staging file

- The run opens `coai.db` read-only and calls `BackupDatabase` into `<data>/backup/staging/coai.db`, sets
  `journal_mode = DELETE` on the copy, then checks `integrity_check` and `user_version`. This is the code of
  `BackfillBackup`, moved into one shared unit that both callers use.
- Staging is local on purpose. SQLite then never writes over the network, and the source's read lock is held for
  about a second, not for five minutes.
- The staging file is compressed to `coai.db.gz` (`GZipStream`, in the box). The manifest keeps the hash of the
  compressed bytes and the hash of the plain bytes.
- The snapshot is taken first, the files after it. The sessions are then never older than the database, which is
  the direction the server can repair (`Reproject`).

### D9. Copy and verify

- Each file is read once with shared access, hashed while it is read, and written to the folder.
- Then the written file is read back and hashed. A different hash: delete it and copy again, at most 3 tries. Then
  the run fails `verify-failed` and names the path.
- A file whose size changed while it was read is read again, at most 3 times. After that it is copied as read and
  listed in `complete.json` under `changedWhileRead`. That is not a failure.
- Known limit, written in `module_server.md`: a read-back that the operating system answers from its cache proves
  the bytes that were sent, not the bytes on the NAS disk.

### D10. A dated folder, complete only when marked

    <home>/coai-backup.json
    <home>/2026-12-11T04-12-08Z.partial/     while the run writes
    <home>/2026-12-11T04-12-08Z/             after the rename
        manifest.json    every file of the set: path, size, sha256, in (the backup id that holds its bytes)
        data/…           only the files whose bytes are new in this backup
        complete.json    written last: id, manifest hash, files, bytes, copied files, copied bytes, start, end

- A restore point is a folder with no `.partial` suffix **and** a `complete.json` whose manifest hash matches.
- Anything else is never read as a backup. The next run, holding the lease, removes every `.partial` folder.
- An interrupted run starts again from nothing. Because the run is detached, only a shutdown interrupts it.

### D11. Incremental by hash

- The run hashes every local file (about 113 MB on a local disk: seconds).
- A file whose path and hash are in the last complete manifest is not copied. Its entry keeps the old `in`.
- The last manifest is read from `<data>/backup/manifests/`. Its hash is checked against the home's
  `complete.json` (one small read). Without a local copy the manifest is read from the home.
- The first backup copies everything: about 113 MB, about 10 minutes to write and 10 to read back at 0.2 MB/s.
- A later one copies the database, the ledgers that grew and the day's files. With the database compressed 4 to 1
  (an assumption; E1.S2 measures it) that is about 24 MB, about 4 minutes. Plain, it is about 72 MB and 12 minutes.
- Bytes proved when written are not read again by later backups. `--backup-restore --verify-only` reads them all.

### D12. Retention: 7 restore points, a constant

- After a complete backup, and only then, the run keeps the newest 7 restore points.
- For an older one it removes `complete.json` first, then deletes exactly the files that no kept manifest names.
  It computes that from the manifests and lists nothing on the NAS.
- A file that a kept backup still names stays where it is. The newest restore point is never touched.
- A restore by hand is still a plain overlay (D16).

### D13. The one-shot modes, the state file, the feature

| Mode | What it does | Exit |
|---|---|---|
| `--backup [--detach] [--if-due] [--data-dir <d>] [--to <d>]` | One run in this process. With `--detach` it starts itself detached and returns at once. With `--if-due` it does nothing when D4 says nothing is due. | 0 done or nothing due; 75 another run holds the lease; 78 no backup folder; 74 the run failed |
| `--backup-status` | Prints the schedule, the folder, the home, whether one is due, the last success, the last attempt and a live run. Reads only local files. | 0 |
| `--backup-restore --from <home> [--id <id>] --to <empty folder>`, `--list`, `--verify-only` | D16 | 0; 65 bad arguments; 74 a file failed its hash |

- None of them exits 64. All three are added to the list in `.agents/PROJECT.md`. Their stdout is one JSON object.
- `<data>/backup/state.json` is written only by the run, through `AtomicFile`: `lastSuccess` (id, start, end,
  files, bytes, copied files, copied bytes), `lastAttempt` (result, reason, sentence, failures in a row) and
  `running` (pid, phase, files and bytes done, a beat every 5 s).
- `--features` lists `dataBackup`.

### D14. A notice only for a failure

- A failed run writes one `ServerNotice`: a new code `backup-failed`, the subject is the reason word, the title
  says what failed and the cure.
- The reasons: `folder-missing`, `folder-not-writable`, `home-vanished`, `other-installation`, `write-failed`,
  `stalled`, `too-long`, `verify-failed`, `snapshot-failed`.
- At most one notice per reason per backup day while the failures go on.
- Not failures, no notice: nothing due, a lease held, no folder chosen, schedule `off`, one interrupted run. Two
  interrupted runs in a row are `write-failed`.
- A success writes no notice. The page shows it.

### D15. The page and the commands

- Setup › MCP server gets a **Backup** block under "Where this window keeps its data". It is built by a new pure
  module, `backupView.ts`. `panelView.ts` (3,211 lines) gains one call.
- It shows: the schedule (a select); the folder with "Choose…" and the home under it; the last backup (time,
  "complete", files, size, what was copied, how long); the last failure in the error colour with its cure; a live
  run ("31 of 118 MB"); how much the home holds, computed from the manifests.
- Buttons: **Back up now**, **Restore a backup…**.
- Commands: `coai.backupNow`, `coai.changeBackupDirectory`, `coai.restoreBackup`.
- The state comes from `--backup-status`, read when the block is drawn, and every 5 s while a run is live and the
  page is visible.
- With a binary that does not list `dataBackup`: the settings are saved, the buttons are disabled, and one line
  says the installed coai-mcp is too old.

### D16. Restore

- By command: `--backup-restore` writes a restore point into an **empty** folder, never into a live data folder.
  It takes each file from the folder its manifest entry names, checks every hash, unpacks the database, checks its
  plain hash and `integrity_check`, and writes the series id so the restored folder continues the series.
- The extension's command picks the home and the restore point (`--list`), then an empty folder, shows the result,
  and offers the existing "Change where your data lives…".
- By hand, written in `README.md` and in the help: copy `data/` of every dated folder up to the chosen one, oldest
  first, into an empty folder; unpack `coai.db.gz`; point coai at the folder; press "Continue this series here".
  The result can hold files that were deleted before that backup. They are old records, and the server's own
  retention removes them.

### D17. Moving today's data from the NAS to the local disk

Steps 1 and 2 use what exists today and end the outage. They need nothing from this plan.

1. In the WSL window run "Move what is here to another folder…" (`coai.moveDataDirectory`) and pick a local folder,
   for example `/home/jinx/coai-data`. The side travels with the data: it lands in `/home/jinx/coai-data/wsl-ubuntu`.
   The copy reads about 113 MB from the NAS, about 10 minutes today. Every coai-mcp on that folder must be closed
   first; the move refuses otherwise.
2. Give each MCP client the new block the move offers, and restart the sessions.
3. New in this plan: the move's last notice gets one more action, **Back up to the old drive**. It sets this side's
   `coai.backupDirectory` to the old root (`/mnt/v/connectOtherAis`). Backups then go to
   `/mnt/v/connectOtherAis/coai-backups/wsl-ubuntu/`, beside the old data, which is not touched.
4. When the page shows the first backup complete, "Delete the old data folder" removes the old copy as today.
   New: it refuses while the backup home is inside the folder it would delete (an old folder with no side).

Not done: using the old NAS copy as the first backup. It would save one upload and lose the untouched original.

### D18. Units and documents

- No new file is longer than 400 lines. `Program.cs` (2,842 lines) gains three mode lines and one background job
  line. `panelProvider.ts` and `panelView.ts` gain wiring only.
- Every new JSON type is registered in `ServerJsonContext.cs` (Native AOT).
- Documents: dated sections in `module_server.md`, `module_extension.md`, `module_tests.md` and `architecture.md`;
  `README.md` (backup, restore by hand); `.agents/PROJECT.md` (the modes); `POST_DEPLOY.md` (one check); help in
  five languages; the row in `todo/README.md` in the commit that adds this file.

## 4. Growth

| What grows | Size at today's volumes | Who retires it | When interrupted |
|---|---|---|---|
| The backup home | about 113 MB once, plus about 24 MB a day compressed (72 MB plain): about 280 MB (620 MB plain) at 7 restore points | D12, after each complete backup | a `.partial` folder is removed by the next run under the lease |
| `usage.jsonl` and the other ledgers, copied whole when they grew | 6.3 MB today, about 30 MB in a year: about 2.5 minutes of each backup at 0.2 MB/s | not solved here; a follow-up may copy tails | — |
| `<data>/backup/staging/` | up to 64 MB plus the compressed copy, during a run | the run's `finally`; the next run empties it first | the next run |
| `<data>/backup/manifests/` | 7 files of about 0.6 MB | pruned with their restore point | rebuilt from the home |
| `state.json`, `identity.json`, `lease` | under 8 KB together | overwritten in place | a dead `running` record is cleared by the next run that takes the lease |
| Notices | at most one per reason per day while failing | the ledger's own roll | — |
| Processes | one run per data folder | the lease; the 10-minute stall rule; the 6-hour limit | the kernel frees the lease |

## 5. Boundaries

| Item | Which plan builds it | The other plan's part |
|---|---|---|
| A fast start on a slow data folder: the writes before the transport (`Program.cs:2257-2317`) | not this plan; a follow-up of [the idle-server plan](PLAN_an_idle_server_is_idle_and_starts_at_once.md) | this plan adds nothing before the transport, and gives the owner the local data folder that makes those writes fast |
| One more background job after `Ready` | this plan, E2.S1 | the idle-server plan's start path is not changed |
| A named folder that is never created | this plan, for the backup folder (D3) | [the named-root plan](PLAN_a_named_root_that_goes_away_while_serving.md) keeps the data folder; the `backup/` folder inside the data folder is one more creation site for its census |
| The online backup of `coai.db` | this plan moves it into one shared unit, E1.S2 | `--backfill-authors` keeps its own stricter "the source was quiet" check and calls the shared unit |

Order: this plan can go first. The same rows are written into the two other plans in the commit that adds this
file. Disjoint: the round engine, the consultant, the chat.

## 6. Stories and tasks

Every story starts with its failing test. The stories are in this file; an `_E<n>` file is split off only if this
file passes 45 KB.

### E1 — the server makes one verified backup

**E1.S1 — the settings and the due rule**
- T1. Tests, RED: the table of D4 (04:59 and 05:01, a missing state, the 12-hour edge, the hour after a failure, a
  clock set back, the day a clock change happens).
- T2. `BackupSettings` from the layered settings: folder, schedule (unknown word = `daily`, and said), speed cap.
  It never asks the disk.
- T3. The home path and `<name>` as one pure function.
- dod: the table is green; no settings code touches the folder.

**E1.S2 — the database snapshot**
- T1. Measure on a copy of the owner's database: the seconds of `BackupDatabase` to a local file, of
  `integrity_check`, and the gzip ratio and time. Record them in `module_server.md`.
- T2. Move the copy and the inspection out of `BackfillBackup` into one shared unit. `BackfillAuthorsBackupTests`
  stays green with no test edited.
- T3. Test: a writer commits rows during the snapshot; the copy opens, says `ok`, and holds a consistent count.
- dod: one implementation, two callers; the measurement is written down.

**E1.S3 — the backup set, and copy with verify** (cornerstone)
- T1. `backup` on every entry of `shared/data-inventory.json`; both census tests fail on an entry without it.
- T2. The server's set as code, level with the file; a test that `keys/` and `servers/` can never be in a manifest.
- T3. The copy: a streamed read with shared access, the hash, the write, the read-back, three tries; the speed cap;
  a seam for the destination, in the manner of `BackfillSeams`.
- T4. Tests: a changed byte in the destination gives a retry, then `verify-failed`; a file that grows while read.
- dod: no file is counted as copied without an equal read-back hash.

**E1.S4 — the run: lease, folder, mark, state** (cornerstone)
- T1. The lease, and exit 75 for the second run.
- T2. The folder rules of D3: missing, not writable, `other-installation`, `home-vanished`; nothing is created in
  a missing root.
- T3. `.partial`, `manifest.json`, `complete.json` last, the rename; the sweep of `.partial` folders.
- T4. `state.json` and the beat; the stall and the 6-hour limits.
- T5. Tests: a run killed after each step leaves no restore point, and the next run completes.
- dod: a restore point exists only with `complete.json`; a killed run is never one.

**E1.S5 — incremental and retention**
- T1. The manifest difference as a pure function with table tests.
- T2. The local manifest copies and the check against the home.
- T3. The prune by references, `complete.json` removed first.
- T4. Test: 8 runs with changes give 7 restore points, and every one restores exactly.
- dod: a second run with nothing changed copies only what changed; no kept restore point loses a file.

**E1.S6 — the modes**
- T1. `--backup` and `--backup-status` in the mode table, the JSON types, the exit codes of D13, never 64.
- T2. `--features` lists `dataBackup`; `.agents/PROJECT.md` lists the modes.
- T3. `ABackupCliScenarioTests` on the real binary (section 8).
- dod: the first backup of a seeded folder is made and read back by the real binary.

### E2 — the schedule, and the start stays fast

**E2.S1 — the scheduler and the detached run**
- T1. `BackupSchedule.RunInBackground`: waits for `Ready`, the delay, the due check, the launch through
  `DetachedLauncher`, then every 30 minutes; ends with serving.
- T2. `--backup --detach`.
- T3. Measure on WSL and on Windows: a run of 10 minutes outlives the end of its session. Record the road taken.
- dod: no code of the serving process opens the backup folder (a test names any that does).

**E2.S2 — the start budget** (cornerstone)
- T1. `TheBackupNeverDelaysTheStartTests`, real binary, a backup due and the folder missing: `initialize` in under
  10 s, and a tool call answers.
- T2. The same with a folder slowed by `COAI_BACKUP_MAX_KBPS`: `initialize` and a tool call answer while
  `--backup-status` says a run is live.
- T3. RED proof: with the run called inside the start, T2 fails.
- dod: both tests are in the ordinary suite on Windows and Linux.

**E2.S3 — the failure notice**
- T1. The code `backup-failed`; the redaction guard test for it.
- T2. Once per reason per backup day; none for the cases of D14 that are not failures.
- dod: three failed attempts on one day give one notice.

### E3 — restore

**E3.S1 — `--backup-restore`**
- T1. `--list`; the restore into an empty folder with every hash checked; the refusal of a folder that is not empty.
- T2. `--verify-only`.
- T3. Scenario: back up, restore, open the database, compare every file's hash; a damaged file in the home is named
  and the restore fails.
- dod: a restore either checks every file or fails naming one.

**E3.S2 — the procedure by hand**
- T1. `README.md` and the help text; a test follows the written steps with plain file copies and compares.
- dod: the written steps give the same files as the command.

### E4 — the person sets it and sees it

**E4.S1 — the settings**
- T1. `package.json`: the two settings with their descriptions.
- T2. `PATH_SETTINGS`, `ALWAYS_PER_SIDE`, `NEVER_TRANSFERRED`; the census tests.
- T3. The wire: this side's folder and the schedule into the settings file; a golden for "nothing set".
- dod: a folder saved in a WSL window is not read in a Windows window.

**E4.S2 — the Backup block**
- T1. `backupView.ts`, pure: every state of D15 as a table test.
- T2. The host: `--backup-status` through `serverRun`, the 5-second re-read while a run is live.
- T3. Tests that RUN the page: the schedule select posts; a failed state draws its cure; an old binary disables the
  buttons. For each, say what it would see if the behaviour were deleted.
- dod: the page shows the last time, the result and the size from a real status answer.

**E4.S3 — the commands**
- T1. `coai.backupNow`, `coai.changeBackupDirectory`, `coai.restoreBackup` in `shell/ids.ts`, `package.json` and
  the legacy module. `entryPurity.test.ts` and `entry-firewall.mjs` stay green.
- T2. "Choose…" stores the picked folder and creates nothing; the two adopt actions of D3.
- dod: every command has a scenario in the host suite.

**E4.S4 — the move offers the backup**
- T1. The action **Back up to the old drive** on the move's last notice.
- T2. The delete's new refusal as a pure rule in `dataMove.ts`, with its test.
- dod: after a move and one press, the status names the old root as the backup folder.

**E4.S5 — the check at a window start**
- T1. In the install module, after its work: one spawn of `--backup --detach --if-due`. Exit 64 is an older binary
  and is silent.
- T2. `node scripts/run-host.mjs measure` with a backup due and a missing folder: M1 and M2 inside their limits.
  Record it in `research/RESULTS_v2_start.md`.
- dod: the measured start is not slower than the recorded one.

**E4.S6 — help and documents**
- T1. `help.ts` and the four translations; `helpCoverage.test.ts`.
- T2. The documents of D18.
- dod: `plan-lifecycle.mjs` is clean.

## 7. Build order

1. The commit that adds this file adds its `todo/README.md` row and the boundary rows in the two other plans.
2. The plan goes through `review_plan`. One `cons` consultation is taken on E1.S4 before it is coded.
3. E1.S1, S2, S3, S4, S5, S6. Then E2. Then E3. Each epic's code goes through `review_code` with its scope.
4. The server is released (`mcp-v*`). `--backup` then works by hand and on its schedule from the settings file.
5. E4, then the extension release (`extension-v*`).
6. In between: an older extension with the new server writes no backup keys, so nothing is backed up. A new
   extension with an older server shows the "too old" line.
7. The owner's move (D17, steps 1 and 2) can be done today.

## 8. Test plan

Unit, server: the due table; the home path; the manifest difference; the prune; the folder rules; the set against
the inventory.

Scenario, server, the real binary where the order of a process is the claim:

- a seeded folder with a live writer: the first backup is complete; a restore opens, `integrity_check` says `ok`,
  every file's hash is equal;
- a second run copies only what changed, and a restore of each point is exact;
- **a missing folder**: exit 74, `folder-missing`, one notice, the root still absent on disk;
- **a slow folder** (`COAI_BACKUP_MAX_KBPS`): the state shows the run; a second `--backup` exits 75; a kill leaves
  only a `.partial` folder; the next run removes it and completes;
- **the hash failure**: the seam changes one byte after the write; three tries; `verify-failed` names the path; no
  `complete.json`; the earlier restore point still restores; one notice. RED proof: with the read-back removed, the
  damaged backup is marked complete;
- a root that exists with its home gone: `home-vanished`, nothing written;
- two runs started together: one completes, one exits 75;
- 8 runs: 7 restore points;
- `keys/` and `servers/` in the data folder: in no manifest;
- **the start budget**: E2.S2, both cases, with its RED proof.

Unit, extension: the view table; the wire; the per-side reader; the delete rule; the census tests; help coverage.

Page, extension: run, not read (`.agents/PROJECT.md`).

Host, extension: the three commands; the measure launch of E4.S5.

Every new suite gets a dated section in `research/module_tests.md`, with what it does not prove: a real NAS, a
cache that answers the read-back, a run of hours.

## 9. Risks

- **A file changes while it is read.** A ledger can end in a half line; a session file can be between two states.
  D9 reads again and records it. The database is the authority for rounds.
- **The database and the files are from two moments.** Seconds apart, in the direction the server repairs (D8).
- **The gzip ratio is an assumption.** E1.S2 measures it. Under 2 to 1 the database is stored plain.
- **The detached road on Windows** is recorded as "not measured" in `DetachedLauncher`. E2.S1.T3 measures it.
- **A prune that deletes too much** is the worst bug here. It deletes by reference only, after a complete backup,
  never in the newest 7. E1.S5.T4 restores every kept point after a prune.
- **A data folder that is itself on a share** makes the lease as reliable as that share's locks. The page says
  nothing about it; `module_server.md` does.
- **The ledgers are copied whole** (section 4).

## 10. Questions for the owner

1. The default: is the schedule `daily` (the first check after 05:00 local time) as soon as a folder is chosen,
   with no operating-system task, so that a backup happens only while coai-mcp or the extension is started or
   running? Draft: **yes**.
2. `keys/` (the claude key pool) and `servers/` (Team-server sign-ins) are never in a backup, so after a reinstall
   they are entered again. Draft: **yes, never on the share**.
3. Keep 7 restore points, as a constant and not a setting; backups are incremental folders, restored by the
   command or by an overlay by hand. Draft: **7, no setting until someone needs another number**.
4. Store the database compressed (`coai.db.gz`): several times less to send over the slow NAS, and one more step in
   a restore by hand. Draft: **yes, when E1.S2 measures 2 to 1 or better**.

## 11. Definition of Done

- [ ] With the data on the local disk and the backup folder on V:, the first start after 05:00 makes a backup that
      the page shows as complete, with its time, its files and its size. The live check is in `POST_DEPLOY.md`.
- [ ] `initialize` and the extension's menu are inside their limits with a backup due and the folder missing, and
      with the folder slow.
- [ ] Every copied file has an equal read-back SHA-256; a file that fails it fails the backup and names itself.
- [ ] A killed or failed run leaves no restore point; the earlier ones still restore.
- [ ] Two windows and two sides starting together make one backup per data folder.
- [ ] A failed backup writes one notice with its cure; a success, a skip and a held lease write none.
- [ ] "Back up now" works; a restore into an empty folder checks every file; the procedure by hand is written and
      tested.
- [ ] After a move from the NAS, one press points the backup at the old drive, and the old data is not touched.
- [ ] No key and no sign-in is in any backup.
- [ ] Every growth surface of section 4 has its owner in code.
- [ ] The three modes are in `.agents/PROJECT.md`; the module documents, `README.md` and the help in five languages
      say what runs.
- [ ] `node .agents/conventions/tools/plan-lifecycle.mjs` is clean; the plan is promoted in the last task.

## Changes

None yet. The ledger opens at the first approval.

## Epics

Cornerstones: 3 of 17 — E1.S3, E1.S4, E2.S2.

### E1 — the server makes one verified backup (MVP)

- Goal: `coai-mcp --backup` makes a complete, verified, incremental backup, and nothing else can pass for one.
- Scope: a new `src_mcp/src/Server/Backup/` folder, the shared snapshot unit taken from
  `src_mcp/src/Server/Backfill/BackfillBackup.cs`, `Program.cs` (mode lines only), `FeaturesMode.cs`,
  `ServerJsonContext.cs`, `shared/data-inventory.json`, the server's tests.
- Depends on: nothing.
- doneWhen:
  - the real binary backs up a seeded folder with a live writer, and a second run copies only what changed;
  - the hash failure, the missing folder and the killed run leave no restore point;
  - the 8th run leaves 7 restore points that all restore;
  - the measurements of E1.S2.T1 are in `module_server.md`.
- Stories: E1.S1 to E1.S6.

### E2 — the schedule, and the start stays fast (MVP)

- Goal: a due backup starts by itself after a start, detached, and the start is not slower.
- Scope: a scheduler unit in `src_mcp/src/Server/Backup/`, `Program.cs` (one background job line),
  `src_mcp/core/Notices/ServerNoticeCodes.cs`, the start tests.
- Depends on: E1.
- doneWhen:
  - both start-budget tests are green on Windows and Linux, with their RED proof recorded;
  - a detached run of 10 minutes outlives its session on WSL and on Windows, measured;
  - three failed attempts in one day give one notice.
- Stories: E2.S1 to E2.S3.

### E3 — restore

- Goal: a restore point comes back as a data folder, every file checked.
- Scope: `--backup-restore` in `src_mcp/src/Server/Backup/`, `README.md`, the help text.
- Depends on: E1.
- doneWhen:
  - a restore of every kept point equals its manifest, hash by hash;
  - the steps by hand give the same files in a test.
- Stories: E3.S1, E3.S2.

### E4 — the person sets it and sees it

- Goal: the two settings, the Backup block, the three commands, and the offer after a move.
- Scope: `src_vs_code/package.json`, `pathSettings.ts`, `settingsShape.ts`, `configTransfer.ts`, a new
  `backupView.ts` and its host module, `dataCommands.ts`, `dataMove.ts`, `shell/ids.ts`,
  `shell/modules/install/flow.ts`, `help*.ts`, the extension's tests and documents.
- Depends on: E1.S6 for the status and the feature; E3.S1 for the restore command.
- doneWhen:
  - the first line of the Definition of Done holds on the owner's machine;
  - the page tests run the page;
  - the measured start is inside its limits with a backup due.
- Stories: E4.S1 to E4.S6.
