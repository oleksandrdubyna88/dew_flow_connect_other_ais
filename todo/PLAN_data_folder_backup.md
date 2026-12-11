# PLAN — the data folder is backed up on a schedule

> Status: **plan only, nothing implemented yet, 2026-12-11; plan gate round 1 folded in (11 findings, see Changes).**
> Scope: `src_mcp` (three new one-shot modes, a background scheduler after the start, the backup run with its
> supervisor, its state and notices), `src_vs_code` (two settings, the Backup block on Setup › MCP server, three
> commands, one offer in the move), `shared/data-inventory.json`, the documents. Not in scope: the Team server, the
> hub (epoch 2), an operating-system scheduled task, making the start itself fast on a slow data folder.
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
| The live folder, measured today: `coai.db` 63.6 MB (WAL); `sessions/` 1,574 files, 24.9 MB; `logs/` 1,060 files, 8.4 MB; `documents/` 7.4 MB; `usage.jsonl` 6.3 MB; about 113 MB and 3,800 files in all. `empty/` is not measured: its listing did not finish in 50 s. Listing `sessions/` took 12 to 50 s, so metadata is slow too | `/mnt/v/connectOtherAis/wsl-ubuntu` |
| The database is SQLite in WAL mode | `src_mcp/storage/SqliteMigrator.cs:80-81` |
| The server already makes an online backup: `BackupDatabase`, `journal_mode = DELETE` on the copy, `integrity_check`, `user_version`; and reads a file with sharing a live writer allows | `src_mcp/src/Server/Backfill/BackfillBackup.cs:185-196`, `:218-225`, `:244-257` |
| Every entry of the data folder has a recorded fate. `keys/`: "a backup of it is a copy of every key". The extension's list is held level with it by a test | `shared/data-inventory.json`, `src_vs_code/src/dataDir.ts:515` |
| Writers by rename (a reader sees one whole version): sessions, consultations, question consults, documents, role jobs, chats | `SessionStore.cs:475`, `ConsultationStore.cs:49`, `QuestionConsultStore.cs:40`, `ArtifactStore.cs:63-64`, `RoleJobFolder.cs:80-88`, `chatStoreFile.ts:556` |
| Writers by append: the ledgers. One writer in place was found | `JsonlLedger.cs`, `jsonlLedger.ts:154`; `RolePrompts.cs:218` |
| The start answers `initialize` first; the vault and the service are built in the background; other jobs begin after `Ready` | `src_mcp/src/Program.cs:2334`, `:2400-2407` |
| A program that must outlive its starter: `systemd-run`, `setsid`, `nohup`, Windows | `src_mcp/runners/Detach/DetachedLauncher.cs`, used at `RoleJobService.cs:187` |
| A lock the kernel releases when its holder dies: a file held open with `FileShare.None` | `src_mcp/src/Server/SessionClaim.cs:25` |
| A path is confined to a root by its real path | `src_mcp/runners/Files/RealPath.cs:147` |
| The server tells the person through a ledger the extension reads; a new field is gated on `--features` | `ServerNotices.cs`, `ServerNoticeCodes.cs`, `FeaturesMode.cs:19` |
| Path settings are a registry with a census test; `dataDirectory` is always per side; a setting reaches the server through the settings file; a path is never exported | `pathSettings.ts:116-128`, `settingsShape.ts:285`, `:471-472`, `configTransfer.ts:29-40` |
| The move copies, checks, then points the window; the delete is a second command; "is this path inside that one" | `src_vs_code/src/dataCommands.ts:407`, `:650`, `:633` |
| Commands are listed in the shell; `activate` only registers. Limits: `activate` 100 ms, the real menu 2000 ms (3000 ms on Windows) | `src_vs_code/shell/ids.ts:102-104`, `scripts/coldstart-lib.mjs:44` |

## 3. Decisions

### D1. coai-mcp makes the backup, as a detached one-shot

- The backup is `coai-mcp --backup`, a process of its own, started through `DetachedLauncher`.
- The serving process only decides "is one due" and starts that process. It never opens the backup folder.
- Why the server: it owns `coai.db` and the SQLite library. The extension has no SQLite, and its `activate` may do
  nothing.
- Why detached: a stdio server ends with its Claude session. At 0.2 MB/s the first backup takes about 20 minutes.

### D2. Two settings

| Setting | Values | Default | Wire key |
|---|---|---|---|
| `coai.backupSchedule` | `off`, `daily` (the first start of the day), `every12h` | `daily` | `COAI_BACKUP_SCHEDULE` |
| `coai.backupDirectory` | a folder path | empty | `COAI_BACKUP_DIR` |

