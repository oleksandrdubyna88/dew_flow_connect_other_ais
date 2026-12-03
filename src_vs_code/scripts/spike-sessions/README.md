# Spike driver: sessions through the creds MCP (epoch 4 E2, story s1)

Outside the product: `scripts/**` is not in the VSIX and no bundle reads this folder (a test holds both). Owner steps: [RUNBOOK.md](RUNBOOK.md).

| File | What it is |
|---|---|
| `start.mjs` | The one command. Copies the driver to a run folder under `out/`, opens one editor window with it as a development extension, waits for the draft. |
| `ext/` | The thin development extension (`package.json`, `extension.cjs`). It does nothing without the `config.json` that `start.mjs` writes. |
| `driver.mjs` | The measures S1 to S4. The editor and the person are seams, so the unit tests run it with a fake creds MCP. |
| `mcpStdio.mjs` | A small stdio client of the creds MCP, with the safety measures of the product client: an executable with an argument list (no shell), only the names of `ENV_NAMES` from the environment, a private working folder, a deadline for every call (30 s; 5 min for a call that can open a dialog), and the process tree ended at the end. |
| `results.mjs` | Writes the results draft and its closing table "the product may rely on". |

Its own tests: `src/test/spikeDriver.test.mjs` (the fake creds MCP is `src/test/fakeCredsMcp.mjs`). Run: `node scripts/run-tests.mjs src/test/spikeDriver.test.mjs` in `src_vs_code`.

## What it measures

- S1: the binary (found in the VS Code storage folders, or `--creds-mcp`), `--version`, `initialize`, `tools/list`, and the host kind.
- S4: for `creds_folders`, `creds_list`, `creds_create`, `creds_open_terminal`, `creds_run` and `creds_exec`: the time of each call and whether the person saw a dialog;
  whether creds answers a second call while a first call waits for the person; optional: how long creds waits (the driver stops at 6 minutes).
- S2: `onDidCloseTerminal` for three cases (the tmux session ends, the ssh connection is cut, the person closes the terminal): the terminal name, `exitStatus.code`, `exitStatus.reason`.
- S3: a PNG of about 2 KiB and one of about 48 KiB (both under 100 KiB) are written on the host through `creds_exec`; the sha256 of the host file is compared with the local one.

## The fixed lines (the only command text of the driver)

- the terminal entry it creates when the folder has none: `tmux new-session -A -s coai-spike`
- the dialog probe: `echo coai-spike-dialog`
- the PNG: `printf %s '<base64 of the PNG>' | base64 -d > /tmp/coai-spike-<8 hex>.png && sha256sum /tmp/coai-spike-<8 hex>.png && rm -f /tmp/coai-spike-<8 hex>.png`

The driver holds no credential. It calls only `creds_folders`, `creds_list`, `creds_create`, `creds_open_terminal`, `creds_run` and `creds_exec`.
A call that creds refuses is written with its `error` and `hint` as creds wrote them. No other answer body is written: only counts, entry names, durations and hashes.

## Known limits

- A PNG of 48 KiB is 64 KiB of base64 in one command line. A host shell may refuse a longer argument (about 128 KiB); the result then says so.
- Whether the `~.` escape works in a creds terminal is part of what the run finds out.
- The dialog test needs an entry with the consent setting "every time"; without a dialog the second-call question is written as "could not be measured".
