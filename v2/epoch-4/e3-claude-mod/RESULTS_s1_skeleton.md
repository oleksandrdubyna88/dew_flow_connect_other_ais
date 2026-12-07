# Results — E3 s1 t2: the mod skeleton

> 2026-12-03, WSL (Linux). Code at the commit of this file. Native Windows was not run.

## What was built (d1 to d3)

- `mods/coai-band`: `.claude-plugin/plugin.json`, `hooks/hooks.json`, `hooks/register.tsx` (one dim line `coai band (skeleton)` above the
  prompt, and what the rest of the chain draws stays under it), `tests/band.test.tsx` (2 tests), `tsconfig.json`, `package.json`,
  `package-lock.json`, `scripts/claude-bin.mjs`. The structure is that of `dew_flow_mods · plugins/agent-models`. The line of the
  skeleton is a deviation from "an empty band": without a visible mark a real session cannot show that the mod is loaded. Story s2
  replaces it.
- The vendor validator: `npm run validate` (= `claude plugin validate --strict .`, run by the pinned CLI in an empty HOME) passes with no
  warning. The plain run of the validator with `--profile directory` would report `ICON_MISSING`; that is a rule of the public catalog
  and the mod is not submitted there.
- The tests: `npm run test:mod` (= `claude plugin test .`; not named `test`, because a repository test refuses a job that runs `npm test` without `fetch-tags`), 2 pass, 0 fail. The first test was seen red when the line text was changed.
- One CI job `mod · coai band · validate · test` (`.github/workflows/ci.yml`, job `band-mod`) on Linux: `npm ci --ignore-scripts`,
  strict validate, tests. It runs when a file under `mods/` changed (a pull request: `git diff HEAD^1 HEAD`, the merge commit against
  its base) and on every push to main and manual run. No sign-in: `scripts/claude-bin.mjs` runs each call with an empty HOME and no
  `ANTHROPIC_*` variable.

## The dependency (d2)

| | |
|---|---|
| Package | `@anthropic-ai/claude-code`, devDependency of `mods/coai-band` only, exact `2.1.335` (the CLI that the road was measured with) |
| Publisher | Anthropic PBC (npm maintainers are Anthropic accounts; `author: Anthropic <support@anthropic.com>`) |
| Last release | 2026-12-02 (this version) |
| Licence | `SEE LICENSE IN README.md`: "© Anthropic PBC. All rights reserved. Use is subject to the Legal Agreements" (code.claude.com legal and compliance). Not redistributed: only the manifest and the hooks are embedded in the server binary; `node_modules` is never shipped |
| Install | `npm ci --ignore-scripts`; the native binary is the optional dependency of the platform, and the lockfile pins its integrity |

The extension (`src_vs_code`) and the server (`src_mcp`) got no new dependency.

## The real session (d4): first attempt, stopped (history; the third attempt below ran)

The sign-in lock was taken and the session was started as the rules say (scratch HOME, scratch CLAUDE_CONFIG_DIR, `env -i`, the
skeleton installed by road B beside agent-models from the marketplace, `--model haiku`, tmux). Before any prompt the CLI showed a
dialog **"Managed settings require approval"**: the organization's managed settings send telemetry (the content of prompts and
answers, depending on the organization) to an internal collector, and ask "Only accept if you recognize this as your organization's
telemetry collector". The coder cannot recognize it and a scratch config folder holds no earlier approval, so the coder answered
nothing (the session was ended with Esc), released the lock, removed the copied sign-in file from the scratch folder and made no
model call. The sign-in file was not newer, so nothing was copied back. The owner or the lead must say if this approval may be given
in a scratch config folder, or give another way to start a session without it.

## The real session (d4): second attempt, 2026-12-05 — NOT done (stopped at the folder-trust dialog)