- With no folder nothing is backed up, whatever the schedule says. The page says so in one quiet line. Nothing asks.
- `coai.backupDirectory` is kept per side, exactly like `coai.dataDirectory`: it joins `ALWAYS_PER_SIDE`. A value
  typed into the shared `settings.json` is used only by a side that has none of its own, and only when it is spelled
  for that side's operating system (the rule of `chooseStorage`, `dataDir.ts:176`).
- When both sides are known, the page shows the other side's folder read-only, as it does for the data folder.
- It joins `PATH_SETTINGS`: `kind: 'folder'`, `mustExist: true`, `saidBy: 'server'`, `place: 'setup/mcp'`,
  `wireKey: 'COAI_BACKUP_DIR'`, `asksDisk: false`. It joins `NEVER_TRANSFERRED`.
- One deliberate difference from the per-side plan: this folder is **not** checked at every start. A check of a NAS
  can hang. The finding comes from the last backup attempt (D14).
- `coai.backupSchedule` is one shared value. A side with no folder makes no backup.
- Environment only: `COAI_BACKUP_MAX_KBPS` (0 = no limit, the default) caps the copy speed. The tests use it to
  make a slow folder.

### D3. The backup folder

- coai never creates the folder a person named, only its own folders inside it.
- The folder must not be the data folder, be inside it, or contain it (`folder-overlaps-data`). The picker checks
  it (the rule of `isInside`) and the server checks it again on real paths.
- The backup home is `<backupDirectory>/coai-backups/<name>/`. `<name>` is the data side when one is set, else
  `default`. The home holds `coai-backup.json`: a format number and the id of its installation.
- **A home is made only by a person's press.** "Choose…" and "Start a new series here" run
  `--backup --start-new-series`. It makes the home and its marker, and writes `<data>/backup/identity.json`: the id,
  the home, and the volume the home is on (Linux: mount point, filesystem type and device number; Windows: volume
  serial and drive type).
- At that press, a folder on the data folder's own volume makes nothing and answers `sameVolume`. The page says
  "This folder is on the same disk as your data" and offers "Use it anyway" (`--allow-same-volume`). So an empty
  mount point of a drive that is not mounted is seen at the press.
- A scheduled run, and every run without that flag, never makes a home. It needs the marker with this id, on the
  recorded volume. A missing marker or another volume is `home-vanished`; another id is `other-installation`.
  Nothing is written.
- "Continue this series here" runs `--backup --adopt-series`: it checks the home's newest restore point, then
  records the home's id and volume locally. It is also the last step of a restore by hand.
- Missing: the check of the folder has 15 seconds, ends `folder-missing`, creates nothing.
- Slow: no speed requirement. `stalled` after 10 minutes without one byte written; `too-long` after 6 hours. D5
  says who enforces the three limits.

### D4. The schedule, exactly

- The backup day of a moment is the local calendar date of that moment minus 5 hours, in the process's time zone.
- `daily` is due when the last successful backup started on an earlier backup day: the first check after 05:00.
- `every12h` is due when the last successful backup started 12 hours ago or more, or there is none.
- After a failed attempt nothing is due for 1 hour.
- A check happens: 2 to 3 minutes after a coai-mcp start is `Ready`; then every 30 minutes while that server lives;
  and once per window start in the extension, after its install step (E4.S5).
- The check is one pure function over the schedule, the state file and a `TimeProvider`.

### D5. One backup at a time, under a supervisor

- `--backup` is a supervisor. It takes `<data>/backup/lease` (held open with `FileShare.None`; the kernel frees it
  when the process dies; it is on the local disk), writes a new run id, and starts a worker (`--backup --worker`,
  internal). The supervisor touches only local files. The worker makes every call on the backup folder.
- The supervisor enforces the three limits of D3. A timer inside a process cannot end a blocked network call; a
  kill from outside can. On a limit it kills the worker's process tree, writes the failed state and the notice, and
  frees the lease. It does not wait for a worker the kernel will not end.
- A worker checks the run id before each file and before `complete.json`. A worker whose id is no longer current
  stops. The next run removes its `.partial` folder.
- A second run exits 75 at once and writes nothing. That is not a failure and makes no notice.
- **Nobody trusts a `running` record.** The scheduler and `--backup-status` try the lease with a non-blocking open
  and close it at once. A free lease with a `running` record is `interrupted`: the scheduler counts no live run,
  the status says so, and the next run records it. A starting run tries the lease 3 times in 300 ms, so a probe
  never costs it the run.
