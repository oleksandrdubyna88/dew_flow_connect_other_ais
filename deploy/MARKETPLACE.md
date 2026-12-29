# The extension on the VS Code Marketplace

A pushed tag `extension-v*` releases the extension. Release-please makes the tag; nobody makes one by hand. The work is done by
three jobs of [`release.yml`](../.github/workflows/release.yml), after every test suite has passed:

1. `extension` tests the extension and packages one `.vsix`.
2. `extension-marketplace` publishes that file. It then downloads the version from the Marketplace and compares the bytes.
3. `extension-release` attaches the same file to the GitHub release and makes it public.

If a job fails, the ones after it do not run, and the GitHub release stays a draft.

## The dry run

```bash
gh workflow run release.yml --ref main -f target=extension
```

It runs every suite, builds the package and checks the credential. It publishes nothing. Do it on `main` before a release when the
credential, `@vscode/vsce` or a private package has changed.

- On `main` only: from another branch, the dispatch builds the package and stops there.
- Never on a tag. GitHub then uses the workflow file of that tag, and an old file (up to `extension-v3.0.0`) can publish on a dispatch.

## The switch

The variable `MARKETPLACE_AUTH` of the GitHub environment `marketplace` chooses the credential:

| Value | How the package is published |
|---|---|
| not set, or `pat` | With the stored token, the secret `VSCE_PAT`. |
| `oidc` | With trusted publishing: no stored token. |
| `manual` | Not by the job. You have uploaded this run's package by hand; the job only compares it. A dry run is red: it has nothing to check. |
| anything else | The job is red. |

## Trusted publishing

vsce exchanges the job's GitHub token for a Marketplace credential that lives for minutes. The Marketplace accepts it because the
publisher `remsoftdev` has a policy for this repository
(<https://marketplace.visualstudio.com/manage/publishers/remsoftdev>, *Trusted Publishing*):

| Field | Value |
|---|---|
| Policy name | `connect-other-ais release` |
| Repository owner | `oleksandrdubyna88` (#71817001) |
| Repository | `dew_flow_connect_other_ais` (#1352342534) |
| Workflow | `release.yml` |
| Environment | `marketplace` |

- The policy binds to the numeric ids of the owner and the repository, not only to the names. A new repository with the same name
  needs a new policy.
- Do not rename the workflow file or the environment: the policy would no longer match.
- Never leave the environment empty in the policy. It keeps the other jobs of `release.yml` out.
- The policy belongs to the publisher, so this job could publish any extension of `remsoftdev`.

**Turn it on.** First do a dry run with the switch as it is, to know that the stored token still works as the way back. Then:

```bash
gh variable set MARKETPLACE_AUTH --env marketplace --body oidc
gh workflow run release.yml --ref main -f target=extension
```

The job must say *"The token exchange passed. Nothing was published."* This proves the policy. Only a release proves the right to
upload.

**Go back.**

```bash
gh variable set MARKETPLACE_AUTH --env marketplace --body pat
```

**Take the access away.** The switch does not do that. Delete the policy on the publisher's page.

## The stored token

`VSCE_PAT` is an Azure DevOps token with the scope *Marketplace (Manage)*, stored on 2026-09-01. It is the way back until a release has
gone out through `oidc`; then the token and its path are deleted (#1188). Azure DevOps tokens live for a year at most, and global ones
stop on 2027-01-27.

## When the job is red

**In a dry run:** repair the credential, the policy or the install, and do the dry run again. Never upload the package of a dry run.

**In a release** (a pushed tag):

A red publish step does not prove that nothing was published: the upload can arrive before the client gives up. Always repair with
***Re-run failed jobs***. It keeps this run's package, and a version that is already published is passed over.

| What is red | What to do |
|---|---|
| The token exchange (`oidc`) | Compare the policy with the table above. To release now, go back to `pat` and *Re-run failed jobs*. |
| The stored token is refused (`pat`) | Set `oidc`, or upload by hand (below). |
| The install, or anything else before the upload | Upload by hand (below). |
| *"the Marketplace did not serve …"* | Wait, then *Re-run failed jobs*. |
| *"serves another package …"* | See below. Never upload again: the Marketplace does not replace a version. |
| The GitHub release | *Re-run failed jobs*. |

**Upload by hand.** Download the artifact `extension-vsix` of that run, upload its `.vsix` on the publisher's page, set the switch to
`manual`, and *Re-run failed jobs*. Set the switch back after the release.

**"Serves another package."** The usual cause is *Re-run all jobs*: it builds a new package, and its bytes differ from the published ones.
Take the package that users already get, check that its version and content are right, and put it on the release by hand:

```bash
V=3.1.0   # the version, without "extension-v"
curl -fL -o "connect-other-ais-$V.vsix" "https://remsoftdev.gallery.vsassets.io/_apis/public/gallery/publisher/remsoftdev/extension/connect-other-ais/$V/assetbyname/Microsoft.VisualStudio.Services.VSIXPackage" &&
gh release upload "extension-v$V" "connect-other-ais-$V.vsix" --clobber &&
gh release edit "extension-v$V" --draft=false
```

If nobody ran *Re-run all jobs*, find out who published that version before you do anything else.
