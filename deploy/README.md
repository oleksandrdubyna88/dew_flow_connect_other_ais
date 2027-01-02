# Deploying the ConnectOtherAIs Team server

One company subscription per vendor, on one machine, behind your company's sign-in.

> **`coai.remsoft.dev` is deployed and running** as a **systemd unit**, not a container — see *How
> this host actually runs it* below for why, and *The container* for when you would want the other
> shape. The steps here are the ones that were run, in the order they were run.

---

## What this adds to the machine, and what it does not touch

`dew_flow_creds_for_devs` **is not modified at all.** No shared docker network, no `EXTRA_DOMAINS`, no
edit to the vault's site file or its certificate. That is possible because of how this box is put
together, which was read on the machine rather than assumed:

| | |
|---|---|
| The vault's compose nginx | binds `127.0.0.1:8081` / `127.0.0.1:8443`, `TLS_MODE=none`. **Not the edge.** |
| The edge | a **host** nginx under systemd, one site file per service in `/etc/nginx/sites-enabled/` |
| TLS | **host** certbot (`certbot.timer`, `authenticator = nginx`), **one certificate per name** |
| How services are reached | loopback, proxied by the host. Nothing needs a shared network. |

---

## How this host actually runs it — systemd, not a container

The three vendor CLIs are **already installed on the host** (`/root/.local/bin/{codex,claude,agy}`,
symlinked into `/usr/local/bin`), and every account slot under `/opt/coai/data/accounts/` is
**already signed in**. A container that installed its own copies would add ~750 MB to the image to
duplicate binaries that are already there, and the slots' credentials live on disk either way.

So the deployment is:

| | |
|---|---|
| `/opt/coai/src` | a checkout, used only to build |
| `/opt/coai/bin/coai-server` | the Native AOT binary — **21 MB** |
| `/opt/coai/data` | `vendors.json`, the signed-in account slots, sessions, `usage.jsonl` |
| `/opt/coai/logs` | one file per run |
| `/etc/coai-server.env` | the configuration, `0600` |
| `/etc/systemd/system/coai-server.service` | the unit |
| `/etc/systemd/system/coai-server.service.d/10-own-user.conf` | the drop-in that makes it run as `coai` |
| `/var/lib/coai` | the home folder of `coai` |

`MemoryMax=1500M` in the unit does what a container's `mem_limit` would: this box has 3.8 GB,
shared with postgres and the vault, and a **4 GB swapfile**. Without a
limit the kernel picks its own victim when a review overshoots, and it may pick postgres.

**The server runs as its own user, `coai`, and not as root** (`coai.remsoft.dev` since 2026-12-23). The base
unit still says `User=root`; the drop-in below overrides it. **Install the drop-in with the unit** — a host
that gets only the base unit runs every vendor CLI as root.

```ini
# /etc/systemd/system/coai-server.service.d/10-own-user.conf
[Service]
User=coai
Group=coai
StateDirectory=coai
Environment=HOME=/var/lib/coai
TemporaryFileSystem=/root:mode=0755,ro
BindReadOnlyPaths=/root/.local/bin /root/.local/share/claude /root/.codex/packages
ExecStartPre=+/usr/bin/install -d -o coai -g coai /opt/coai/bin/logs
ExecStartPre=+/usr/bin/install -d -o coai -g coai -m 0700 /var/lib/coai/.local /var/lib/coai/.local/share
ExecStartPre=+/usr/bin/chown -hR coai:coai /opt/coai/data /opt/coai/logs /opt/coai/bin/logs
```

- **`/root` is empty for the server**, except the three vendor CLIs, read-only at their usual paths. `claude` and
  `codex` in `/root/.local/bin` are symlinks into `/root`, so their targets are bound as well. The CLIs are still
  installed and updated as root.
- **`/var/lib/coai/.local/share` must exist**, and the second `ExecStartPre` line makes it at each start. .NET answers an empty per-user folder when it does not, and then
  every Antigravity review fails with "agy was not launched", while Codex and Claude still answer.
- **After you sign in a slot by hand as root, restart the unit.** The `+` lines run as root at each start and give
  the slot's files back to `coai`. A release restarts the unit itself.