- Each check waits a random 0 to 60 s more, so seven sessions that start together make at most a few processes.
- Two sides have two data folders, so two leases and two homes. They may run at the same time.

### D6. The backup never delays the start

- Server: nothing is added before the transport. One background job is added beside `sweepingRoles`
  (`Program.cs:2407`). It waits for `source.Ready` and the delay of D4, reads one small local file, probes one
  local lease and may start one process.
- Extension: `activate` and the menu path are not touched. The new command ids are thunks in `shell/ids.ts`. The
  one new action at start is one process spawn in the install module, after the first `menuReady`.

### D7. What is copied

- Every entry of `shared/data-inventory.json` gets a third field, `backup`: `true`, `false` or `"snapshot"`.
- `coai.db` is `"snapshot"`. `coai.db-wal` and `coai.db-shm` are `false`: the snapshot holds their rows.
- Everything with `move: true` is `backup: true`. `roles/jobs/` keeps its `only: finished` and `leave` rule.
- `keys/` and `servers/` are `false`: a backup on a share must not hold a key or a sign-in.
- The new `backup/` folder in the data folder is a new entry: `move: false`, `backup: false`.

### D8. The database: an online backup into a local staging file

- The worker opens `coai.db` read-only and calls `BackupDatabase` into `<data>/backup/staging/coai.db`, sets
  `journal_mode = DELETE` on the copy, then checks `integrity_check` and `user_version`. This is the code of
  `BackfillBackup`, moved into one shared unit that both callers use.
- Staging is local on purpose. SQLite then never writes over the network, and the source's read lock is held for
  about a second.
- The staging file is compressed to `coai.db.gz` (`GZipStream`). The manifest keeps the hash of the compressed bytes
  and the hash of the plain bytes.
- The snapshot is taken first, the files after it. The sessions are then never older than the database, which is
  the direction the server can repair (`Reproject`).

### D9. Copy and verify

- Before the read the worker takes the file's size, its mtime, and its ctime where the platform has one. It reads
  the file once with shared access and hashes it. Then it takes the three again. Any difference: read again, at
  most 3 times. This also catches a rewrite in place that keeps the size.
- A file that never settles: an append-only file (a ledger, a log) is stored as read and listed under
  `changedWhileRead`. Any other file is **not stored**: its entry keeps the bytes of the last backup, or it is
  listed under `skipped` when there are none. A file that may be torn is never marked verified.
- The written file is read back and hashed. A different hash: delete it and copy again, at most 3 tries. Then the
  run fails `verify-failed` and names the path.
- The writers (section 2): most write by rename, the ledgers append, one writes in place. Not checked yet:
  `escalations/`, `callers/`, `prompts/`, `unparseable/`, `empty/`, `logs/`. E1.S3.T3 finishes the list.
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

### D11. Incremental by hash

- The worker hashes every local file (about 113 MB on a local disk: seconds).
- A file whose path and hash are in the last complete manifest is not copied. Its entry keeps the old `in`.
- The last manifest is read from `<data>/backup/manifests/`; its hash is checked against the home's
  `complete.json`. Without a local copy it is read from the home. Its entries pass D19 first.
- The first backup copies everything: about 113 MB, about 10 minutes to write and 10 to read back at 0.2 MB/s.
- A later one copies the database, the ledgers that grew and the day's files: about 24 MB and 4 minutes with the
  database compressed 4 to 1 (an assumption; E1.S2 measures it), about 72 MB and 12 minutes plain.
- Bytes proved when written are not read again by later backups. `--backup-restore --verify-only` reads them all.

### D12. Retention: 7 restore points, and nothing else is kept

- Only after a complete backup. Kept: the newest 7 restore points. R: every (`in`, path) pair a kept manifest names.
- An older restore point expires: its `complete.json` is removed first. Its `manifest.json` stays, because the
  entries whose `in` is its own id are the list of the bytes that folder holds.
- Every run then prunes **every** dated folder that is not kept, not only the newly expired one: each file the
  folder holds that is not in R is deleted. A folder that no kept manifest names by `in` is removed whole, with its
  manifest.
- `<data>/backup/holds/<id>.json` records what each folder still holds, so nothing is listed on the NAS and no
  delete is repeated. If it is lost, it is rebuilt from the folders' manifests.
- So after a prune the home holds exactly the bytes the 7 kept manifests name. The newest restore point is never
  touched. Every path passes D19 before a delete.

### D13. The one-shot modes, the state file, the feature

