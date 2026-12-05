# RESULTS — the UI kit as a dependency of the extension: the install road, verified (v2 epoch 4, E4, s1 t1)

> What this file is: the record of the one-time check that `@oleksandrdubyna88/vscode-webview-kit@0.2.0` installs into `src_vs_code`
> from GitHub Packages on a fresh clone with an empty package cache, and what happens without access. The value that gives the access
> is left out of every command below: it came from the GitHub CLI session of the developer, into the environment of the one
> command, and was never written to a file or printed.
> Task: `v2/epoch-4/e4-local-pages/stories/s1-kit-page-host/tasks/t1-adopt-kit/task.yaml`. Design: `v2/epoch-4/e4-local-pages/SPEC.md` § A.

## 1. The package

| | |
|---|---|
| Name and version | `@oleksandrdubyna88/vscode-webview-kit` 0.2.0, exact (`"0.2.0"`, no range) |
| Where it is | `https://npm.pkg.github.com` (GitHub Packages), repository `dew_flow_vscode_kit` |
| Licence | MIT (`license` of the package, and `"license": "MIT"` in the lock file entry) |
| Publisher | `oleksandrdubyna88` (the scope and the owner of the repository) |
| Kind of dependency | `devDependencies` only; `dependencies` of `src_vs_code/package.json` stays empty: the extension has zero runtime dependencies. The page bundles inline the code of the kit, and the vsix has no `node_modules` |
| Lock entry | `resolved: https://npm.pkg.github.com/download/@oleksandrdubyna88/vscode-webview-kit/0.2.0/fcf7af2e...`, `integrity: sha512-ydzXTgD0...` |

## 2. The registry line

`src_vs_code/.npmrc` is committed and holds two lines of settings and no value:

```
@oleksandrdubyna88:registry=https://npm.pkg.github.com
//npm.pkg.github.com/:_authToken=${NODE_AUTH_TOKEN}
```

Only the scope of the kit goes to GitHub Packages; every other package stays on the public registry (`npm config get registry` still
answers `https://registry.npmjs.org/`). npm accepts the unset variable for every command that does not need the kit (`npm run`, `npm ls`,
`npm config`); the form `${NODE_AUTH_TOKEN-}` (a default) is NOT understood by npm 11 and made the request unauthenticated, which is why the
plain form is used.

## 3. The one-time check (2026-12-05)

A fresh clone of the branch at `2757b9c6` into an empty folder, and a package cache that did not exist before each run:

```
git clone --branch feat/v2-ep4-e4 --no-hardlinks <repository> <folder>/clone
cd <folder>/clone/src_vs_code

# without access: the variable is removed from the environment of the command
env -u NODE_AUTH_TOKEN npm ci --cache <folder>/cache1
  -> exit 1
  -> npm error code E401
  -> npm error 401 Unauthorized - GET https://npm.pkg.github.com/download/@oleksandrdubyna88/vscode-webview-kit/0.2.0/fcf7af2e... - unauthenticated: User cannot be authenticated with the token provided.

# with access: the value is given to this one command from `gh auth token`
NODE_AUTH_TOKEN="$(gh auth token)" npm ci --cache <folder>/cache2
  -> exit 0, the kit is in node_modules/@oleksandrdubyna88/vscode-webview-kit (LICENSE, README.md, dist/, package.json, scripts/)
```

The session of the developer held the scopes `gist, read:org, repo, workflow, write:packages` (`write:packages` includes the read right).
Nothing was written to `.npmrc`, a shell profile or a script, and the value was not printed. `README.md` ("The UI kit package") names the command
and the cure for the refusal.

## 4. CI

Each workflow job that runs `npm ci` for the extension has `permissions: packages: read` and gives `NODE_AUTH_TOKEN: ${{ secrets.GITHUB_TOKEN }}`
to the install step only: `ci.yml` (jobs `build-test`, `extension`, `extension-host`, `measure`), `release.yml` (job `extension`) and
`sonarcloud.yml` (the install is a step of its own, so the value is not in the environment of the step that runs the tests). A job that
cannot read the package fails at `npm ci`: red, never skipped. Dependabot ignores the kit (it has no access value for that registry; a new
kit release is adopted by a task).

The first CI run of the branch with this change: see the end of this file (section 5).

## 5. The first CI run of the branch

(written after the run; the stop rule of the task is: when CI cannot read the package after one fix round, the task stops and the lead asks
the owner to give this repository read access to the package)