- **A restart loses the reviews that are queued or running**: jobs live in memory only, so a client gets `lost` and
  must send its review again. There is no pause command, so restart at a quiet time.
  `pgrep -u coai -af 'codex|claude|agy'` shows the vendor CLIs that run now. An empty answer is a good sign and not
  a proof: it does not see a queued review, or one whose CLI has not started yet.

Once, before the first start with the drop-in:

```bash
useradd --system --user-group --home-dir /var/lib/coai --shell /usr/sbin/nologin coai
systemctl daemon-reload && systemctl restart coai-server
systemctl show coai-server -p User          # MUST be User=coai
ps -o user= -p "$(systemctl show coai-server -p MainPID --value)"   # the live process: MUST be coai
```

### Building and installing

```bash
# once
apt-get install -y clang            # Native AOT links with the platform toolchain
git clone --depth 1 -b main https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais.git /opt/coai/src

# each release — one command; it publishes, inspects, switches, canaries and self-rolls-back
cd /opt/coai/src && git fetch origin main && git reset --hard origin/main
COAI_TOKEN=<a Team-server session token> deploy/systemd-release.sh <version>
```

The AOT publish takes several minutes — run it detached rather than inside a command with a timeout.

### The release script, and why it is a script

[`systemd-release.sh`](systemd-release.sh) is the whole procedure, because a release on a host needs things a list of commands in a README
cannot give: an immutable version-addressed artefact, the last three retrievable, a rollback that
builds nothing and is **one command**, and a look inside the artefact before it is trusted.

| | |
|---|---|
| `systemd-release.sh 0.5.4` | publish → inspect → switch → canary, rolling itself back if any step fails |
| `systemd-release.sh --from <path> 0.5.4` | the same, from an artefact CI already built — a directory or the release `.tar.gz` |
| `systemd-release.sh --rollback` | pop one deployment off the trail. No build. Seconds. |
| `systemd-release.sh --list` | what is live and what is retained |

`source`d rather than run, the script defines its functions and stops — nothing is parsed, released or rolled
back. That is how the server suite runs the real canary against a stub curl (`TheCanaryFallbackRunsTests`).

### From CI — `deploy the Team server`

Since the `server-v*` release line publishes binaries, the ordinary way to update this host is the
**[deploy-server.yml](../.github/workflows/deploy-server.yml)** workflow: *Actions → deploy the Team
server → Run workflow*, and type the version.

```
version 0.5.5
  → refuses anything that is not a version, before an approval is spent
  → refuses a version whose release has no linux-x64 archive
  → production environment: someone approves
  → ssh "deploy 0.5.5"                     ← the ONE thing the key can say
      the wrapper, on the host:
        validates the version again, on this side of the connection
        git pull --ff-only, so the release script is never behind the workflow
        downloads the archive + .sha256 from the release, verifies both
        systemd-release.sh --from <archive> 0.5.5   ← the same script, the same canary
  → asserts https://coai.remsoft.dev/api/health reports 0.5.5
  → on any failure after the swap: ssh "deploy --rollback", and says so
```

### The key is an update button, not root

The CI key carries a **forced command** and can start nothing else — no shell, no pty, no
forwarding, no `scp`:

```
# in /root/.ssh/authorized_keys, one line:
restrict,command="/opt/coai/src/deploy/coai-deploy-cmd.sh" ssh-ed25519 AAAA…  coai-deploy-ci
```

The forced command points at the file **in the checkout**, not at a copy under `/root`, so a fix to
the wrapper reaches this host the same way a fix to the release script does — the wrapper pulls, and
the next run uses what it pulled. A copy under `/root` would have been a second thing to keep in
step, which is exactly the defect this shape was adopted after: on 2026-09-08 the host's release
script was three commits behind the workflow that invoked it and the deploy died on an option it had
never heard of.

Setting it up on a new host is two commands, and the checkout must exist first:

```bash
git clone https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais.git /opt/coai/src
printf 'restrict,command="/opt/coai/src/deploy/coai-deploy-cmd.sh" %s
' "$(cat deploy_key.pub)"   >> /root/.ssh/authorized_keys
```