| Mode | What it does | Exit |
|---|---|---|
| `--backup [--if-due] [--data-dir <d>] [--to <d>]` | One supervised run in the foreground. With `--if-due`, nothing when D4 says nothing is due. | 0 done or nothing due; 75 the lease is held; 78 no folder, or one that overlaps the data; 74 the run failed |
| `--backup --detach …` | Reads the settings (78), starts the supervisor detached, then waits up to 5 s until the lease is held and `running` is written, or the child has ended. It never touches the backup folder itself. | 0 started; 75; 78; 74 the child ended with a failure or never took the lease |
| `--backup --start-new-series [--allow-same-volume]`, `--backup --adopt-series` | The two transitions of D3, under the lease and the supervisor. | 0; 75; 78; 74 |
| `--backup-status` | The schedule, the folder, the home, whether one is due, the last success, the last attempt, and a live or interrupted run (the lease probe of D5). Local files only. | 0 |
| `--backup-restore --from <home> [--id <id>] --to <empty folder>`, `--list`, `--verify-only` | D16 | 0; 65 bad arguments; 74 a file failed its hash or the manifest is refused |

- None of them exits 64. The three modes join the mode table (`Program.cs:439-488`) and the list in
  `.agents/PROJECT.md`. Stdout is one JSON object.
- `<data>/backup/state.json` is written through `AtomicFile`: `lastSuccess`, `lastAttempt` (result, reason,
  sentence, failures in a row) and `running` (run id, both pids, phase, files and bytes done, a beat every 5 s).
- `--features` lists `dataBackup`.

### D14. A notice only for a failure

- A failed run writes one `ServerNotice`: a new code `backup-failed`, the subject is the reason word, the title
  says what failed and the cure.
- The reasons: `folder-missing`, `folder-not-writable`, `folder-overlaps-data`, `home-vanished`,
  `other-installation`, `write-failed`, `stalled`, `too-long`, `verify-failed`, `snapshot-failed`, `bad-manifest`.
- At most one notice per reason per backup day while the failures go on.
- Not failures, no notice: nothing due, a lease held, no folder chosen, schedule `off`, a success, one interrupted
  run. Two interrupted runs in a row are `write-failed`.

### D15. The page and the commands

- Setup › MCP server gets a **Backup** block under "Where this window keeps its data" (`panelView.ts:1867`), built
  by a new pure module, `backupView.ts`. `panelView.ts` (3,211 lines) gains one call.
- It shows: the schedule (a select); the folder with "Choose…", the home and its volume; the last backup (time,
  "complete", files, size, what was copied, how long); the last failure in the error colour with its cure; a live
  run ("31 of 118 MB") or "interrupted"; how much the home holds, computed from the manifests.
- Buttons: **Back up now** (it shows the answer of `--backup --detach`, a failure in the first seconds included),
  **Restore a backup…**, and, when the state asks for one, the two series buttons of D3.
- Commands: `coai.backupNow`, `coai.changeBackupDirectory`, `coai.restoreBackup`.
- The state comes from `--backup-status`, read when the block is drawn, and every 5 s while a run is live and the
  page is visible.
- With a binary that does not list `dataBackup`: the settings are saved, the buttons are disabled, and one line
  says so.

### D16. Restore

- By command: `--backup-restore` writes a restore point into an **empty** folder, never into a live data folder.
  It takes exactly the files the chosen manifest names, each from the folder its `in` names (expired folders
  included), checks every hash, unpacks the database, checks its plain hash and `integrity_check`, and writes the
  series id.
- The extension's command picks the home and the restore point (`--list`), then an empty folder, shows the result,
  and offers the existing "Change where your data lives…".
- By hand, written in `README.md` and in the help: a short script (PowerShell, and `sh` with `python3`) reads the
  chosen `manifest.json` and copies exactly the files it names, each from `<home>/<in>/data/<path>`, into an empty
  folder, and nothing else. It refuses a path or an id that D19 refuses. Then: unpack `coai.db.gz`, point coai at
  the folder, press "Continue this series here". A file deleted before that backup is not restored.

### D17. Moving today's data from the NAS to the local disk

Steps 1 and 2 use what exists today and end the outage. They need nothing from this plan.

1. In the WSL window run "Move what is here to another folder…" (`coai.moveDataDirectory`) and pick a local folder,
   for example `/home/jinx/coai-data`. The side travels: the data lands in `/home/jinx/coai-data/wsl-ubuntu`. The
   copy reads about 113 MB from the NAS, about 10 minutes today. Every coai-mcp on that folder is closed first.
2. Give each MCP client the new block the move offers, and restart the sessions.
3. New: the move's last notice gets one more action, **Back up to the old drive**. That press sets this side's
   `coai.backupDirectory` to the old root (`/mnt/v/connectOtherAis`) and starts the series there (D3). Backups go
   to `/mnt/v/connectOtherAis/coai-backups/wsl-ubuntu/`. The old data beside it is not touched.
