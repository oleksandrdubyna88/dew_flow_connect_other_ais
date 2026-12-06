# Results — E3 s1 t1: which road loads a local mod beside agent-models

> Measured 2026-12-03 on WSL (Linux). Input under test: the Claude Code CLI on the machine (version 2.1.335, history only: it gates
> nothing) and the marketplace `dew-flow-mods`, branch `release`, commit `a11debee2a6c1a0840a5f3c64b61d5cc6dd19c27`
> (agent-models 1.16.0). Stand-in mod: a folder `coai-band` with `.claude-plugin/plugin.json` (version 0.0.1), `hooks/hooks.json`
> and `hooks/register.tsx` (an empty band above the prompt). The vendor validator accepts it.
> Native Windows was not run.

## Set-up (d1)

- Every run: `env -i HOME=<run>/home CLAUDE_CONFIG_DIR=<run>/cfg PATH=<short path> AGENT_MODELS_MOD=off GIT_TERMINAL_PROMPT=0`, in a scratch
  project folder. Six run folders (`A1`, `A2`, `B1`, `B2`, `B3`, `B4`), all outside the repository. No sign-in file exists in them.
- Only the commands `claude plugin marketplace add|list`, `claude plugin install|list|validate` ran. No model call. No `-p` run, no
  session.
- The real `~/.claude` and `~/.claude.json` were not read and not written by any run. One thing outside the scratch runs: `claude --version`
  ran once in the normal shell, before the runs (it prints the version and exits).

## Road A: a plugin entry made by the vendor commands (d2)

Commands (each with `--json`, exit 0 each time):

1. `claude plugin marketplace add <path of a local marketplace folder>` (a folder with `.claude-plugin/marketplace.json`, name
   `coai-local`, one entry `coai-band` with `source: ./plugins/coai-band`)
2. `claude plugin install coai-band@coai-local`

What the files hold after (user scope):

- `settings.json`: `enabledPlugins["coai-band@coai-local"] = true` and `extraKnownMarketplaces["coai-local"] = {source: {source: "directory", path: <folder>}}`.
- `plugins/known_marketplaces.json` and `plugins/installed_plugins.json`: one entry each. The install **copies** the mod into
  `plugins/cache/coai-local/coai-band/<version>/` and `installPath` points there.
- `claude plugin list --json`: `coai-band@coai-local`, `scope: user`, `enabled: true`.

## Road B: the folder in `env.CLAUDE_CODE_PLUGIN_DIRS` of `settings.json` (d2)

Change: `settings.json` gets `{"env": {"CLAUDE_CODE_PLUGIN_DIRS": "<absolute folder of the mod>"}}`. No command.

- `claude plugin list --json`: `coai-band@inline`, `scope: session`, `enabled: true`, `installPath` = the folder itself (no copy).
- Two entries are separated by `:` on Linux (B3: both listed). With `;` on Linux the value is read as ONE path (`inline[0]`,
  nothing loaded): the delimiter is the one of the platform.
- A path with a space works (B4). A relative path loads nothing (B4). A missing folder gives a broken entry `inline[0]`, exit 0 (B4):
  the installer must write only an absolute path of a folder that exists.
- A value in the process environment is **replaced**, not merged, by the value in the settings `env` block (B4: process value
  `other-mod`, settings value `coai-band`, only `coai-band` listed).

## Both install orders (d3)

| Run | Order | Road | Registered after the second install |
|---|---|---|---|
| A1 | agent-models (marketplace) first, then coai | A | both: `agent-models@dew-flow-mods`, `coai-band@coai-local` (all `enabled`) |
| A2 | coai first, then agent-models | A | both |
| B1 | coai (variable) first, then agent-models (marketplace) | B | both: `coai-band@inline`, `agent-models@dew-flow-mods`. The vendor install rewrote `settings.json` and kept the `env` block with the same value and the same place (first key) |
| B2 | agent-models first, then coai (variable, written with `jq`) | B | both. The keys that the vendor commands wrote stayed as they were |
| B3 | two folders already in the variable, `:` delimiter | B | both folders listed |

What this proves, and what it does not: `claude plugin list` shows what the engine registers. It does not show that a session loads
the hooks module of the mod. That is the task of the real session of s1 t2 and of s4 t1.

## Chosen road: B, the variable (d4)

Both roads keep both mods in both orders, so the stop rule of SPEC section E does not apply and s3 is built.
Reason for B:

1. The installer has to change one value in one JSON file. Road A needs the `claude` program at install time (on the `PATH` of the
   installer, started as a child), writes four places that the vendor owns (two internal JSON files, two keys in `settings.json`)
   and copies the mod into the engine cache. An upgrade of our folder would then change nothing until `plugin update` runs, and the
   transaction of SPEC E (folder plus registration) would have to cover files that the engine rewrites.
2. Road B loads the folder itself. An upgrade is the folder swap of SPEC E; the registration (the value) stays the same string.
3. Road B matches SPEC E step 5 and task s3 t1 d5 (append with the delimiter of the platform, keep the entries that were there).

Open points for s3 that this measure found: write an absolute path only; the delimiter is `:` on Linux and `;` on Windows (Windows
not measured here); a value set in the process environment is replaced by the settings value, so a person who uses the process
variable loses it for sessions that read this settings file (the installer must say so, or refuse when the value is set in the
environment of the installer); keep every other key of `settings.json`.