The model is `dew_flow_creds_for_devs`', which has deployed to this same host that way since it
shipped (`/root/rsd-deploy-cmd.sh`). Its own comment says it best: a leaked key is an update button,
not root.

The wrapper accepts three shapes and refuses everything else with exit 90:

| sent over ssh | what happens |
|---|---|
| `deploy <version>` | pull, fetch that release's `linux-x64` archive, verify, `systemd-release.sh --from` |
| `deploy --rollback` | pull, `systemd-release.sh --rollback` — no download, nothing to fetch |
| `health` | what the unit itself answers on `127.0.0.1:8090/api/health`, before anything is refreshed |

A trailing ` nopull` on either `deploy` form skips the refresh. It is stripped **before** the version
is parsed, so the version token is validated on its own.

The archive is fetched **by the host, from the release** rather than pushed from the runner. A forced
command has no `scp`, and the file attached to the release is the one a person can verify — the
runner's copy is one hop further from it. The staging directory is created under `/root` rather than
`/tmp`: the script unpacks as **root**, and `/tmp` is world-writable, so anything else on that box
could pre-create the name as a symlink and have root extract through it.

It **runs the script rather than replacing it**: the release trail, the atomic symlink swap, the
per-vendor canary and the rollback stay in one place that a person can also run by hand. What the
workflow adds is what a person cannot do from the host: the artefact comes from a build that was
tested and smoked on this RID, so the box stops linking Native AOT under a `MemoryMax=1500M` unit,
and the version answering the public URL is asserted afterwards by something that is not the server.

It is **dispatched, never automatic**. A deploy that fired itself on a tag would have restarted this
server in the middle of the load campaign that ran against it on 2026-09-08.

Four secrets on the `production` environment, and the run stops naming any that is missing:

| Secret | What it is |
|---|---|
| `COAI_DEPLOY_HOST` | the host to reach |
| `COAI_DEPLOY_USER` | the account to reach it as |
| `COAI_DEPLOY_KEY` | its private key |
| `COAI_DEPLOY_KNOWN_HOSTS` | the host's public key — `ssh-keyscan <host>`. There is no `StrictHostKeyChecking=no` anywhere in that file, because a fallback hands a deploy key to whoever answers on port 22. If the host is rebuilt, this secret is what needs updating, and the failure says so in those words. |

Two optional repository *variables*: `COAI_PUBLIC_URL` (default `https://coai.remsoft.dev`) and
`COAI_CANARY_TOKEN_FILE` (default `/etc/coai-canary.token`) — a PATH on the host, because the token
itself must never cross into a workflow.

The manual sequence above is not replaced: it is what an offline release, a commit no tag names, and
a host that cannot reach GitHub still use.

What it does that the old hand-run sequence did not:

- **Every release is its own directory**, `/opt/coai/releases/<version>-<utc>`, never written to
  again. `/opt/coai/bin` is a **symlink**, swapped with one `mv -T` — a single rename, so there is no
  instant at which the live tree is half-new. Copying file-by-file over the running directory (the
  previous instructions) leaves old and new assemblies mixed if it is interrupted, and the unit then
  starts a combination nobody has tested.
- **Four are kept** — the current one plus the three the rule requires — and the oldest is pruned only
  *after* a release passes its canary. The previous instructions did `rm -rf bin.rollback` **before**
  copying the replacement, so two bad releases in a row left nothing to go back to, and an interruption
  between the two commands left nothing at all.
- **`--rollback` pops a trail**, it does not overwrite a single "previous" pointer. That exact defect
  was measured in this family: a rollback that did not record where it rolled back *from*, so a second
  consecutive rollback returned to the place it had just left.
- **The artefact is opened before it is trusted**: the binary must exist and must contain the version
  string it was asked to build. A build reporting success while silently copying nothing is the trap
  the rule was written for, and a clean `0 error(s)` is not evidence about the file.
- **The token never reaches argv.** `curl` reads it from a `600` config file, so it is in no `ps aux`
  listing and in no `~/.bash_history`. Putting it in `-H "Authorization: Bearer $TOKEN"` — which is
  what this README said for one commit — publishes a live credential to every other account on the box.