4. When the page shows the first backup complete, "Delete the old data folder" removes the old copy as today.
   New: it refuses while the backup home is inside the folder it would delete (an old folder with no side).

Not done: using the old NAS copy as the first backup. It would lose the untouched original.

### D18. Units and documents

- No new file is longer than 400 lines. `Program.cs` (2,842 lines) gains three mode lines and one background job
  line. `panelProvider.ts` and `panelView.ts` gain wiring only. New JSON types go into `ServerJsonContext.cs`.
- Documents: dated sections in `module_server.md`, `module_extension.md`, `module_tests.md` and `architecture.md`;
  `README.md` (backup, restore by hand); `.agents/PROJECT.md` (the modes); `POST_DEPLOY.md` (one check); help in
  five languages; the row in `todo/README.md` in the commit that adds this file.

### D19. A manifest is untrusted input

- One validator, used by the restore, the prune, the incremental reference check and `--adopt-series`.
- A path must be relative, with `/` between its parts, with no empty part, no `.` or `..`, no drive, no root and
  no NUL, and its first part must be an entry of the inventory with `backup` set.
- An `in` must match the id pattern of a dated folder.
- The resolved source must be under `<home>/<in>/data` and the resolved destination under the target folder, by
  real path (`RealPath.ResolveBelow`). A symlink or a reparse point on the way is refused.
- One bad entry refuses the whole operation (`bad-manifest`) before anything is written or deleted.

## 4. Growth

| What grows | Size at today's volumes | Who retires it | When interrupted |
|---|---|---|---|
| The backup home | about 113 MB once, plus about 24 MB a day compressed (72 MB plain): about 280 MB (620 MB plain) at 7 restore points | D12, after each complete backup, over every folder | a `.partial` folder is removed by the next run; a prune that stopped is finished by the next one |
| The ledgers, copied whole when they grew | `usage.jsonl` 6.3 MB today, about 30 MB in a year: 2.5 minutes of each backup at 0.2 MB/s | not solved here; a follow-up may copy tails | — |
| `<data>/backup/staging/` | up to 64 MB plus the compressed copy, during a run | the supervisor at the end | the next run empties it first |
| `<data>/backup/manifests/`, `holds/` | one file of about 0.6 MB per folder in the home | removed with their folder | rebuilt from the home |
| Processes | one supervisor and one worker per data folder | the lease; the three limits | the kernel frees the lease; a late worker stops on its run id |

## 5. Boundaries

| Item | Which plan builds it | The other plan's part |
|---|---|---|
| A fast start on a slow data folder: the writes before the transport (`Program.cs:2257-2317`) | not this plan; a follow-up of [the idle-server plan](PLAN_an_idle_server_is_idle_and_starts_at_once.md) | this plan adds nothing before the transport |
| One more background job after `Ready` | this plan, E2.S1 | the idle-server plan's start path is not changed |
| A named folder that is never created | this plan, for the backup folder (D3) | [the named-root plan](PLAN_a_named_root_that_goes_away_while_serving.md) keeps the data folder; `backup/` inside it is one more creation site for its census |
| The online backup of `coai.db` | this plan moves it into one shared unit, E1.S2 | `--backfill-authors` keeps its stricter "the source was quiet" check and calls the shared unit |

Order: this plan can go first. The same rows are written into the two other plans in the commit that adds this
file. Disjoint: the round engine, the consultant, the chat.

## 6. Stories and tasks

Every story starts with its failing test. An `_E<n>` file is split off only if this file passes 45 KB.

### E1 — the server makes one verified backup

**E1.S1 — the settings and the due rule**
- T1. Tests, RED: the table of D4 (04:59 and 05:01, a missing state, the 12-hour edge, the hour after a failure, a
  clock set back, the day a clock change happens).
- T2. `BackupSettings` from the layered settings: folder, schedule (unknown word = `daily`, and said), speed cap,
  the overlap rule on the spelled paths. It never asks the disk.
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
- T3. The writer list of D9 finished for every entry of the set, written in `module_server.md`.
- T4. The copy: size, mtime and ctime before and after; a streamed read with shared access; the hash; the write;
  the read-back; three tries; the speed cap; a seam for the destination, in the manner of `BackfillSeams`.
- T5. Tests: a changed byte in the destination gives a retry, then `verify-failed`; a ledger that grows while
  read; **a rewrite in place of the same size during the read is read again**; a file that never settles is not
  stored and keeps the last backup's bytes.
