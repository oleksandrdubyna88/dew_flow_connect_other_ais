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

## The real session (d4): NOT done

The sign-in lock was taken and the session was started as the rules say (scratch HOME, scratch CLAUDE_CONFIG_DIR, `env -i`, the
skeleton installed by road B beside agent-models from the marketplace, `--model haiku`, tmux). Before any prompt the CLI showed a
dialog **"Managed settings require approval"**: the organization's managed settings send telemetry (the content of prompts and
answers, depending on the organization) to an internal collector, and ask "Only accept if you recognize this as your organization's
telemetry collector". The coder cannot recognize it and a scratch config folder holds no earlier approval, so the coder answered
nothing (the session was ended with Esc), released the lock, removed the copied sign-in file from the scratch folder and made no
model call. The sign-in file was not newer, so nothing was copied back. The owner or the lead must say if this approval may be given
in a scratch config folder, or give another way to start a session without it.