The canary's token is given as **`COAI_TOKEN_FILE`** — a path to a `0600` file — rather than
`COAI_TOKEN=<value>`, for the same reason it never reaches `-H`: a value on the command line is in
the process table for every account on the box and in `~/.bash_history` afterwards. A path is not.
The wrapper points it at `/etc/coai-canary.token`.

**That token EXPIRES, and an expired one used to look exactly like a broken release.** It is an
ordinary session token, so `Coai:SessionTtlDays` (7 by default) applies to it like any other. It
happened to `server-v0.6.0` on 2026-09-14: three vendors refused in **350 ms**, far too fast for
anything to have reached a vendor, against a release whose auth path was byte-identical to the one
serving — and the deploy reported a version that "did not take effect", which is true and says
nothing about the version.

Two changes came out of that, and between them the failure now costs a second instead of an hour:

- **The wrapper asks first.** It runs `systemd-release.sh --check-token` **before** the artefact is
  fetched, staged or swapped; that calls `/api/whoami` — the same `RequireCaller` gate the canary's
  submit goes through — and an expired token then stops the deploy having touched nothing, with a
  message that names the cause and says the release is innocent.

  It goes over the **public origin**, not loopback, and that is not a preference: with
  `Coai__RequireForwardedHttps` set, this server refuses everything but `/api/health` over plain HTTP
  with `403 HTTPS required.`, whatever the token. A loopback preflight would therefore refuse every
  deploy and blame the credential — measured against the live box on 2026-09-14, which answered 403
  to a loopback `/api/whoami` for a reason that had nothing to do with the token. The check lives in
  the release script for the same reason: `$URL`, `require_https_origin` and the token reader are
  already there, and a second copy of the origin guard is a second place for it to drift.
- **The canary keeps the status.** It used to read only the body, and a `401` has none — so the one
  sentence it could print, *"the server refused the review"*, fitted a dead credential and a dead
  vendor equally. It now reads `HTTP 401: the canary's own token was not accepted …`.

Mint a fresh session token and write it there:

```bash
install -m 600 /dev/null /etc/coai-canary.token
printf '%s' "<a fresh Team-server session token>" > /etc/coai-canary.token
```

### One-time, on a host that predates this layout

`bin` has to become a symlink before the script can swap it, and the build that is already serving
should be the first entry in the trail rather than something to be re-published. Run once
(`coai.remsoft.dev` was migrated this way on 2026-09-08):

```bash
cd /opt/coai && mkdir -p releases
FIRST="releases/<the live version>-$(date -u +%Y%m%dT%H%M%SZ)"
cp -a bin "$FIRST"                          # copy, so the running unit keeps its files
printf '%s\n' "/opt/coai/$FIRST" > releases/.trail
mv bin bin.premigration && ln -sfn "/opt/coai/$FIRST" bin
systemctl restart coai-server && curl -sS https://coai.remsoft.dev/api/health
rm -rf bin.premigration                     # only after the health check answers
```

### The canary decides, not `systemctl`

The script submits **one real review per vendor in `vendors.json`** and polls each to a terminal
state — never judging on a single bounded wait, because a `wait` shorter than the review's own budget
returns `running` for a healthy slow reviewer and calling that a failure rolls back a deployment that
was fine.

A release passes only when every vendor reaches `done` with a non-empty answer. Anything else — a
`failed`, an empty answer, or no terminal state inside the budget — rolls back automatically and exits
non-zero.

That check is not ceremony. Until 2026-09-07 this server had never completed a single review: every
one was recorded `NotStarted` while the vendor CLI's own transcript showed a perfect answer, and
`usage.jsonl` held exactly two lines, weeks apart, both failures. `systemctl is-active` was green
throughout, and so was `/api/health`. One canary review would have found it the day it was deployed —
and a canary that asked only about `claude` would still have missed the two vendors whose CLIs need a
schema file on disk, which is why it asks about every vendor the catalog offers.

### Checking it

```bash
systemctl is-active coai-server
ss -ltn | grep 8090                      # MUST be 127.0.0.1:8090, never 0.0.0.0
curl -sS https://coai.remsoft.dev/api/health
journalctl -u coai-server -n 50 --no-pager
```

### Which ROLES this box will run

