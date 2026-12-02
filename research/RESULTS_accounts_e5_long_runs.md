# E5 — the long runs on extensions 2.1.0 and 2.2.0

Plan: `research/PLAN_the_terminal_panel_shows_the_accounts_and_their_usage.md`, epic E5. The build is the released
extension 2.1.0 (tag on `9060cb87`). Before the tag, the owner's VS Code ran VSIX 2.0.904 and then 2.0.905 from the
same code. R12 ran on 2026-12-02 on the released 2.2.0. This file holds what has run.

## R7 — the live sessions are not touched

Before values: 2026-11-26 22:47:54 UTC. After values: 2026-11-27 05:29:50 UTC. In between, the tab ran its 10-minute
round all night.

### WSL distro `Ubuntu`, the default user — PASS

| What | Before | After |
|---|---|---|
| Claude Code processes | 6, all started 2026-11-25 19:20 | the same 6 pids, the same start times |
| `~/.claude/settings.json` sha256 (first 16) | `1ec5c123daf753fa` | `1ec5c123daf753fa` |
| MCP servers in `~/.claude.json` | 3 names | the same 3 names |
| `agy` binary | 280593096 bytes, mtime 2026-11-26 08:42:19 +0100 | the same |

### VM `ai1-dev3` — PASS on processes and files; the sign-in state was not re-read

After values: 2026-11-27 11:00:17 UTC, read through the creds MCP with the owner's consent. Two earlier calls did not
run: the night call timed out with no one to answer, and the call at 05:29 UTC was refused with "Another request
holds this window's dialog place". Neither was worked around. A restart of the owner's PC freed the dialog.

| What | Before (2026-11-26 22:47:54 UTC) | After (2026-11-27 11:00:17 UTC) |
|---|---|---|
| claude/node processes | 14 pids, started from 2026-11-05 to 2026-11-26 | the same 14 pids, the same start times |
| `~/.claude/settings.json` sha256 (first 16) | `4ceed143825dda57` | `4ceed143825dda57` |
| MCP servers in `~/.claude.json` | 3 names | the same 3 names |
| `~/.local/bin/agy` | 280593096 bytes, mtime 2026-11-26 11:36:18 UTC | the same |
| backups in `~/.claude/backups` | 5 | 5 |

A first after-read of `agy` showed 4096 bytes: `command -v agy` found nothing in a non-login ssh shell, so the
read measured the home folder. The read by the full path above is the one that counts.

The logged-in state was not read again. So this row shows that no process was restarted and that the recorded indicators (the settings hash, the MCP names, the `agy` size and time, the backup count) did not change; it does not show by itself that no session was asked to sign in again. The 14 sessions ran on through the whole night, and nobody reported a sign-in prompt.

## R10 — the places that lack `jq`

| Place | `jq` | Package manager | root, or `sudo` with no password |
|---|---|---|---|
| WSL `Ubuntu`, the default user | missing at 05:29 UTC; present since 07:39 UTC (the owner installed it) | `apt-get` | `sudo` asks for a password |
| WSL `Ubuntu`, root | as the default user (the same file system) | `apt-get` | is root |
| VM `ai1-dev3`, the ssh user | present (`/usr/bin/jq`) | `apt-get` | `sudo` asks for a password |

The tab showed the fixed command `sudo apt-get install -y jq` for the Ubuntu rows. The owner ran it on
2026-11-27 at 07:39 UTC. `dpkg` recorded three packages: `jq`, `libjq1` and `libonig5`. Both the default user and
root find `/usr/bin/jq` now. Whether the next round reads the accounts in the tab is not yet recorded. This table
is the input of E6: of the places measured, none lacks `jq` now, and none has `sudo` without a password.

**R10 (f), root of the WSL distro, 2026-11-27 13:2x UTC:** `command -v` finds none of `claude`, `codex` and `agy` for
root, and `/root/.claude` and `/root/.codex` do not exist. The `PATH` of that call was root's login `PATH` in the distro: the
system folders, then the Windows folders WSL appends. A second check, 2026-11-27 21:1x UTC, looked by full path: `/root/.local/bin`
does not exist; none of `claude`, `codex` and `agy` is in `/usr/local/bin`, `/usr/bin` or `/root/.npm-global/bin`; and
`/root/.gemini` does not exist either. So root is a place with no AI tool: E6 would install nothing
there. With the rows above, E6 would install on no measured place of the owner.

