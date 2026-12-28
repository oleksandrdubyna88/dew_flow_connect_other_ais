# The agy coder copies the sign-in file that agy writes now

> Status: **plan only, 2026-12-25 — a side finding of the fix that passes the SSH names to agy** (`research/module_runners.md`, row `AntigravityEnvironment`). Nothing here is built or measured yet.

## The finding

The agy CODER runs in a systemd unit that sets its own environment (`AgyCoderUnit.Environment`) and gets a COPY of
the person's sign-in: the file `~/.gemini/antigravity-cli/antigravity-oauth-token` (`AgyCoderUnit.SignInRelative`,
`BoundaryUnit.CopyVendorSignInFiles`). On two Linux machines with agy 1.6.4 (2026-12-25) the person's sign-in lives in
`antigravity-oauth-token-unified`; the old file is gone or kept as `.bak`. The coder therefore starts with no
sign-in, and its unit has no SSH name either, so agy would also look in the keyring.

## What a fix has to settle

1. Which file or files agy 1.6 reads, measured with a copy in an empty home (not guessed from the names).
2. Whether the unit then needs `AGY_CLI_FORCE_FILE_TOKEN_STORAGE` or the SSH names, measured the same way.
3. The preflight (`AgyCoderPreflight`) checks the same file the copy writes, and the hidden real files
   (`BoundaryUnit.SignInHidden`) include the new name.