- dod: no file is counted as copied without an equal read-back hash and an unchanged stat.

**E1.S4 — the run: supervisor, lease, folder, mark, state** (cornerstone)
- T1. The supervisor and the worker, the run id, the lease with its three tries, exit 75 for a second run.
- T2. The folder rules of D3: overlap, missing, not writable, `other-installation`, `home-vanished` (no marker;
  another volume). A run without the series flag creates nothing in the folder.
- T3. `--start-new-series`, `--allow-same-volume` and `--adopt-series`, with the volume record.
- T4. `.partial`, `manifest.json`, `complete.json` last, the rename; the sweep of `.partial` folders.
- T5. `state.json` and the beat; the three limits, enforced by the supervisor.
- T6. Tests: a run killed after each step leaves no restore point and the next run completes; **a worker call
  that never returns** ends `stalled` inside the limit, the lease is free, and the next run completes; a late
  worker with an old run id writes nothing; a scheduled run on an empty folder (a drive not mounted) ends
  `home-vanished` and the folder stays empty.
- dod: a restore point exists only with `complete.json`; no blocked call holds the lease past its limit; no home
  is made without a press.

**E1.S5 — incremental and retention**
- T1. The manifest difference as a pure function with table tests.
- T2. The local manifest copies, the `holds` files and the check against the home.
- T3. The prune of D12 over every folder that is not kept.
- T4. Test: 8 runs with changes give 7 restore points, and every one restores exactly.
- T5. Test: 30 runs with files added, changed and deleted. After each prune the files in the home are exactly
  those the kept manifests name; the bytes of an expired point go when their last reference goes; no folder without
  a reference is left.
- dod: the storage is bounded by the 7 kept manifests; no kept restore point loses a file.

**E1.S6 — the modes**
- T1. The modes and flags of D13 in the mode table, the JSON types, the exit codes, never 64.
- T2. `--backup --detach`: the 5-second wait; the tests of started, lease held, and a child that fails at once.
- T3. `--backup-status` with the lease probe: a `running` record with a free lease reads `interrupted`.
- T4. `--features` lists `dataBackup`; `.agents/PROJECT.md` lists the modes.
- T5. `ABackupCliScenarioTests` on the real binary (section 8), the two series flags included.
- dod: the real binary starts a series, makes the first backup and reads it back, before the `mcp-v*` release.

### E2 — the schedule, and the start stays fast

**E2.S1 — the scheduler and the detached run**
- T1. `BackupSchedule.RunInBackground`: waits for `Ready`, the delay, the due check, the lease probe, the launch
  of `--backup --if-due` through `DetachedLauncher`, then every 30 minutes; ends with serving. It never passes a
  series flag.
- T2. Test: a `running` record left by a dead process does not stop the next due run.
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

**E3.S1 — `--backup-restore`** (security)
- T1. The validator of D19 with table tests; the prune and the reference check call it.
- T2. `--list`; the restore into an empty folder with every hash checked; the refusal of a folder that is not
  empty; `--verify-only`.
- T3. Scenario: back up, restore, open the database, compare every file's hash; a damaged file in the home is named.
- T4. Hostile manifests: `..`, an absolute path, a drive, a bad `in`, a symlink in the home that leaves it. Each
  is refused, and nothing is written or deleted outside the two roots.
- dod: a restore either checks every file or fails naming one; no manifest moves a byte outside its roots.

**E3.S2 — the procedure by hand**
- T1. `README.md`, the help text and the two scripts.
- T2. Test: a series with a file added, one changed and one deleted; the script's result and the command's
  result are the same set of files, hash by hash, and the deleted file is in neither.
- dod: the written steps give exactly the files of the chosen manifest.

### E4 — the person sets it and sees it

**E4.S1 — the settings**
- T1. `package.json`: the two settings with their descriptions.
- T2. `PATH_SETTINGS`, `ALWAYS_PER_SIDE`, `NEVER_TRANSFERRED`; the census tests.
- T3. The wire: this side's folder and the schedule into the settings file; a golden for "nothing set".
- dod: a folder saved in a WSL window is not read in a Windows window.

**E4.S2 — the Backup block**
- T1. `backupView.ts`, pure: every state of D15 as a table test, `interrupted` and the two series states included.
- T2. The host: `--backup-status` through `serverRun` (`roundsDbRead.ts:329`), re-read every 5 s while a run is live.
- T3. Tests that RUN the page: the schedule select posts; a failed state draws its cure; an old binary disables the
  buttons. For each, say what it would see if the behaviour were deleted.
- dod: the page shows the last time, the result and the size from a real status answer.