> WSL (Linux). Native Windows was not run. Code at the commit of this file (build of `dew_flow_connect_other_ais.slnx`, Debug, under the heavy lock: 0 warnings, 0 errors).
> The owner allowed on 2026-12-05 ("yes E3") that the organization dialog "Managed settings require approval" is accepted in a scratch config folder that the coder made.

What was prepared and seen (no model call, no prompt):

- Scratch folders `S1` (agent-models first, coai second) and `S2` (coai first, agent-models second) under `/home/jinx/coai-t3/scratch-e3-real/`, each with its own `home`, `cfg`
  (`CLAUDE_CONFIG_DIR`, mode 700) and `proj`. Scripts: `prep.sh <N> <am-first|coai-first>` (install) and `fixtures.sh <N>` (stand-in data); they are outside the repository.
- agent-models came from its vendor road: `claude plugin marketplace add https://github.com/oleksandrdubyna88/dew_flow_mods.git#release`, then
  `claude plugin install agent-models@dew-flow-mods`, run with `env -i` and the scratch HOME and config folder. coai came from `coai-mcp --setup-clients --only claude --binary <the built binary>`
  (the chosen road B: the mod folder `cfg/mods/coai-band` with the marker `.coai-installed`, `env.CLAUDE_CODE_PLUGIN_DIRS` in `cfg/settings.json`, and
  `pluginConfigs["coai-band"].options.coaiPath`; the same run wrote the MCP entry and the SessionStart hook, as it always does).
- In both orders `claude plugin list --json` shows `agent-models@dew-flow-mods` (user, enabled) and `coai-band@inline` (session, enabled). This is the registration only; it is not
  proof that a session loads the hooks module.
- The shared keys folder of agent-models (the fixed Linux path of its `SHARED_DIR`) is not a home folder on this machine (`/home` holds one user), and the personal keys folder is under the scratch HOME, so the mod can reach no key.
- Stand-in data for the band, written under the scratch HOME (`~/.local/share/coai-mcp`): two phrases (one with two lines and a tab), one consultation record (status `open`) and
  one failure notice. They are test records, not made by a real consultation or a real failure. The reader mode printed all three lists from them
  (`coai-mcp --band-json` with the scratch HOME, no model call).
- The sign-in lock was taken, the sign-in file copied into `S1/cfg` only, and one tmux session started: `claude --model haiku` in `S1/proj`, `env -i`, scratch HOME and config folder.
  Dialogs in order: (1) "Managed settings require approval": accepted with Enter, as the owner allowed; (2) the first-run theme picker: Enter on the default "Auto"; (3) the "Security notes" page: Enter;
  (4) **"Accessing workspace: ... Is this a project you created or one you trust?"** for the empty scratch project folder. The rules say that any other dialog stops the work, so the
  coder pressed Esc, killed the tmux session, copied nothing back (the sign-in file was not newer), removed the copied file and released the lock. No prompt was typed and no model call was made.
  Dialogs (2) and (3) were passed on the coder's judgment: they ask nothing about trust. The lead may judge that this was one step too far.

Open: the lead or the owner must say that "Yes, I trust this folder" may be pressed for a scratch project folder that the coder made (or give the way to pre-set it). Then
sessions S1 and S2 can run at once; everything else is ready. The lead also reported that the scratch sign-in hit its weekly limit (resets 9am Paris); this attempt did not reach a prompt, so it did not meet that limit.
Status of t2 stays `todo`: d4 is not met.

## The real session (d4): third attempt, 2026-12-05 — both sessions ran

> WSL (Linux), Claude Code 2.1.337 (history only), `--model haiku`, tmux 200x50. Native Windows was not run. Code under test: the head of this branch (build under the heavy lock, 0 warnings, 0 errors).
> The owner allowed on 2026-12-05 ("yes E3", then "запускай") that the coder accepts, in a scratch config folder that the coder made and in a scratch project folder that the coder made:
> "Managed settings require approval", the first-run theme picker, the "Security notes" page and "Yes, I trust this folder". The coder did so; no other dialog was accepted.
> The sign-in: the file of the scratch sign-in folder of the runner, copied with `cp -p` into the scratch config folder under the sign-in lock and removed after the session. Not newer after both sessions, so nothing was copied back. The account name is a stand-in (`<account-1>`, `<account-2>`) in every file here.

