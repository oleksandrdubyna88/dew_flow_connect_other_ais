# PLAN — a WSL interop program that hits its ceiling is ended on the Windows side too

> Status: **plan only, nothing implemented yet, 2026-12-12.** Scope: `src_vs_code/src/wslNetwork.ts` (`interop`), `src_vs_code/src/processLauncher.ts` (`endTree`).
> Found by a review thread of PR #1105 (a side finding, kept as a todo: the owner's rule is that side findings become todos, not builds).

## The symptom

From a WSL distro the extension starts Windows programs through the interop stub (`interop` in `wslNetwork.ts`: `powershell.exe`, `netsh.exe`, `wsl.exe`). When one hits
its ceiling, `interop` calls `terminate()` on the launcher's handle. In WSL that is the POSIX road (`process.platform` is `linux`): SIGTERM and SIGKILL to the process group
of the **Linux-side stub**, and a walk of the Linux process tree. `taskkill` runs only where `process.platform` is `win32`. So the stub and its group end, the call answers
`''`, and a Windows program that survives its stub — and the Windows processes it started — keep running. Nothing reports it.

## What is not known yet

- Whether the Windows program dies with its stub (WSL's interop relays the stub's end to the Windows process in some cases and not in others; not measured).
- Which of the three programs can start children that outlive it.

## Build order

1. **Measure**: start a Windows program that ignores the end of its stub (a `powershell.exe` waiting on `Start-Sleep`), end the stub, and read the Windows process list.
2. If it survives: after the Linux-side kill, ask Windows for the tree — `taskkill.exe /f /t /pid <WinPid>` through the same launcher, by absolute path, with the Windows pid the
   program prints for itself — and report a failure of it in `Termination` the way the win32 road does.
3. A test with a fake `taskkill.exe` stub through the `EndOps` seam (the real thing cannot run in CI).