**E4.S3 — the commands**
- T1. `coai.backupNow`, `coai.changeBackupDirectory`, `coai.restoreBackup` in `shell/ids.ts`, `package.json` and
  the legacy module. `entryPurity.test.ts` and `entry-firewall.mjs` stay green.
- T2. "Choose…": the overlap refusal as a pure rule with its test; then `--start-new-series`; the second press for
  the same volume; the two series buttons call their flags.
- T3. "Back up now" shows what `--backup --detach` answered.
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
3. E1.S1 to S6, then E2, then E3. Each epic's code goes through `review_code` with its scope.
4. The server is released (`mcp-v*`) with E1 to E3: the series flags and the restore are in it.
5. E4, then the extension release (`extension-v*`). In between, an older extension writes no backup keys, and a
   new extension with an older server shows the "too old" line.
6. The owner's move (D17, steps 1 and 2) can be done today.

## 8. Test plan

The tests are listed with their stories (section 6). By kind:

- Unit, server: the due table; the home path; the overlap rule; the manifest difference; the prune; the validator;
  the folder rules; the set against the inventory.
- Scenario, server, on the real binary where the order of a process is the claim: E1.S4.T6, E1.S5.T4 and T5,
  E1.S6.T2 and T5, E3.S1.T3 and T4, E3.S2.T2.
- The simulated folders: **missing** (exit 74, `folder-missing`, one notice, the root still absent on disk);
  **not mounted** (an empty root: `home-vanished`, nothing written); **slow** (`COAI_BACKUP_MAX_KBPS`: the state
  shows the run, a second run exits 75, a kill leaves only a `.partial` folder, the status reads `interrupted`,
  the next run completes); **never returns** (the destination seam blocks: `stalled`, the lease free).
- **The hash failure**: the seam changes one byte after the write; three tries; `verify-failed` names the path; no
  `complete.json`; the earlier restore point still restores; one notice. RED proof: with the read-back removed, the
  damaged backup is marked complete.
- **The start budget**: E2.S2, both cases, with its RED proof.
- Extension: unit (the view table, the wire, the per-side reader, the overlap and delete rules, the census tests);
  the page is run, not read (`.agents/PROJECT.md`); host (the three commands, the measure launch).

Every new suite gets a dated section in `research/module_tests.md`, with what it does not prove: a real NAS, a
cache that answers the read-back, a run of hours, a worker the kernel will not end.

## 9. Risks

- **A worker blocked in the kernel may not die at once.** The supervisor does not wait for it; the run id stops it
  later (D5). On Linux such a process can stay until the mount answers.
- **The volume check differs per platform** (WSL drvfs and 9p, SMB, a mapped drive). E1.S4.T3 records what each
  one reports, and the check compares only what that platform gives.
- **The database and the files are from two moments.** Seconds apart, in the direction the server repairs (D8).
- **The gzip ratio is an assumption.** E1.S2 measures it. Under 2 to 1 the database is stored plain.
- **The detached road on Windows** is recorded as "not measured" in `DetachedLauncher`. E2.S1.T3 measures it.
- **A prune that deletes too much** is the worst bug here. It deletes by reference only, after a complete backup,
  never in the newest 7, and only validated paths. E1.S5.T4 and T5 restore every kept point after a prune.
- **A data folder that is itself on a share** makes the lease as reliable as that share's locks.

## 10. Questions for the owner

1. The default: is the schedule `daily` (the first check after 05:00 local time) as soon as a series is started,
   with no operating-system task, so that a backup happens only while coai-mcp or the extension is started or
   running? Draft: **yes**.
2. `keys/` (the claude key pool) and `servers/` (Team-server sign-ins) are never in a backup, so after a reinstall
   they are entered again. Draft: **yes, never on the share**.
3. Keep 7 restore points, as a constant and not a setting; backups are incremental folders, restored by the
   command or by the script. Draft: **7, no setting until someone needs another number**.
4. Store the database compressed (`coai.db.gz`): several times less to send over the slow NAS, and one more step in
   a restore by hand. Draft: **yes, when E1.S2 measures 2 to 1 or better**.

## 11. Definition of Done

- [ ] With the data on the local disk and a series started on V:, the first start after 05:00 makes a backup that
      the page shows as complete, with its time, its files and its size. The live check is in `POST_DEPLOY.md`.
- [ ] `initialize` and the extension's menu are inside their limits with a backup due and the folder missing or slow.
- [ ] Every copied file has an equal read-back SHA-256 and an unchanged stat; a file that fails fails the backup.
- [ ] A killed, failed or blocked run leaves no restore point and frees the lease inside its limit.
- [ ] No run without a person's press makes a home; a drive that is not mounted is `home-vanished`.
- [ ] Two windows and two sides starting together make one backup per data folder; a dead `running` record blocks
      nothing.