**What was seen in session S1** (scratch `S1`: agent-models installed first, then coai by `--setup-clients --only claude --binary <built coai-mcp>`; the same folder as in the attempt above):

- The engine's own list of loaded mods (`/plugin`, tab "Installed"): `2 mods active · coai-band, agent-models`. The list: `agent-models` (plugin, dew-flow-mods), `coai-band` (plugin, inline), `coai` (MCP).
- Both bands, in the same session, above the prompt (pane text, account replaced):
```
[ Check the diff first, ][ Short one ]
cons · open · alpha@feat/x · codex gpt-x
Disk is full (stand-in failure)
[ messages ]  [ <account-1> ]  [ login ▾ ]  [ tasks (0) ]  [ last answer ▾ ]  [ wake in 59m ]  [ restart ▾ ]

────────
❯ 
────────
  ⏵⏵ auto mode on (shift+tab to cycle)
```
  The first line is the phrase buttons of coai, the next two lines are the consultation row and the failure row of coai (the failure line is drawn in red; a text capture has no colour), and the line
  with `messages`, the account, `login`, `tasks`, `last answer`, `wake` and `restart` is agent-models.
- The band is the full band of story s2, not the one-line skeleton of s1: story s2 was built before this session could run. The skeleton alone was therefore not seen loaded "before story s2 starts" (the words of d4): that order can no longer be met, and the dod words are not changed.

**The coaiPath proof (security finding E3S-1).** The rows of the band come only from `coai-mcp --band-json`, which the mod starts by the path in its options. In `cfg/settings.json` the path is only at
`pluginConfigs["coai-band"].options.coaiPath` (no other key holds it, and no program of that name is on the PATH of the session: `PATH=/usr/bin:/bin:~/.local/bin:<node>`), and the session drew the stand-in phrases, consultation and failure from the scratch data
folder. With no readable option the band would show the fault line "no coai-mcp path" and no rows. So a real session reads `options.coaiPath`. Not measured: the same session with the option removed (a negative control).

**Stand-ins.** The data of the band (two phrases, one consultation record with status `open`, one failure notice of class `failure`) are files written by `fixtures.sh` into the scratch data folder; they were not made by a real
consultation or a real server failure. The phrase of two lines and a tab shows how the button keeps the original text.

**The phrase press (d4 of s4 t1).** The renderer was switched to fullscreen (`/tui fullscreen`) so that the terminal reports mouse clicks. A mouse click (an SGR mouse report sent by tmux) on the button `Check the diff first,` put the exact text into the prompt box and sent nothing:
[ Check the diff first, ][ Short one ]
cons · open · alpha@feat/x · codex gpt-x
Disk is full (stand-in failure)
[ messages ]  [ <account-1> ]  [ login ▾ ]  [ tasks (0) ]  [ last answer ▾ ]  [ wake in 59m ]  [ restart ▾ ]
                                                                                                                                                      
────────
❯ Check the diff first,
          then run the tests.
  No shortcuts.
────────
  ⏵⏵ auto mode on (shift+tab to cycle)
The box shows the two lines and the tab of the original text. A mistake of the coder followed: it tried to clear the box with Ctrl-U (which clears one line only), typed `/plugin` after the text and pressed Enter, so the half-edited text
`Check the diff first,<newline><tab>then run the test/plugins.` WAS sent as a prompt (haiku, one turn that ran two read-only shell commands in the scratch folder) and was interrupted with Esc. The press itself had been recorded before that. In session S2 the box was emptied with the keys of the line editor and checked before the next step; nothing was sent.
Model turns: S1 about 2 to 3 (the mistaken prompt, interrupted), S2 none.