A deploy here is what puts new **built-in** review roles on the machine, and a tag alone does not do
it. `AcceptedRoles` starts from the catalog the binary was COMPILED with, so a box running an older
release knows only the roles that release shipped, and `coai-mcp` correctly leaves the rest out of a
round rather than sending one it will refuse.

A role an OPERATOR adds needs no deploy: `Coai:ExtraRoles` and `Coai:AllowAnyRole` are configuration,
read at startup, so a restart is enough. The two are different questions and the check below answers
both — whatever the box lists is what it will run.

So after deploying a release that adds a role, check that this box knows it. The document roles
arrived in plan 4 and are the current example:

The token reaches `curl` through a `600` config file and never through `-H`, for the reason this
README gives above: a value on the command line is in the process table for every account on the box.
It is the same three lines `systemd-release.sh` uses for the canary.

```bash
cfg=$(mktemp); chmod 600 "$cfg"; trap 'rm -f "$cfg"' EXIT
printf 'header = "Authorization: Bearer %s"\n' "$(tr -d '\r\n' < "$COAI_TOKEN_FILE")" >"$cfg"
curl -sS -K "$cfg" https://coai.remsoft.dev/api/catalog | jq .roles
# ... "DocumentReview", "DocumentSummary" ...
```

Until those names appear, a document round runs on local reviewers only and every panel says so on
its roles page — which is correct behaviour and not a fault to chase.

---

### Changing the server from the page

An admin (`Coai:Admins`) can choose which models a vendor offers without signing in to this machine. It is off until the host
says so, so that installing a release never hands anybody a new right:

```ini
# /etc/systemd/system/coai-server.service.d/20-remote-management.conf
[Service]
Environment=Coai__RemoteManagement=true
```

Then `systemctl daemon-reload` and one restart. **From that moment `Coai:Admins` is more than a right to look:** each of them may change
what this server runs on the company's accounts. Read the list again before you switch it on.

A change is written into `vendors.json` itself: only the `models` of one vendor, and everything else in the file stays as it was. The
layout is rewritten, two spaces deep. Each change is in the log with the person, the old list and the new one:
`journalctl -u coai-server | grep 'models of'`.

**Editing the file by hand still works.** A save from the page is refused when the file changed after the person opened the page, and while
the file is broken. What it cannot see is an editor that writes in the same moment, so put the new file in place with one `mv`, and do not
leave it open in an editor while others use the page.

The file must be replaceable, not only writable: a container that mounts `vendors.json` alone, instead of its folder, cannot do it, and
the page then says so.

### Updating the CLIs from the page

With this set up, an admin can update `claude`, `codex` and `agy` from the settings page, and go back to the version before. Without it
the page shows the versions and nothing else. It needs `Coai__RemoteManagement=true` from the section above.

An update is installed beside the version in use, asked for its version, and tried with **one real review** on a ready account (it costs a
little quota and is in `usage.jsonl` as `canary`). A CLI that no vendor in `vendors.json` uses gets no review, only the version check. Only then it comes into use, for the reviews that start after that moment. Running
reviews keep their version and the server is not restarted. When anything fails before the switch, the old version stays; the page says which version is in use. Nobody signs in again for an
update, unless the vendor ended the sign-in or the new version rewrote an account's sign-in file in a form the old one cannot read; that
account then shows "needs sign-in".

**The CLIs belong to a user of their own, `coai-updater`.** The server (`coai`) can only ask, with a small file, for one of five fixed
things; it cannot write a program. So a review that breaks out of its CLI cannot change the programs of the next review. And an
installer, which is a program from the internet, does not see the accounts.

| | owner | |
|---|---|---|
| `/opt/coai/cli-updater` | `root` | the script, the two installers it runs, nothing else |
| `/opt/coai/clis` | `coai-updater` | `bin/<cli>` (what runs), `previous/<cli>`, `releases/`, `status/` |
| `/opt/coai/cli-requests` | `root` | `new/` is watched, `mine/` is the server's, `taken/` is the updater's |

Once, as root, at a quiet time, because the last step restarts the server:

```bash
useradd --system --user-group --no-create-home --home-dir /nonexistent --shell /usr/sbin/nologin coai-updater
install -d -o root -g root -m 755 /opt/coai/cli-updater /opt/coai/cli-requests
install -d -o coai-updater -g coai-updater -m 755 /opt/coai/clis /opt/coai/clis/{bin,previous,releases,status}
install -d -o coai-updater -g coai         -m 1770 /opt/coai/cli-requests/new
install -d -o coai         -g coai         -m 700  /opt/coai/cli-requests/mine
install -d -o coai-updater -g coai-updater -m 700  /opt/coai/cli-requests/taken
cd /opt/coai/src
install -o root -g root -m 755 deploy/cli-updater/coai-cli-updater.sh src_server/install-cli.sh src_server/install-agy.sh /opt/coai/cli-updater/
install -o root -g root -m 644 deploy/cli-updater/coai-cli-updater.{path,service} /etc/systemd/system/

# the first version of each CLI, and a look at it
for cli in claude codex agy; do
    systemd-run --pipe --wait --uid=coai-updater --gid=coai-updater -p PrivateTmp=yes -p ProtectHome=yes \
        /opt/coai/cli-updater/coai-cli-updater.sh --install $cli
    # not as root: it is a program from the internet
    systemd-run --pipe --wait --uid=coai-updater --gid=coai-updater -p PrivateTmp=yes -p ProtectHome=yes /opt/coai/clis/bin/$cli --version
done
```

Then the server is told where they are. The new folder comes **first** on the PATH; keep whatever your unit has after it. The old CLIs stay
where they are, for the way back:

```ini
# /etc/systemd/system/coai-server.service.d/30-clis.conf
[Service]
Environment=PATH=/opt/coai/clis/bin:/root/.local/bin:/usr/local/bin:/usr/bin:/bin
Environment=Coai__Clis__Folder=/opt/coai/clis
Environment=Coai__Clis__Requests=/opt/coai/cli-requests
```

```bash
systemctl daemon-reload && systemctl enable --now coai-cli-updater.path && systemctl restart coai-server
journalctl -u coai-cli-updater        # what an installer said; the page shows only a short reason
```

- **Sign in with the same programs:** put `/opt/coai/clis/bin` first on the PATH of the shell in which you run `coai-server login`.
- **Back to the CLIs as they were:** delete `30-clis.conf`, `systemctl daemon-reload`, restart. Nothing else has changed.
- **"The updater on the server does not answer"** on the page: `systemctl status coai-cli-updater.path`. systemd stops a path unit that
  was started too often in a row, for example because `/opt/coai/cli-requests/new` holds something that the updater cannot remove. Empty that
  folder, then `systemctl reset-failed` and `systemctl restart coai-cli-updater.path`.
- **A new release of this repository does not replace the script.** When `deploy/cli-updater` or an installer changed, run the two
  `install` lines again.
- **Disk:** two versions of all three CLIs take about 2.5 GB. With less than 2 GB free an update is refused.
- **A container cannot do this:** its CLIs belong to the image. Publish a new image instead.

## One-time: the Entra app registration

An administrator, once, in portal.azure.com:

1. **Microsoft Entra ID → App registrations → New registration**: name *ConnectOtherAIs Team Server*,
   **single tenant**, no redirect URI.
2. **Expose an API → Set** the Application ID URI (`api://<client-id>`).
3. **Add a scope** `coai.access`, *Admins and users*.
4. **Add a client application** `aebc6443-996d-45c2-90f0-388ff96faa56` (Visual Studio Code),
   authorised for that scope. **This is the step that is forgotten**, and it produces a 401 with
   everything else correct: without it the extension can only obtain a Graph token, which Microsoft
   makes unverifiable by third parties.

Then in `/etc/coai-server.env`: `Auth__Microsoft__Tenant`, `Auth__Microsoft__Audiences`
(`<client-id>,api://<client-id>`), `Auth__Microsoft__ClientScope`
(`api://<client-id>/coai.access`), `Coai__AllowedDomains`.

The extension refuses any advertised scope that is not `api://<guid>/coai.access`, and asks the
person to confirm the application id the first time it signs into a given server — so a typo here
surfaces as a refusal with a sentence, not as a token minted for the wrong resource.

---

## The edge — in this order, and check each step