- [ ] A failed backup writes one notice with its cure; a success, a skip and a held lease write none.
- [ ] "Back up now" reports a failure of the first seconds. A restore checks every file and takes exactly the
      files of its manifest; the script by hand gives the same files.
- [ ] A hostile manifest writes and deletes nothing outside its roots.
- [ ] After a prune the home holds exactly what the 7 kept manifests name.
- [ ] After a move from the NAS, one press points the backup at the old drive, and the old data is not touched.
- [ ] No key and no sign-in is in any backup. The backup folder never overlaps the data folder.
- [ ] The modes are in `.agents/PROJECT.md`; the module documents, `README.md` and the help in five languages say
      what runs. `plan-lifecycle.mjs` is clean; the plan is promoted in the last task.

## Changes

- 2026-12-11 plan gate round 1: 11 findings accepted, before the first approval. 0 and 8: the prune covers every
  folder that is not kept and removes a folder with its manifest when no kept manifest names it (D12, E1.S5.T5).
  1: a restore by hand copies exactly the files of the chosen manifest, by a script (D16, E3.S2). 2: a manifest is
  untrusted; one validator and real-path confinement (D19, E3.S1). 3: a home is made only by a press, with a volume
  record (D3). 4: a supervisor enforces the limits and kills a blocked worker (D5). 5: size, mtime and ctime around
  the read; an unsettled file is not stored; the writers are listed (D9). 6: the lease probe decides, not the
  `running` record (D5, D13). 7: `--start-new-series` and `--adopt-series` (D3, D13, E1.S4, E1.S6). 9: `--detach`
  waits up to 5 s and reports a failure (D13, D15). 10: the backup folder may not overlap the data folder (D3).

## Epics

Cornerstones: 3 of 17 — E1.S3, E1.S4, E2.S2.

### E1 — the server makes one verified backup (MVP)

- Goal: `coai-mcp --backup` makes a complete, verified, incremental backup, and nothing else can pass for one.
- Scope: a new `src_mcp/src/Server/Backup/` folder, the shared snapshot unit taken from `BackfillBackup.cs`,
  `Program.cs` (mode lines only), `FeaturesMode.cs`, `ServerJsonContext.cs`, `shared/data-inventory.json`, the tests.
- Depends on: nothing.
- doneWhen:
  - the real binary starts a series, backs up a seeded folder with a live writer, and a second run copies only
    what changed;
  - the hash failure, the missing folder, the drive not mounted, the killed run and the call that never returns
    leave no restore point and a free lease;
  - after 30 runs the home holds exactly what the 7 kept manifests name, and all 7 restore;
  - the measurements of E1.S2.T1 are in `module_server.md`.

### E2 — the schedule, and the start stays fast (MVP)

- Goal: a due backup starts by itself after a start, detached, and the start is not slower.
- Scope: a scheduler unit in `src_mcp/src/Server/Backup/`, `Program.cs` (one background job line),
  `ServerNoticeCodes.cs`, the start tests.
- Depends on: E1.
- doneWhen:
  - both start-budget tests are green on Windows and Linux, with their RED proof recorded;
  - a detached run of 10 minutes outlives its session on WSL and on Windows, measured;
  - a dead `running` record does not stop the next due run; three failed attempts in one day give one notice.

### E3 — restore

- Goal: a restore point comes back as a data folder, every file checked, from a manifest that is not trusted.
- Scope: `--backup-restore` and the validator in `src_mcp/src/Server/Backup/`, `README.md`, the scripts, the help.
- Depends on: E1.
- doneWhen:
  - a restore of every kept point equals its manifest, hash by hash;
  - the script by hand gives the same files, a deletion included;
  - every hostile manifest is refused with nothing written outside the roots.

### E4 — the person sets it and sees it

- Goal: the two settings, the Backup block, the three commands, and the offer after a move.
- Scope: `src_vs_code/package.json`, `pathSettings.ts`, `settingsShape.ts`, `configTransfer.ts`, a new
  `backupView.ts` and its host module, `dataCommands.ts`, `dataMove.ts`, `shell/ids.ts`,
  `shell/modules/install/flow.ts`, `help*.ts`, the extension's tests and documents.
- Depends on: E1.S6 for the status, the flags and the feature; E3.S1 for the restore command.
- doneWhen:
  - the first line of the Definition of Done holds on the owner's machine;
  - the page tests run the page;
  - the measured start is inside its limits with a backup due.