## R12 — two windows — PASS, 2026-12-02

The owner's night word of 2026-11-26 was "R12 not by hand", so R12 did not run then. It ran by hand on 2026-12-02
from 18:40 to 21:25 UTC, on the released extension 2.2.0. E6 is parked (entry 6.1), so there is no E6 build to run it on
(entry 5.2).

**Setup.** Two VS Code windows: A held `Creds: <host> / <session>` terminals to all six hosts of the two VMs, and B held
`ai2-dev2` and `ai2-root`. The test host was `ai2-dev2`, the one host open in both windows. A third window held
only WSL terminals, so its tab read no ssh host. The logins were counted in each VM's sshd journal (`Accepted publickey
for <user>`). They were read as `root` through the creds MCP, one call for each read, and those calls are left out of
the counts below. The refusal, stop and withdrawal records were read from the extension's `terminal-hosts` folder on the owner's PC.

**Noise that is not the tab.**
- A `root` login of exactly 62 s, every 5 to 9 minutes, on both VMs, all evening. It ran before the first press and
  kept the same cadence through every step.
- At 20:29:41–49 UTC, logins as `root`, `dev2` and `dev3` opened on both VMs within 8 s and stayed open. A tab read
  closes within 5 to 10 s and asks one host at a time. So this was terminals that reconnected, not a read.

A round of the tab is easy to tell apart: short sessions, one host after another, about every 10.5 minutes.

| Step | Press | Record | Logins of the tested host after the press | Windows show | Result |
|---|---|---|---|---|---|
| (a) | B: Refresh now; while B's round still ran (B showed "reading …"; its read of `ai2-dev2` had ended 13 s before), A: *Not this host* on `ai2-dev2` | refusal 18:50:13 | 0 (B had read `ai2-dev2` at 18:49:47–18:50:00, before the press); the next rounds, at 18:59–19:00, read `dev3` and `root` only | — | PASS for the refusal after the read; the refusal of a host in flight was not caught (finding 6) |
| (a′) | A: *Not this host* on `ai1-dev2`, by mistake | refusal 18:49:38 | 0 on `ai1-dev2` up to 19:05 | — | PASS (an extra case) |
| (b) | A: *Not this host* on `ai2-dev2`, A closed at once; B: a terminal to a new host (`ai2-dev3`) | refusal 19:08:30 | 0 from 19:08:30 to 20:12; B's rounds (19:10, 19:20, 19:31, 19:41, 19:52, 20:03) read `dev3` and `root` only | both: "not allowed: your answer for this host is 'Not this host'"; a new window opened later showed it too | PASS |
| (c) | A: *Stop the round*, A closed at once; B left open | stop 20:15:44 | 0 tab reads on any host of either VM up to 20:46 | both: *Start the round*, "no round has run yet" | PASS |
| (d) | *Start the round*; A: *Withdraw the permission*, A closed at once; B: the chat button of a `Creds:` terminal | withdrawal 20:49:11 | 0 on any host of either VM up to 21:21; the round before the press ended at 20:49:09 | B, after a reload: withdrawn | PASS |

**What the run found besides the gate.** Each finding is in the follow-up plan
`todo/PLAN_accounts_tab_follow_ups_after_r12.md`:
1. Window B's page did not change when A started the round or withdrew the permission. It showed "Reading is allowed" and
   *Start the round* until a reload. The reads followed the shared records, so no login came of it.
2. The withdrawal wrote two marker files, `withdrawn-3.json` and `withdrawn-4.json`, 3 ms apart.
3. The tab reads only `Creds: <host> / <session>` terminals. The owner first opened SSH Connect terminals
   (`Creds SSH: <folder> / <entry>`), and the tab showed no ssh host at all.
4. Antigravity 1.5.22's quota was "not read: the quota command … ended with an error" on `ai1-dev2`, `ai1-dev3` and
   `ai2-root`, and read on `ai2-dev2`.
5. In WSL, the default user's Codex row showed "account not known" with plan `prolite`.
6. Step (a) did not catch the race in flight: B had read the tested host 13 s before the press. The race itself is
   covered by the automated tests on fakes.