Already applied on `coai.remsoft.dev`; this is the sequence for the next host.

### 1. DNS first

```bash
dig +short coai.remsoft.dev @1.1.1.1
curl -fsS https://api.ipify.org; echo
```

The two must match. An A record that has not propagated fails HTTP-01 with an error about the
*challenge*, not about DNS, and that is a confusing half hour.

### 2. The site file — HTTP only, at first

```bash
cp deploy/nginx/coai /etc/nginx/sites-available/coai
ln -sfn /etc/nginx/sites-available/coai /etc/nginx/sites-enabled/coai
nginx -t && systemctl reload nginx
curl -fsS -H 'Host: coai.remsoft.dev' http://127.0.0.1/api/health
```

`deploy/nginx/coai` is **port 80 only, deliberately.** Copying the neighbouring `credsfordevs` file
whole cannot work: it names a certificate that does not exist yet, `certbot --nginx` runs `nginx -t`
before it issues, so the config is invalid, certbot aborts, and nginx will not reload for **any**
site on the box — the vault included.

**Rollback:** `rm /etc/nginx/sites-enabled/coai && nginx -t && systemctl reload nginx`.

### 3. The certificate

```bash
certbot --nginx -d coai.remsoft.dev
nginx -t && systemctl reload nginx
curl -fsS https://coai.remsoft.dev/api/health
```

After this the installed file is **no longer** what this repository holds: certbot's plugin edits it
in place, adding `listen 443 ssl`, the certificate paths and a 301 from `:80`. Re-copying this
repository's version over it later would remove the TLS listener.

**If issuance fails or is interrupted:** nothing is broken — the port 80 vhost still serves. Fix the
cause and run the same command again; certbot is idempotent. To back out entirely,
`certbot delete --cert-name coai.remsoft.dev` then the step-2 rollback.

---

## Two things this deployment already taught

**The HTTPS gate refused everything on a correctly configured host.** `UseForwardedHeaders` consumes
`X-Forwarded-Proto` when the proxy is TRUSTED, and the gate read the raw header — so setting
`Coai:TrustedProxies` correctly is what broke it, and leaving the proxy untrusted is what made it
appear to work. Fixed, with `ForwardedHttpsTests` covering the production pair; every other test in
the suite sets `RequireForwardedHttps=false`, which is why 165 of them missed it.

**The vendor CLIs are installed LATEST, not pinned** — the operator's decision, recorded with its
cost. No installer takes a version argument and two of the three publish no checksum, so "fail on a
digest mismatch" is not implementable against them. A vendor that changes a flag between two builds
passes every test in CI (which drives a fake CLI) and fails every real review. The server probes each
CLI's version at startup and carries it in `/api/catalog` — that is **observability**, not a control.
One pin exists if wanted: Antigravity publishes `manifests/linux_amd64.json` with a sha512. The image
already installs agy from that manifest (`src_server/install-agy.sh`) and refuses a download whose
sha512 differs — still the latest version, but never an unchecked one.

---

## The container — for a host that has none of this

`src_server/Dockerfile` and `deploy/docker-compose.yml` build a self-contained image that installs
the three CLIs itself (~1.27 GB, of which 750 MB is the CLIs and 21 MB is this server). It is the
right shape for a **fresh** machine with no CLIs and no signed-in slots, and it pins the whole
dependency set to one artefact you can roll back.

It is **not** what `coai.remsoft.dev` runs, because that host already had the CLIs and the sign-ins.

```bash
cd deploy && cp .env.example .env    # edit the required values
docker compose up -d
```

`init` runs first and gives `./data` and `./logs` to uid 10001 — without it, first boot fails on any
normal Linux host, since a freshly created bind-mount source belongs to root. Wait for the health
check rather than assuming readiness; `update.sh` does that for you.

---

## Backing up

`/opt/coai/data` is the signed-in accounts, `vendors.json`, the sessions and `usage.jsonl`. Losing it
means every account signs in again and the spending history is gone. Nothing is unrecoverable, and
nothing is automatic — `deploy/backup.sh` covers the compose layout; on this host the equivalent is a
`tar` of `/opt/coai/data` with the unit stopped, because `usage.jsonl` is appended to and a slot's
lock file is held open.
