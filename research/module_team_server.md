# module: team server — one subscription per vendor, shared behind company sign-in

> `src_server/` — `coai-server`, a .NET 10 minimal API on the CredsForDevs VM. A company buys one
> Codex, one Antigravity and one Claude subscription, signs each CLI in once on that machine, and
> everybody's `coai-mcp` sends its review prompts there instead of running a CLI locally.
>
> Plan: [PLAN_team_server.md](PLAN_team_server.md). **Stories 2.1 and 2.2 are what
> exists today**: the host, its authentication and its sessions (2.1); the vendor catalog, the
> account slots and `login` (2.2); the job queue, the runner and the review endpoints (2.3); and what
> the team is spending, with the admin view (2.4). **Epic 2 is complete.** The panel that drives it
> is epic 3; the container and the release are epic 4.

## Purpose

Answer three questions for a person who has signed in with the company's Microsoft account: who
they are, what their client needs to sign in with, and a token their `coai-mcp` can carry — since
that process is started by an MCP client and has no Microsoft session of its own.

## The pipeline, in the order it runs

```mermaid
sequenceDiagram
  participant P as VS Code panel
  participant S as coai-server
  P->>S: GET /api/client-config (no token)
  S-->>P: { microsoftScope, providers }
  P->>P: getSession(microsoft, that scope)
  P->>S: POST /api/session   (Bearer: Entra token, X-Coai-Contract)
  Note over S: version → HTTPS → who is calling → rate limit → route
  S-->>P: 201 { token, expiresUtc, email }   (stored as sha256(token).json)
  P->>P: token → <dataDir>/servers/<hash>.token
```

And one job, from the submit to whichever way it ends — the two paths added on 2026-09-09 marked:

```mermaid
sequenceDiagram
  participant C as A client
  participant S as coai-server
  participant J as JobStore
  participant V as A vendor CLI
  C->>S: POST /api/reviews { kind?, idempotencyKey? }
  Note over S: kind × role checked, key checked for shape, prompt and body size bounded
  S->>J: Submit(job, now)
  alt this key already made a live job
    J-->>S: that job
    Note over S,J: a retry, answered with the first job
  else that job has run out of its clock
    J->>J: Expire it, then queue the new one
  end
  S-->>C: 202 { id, position }
  loop until it answers, fails, or nobody asks
    C->>S: GET /api/reviews/{id}?wait=n
    S->>J: Polled(id, email, now)
    alt any clock has run out
      J->>V: cancel the token
      J-->>S: Failed, saying WHICH clock
    else still alive
      J->>J: stamp LastPolledUtc
    end
    S-->>C: the status
  end
  Note over J,V: the sweep takes the same Expire path on a timer,<br/>so a job nobody polls at all still frees its account
```

**The order is the design**, and each step is a defect somebody already paid for:

| Step | Why it is there, and why it is HERE |
|---|---|
| `X-Coai-Contract` judged first | an old client is told to update (426) rather than handed a 401 about a token that was never the problem. The mechanism has to exist BEFORE the first breaking change or it never usefully exists: the day a shape moves, the old clients are already in the field with no way to say what they speak |
| forwarded-HTTPS check | a request without `X-Forwarded-Proto` did not come through the proxy, so a MISSING header is treated exactly like a plaintext one. The vault shipped the other way round once and omitting the header was a one-line bypass. `/api/health` is the one exemption — the container's own probe has no proxy in front of it |
| the caller resolved | nothing else populates `ctx.User`: there is no default scheme and no `UseAuthentication`. This step AUTHENTICATES; `CallerFilter` then authorises per route |
| the rate limiter | …which is why it can partition on the EMAIL. Behind a reverse proxy the remote address is the proxy's for everyone alive, and the vault was found live in exactly that state — one busy client throttling the entire company |
| the routes, behind `CallerFilter` | one gate for every authorised route. A handler receives a `Caller`, which it can only get if its route was registered with `RequireCaller` — so the check cannot be forgotten into a route that answers 200 to anybody |
| the fallback | anything that is not `/api/…` does not exist here |

### The routes that exist today

| Route | Auth | Answers |
|---|---|---|
| `GET /api/health` | none | `{ok, version}` — the container's own probe, which has no proxy in front of it |
| `GET /api/client-config` | none | `{microsoftScope, providers}` — the caller has no token yet, and a client id is public by construction |
| `POST /api/session` | IdP token only | `201 {token, expiresUtc, email}`; a session may not mint another |
| `DELETE /api/session` | any | `204`; `400` for an IdP token, `500` when the file would not go |
| `GET /api/whoami` | any | `{email, name, isAdmin}` |
| `GET /api/catalog` | any | the allowlist, each CLI's presence, and the account counts — with `slots.resetsUtc`, when the first parked account comes back (story 5.3b) |
| `POST /api/reviews` | any | `202 {id, position}` · `400` naming the allowed vendors/models/**kinds** · `409` an idempotency key reused for a different request · `429 + Retry-After` over the queued cap |
| `GET /api/reviews/{id}?wait=<=25` | owner | the status, and the vendor's RAW answer — and, for a queued job no account can take, `waiting` (story 5.3b) · `403` somebody else's · `404` unknown or lost. **A read that writes**: the poll is the only evidence anybody is still listening, so it stamps `LastPolledUtc` |
| `DELETE /api/reviews/{id}` | owner | `204` |
| `GET /api/usage?window=&scope=&windows=` | any / **admins for `company`** | per-vendor totals for the caller, or for everyone plus per person, **and per kind**; every vendor row carries `models[]` (since 2026-10-09) and the **round counts** (`rounds`, `runsWithoutRound`, `retries`, `repairs`, `followUps`, `cancelled`, `noBudget`, `launchesByKind` — story 5.1, 2026-10-11), and the company answer alone carries `daily` — thirty dense UTC calendar days of launches per vendor, its own range whatever the window. `windows=5h,24h,week` adds a `windows[]` block — each named window's range, vendors and (company) people — from the same scan; absent when not asked — and, beside it, `gauges[]`: rounds per 1 % of each gauge window the ledger's readings name (story 6.2, *Rounds per 1 % of a gauge window* below), also absent when not asked · `400` unknown window, in `window` or in `windows` · `403` company as a non-admin |
| `GET /api/people` | **admins** | who has an unexpired session this server still serves (the allow-list applied): `[{email, displayName, lastUsedUtc}]`, one row per case-insensitive email, sorted by email — and nothing else about a session · `403` as a non-admin, naming `Coai:Admins` (2026-10-09) |

**Every route that has a caller reads its credential from `Authorization: Bearer …` and from
nowhere else** — `Auth.Bearer` looks at that header, and no handler here reads a token out of a
request body. The two anonymous routes above (`/api/health`, `/api/client-config`) have no
credential to read at all, deliberately: a client that has not signed in yet must be able to ask
this server what it wants.
`POST /api/session` is the one people expect to be different, because it is where a session begins;
it is not.

> **How that was learned, 2026-09-07.** Extension 0.31.1 posted the Microsoft token as
> `{ token }` in the body of `POST /api/session`. `RequireCaller` then found no identity and
> answered **401 — before any JWT scheme ran**, which makes this failure hard to read from either
> end: the panel can only say *the server answered 401*, because the challenge carries no body, and
> the journal shows `401 0 null 0.68ms` with **no `JwtBearerHandler` line at all**. The absence of
> that line is the diagnostic: a token that is examined and rejected always logs `IDX…`, and takes
> milliseconds rather than fractions of one. Both halves of the contract had passing tests — the
> server's posting a header and a null body, the extension's asserting the token was in the body —
> and nothing crossed between them.

**An admin is shown the release line, and cannot act on it from here.** The *Team servers* row
carries one more sentence for a caller the catalog marks `isAdmin`: what the newest published
`server-v*` release is, with a `⬆` when it is newer than the version this server reports. Read-only
on purpose — a Team server is DEPLOYED rather than downloaded, so an Update button would mean this
panel touching somebody else's machine, and the request was to show it.

Silent in three states, each of which would otherwise be a sentence teaching nothing: the caller is
not an admin, the server has not said its version yet, or no `server-v*` release exists — which is
the ordinary state today, since the deployment was made by hand and the release line has never been
cut. `latestTeamServerVersion` and the coai-mcp lookup share one tag list, one half-hour clock and
one comparator; the tag PREFIX is the only difference, and it is a parameter rather than a second
copy of the filter.

**The `Local` scheme and a real provider cannot both be configured.** `Startup.Guard` refuses to
start when `Auth:Local:SigningKey` is set alongside a Microsoft tenant or Google: that scheme signs
identities with a shared secret, so beside a real provider it is an identity bypass — anyone with
the key is anyone in an allowed domain. It exists for the tests and for an air-gapped deployment,
and now the server enforces the boundary instead of a comment describing it.

**Something crosses between them now.** `npm run test:contract` in `src_vs_code` drives the
extension's own `createSession` and `ask` against a real instance of this server and asserts the
whole handshake: `201` for a session, the issued token accepted on a later call, and `403` — not
`401` — for an account outside the allowed domain. It needs no Microsoft: this server's symmetric
`Local` scheme (`Auth:Local:SigningKey`, issuer `coai-local`) exists for exactly this, and the
test mints a token for it in fifteen lines of `node:crypto`.

`scripts/run-contract.mjs` starts the built server on a loopback port with a throwaway
`Coai__DataDir` — or steps aside when `COAI_CONTRACT_URL` points at one you are already running,
which is how the `deploy/docker-compose.yml` stack serves the same suite locally. CI runs it in
`build · test · family checks`, the job that has already compiled this server. See
[PLAN_contract_across_the_seam.md](PLAN_contract_across_the_seam.md) for why the container was the
wrong choice *for CI* and the right one everywhere else.

## Core entities

| Type | File | Role |
|---|---|---|
| `Auth` | `src/Auth.cs` | the three JwtBearer schemes (Microsoft by tenant OIDC, Google, Local HMAC) and `AuthenticateAnyAsync`, which tries the SESSION first — a hash lookup before three signature validations — then each configured scheme. `RequireCaller` is the single gate: 401 without an identity, 403 outside the company |
| `TokenIdentity` | `src/TokenIdentity.cs` | mirrored verbatim from the vault: the email comes from a verified token and never from a request; `email_verified:false` is refused; the domain allow-list decides |
| `SessionStore`, `SessionRecord` | `src/Sessions.cs` | server tokens, stored under `sha256(token).json` so the raw token is never written; every write atomic (temp + rename); expiry ABSOLUTE from issue |
| `SessionEndpoints` | `src/SessionEndpoints.cs` | mint, revoke, `whoami` |
| `Startup` | `src/Startup.cs` | the states this server refuses to start in |
| `ContractVersion` | `src/ContractVersion.cs` | mirrored; `X-Coai-Contract`, this product's own version line |
| `ServerJsonContext` | `src/ServerJsonContext.cs` | every serialised shape, source-generated — reflection is off |
| `JsonFileStore` | `src/JsonFileStore.cs` | one atomic read/write/delete for every small JSON file here — the session store's own write path, extracted when the slot state needed exactly it |
| `CallerFilter`, `Caller` | `src/CallerFilter.cs` | the single authorisation gate; a handler can only ask who is calling if its route was registered with `RequireCaller` |
| `VendorConfig`, `VendorCatalog`, `VendorCatalogHost` | `src/Vendors/` | `vendors.json`: the model allowlist, its validation, and its content-hash reload |
| `AccountSlot`, `SlotSelector` | `src/Slots/AccountSlot.cs` | one account's state, and which account the next job goes to |
| `SlotEnvironment` | `src/Slots/SlotEnvironment.cs` | the variables that make one launch use one account and see no other |
| `CooldownParser` | `src_mcp/runners/Reviewers/CooldownParser.cs` (moved from `src/Slots` by story 5.3b — one parser, both halves) | the vendor's own rate-limit sentence → an instant: a stated duration (`Resets in 88h49m9s`), a date, a clock time, *weekly*, else a doubling guess |
| `QueueWaiting` | `src/Slots/QueueWaiting.cs` | why a queued job cannot start now — `SlotSelector.Explain` when no account can take it — the status's `waiting` field (story 5.3b) |
| `SlotRegistry`, `SlotLease` | `src/Slots/SlotRegistry.cs` | the cross-process lock and the persisted per-account state |
| `VendorLogin` | `src/Slots/VendorLogin.cs` | `coai-server login <vendor> <slot>` — the only interactive path |
| `CatalogEndpoints`, `VendorHealthCache` | `src/Vendors/CatalogEndpoints.cs` | `GET /api/catalog`, and the 60 s cache that stops a poll launching a CLI per request |
| `ReviewAttempt`, `ReviewLauncher` | `src/Jobs/ReviewLauncher.cs` | what one launch came back with, and the seam that produces it. `ReviewAttempt` is a **closed two-shape union** — `Answered(Raw, TokensIn, TokensOut)` or `Failed(Outcome)` — see *A review that succeeds* below for why the shape is the whole point |
| `JobRunner` | `src/Jobs/JobRunner.cs` | claims a slot, runs the launcher, maps the attempt to a terminal `JobRecord` and writes the usage line |

## The decisions a reader needs

### A review that succeeds — three defects, each hidden by the one in front of it (2026-09-07)

Until this date the Team server had **never completed a single review**. `data/usage.jsonl` held two
lines, weeks apart, both `outcome: NotStarted`, while the vendor's own CLI transcript beside each one
showed a complete valid answer. `systemctl is-active` and `/api/health` were green throughout.

Nobody had noticed because nothing ever reached the server: the extension never wrote `remoteVendor`
into its settings file, so every Team-server reviewer was excluded from every round before a request
was made ([PLAN_team_server_reviewer_never_called.md](PLAN_team_server_reviewer_never_called.md)).
Fixing that exposed the next defect, and fixing that one exposed the third.

**1. Success was not representable.** `ReviewerExecutor.LaunchAsync` reports a good run by returning
*no* terminal outcome — `ReviewerLaunch.Terminal` is null exactly when the process ran and exited
zero, and its docstring says so. `ReviewLauncher` read that null as an absence of information and
substituted `NotStarted("the executor returned no verdict")`, so `JobRunner.Record`'s success arm — a
`_` fallthrough — was **unreachable for the life of the server**.

It survived 171 green tests because the only thing that ever produced the success shape was the
suite's own fake launcher, handing the runner a `ReviewerOutcome.Ok(null!, …)` the real launcher
cannot construct: it holds the vendor's raw text, never a parsed review. Each side was green against
itself — the failure class `.claude/rules/shared/common/testing.md` names.

The fix is the TYPE. `ReviewAttempt` became `Answered | Failed`, so an `Answered` cannot be built
without an answer and the compiler names every site that must choose. A clean exit with no answer is
`Unparseable`, not `NotStarted`: the CLI *did* start, and saying otherwise sends a reader to look at
accounts and sign-ins. "Empty" means whitespace on the raw ANSWER text — the vendor's own adapter has
already lifted it out of its envelope, so this server still has no parser, and `{"findings":[]}` is a
real answer that travels as one.

**2. The schema file was named but never written.** `ReviewLauncher` handed `runtime.Build` a schema
PATH and never created the file. Claude's adapter needs none — it puts the shape in the prompt — so
claude alone appeared to work while codex and antigravity failed the instant their CLI opened the
path: `Failed to read output schema file /tmp/coai-server-job-*/schema.json`. The writer already
existed as `SchemaFile.Ensure` in the MCP binary, which this server cannot reference, so it **moved
to `CoaiMcp.Core.Findings`** rather than being written a second time. One writer, one file name, both
binaries.

**3. The reason never reached the person** — a client-side defect, but it is what made the first two
so hard to see. See `ReviewerSummaryFactory` and `RemoteAsk.IsProgress` in the runners module.

**What this leaves behind for anyone deploying:** a release is proved by a real review, never by
`is-active`. [`deploy/systemd-release.sh`](../deploy/systemd-release.sh) submits one per vendor in
`vendors.json` and rolls itself back if any of them does not reach `done` with a non-empty answer —
and it asks about *every* vendor precisely because a canary that asked only about claude would still
have missed defect 2.

**The contract is read in both directions now (2026-09-09).** `ContractVersion` puts
`X-Coai-Contract` on every response for a stated reason — "a newer client knows what it is doing
better than an older server does, and its own check against the response header is the right place
to decide" — and until this landed the panel sent its own number and threw the answer away. The one
direction that worked was the server refusing a client as too old (426); a panel talking to a server
too old for IT had no idea.

`ask()` now records it on BOTH arms of `ServerResult`, which matters most on the failure arm: a 426
is precisely the moment a caller wants to know what the other side speaks. Three states, and the last
two are not the same thing — a number is what it answered with, `0` is a server that ANSWERED and
named nothing, and `undefined` is not knowing: no response arrived, or what arrived was not a number.
`panelProvider` keeps the last known value through an `undefined`, so a dropped connection cannot
report a healthy server as ancient.

`SERVER_CONTRACT_REQUIRED` in `teamServerApi.ts` is the mirror of the server's
`Coai:MinimumClientContract` and carries the same rule: raise it only when an older server would be
MISREAD, never because a newer one exists. `contractNote` says so in the row when it is true and
stays silent otherwise — and it REPORTS rather than refuses, because a panel that stopped talking to
a server it merely suspects would turn a warning into an outage, which is the failure the server's
own comment refuses for the mirror case.

**And who is allowed to run it (2026-09-09).** CI reaches this host through a key carrying a
**forced command** — `restrict,command="/opt/coai/src/deploy/coai-deploy-cmd.sh"` — so the key can
start nothing else: no shell, no pty, no forwarding, no `scp`. The wrapper honours exactly
`deploy <version>`, `deploy --rollback` and `health`, validates the version on the server side
before it reaches any command line, and refuses everything else with exit 90. The model is the one
`dew_flow_creds_for_devs` has used on this same box since it shipped; ConnectOtherAIs deployed over
an unrestricted root key until this landed, and never needed to.

Two consequences worth naming, because both were defects before they were design:

- **The wrapper pulls before it runs**, so the release script on the host can never be older than
  the workflow calling it. The first real CI deploy died on `unknown option '--from'` for exactly
  that reason — the checkout was three commits behind. Tracked local modifications are discarded on
  the way, because the only ones this host ever collected were a hand `chmod +x` working around a
  file committed non-executable, and a pull that aborts on them breaks every future deploy.
- **The forced command names the file in the checkout**, not a copy under `/root`. A copy would have
  been a second thing to keep in step — the same shape of defect, one level up.


### Story 1.3 — the client half, and the two failures only a real server showed

The client is `coai-mcp` speaking to the server as an ordinary vendor. `RemoteRuntime` builds a command
line, `--ask-remote` does the HTTP, and everything above the adapter — the round, the scheduler, the
ledger, the panel — sees a reviewer like any other. The shape is `LocalRuntime`'s, reused rather than
invented; the decisions specific to it live in [module_runners.md](module_runners.md).

What this story changed about the SERVER's contract: nothing. What it proved about it: two things, and
neither was visible from either side alone.

- **The two clocks are a contract, not an implementation detail.** `POST /api/reviews` clamps
  `timeoutSeconds` to 30–1800 — the VENDOR's budget, per story 2.3's split of the queue clock from the
  run clock. The shim's own deadline is a different, shorter number, and sending it as the vendor's
  budget asked the server for an eight-second review and earned a `400` naming the range. The two are
  now separate flags on the shim's command line.
- **A client that is killed must still be able to cancel.** `DELETE /api/reviews/{id}` was built in 2.3
  for a client that changes its mind; the case that actually matters is a client that never gets the
  chance. The executor kills an abandoned reviewer, a killed process runs no cleanup, and the review
  then runs to completion on the company's subscription for an answer nobody will collect. The shim
  writes its job id to a file the moment the server accepts, and the parent cancels from that file
  afterwards. **Two things about that `DELETE` are contract facts, not client details:** it must carry
  `X-Coai-Contract`, which the server judges before the token and without which it answers `426`; and
  a client that cannot reach the server must KEEP its claim, because the server's queue deadline is
  slow and the claim is the only thing that can stop the job sooner.
- **`timeoutSeconds` is clamped by the client to the server's own 30..1800.** The range is the
  server's, and a person setting an eight-second reviewer timeout is not asking for a broken review —
  they are asking to wait less. So the client sends a budget the server will accept and enforces the
  shorter wait itself.

`GET /api/catalog` turns out to answer a second question for free. It was specified as the allowlist
feed for *Add a reviewer*; it is also the only honest health probe a remote vendor has, because the
server already counts its slots for its own queue. So a Team-server vendor's row in `providers` reads
*2 of 3 accounts ready on the Team server at …* — and, when nothing is ready, says whether the accounts
are **signed out** (the operator must act) or **rate-limited** (they return by themselves). A client
cannot compute either, and both were already on the wire.

**Deferred deliberately:** the extension's declaration points (`models.ts` RUNTIMES, `vendors.ts`, the
`package.json` enum) are story 3.1's. Shipping them now would put a `remote` option in the panel that
nobody can configure — no server URL field, no sign-in, no token — so every reviewer it created would
exit `77 not signed in`. An accepted finding from the code round said so.

### Epic 3 — the panel, and the three things it had to be told

The extension's half: a **Team servers** section, adding a reviewer from a server's catalog, and
what each server says was spent on it. `teamServers.ts` is pure, `teamServerApi.ts` is the wire,
`teamServerAuth.ts` is the half that touches `vscode` and the disk, `teamServerView.ts` is the
markup. Everything except the last is testable in plain Node, which is why the security decisions
below are assertions rather than comments.

**One URL, one token file — asserted from both languages.** The extension WRITES the token and the
MCP shim READS it, each deriving the path independently: TypeScript's `URL` here, .NET's `Uri`
there. Isolated tests on each side cannot see a divergence, because each side is self-consistent;
the failure appears only as somebody signing in successfully and being told they are not signed in
one second later. So the vectors live in `shared/team-server-url-vectors.json` and BOTH suites
assert them — 38 C# assertions and their TypeScript twins. Two reviewers raised it independently on
the plan round, and the two languages turned out to already agree on every vector.

**A row's id and the server's name for a vendor are two different things.** Rows are
`<serverId>-<vendor>` so two Team servers each offering `codex` do not collide, and the id names the
row, its spending history and its vault key. The server knows only `codex`. `remoteVendor` carries
that, all the way to `--vendor`. Without it every Team-server review would have been refused on
arrival and reported as a vendor the server "does not offer" — which reads exactly like a typo.

**And for its first two releases it did not carry it.** `VendorDto.RemoteVendor` and
`VendorIdentity.VendorOnServer` shipped with epic 3 and nothing filled them: `vendorsEnv` in
`src_vs_code/src/vendors.ts` wrote `id`, `runtime`, `model`, `baseUrl` and the two stage flags, and
the field the whole seam exists for was never in the JSON. Both halves' tests passed, because each
half was self-consistent — the C# side parsed a field the TypeScript side never sent, and no test
anywhere asserted the crossing. `PLAN_team_server.md:401` had named `vendorsEnv` as a site to change
and `:712` had asked for the `settingsReach` test; neither was done, and nothing failed to say so.
Fixed 2026-09-07 with the assertion on both sides — `settingsReach.test.ts` for what is written,
`VendorRuntimeSurvivesParsingTests.ATeamServerRowReachesTheAdapterUnderTheServersOwnNameForIt` for
what is read. `teamServerId` deliberately does not cross: the server has no field for it and no
question it answers.

**And a row that still has no name for its server says so, instead of reading as a typo.** When the
catalog does not list what was asked for, `RemoteProbe.NotOffered` now adds — only when the row
recorded no `remoteVendor` — that its own id was used as the name and that a row from a Team server
should be removed and added again. It does NOT claim the id was never typed: `VendorIdentity`
falls back to the id, which is right for a hand-written row somebody called `codex`, and nothing at
the probe can tell that apart from a generated `remsoftdev-claude`. The first draft of the sentence
did claim it, and the repository's own test for the plain message was the fixture that refuted it.

**A sign-in belongs to a SIDE of the machine, not to the machine.** The token file is per side
already — `coaiDataDir()` is a path on whichever extension host is running — so the record that
describes it is too, and the panel renders THAT rather than the shared intention. With settings
shared, a WSL window opened after a Windows sign-in mints its own token from the shared record
without asking anybody, and no token crosses between the two filesystems; with the sides separated,
each can hold a different account. A sign-out stamps the moment, and every other side under the same
record signs itself out on its next refresh — otherwise signing out on Windows left a usable token
inside the distro and a live session on the server. The whole rule is one pure function,
`sessionAction`; see [module_extension.md](module_extension.md).

**The server id is generated once and never rewritten.** Not the display name, which is editable, and
not the URL, which can be corrected after a typo: either would orphan every reviewer row the first
time somebody changed it.

**An advertised scope is a trust boundary, not a shape.** A person adds a server by typing a URL, so
a hostile one could otherwise advertise any scope and have the extension mint a Microsoft token for
it and post it straight back. Two things are pinned: the resource must be `api://<guid>` — never a
Graph scope — and the permission must be exactly `coai.access`. The application id is still the
server's to choose, so the first sign-in to a given server asks the person to confirm it, once.
Entra's own consent screen is the second backstop, not a substitute.

**Silent renewal is silent.** `clearSessionPreference` forces an account prompt and `createIfNone:
false` forbids showing one, so the pair the plan originally specified could only ever return
nothing — and the extension would have read that as an expired identity session and signed people
out. Weekly. Which is the exact thing silent renewal exists to prevent.

**A sign-in that half worked is undone.** If the session is created but the token cannot be written,
the session is DELETED again: otherwise a live session exists on the server that this machine can
neither use nor revoke. Signing out is best effort against the SERVER — one that is down must not
keep somebody signed in locally — and NOT best effort against the disk, where a surviving token is a
usable credential and its path is named.

**Removing a server deals with what pointed at it**: it signs out first, then names the reviewer rows
that cannot work without it and lets the person choose, because those rows carry spending history.

**Nothing renders from the network.** The panel draws from what was last learned and a fetch
repaints when it lands; every request carries an `AbortController` deadline, and a refusal, a
timeout and a dropped connection are all answers rather than exceptions thrown into a render. A
catalog that could not be re-fetched is shown as STALE rather than as absent.

### Story 2.1 — identity and sessions

- **A session is minted from an identity provider's token and never from another session.** A token
  that could mint its own successor would never expire, which is the one property a deadline exists
  to give it.
- **The deadline is absolute, not sliding.** A session that renewed itself on use would let a stolen
  token live for as long as the thief kept using it. The panel re-mints silently before it passes,
  so nobody is logged out by it. `LastUsedUtc` is informational and written back at most hourly —
  the alternative is a disk write per request for a field that decides nothing, and a long poll asks
  every twenty-five seconds.
- **The domain is re-checked on every request, not only at sign-in.** The session's principal
  carries the email as an ordinary claim, so `RequireCaller` applies the allow-list to a session
  exactly as to a token. Without this, somebody whose domain is removed keeps a week of access to
  the company's paid subscriptions.
- **A Microsoft tenant with no audience refuses to START** — stricter than the vault, which only
  warns. That server predates its own app registration and had deployments without one; this server
  mints sessions, so an unchecked audience means any token issued to anyone in the tenant for any
  other application buys a seven-day pass. The registration exists from day one, so there is nothing
  to be lenient about.
- **`DELETE /api/session` refuses an identity provider's token** rather than answering 204. A
  stateless token is not this server's to withdraw, and saying 204 would tell a person a credential
  was revoked when nothing was.
- **`DELETE` answers 500 when the file would not go.** A revoke that reports 204 over a failed
  delete tells a person their credential was withdrawn while a stolen bearer goes on working until
  it expires — the one lie a revoke endpoint must not tell. `SessionStore.Revoke` returns whether it
  happened, and "already gone" counts as gone.
- **`X-Forwarded-*` is trusted from loopback and the private ranges only.** An earlier draft cleared
  the list, which trusts those headers from anybody who can reach the socket: a direct caller could
  send `X-Forwarded-Proto: https` and walk past the HTTPS check, or forge `X-Forwarded-For` and move
  into another person's rate-limit partition. `Coai:TrustedProxies` overrides it, all or nothing —
  a half-read list is a trust boundary nobody wrote, and it would fail open.
- **A swallowed filesystem failure is still reported.** An unreadable session and an unknown one are
  the same 401 to a caller and completely different things to an operator; the store takes a
  callback and the host logs it.
- **The raw token is never stored.** The file is named by its SHA-256, so a stolen data directory
  reveals which emails have sessions and nothing anyone could authenticate with.

### Story 2.2 — the vendors and the accounts

- **Concurrency on an account is an INVARIANT, not a setting.** The draft had `slotConcurrency` in
  `vendors.json`, defaulting to 1. It is gone: every one of these CLIs rewrites its own OAuth token
  on rotation, so two processes on one account race and the loser gets `invalid_grant` — the account
  is signed out until a human returns to the VM. An option whose only safe value is its default is a
  loaded gun with a note on it.
- **The lock is a file handle, because the other holder is another process.** A review runs inside
  the server; `login` arrives as `docker compose exec`. `FileShare.None` is kernel-enforced across
  processes and released when the handle closes — including on a kill — which is the same exclusion
  `EngineLease` already uses for the GPU. A leftover `.lock` FILE blocks nothing; only the handle
  carries the lock. An age threshold was proposed on the plan round and declined: it would break a
  lock whose holder is alive and working, which is precisely the race this prevents. The bounded
  wait (`Coai:LoginWaitSeconds`, default 2 min) is what makes a genuinely hung review visible.
- **Health is about the BINARY; usability is about the ACCOUNTS.** `VendorProbe` runs the CLI with
  the server's environment, not any slot's `HOME`, so it can only answer "is it installed". If it
  were allowed to imply authentication, a vendor whose every account was signed out would show
  healthy while every job failed. The two never mix, and the test asserts the separation rather than
  a value — so it does not depend on whether the developer happens to have codex installed.
- **`needs sign-in` is not a cooldown.** A cooldown clears itself by the passage of time; being
  signed out never does. They are separate fields with separate cures, and the catalog's counts and
  `SlotSelector.Explain` say which applies — "try again in an hour" and "nobody will ever try
  again" must not look the same.
- **A bad `vendors.json` keeps the previous allowlist AND says so on the catalog.** Emptying the
  allowlist on a typo refuses every review, which looks like an outage with no error. But keeping the
  old one means disk and behaviour disagree, so the reason travels in `CatalogDto.Error` — visible on
  the screen the operator is already looking at, not only in a log on a box they must SSH into.
- **The reload token is a content hash.** A same-size replacement inside the filesystem's timestamp
  resolution leaves a metadata stamp unchanged, and the operator would conclude hot reload is broken.
  The file is read ONCE and hashed from those same bytes, so the host can never remember a token for
  content it did not parse. A UTF-8 BOM is skipped — several editors write one, and the reward for
  using Notepad was `'0xEF' is an invalid start of a value`.
- **Isolation is more than `HOME`.** `XDG_CONFIG_HOME`, `XDG_DATA_HOME`, `XDG_CACHE_HOME` and
  `XDG_STATE_HOME` are redirected into the slot as well. Tools that store state under those read them
  from the ambient environment when unset, so two slots would share one config directory and the
  second sign-in would overwrite the first. For `antigravity`, which has no directory variable of its
  own, these ARE the whole isolation.
- **What a job can reach: its prompt, its account, its own directory — and nothing else** (story 2.2
  of [PLAN_a_reviewer_on_the_team_server_is_confined_to_its_prompt.md](PLAN_a_reviewer_on_the_team_server_is_confined_to_its_prompt.md),
  2026-09-11). A job is one authorised employee's arbitrary prompt run through an agentic CLI on the
  box that holds every shared account, as root, and the finding text goes back to that employee
  verbatim. So `ReviewLauncher` launches every reviewer confined, and it does so through ONE step
  (`Confined`) reading ONE value (`Confinement.OfEveryJob`), from which both halves are derived: the
  adapter's — `ReviewerSettings.Confined`, so claude's `--disallowedTools` names `Bash`, `Read`,
  `Glob`, `Grep`, `WebFetch`, `WebSearch`, `Task` and `Agent` beside the write tools — and the
  launcher's — `ProcessRequest.InheritsEnvironment = false`, so the child starts from
  `ProcessEnvironment.Passthrough` rather than from the server's process, where `/etc/coai-server.env`
  lives. Two flags on two types that never meet was epic 1's accepted Major (codex): set one and miss
  the other and you have an isolated environment with a shell, or the reverse, and both look
  confined. The slot's own variables are applied last and still arrive, so confinement takes nothing
  from the account isolation above; and `TMPDIR`, `TMP` and `TEMP` are set to the job's own
  `coai-server-job-…` directory (gemini, Major) — the allowlist passes them through, and on a shared
  box as root that is one `/tmp` for every job and the host's sockets. The directory is deleted in
  the same `finally`, so nothing a reviewer writes there outlives the job. The retry the finding
  assumed does not exist in this binary: the launcher makes ONE launch (`LaunchAsync`, no repair) —
  plus at most the one continuation its adapter asks for, derived FROM `Confined`'s output (next
  bullet) — and the server's own retry is the runner requeueing onto another account, which re-enters
  the same step. What the suite asserts is what is SENT — `ReviewLauncherTests` reads both halves off the
  launched request, `ConfinementTests` holds the derivation — and whether the installed CLI accepts
  that argv is observable only on the box, which is `POST_DEPLOY.md` item 11. Codex and antigravity
  take no new flag; what their sandboxes leave open, reads, is
  [PLAN_team_server_unprivileged.md](../todo/PLAN_team_server_unprivileged.md)'s to close.
- **An agy reviewer whose shell command was auto-denied is asked again, HERE** (issue #515,
  2026-09-25). Headless `--mode plan` cannot ask anybody whether `run_command` may run, so agy denies
  it and ends its turn with an empty response. Locally the executor continues the SAME conversation
  (#504); on this host the conversation lives in the SLOT's `HOME`, so a repair from the client is a
  fresh job that meets the same denial. `ReviewLauncher.RunAsync` therefore asks the adapter the same
  question the local executor does — `IReviewerRuntime.FollowUp(first, transcript)` — after a CLEAN
  exit with an EMPTY answer (the "nothing" `Read` maps to `Unparseable`; the transcript is
  `ReviewerLaunch.Evidence`, which is exactly the labelled process transcript in that case). A
  continuation is `first with { --conversation <id>, stdin "commands are not available — answer
  now" }`, so it runs as the same account, in the same directory, under the same confinement; it
  gets the lesser of what the job's `RunBudget` left and its own timeout, and is NOT started below
  `LeastFollowUp` (10 s), where its timeout would replace the denial with a vaguer story — the
  `Unparseable` then says it was "not asked again" and why. Its verdict is the job's: an answer (both
  launches billed), an `Unparseable` that says the continuation came back empty too (both billed), or
  its own terminal outcome — which, like every terminal outcome on this server, carries no usage, so
  the first launch's tokens are then not recorded. Only agy's adapter implements `FollowUp`; claude
  and codex jobs are one launch, as before. **Not covered here, as locally:** a denied turn that still
  wrote a non-JSON answer (the client repairs it) and a denial that exited non-zero. Whether the
  conversation resolves under a confined environment on the box's installed agy is observable only
  there — the suite asserts what is SENT (`ReviewLauncherTests`, the eight #515 tests).
- **An agy job's answer is the CLI's `structured_output`, once** (2026-11-13). agy 1.5.8 with `--json-schema` adds
  a reminder turn and `result.response` carries every turn's text — four copies in the one canary review of
  gemini-4-hydrogen-low on this server. The job reads the answer through the shared adapter
  (`AntigravityRuntime.ReadAnswer`, #990), which returns `structured_output` when it is an object and `response`
  otherwise; `ReviewLauncherTests.AnAgyJobsAnswer_IsTheStructuredOutput_NotEveryTurnsText` pins it here (red with
  the pre-#990 adapter).
- **A Team-server agy reviewer's tool calls are answered by `coai-server --agy-hook`** (2026-11-15). The read-only
  folder's hook starts this binary (`Program.cs` routes `--agy-hook` before the web host), and on agy 1.5.9 — which
  renamed `view_file` to `read_file` — `AntigravityReadOnly.Decide` allows exactly those two tools and denies every other
  (#995). `TheServerBinaryAnswersTheAgyHookTests` runs the built server binary and pins it, so a server release carries the fix. Since 2026-11-16 `Decide` also allows a reader only inside the job's granted roots and outside the coai folder, so one job's reviewer cannot read another job's folder under `/tmp` (RESULTS_agy_read_file.md §6, SECURITY.md).
  *(Note 2026-11-18, `research/PLAN_the_agy_hook_on_windows_folds_dot_dot_as_text.md`: the hook now knows the coai folder from where it runs, so the
  Team server's per-slot `HOME` and `XDG_DATA_HOME` do not matter; it looks at no network or device path; and `TheServerBinaryAnswersTheAgyHookTests`
  gains the cases S7 to S11 — a root that sorts before the coai folder, the coai folder denied wherever it stands, a hook run outside `.agents`,
  a network `Path`, and a `Path` with a `..`. Today's job roots sort after `/root/.local/share`, so the server cannot show the old defect; the release runs the
  `POST_DEPLOY.md` hook probes as before. A job folder on a network mount is not supported. See RESULTS_agy_read_file.md §7.)*

```mermaid
sequenceDiagram
  participant R as JobRunner
  participant L as ReviewLauncher
  participant V as agy (the slot's HOME)
  R->>L: RunAsync(job)
  L->>V: first launch (Confined)
  V-->>L: exit 0, empty response, "auto-denied", conversation_id
  alt the adapter has a FollowUp and at least 10 s of RunBudget is left
    L->>V: --conversation id, "commands are not available, answer now"
    V-->>L: the schema's JSON, or nothing, or a terminal outcome
    L-->>R: that answer or Unparseable (both launches billed), or the terminal outcome
  else a FollowUp, but less than 10 s left
    L-->>R: Unparseable, "not asked again" and why
  else no follow-up
    L-->>R: as before
  end
  Note over L: the job's directory (schema, TMPDIR) is deleted after BOTH launches
```

- **The cooldown guess errs LONG.** Waiting too long costs one queued review some latency; retrying
  too early spends quota against a live limit, which on some plans extends it. So an unzoned time is
  never allowed to resolve to less than the 30-minute fallback, repeats double to a 5 h ceiling, and
  every pattern in the parser matches a line somebody actually captured from the VM.
- **A stated DURATION is believed (2026-10-11, story 5.3a of `research/PLAN_every_round_is_counted.md`).** agy says how
  long, not when — `… Individual quota reached. … Resets in 88h49m9s.` — and no form read it, so an exhausted Gemini
  slot sat on the doubling 30-minute guess and was asked again into the refusal for the whole ~110 h. The duration
  form (`Resets in <h>h<m>m<s>s`, any part may be absent, one space allowed inside — `2h 30m`) is read FIRST, so
  "resets in" is never offered to the clock-time form that also starts at "resets"; it is believed like a named
  instant (`MaxGuess` caps only the guess) up to `MaxStatedWait`, fourteen days — longer than any window these vendors
  state. **It is read whole or not at all:** text glued to a unit (`2seconds`) or a spaced number after it
  (`2h 30 minutes`) refuses the match, and so does a punctuation separator before more digits (`2h, 30m`, `2h; 30m`),
  because its first part alone is a SHORTER wait than the one stated (CodeRabbit on #754, twice); a comma that ENDS
  the duration (`2h, then try again`) still reads it. A wait that was stated and could not be read — such a form, a wait in words (`Resets in one hour`), a
  number past the ceiling, one too large to be an instant — errs LONG, to `MaxGuess` (5 h), never the 30-minute retry
  and never a throw that fails the job. **"Weekly" is checked first**, because its guess is the longer one (a day): a
  line saying both errs to the day.
  `SlotRegistry.MarkCoolingDown` already persisted what the parser answers, so the parser was the whole fix.
  A punctuation separator before more digits (`2h, 30m`, `2h; 30m`) refuses the match too, while a comma that ends the
  duration (`2h, then try again`) still reads it (CodeRabbit on #754 again).
- **The parser lives in the shared runners library now (2026-10-11, story 5.3b).** `CooldownParser` moved to
  `src_mcp/runners/Reviewers/CooldownParser.cs`: the dependency runs server → mcp, so the local half could not reach it
  here, and a second copy would be two readings of one vendor sentence. The server still parks a slot on `Until`; the
  local half reads `StatedReset`, the same reading without the guess (module_runners.md, *A stated reset is never
  waited out locally*). Its tests moved with it, to `src_mcp/tests/CooldownParserTests.cs`; `AStatedResetParksTheSlotTests`
  (the server's park) stays here.
- **A parked account is heard (2026-10-11, story 5.3b).** Two additive, defaulted fields, so an older client reads both
  answers unchanged:
  - `/api/catalog` — `vendors[].slots.resetsUtc`: when the FIRST parked account of that vendor comes back, the earliest
    `CooldownUntilUtc` among the slots cooling down, in UTC (`O`), empty when none is. An instant only — never a slot's
    name, never an email (`TheCatalog_SaysWhenTheFirstParkedAccountComesBack_NamingNoAccount` asserts the body carries
    neither). The extension's Team servers view says it: *codex: all 2 rate-limited, they come back by themselves — the
    first in 89 h (Wed 04:49)*.
  - `GET /api/reviews/{id}` — `waiting`: for a QUEUED job that no account can take now, `SlotSelector.Explain`'s sentence
    (*every account is rate-limited; the first comes back at …*, or *every account is signed out — run `coai-server
    login …`*), computed at the poll by `QueueWaiting` (`src/Slots/QueueWaiting.cs`) from the same registry the runner
    claims from; empty for a job that is not queued and for one an account could take (its `position` says the rest).
    **Its own field, not `reason`:** `reason` is the FAILURE's own words, and the shipped shim renders it inside its
    failure sentence — a queued job has failed at nothing. `Explain` was written for this and no status path called it
    until now (5.3a's code round). The shim appends it to its queued progress line.
- **`login` is attached to the terminal, and is the ONE thing here that does not use
  `ProcessLauncher`.** That launcher redirects stdout, stderr and stdin, which is right for
  everything that wants output as a string — and fatal for a sign-in, which prints a URL and a code
  and then waits for a person. Captured, the operator saw nothing and the CLI read EOF from a closed
  stdin: the one interactive command in the product was the one command that could not be used.
  `InteractiveProcess` starts the child with every redirection off. Widening `ProcessLauncher` with a
  "do not redirect" flag was the alternative and is worse — its whole return type is
  `StdOut`/`StdErr`, and a mode where both are empty by construction is a shape that lies.
- **The lease writes state BEFORE it releases the lock.** The other order leaves a window in which
  another process takes the account, reads the state and writes it back while this lease is still
  about to write its own — and the later write silently overwrites whatever the other just recorded,
  which could be a fresh cooldown or a needs-sign-in. The account would then look ready and be picked
  again immediately: the exact outcome the lock exists to prevent. The release is in a `finally`, and
  the state write cannot throw out of a `Dispose`.
- **The vendor `id` is validated as a path segment, exactly as a slot name is.** It becomes a
  directory under `accounts/`, so `"id": "../shared"` would have created directories and written
  OAuth credentials outside the data root. The slot names were checked from the first draft and the
  id simply was not.
- **Every swallowed filesystem failure is reported.** A chmod that could not be applied still leaves
  credentials readable by other users on the host; a token file that exists but cannot be read is
  indistinguishable from an absent one unless somebody says so — and `login` would start an
  interactive sign-in for an account that already had a perfectly good token. Both now name the path
  in the log. Refusing to SERVE over a failed chmod was proposed and declined: this process may not
  own the mode of a bind-mounted volume, and a server that will not start is worse than a loud one.
- **Probes are cached per RUNTIME and run in parallel.** One global semaphore made every catalog
  request wait behind whichever probe was running — including requests for other vendors and ones
  whose answer was already cached — and the vendors were probed one after another, so ten vendors
  meant ten sequential process launches before the endpoint answered.

- **A handler needs a second parameter.** A lambda whose only parameter is `HttpContext` is treated
  as a `RequestDelegate`, whose return value is discarded — the catalog answered 200 with an empty
  body until it took a `CancellationToken` too. Found by its own tests.

### Story 2.3 — the jobs

- **Queueing and running are different clocks, and conflating them was a real bug.** The draft
  stamped one deadline at submit. With a global concurrency of one, the second job of a pair then
  arrived at its account with almost no time left — or expired having never run at all. So a queued
  job is judged on how long it has WAITED (`Coai:QueueWaitMinutes`, 10 by default) and a running one
  on how long it has RUN, from the moment it started.
- **The server owns both deadlines, not the client.** A client that is killed, sleeps or loses its
  network stops costing anything: its queued job is discarded BEFORE it is ever handed an account.
  Without that, an abandoned review wins a slot ten minutes later and spends the team's subscription
  on an answer nobody collects. `DELETE` is the polite path; the deadline is the one that holds when
  the client is gone.
- **Cancelling is atomic with dispatch.** `Cancel` and `TryClaim` take the same lock, so a `204` can
  never be followed by a launch. Telling somebody their review was cancelled and then paying for it
  is the one outcome a cancel must not produce.
- **The id carries the server run**, so a poll after a restart says `lost` rather than `unknown` —
  opposite instructions for a client. An epoch that does not parse, or is not strictly earlier than
  this run's, is `unknown`: `lost` is what makes automated clients start recovery, so a typo or a
  skewed clock must not produce it.
- **Somebody else's review answers 403, not 404.** Hiding existence was the first draft and two
  reviewers argued the same thing against it: every caller is an authenticated member of one company
  and an id is an unguessable `<epoch>-<guid>`, so confirming existence leaks nothing worth having,
  while hiding it left a person chasing a missing review unable to tell a mistyped id from a dropped
  job.
- **Two caps, counting different things.** `Coai:PerCallerQueued` (20) is how many of your reviews
  may WAIT — the next is refused with `429` and a `Retry-After`, because a queue nobody drains just
  holds other people's turn. `Coai:PerCallerRunning` (3) is how many may be on a vendor at once —
  exceeding it refuses nothing, it leaves the job queued.
- **A poll of a FINISHED review returns at once**, whatever `wait` says. Waiting for a change that
  already happened is how a client reconnecting after a blip stares at an answer the server already
  has for twenty-five seconds.
- **Every path ends in a terminal state.** The six vendor outcomes describe what the VENDOR does; a
  broad catch covers what the machinery does, because a job stuck `Running` is a caller polling for
  ever and an account nobody releases.
- **The sweep is on a timer, not an event.** An event-driven deadline is only checked when something
  happens, so a running job whose deadline passes on an idle server would keep going and keep
  spending.
- **The server returns the vendor's RAW answer.** Parsing, repair and de-duplication stay in the
  client, so the same parser does not exist twice and drift.
- **A cancel STOPS the vendor, it does not merely relabel the record.** Each running job registers a
  cancellation source in the store, and the same call that ends the record fires it. Without that the
  API reported `cancelled` while the CLI went on running, went on spending against the account, and
  held the slot the whole time.
- **A rate-limited account is parked and the review moves to the NEXT one.** Failing outright told a
  caller "rate limited" while a second signed-in account sat idle, which defeats the point of
  configuring more than one. Only when no account can take it does the review fail, carrying the
  vendor's own sentence.
- **Waiters are per job.** One shared list is woken by every submit and finish anywhere on the
  server, so a client polling its own queued review returned in milliseconds because a stranger's job
  moved — a long poll that had quietly become a busy poll, and a busy poll runs into the rate limiter.
- **An out-of-range `timeoutSeconds` and an unknown role are REFUSED naming the legal values**, not
  clamped or silently substituted. Somebody who asked for five seconds and got thirty draws the wrong
  conclusion from the result; a review that ran under a role nobody asked for looks like a normal one.
  **The legal values come from the shared role catalog since 2026-09-12** (`RoleCatalog.Builtin`,
  read from `shared/builtin-roles.json` through the core this server already references) rather than
  from a C# enum, and the endpoint canonicalises the spelling it accepts — a job sent as
  `architecture` is recorded, billed and answered as `Architecture`, which the old
  `Enum.TryParse(ignoreCase: true)` did and which is what stops one role becoming two rows in the
  usage view. It is still the SHIPPED five and nothing else: letting a company name roles of its own
  is `Coai:ExtraRoles`/`Coai:AllowAnyRole`, a later plan. What went with the enum is
  `ReviewLauncher.RoleOf`, whose `Enum.TryParse(...) ? parsed : default` turned any name it did not
  know into `PlanCritique` — harmless only because the endpoint refused first, and now impossible
  rather than guarded.
- **`lost` requires the whole id shape**, epoch and GUID. `123-typo` has an old-looking prefix, and
  `lost` is the answer that tells an automated client to resubmit — reporting it for an id nobody
  ever issued is how a typo turns into duplicate vendor spend.
- **The pump drains rather than ticking.** Starting one review per vendor per second left nine of ten
  free accounts idle while a queue backed up; it keeps starting while the vendor keeps saying yes, and
  the slot lock is what stops it. **What it does NOT yet do is use a second account** — measured
  2026-09-09: the drain ends at the first refused acquire, and `SlotSelector.Pick` returns the one
  least-recently-used ready account, whose `LastUsedUtc` is only written when its lease is RELEASED.
  So a busy account stays first in the ranking and is offered again, and a vendor runs one review at a
  time however many accounts it has. Nil effect on this deployment, which has one slot per vendor, and
  total on the day a second is signed in. Deliberately not fixed (the operator, 2026-09-11):
  [../todo/PLAN_the_second_account_actually_runs.md](../todo/PLAN_the_second_account_actually_runs.md).
- **The start signal is answered on EVERY exit, and the pump does not trust that it will be.** A
  filesystem error before the runner reached its claim — the audit's shape, a directory where a
  `.lock` file belongs — left `PumpAsync`'s promise unanswered for ever: the pump waited on it, no
  later vendor pumped, `Expire` never ran again, `StopAsync` wedged, and `/api/health` stayed green
  through all of it. Two guards, one at each end of the promise, because a wait whose correctness
  depends on another file keeping a promise is exactly what the next edit to that file breaks:
  `JobRunner` answers it in a `finally`, and `JobPump` waits on the promise OR the run, whichever
  settles first. The existing continuation still logs the fault.
- **A job's cancellation source is fired on cancel and disposed on FINISH, never both at once.**
  Cancelling and disposing in one breath meant the runner was awaiting on a token whose source had
  gone, so an ordinary cancellation surfaced as an `ObjectDisposedException` and was reported as
  "the server could not run this review".
- **Rotation is bounded by the accounts that have already refused**, not by the queue clock alone. A
  job whose vendor is saturated would otherwise cycle its accounts for the whole ten-minute window,
  re-asking ones it already knew were exhausted — failing either way, the only difference being how
  long the caller waited to be told.
- **The drain is bounded by the account count.** One tick starts at most as many reviews as the
  vendor has accounts, because that is the most that can run at once. A bare `while` was correct in
  principle and is the kind of correct that stops being true after somebody edits the claim path, in
  a loop that runs once a second for ever.
- **One ledger, not two.** `UsageLedger` gained an email column and a `RecordJob` overload rather
  than `src_server` growing its own JSONL writer — a second writer is how two spending records come
  to disagree.
- **The whole usage travels (2026-10-10, story 3.1 of `research/PLAN_every_round_is_counted.md`).** Every one of the 4 091
  lines on the live server held 0 cached and 0 reasoning tokens, and a crashed vendor's tokens were dropped: two longs
  carried the usage from the launcher to the ledger. Now `ReviewAttempt.Answered` and `ReviewAttempt.Failed` carry the
  launch's whole `Usage` — after a follow-up, both launches together, a terminal outcome included — `JobRecord.Usage`
  replaced `TokensIn`/`TokensOut` (both stay as read-only views for the status DTO), `JobTransitions.Succeed/Fail` take
  a `Usage`, `JobRunner` keeps it for EVERY failure (it used to for `Unparseable` alone), and `Ledger` writes through
  `RecordJob`'s `Usage` overload — cached, reasoning, *no price set* and *usage not captured* as a local line writes
  them. `UsageReader` reads the three fields back (`UsageEntryDto`, `UsageLine`); a line from before them reads 0 / 0 /
  empty, which is what it always meant. A `Failed` built from an outcome alone carries `ReviewerOutcome.TotalUsage`.
- **Every launch is a line (2026-10-10, story 3.3 of `research/PLAN_every_round_is_counted.md`).** Row 10 of the paid-path
  census (`research/RESULTS_vendor_quota_gauges.md` §5.1): a follow-up folded into the first launch's line, and an
  attempt a rate-limited slot handed back to the queue wrote NOTHING (`RateLimited` returned null and `Record` returned
  before the ledger). Now:
  - `ReviewAttempt.Launches` — the first launch and its follow-up in the same conversation (#515), each with what IT
    reported and how long it took (`ReviewLauncher.Launches`); the attempt's own usage stays the sum the job reports.
  - `JobRunner.Ledger` writes one line per launch through `LaunchLines.Of` (the same rule as the local ledger: the
    parts only when they add up to the job's usage exactly), every line carrying the **job's id as its `turn`** — a job
    IS one reviewer turn, and its id is already in the server's log — and its **`attempt`**: `first` when the job met
    one account, `rotated` when another had refused it, `followUp` for the continuation. The first launch of a
    follow-up pair says `UnparseableByVendor` (it ended with an empty answer, which is what a follow-up is asked
    after); the last line says the job's own ending.
  - A requeued attempt writes its own line before the job goes back to the queue: `RateLimited`, `rotated`, its usage
    (usually none — 0/0 with whatever note the usage carries), its seconds from the claim (`JobRunner.Refused`, a
    terminal record built for the line only, never stored). A review is counted by its turn, so this adds a launch,
    not a review.
  - `UsageEntryDto` and `UsageLine` read `turn` and `attempt`; a line older than the fields reads both empty.
  Still NOT written: a job ended by an infrastructure throw (the runner's broad catch — `NotStarted`, no line), and the
  cumulative difference of an agy follow-up (each line carries its own launch's report —
  `todo/PLAN_the_reviewer_follow_up_is_billed_once.md`). A job ended by the host stopping IS written since story 3.2 (below).
- **Each line says what it ran with (2026-10-11, story 3.4 of `research/PLAN_every_round_is_counted.md`).** A server line
  said who, which vendor and model and what it cost — not which CLI release ran it, whether the request's effort was
  applied, what tier the launch was told, or which account carried it. Now every line of a job carries:
  - `cli` — the vendor's runtime — and `cliVersion`: the first line of what that CLI last said to the catalog's health
    probe (`VendorHealthCache.LastSeenVersion`, handed to `ReviewLauncher` as `versionOf` in `Program.cs`). Never a
    `--version` per job: a server nobody's panel has asked since it started writes it empty.
  - `effort` / `effortFrom` as the launch's argv carried it: the request's effort taken as asked → `row`; lowered to
    `Coai:MaxEffort` → `server`; refused (`ClientOptions`' `Dropped` — every codex effort) → `dropped`, effort empty.
    `ClientOptions.Take` reads that off the same notes the 202 answers with (`TakenOptions.EffortFrom`), and the job
    carries it (`JobRecord.EffortFrom`) to its line. A request that asked none: what the SLOT's own codex
    `config.toml` names (`cli-config`), read through the launch's own environment — `CODEX_HOME`/`HOME` are the slot's.
  - `tier` / `tierFrom` as the argv carried it, labelled `server`: the request carries no tier, and a server launch is
    built with fast mode Off, so a codex job is told `service_tier=default` — whatever the slot's configuration says.
    A claude job on this server is handed no fast-mode file (no data folder) and claude's own settings are not read,
    so its tier is empty.
  - `job` (the job's id, which its `turn` also carries) and `slot` — the slot's NAME from `vendors.json`, which
    `VendorConfig.Refusal` holds to letters, digits, `-` and `_`; the account's sign-in is never named.
  `ReviewLauncher.RanWith` labels the confined launch after it is built (`ReviewAttempt.RanWith`), `JobRunner.Ledger`
  writes it on every line of the attempt — a requeued one's included — through `RecordJob`'s new `ranWith`, `job`
  and `slot`. `UsageEntryDto` and `UsageLine` (`RanWith`, `Job`, `Slot`) read the eight fields back; a line older than
  them reads `LaunchOptions.None` and empty.
- **How a job ended is said, not guessed (2026-10-11, story 3.2 of `research/PLAN_every_round_is_counted.md`).** The
  deployed server's own ledger line for a review its client withdrew after 8.4 s said `TimedOut` and a free 0/0
  (`tests/fixtures/usage/timed-out-withdrawal.jsonl`): the executor read only the launcher's `TimedOut` flag
  ([module_runners.md](module_runners.md)); `JobStore.Cancel` and `JobStore.Expire` both stored `FailureKind.Cancelled`,
  told apart only by a sentence; `JobRunner` wrote its ledger line from its OWN recomputed record, so a cancel that landed
  while `Finish` ran was written as whatever the runner thought (an `ok`); and a thrown `OperationCanceledException`
  finished the job and wrote nothing. Now:
  - **A withdrawn launch is `Cancelled`, with its usage not captured.** `ReviewerExecutor` returns the new
    `ReviewerOutcome.Cancelled` (launch usage `Unknown`), `ReviewLauncher.Read` carries it, `JobRunner.Failed` maps it to
    `FailureKind.Cancelled`. A kill with only `TimedOut` set is still `TimedOut` — the reviewer's own deadline, the
    server's backstop exists to be later than.
  - **The cause is a WORD, set at the transition.** `JobRecord.EndCause`, one of `EndCauses` (in the runners library, so
    the ledger and the extension spell it the same): `JobStore.Cancel` → `withdrawn`; `JobStore.Expire` →
    `abandoned` / `backstop` / `queueExpired` from `JobTransitions.Expiry`, which pairs the cause with the sentence
    `ExpiryReason` always gave so the two cannot disagree; the runner's own `hostStopped` only when no store transition
    ended the job (the host's token). `JobTransitions.Cancel` is the one transition that writes the kind.
  - **The ledger reads the STORE's terminal record.** `JobStore.Finish` returns the record the store keeps — the one
    given, or the earlier cancel/expiry record carrying the late attempt's `Usage` (a billed first launch under a
    cancelled follow-up, an answer that landed a second before the DELETE: a status answering 0 for it would move the
    free-withdrawal lie from the ledger to the wire) — and `JobRunner.Ledger` writes from that, with `endCause` on the
    line that says `Cancelled` (`RecordJob`'s new parameter; a follow-up pair's first line ended on its own). The
    races: a cancel BEFORE `Finish` — the store's record wins, the attempt's usage rides on it; a cancel AFTER —
    `Cancel` finds a terminal job and answers null; the store's lock orders the two, and `Expire` fires the token
    before it writes but never releases the lock in between.
  - **Both shapes, exactly one line.** A launcher that reports `Cancelled` and one that throws converge:
    `JobRunner.RunAsync`'s catch records `new ReviewAttempt.Failed(new ReviewerOutcome.Cancelled())` through the same
    `Record`, and `ReviewLauncher.FollowedUpAsync` turns a cancellation thrown out of the FOLLOW-UP into a `Cancelled`
    launch so the denied, billed first launch keeps its line (a first launch that throws has nothing earlier to keep).
  - **On the wire, a NEW optional field, never a new failure name.** `ReviewStatusDto.EndCause` (trailing, defaulted);
    `failure` stays `cancelled`. Measured before choosing: `coai-mcp --ask-remote` and the extension's `remoteAsk.ts`
    both branch on `status` and only render `failure` inside a sentence, and `RemoteStatus` sets no
    `UnmappedMemberHandling`, so an older client ignores the field — a new failure NAME would have been shown verbatim
    by every shipped client, harmless but unmeasured. `http/reviews/happy.http` asserts both.
  - `UsageEntryDto`, `UsageLine.EndCause` and the extension's parser (`usage.ts`, `endCauseOf`) read it back; a line
    older than the field, every other ending and a local line say nothing. Nothing renders it yet.
  Not changed: a queued job that expires writes no line (nothing was sent); the local executor's line has no cause (the
  round's clock and the MCP client's own cancellation reach it as one token); `ReviewerOutcome.TimedOut`'s launch usage
  stays `Usage.None` on the server's attempt (a deadline line still reads 0/0 — not this story's defect, listed in the
  plan's open tail).
- **Each line names its round (2026-10-11, story 4.2 of `research/PLAN_every_round_is_counted.md`).** Every line of a job
  carries the `round` its request sent and the client's own word for the request (`clientAttempt`) beside the server's
  `attempt` — see *The round on the wire, as the server records it* below for how the request's fields are read.

### Story 2.4 — the money, and the contract suite

- **The ledger IS the source.** `usage.jsonl` already exists, is append-only, and a scan of a year is
  milliseconds at this deployment's ceiling. A table would mean a schema, a migration and two places
  that disagree about what a review cost. Aggregation is pure functions over parsed lines.
- **An unknown price is never zero.** Most lines have no price at all — these are subscription CLIs,
  not metered APIs — so summing null as zero would render "we do not know" as "this was free", the
  most expensive possible lie for a page about money. A mixed group reports `costIsFloor` AND
  `unpricedRuns`, because a bare flag cannot tell "one of forty is missing" from "thirty-nine are".
- **Failed runs are counted, never filtered.** A review that burned ninety seconds and answered
  nothing spent the same as one that answered.
- **Windows are half-open, `[from, to)`.** With both ends inclusive a run on the boundary belongs to
  two adjacent windows; with both exclusive it belongs to neither. The upper bound sits a second past
  now so a review that finished during the request is in `today`.
- **`week` is the last seven days, not the ISO week** — a calendar week shows a near-empty box every
  Monday morning, which reads as "we spent almost nothing" exactly when somebody looks. The cost is
  that the name is approximate, so the answer always carries the range it used.
- **Emails match case-insensitively.** An identity provider may return `Alice@Example.com` where the
  ledger holds `alice@example.com`; matching exactly shows that person an empty page and splits them
  into two rows in the company view.
- **`unreadableLines` is reported to an ADMIN only.** One torn line from months ago would otherwise
  sit on every person's own page for ever, telling them their record is damaged about something they
  cannot see, fix, or have caused.
- **The reader shares the file with the writer.** A read's default share mode forbids writers, so a
  review finishing while somebody looked at the usage page would fail to append its line and the
  spending record would silently lose a row.

### Who, with what, and per day — the Team server tab's server half (2026-10-09)

Epic 2 of [PLAN_team_usage_by_person.md](../todo/PLAN_team_usage_by_person.md), stories 2.1 and 2.2:
two additive answers and one new route, so an admin's tab can show names, a last seen, a price per
model and a month of bars. Nothing here changes what an older client reads.

- **`models[]` under every vendor row, in BOTH scopes.** The client prices each MODEL at its public
  list price, because a vendor's current model is not what ran (D4). Each model row carries the cost
  trio its vendor row carries — `costUsd`, `costIsFloor`, `unpricedRuns` — and all three rows on the
  page (vendor, model, kind) are built by ONE arithmetic, `UsageTotals.Add`, so they cannot disagree
  about a failed or an unpriced run. Grouped by the model id ordinally, and a line with no model —
  every line written before the column — is kept under `""`, which the client labels *unknown*:
  dropping it would hide spending. Computed for the personal answer too, because the JSON context
  writes nulls and a company-only breakdown would have put `"models": null` on every person's page.
- **`daily` on the company answer, and only there.** Thirty UTC calendar days ending with today,
  `[today − 29 days 00:00, tomorrow 00:00)`, DENSE: thirty buckets whatever happened, a `day` that is
  a `yyyy-MM-dd` STRING the client prints as it is (never through `new Date()`, which shifts it into
  the viewer's day), and on every day a row for every vendor seen anywhere in the range, zero where
  nothing ran — so a stacked bar needs no lookup. It is not the `month` window's trailing 30 × 24
  hours; a bar is a day and a day has a date. Omitted when null rather than written as `null`, which
  is the one place `ServerJsonContext` does that on purpose: a client reads the ABSENCE of `daily` as
  "not the company answer, or a server older than the chart" (D8), never as zero.
- **One scan for two ranges.** The reader keeps only what is inside the range it is handed, so a chart
  built from a `today` read would have shown one bar. The company branch reads the UNION of the
  selected window and the chart's thirty days once (`UsageRange.Union`), then the summary applies the
  window and the chart applies its own range to the same lines. The personal answer has no chart and
  still reads its window alone. When the deferred read-from-the-end plan reopens, its stop condition
  is the OLDER of the two ranges.
- **`GET /api/people` — the roster, three fields, admin-only.** The ledger knows who SPENT; only the
  sessions know who is signed in, and until this nothing listed them. `SessionStore.Active(now)` reads
  `sessions/*.json` directly and is the opposite of its siblings in three ways: it never deletes
  (`Sweep` and `Validate` do), it never moves `LastUsedUtc`, and it never reports a file it could not
  read — a vanished file is a session revoked between the listing and the read, a torn one is a write
  the sweep will remove, and a log line about either sixty times an hour per open admin page would
  bury the failures that matter. One row per case-insensitive email: the newest session's casing and
  its latest NON-EMPTY name (a renamed person signs in again, and the newest session carries the new
  name; a hand-written `"name": null` reads as empty rather than as a 500), the latest use over EVERY
  unexpired session, not the newest's (a laptop that never signs out is older than the phone that
  signed in yesterday) — at the store's one-hour resolution, so the page says *within the hour*. The
  endpoint drops a session whose domain has since left `Coai:AllowedDomains` (`CallerFilter.Admits`,
  the gate's own predicate): the store would still accept it, the server refuses every request from
  it, and a roster is for people the server serves. The same inline admin check and the same `403` as
  `scope=company`; the wire shape is pinned by a test that enumerates the JSON keys, because the number
  of fields is the privacy boundary. A display name is identity-provider text and is answered as it
  is — escaping it is the page's job, and a server that "cleaned" it would hand back a name that is
  not the person's.
- **Expired session files are swept at boot and every hour** — `SessionSweeper`, a hosted
  `PeriodicTimer` like `JobPump`'s deadline sweep. Until 2026-10-09 the only sweep was the boot line in
  `Program.cs`, and `Validate` removed an expired file only when its token was presented again, so a
  server that is never restarted kept every session whose owner simply stopped — and the roster read
  walked all of them once a minute. Each tick is its own unit: a failed sweep is logged and the next
  one runs.
- **A last-used stamp that cannot land is a warning, not a refused request.** `Validate` rewrites a
  session file once an hour by rename, and on Windows a rename over a file somebody holds open is
  refused (`UnauthorizedAccessException`) — a backup, an editor, or the roster's own read in progress.
  The stamp decides nothing, so `Validate` reports the failure and answers the session as it now is;
  `Issue` keeps throwing on a failed write, because a token the server never stored can only ever be
  refused. The obvious alternative — the reader granting `ReadWrite | Delete` — was measured and does
  not let `File.Move(overwrite)` through (`MoveFileEx` has no POSIX rename); `JsonFileStoreTests`
  keeps that measurement as a test so the share-side fix is not tried a second time.
- **The sweep deletes only what it has READ and judged** (risk consultation on story 2.1, 2026-10-10,
  HIGH). `JsonFileStore.Read` answered one null for three facts — absent, could not be opened, not
  JSON — and `Sweep` deleted every null. On Windows a session file is unreadable for exactly as long as
  another hand holds it, including this server's own rename of it under a last-used stamp, so the
  hourly sweep could delete a LIVE session; the concurrency test below lost one before the fix.
  `JsonFileStore.TryRead` now answers a closed `FileRead<T>` — `Absent`, `Unreadable(reason)`,
  `Corrupt(reason)`, `Found(value)` — and `SessionStore.Classify`, a pure function with its own test,
  judges only `Found` and `Corrupt`: expired, torn, or naming nobody is litter; `Unreadable` is kept
  and said once in the log ("kept — the sweep deletes only what it has read and judged"). `Read` stays
  as the convenience for callers that decide nothing on the difference (`Validate`, the slot state).
  Two more from the same consultation: a record with `"email": null` — valid JSON, future deadline —
  took every admin's roster down with a 500 through the gate's domain check; the store now judges a
  record *usable* by its email in one place (`Validate` refuses it, `Active` skips it, `Sweep` removes
  it and says so once), and `Write` no longer leaves its `*.tmp` behind when the rename is refused,
  which the hourly stamp did once an hour for ever. Pinned by `PeopleAndUsageAgreeTests` (the roster
  and the company spending answer a raw-token caller and a session caller alike — a mixed-case
  configured admin, a non-admin, an anonymous caller, and an admin a restart removed) and
  `SessionStoreConcurrencyTests` (six workers issuing, stamping, sweeping and listing over one
  directory: every live token still validates, the listing never throws, no `*.tmp` remains).
- **A vendor id is canonicalised once, in the reader**, to lower case — the form the catalog groups
  by (case-insensitively) and the palette knows. The summary, the people, the kinds and the chart each
  group case-insensitively but each kept the FIRST casing it met, and the summary and the chart meet
  different lines (the window's against the chart's), so one answer could say `Codex` where the other
  said `codex` and a client joining the two by id found nothing.
- **The refusal shape is one function now.** `Refusal.Json(because, status)` — the `{ error }` body
  every endpoint here answers — was built in-line at each endpoint until `/api/people` would have been
  the third copy; `UsageEndpoints` and the new route go through it. `SessionEndpoints` and the five
  in-line sites in `ReviewEndpoints` still build it by hand and are the next thing to move.
- **The admin decision is one function too** (code round on E1+E2, 2026-10-10). `AdminOnly.RefusalFor(caller,
  what)` — null for an admin, otherwise the 403 whose sentence names `Coai:Admins` and what was asked —
  is the predicate and the sentence in one place. `/api/people` is admin-only as a whole and is
  registered with `RequireAdmin(gate, "/api/people")` (an endpoint filter after `RequireCaller`, so the
  handler runs for nobody else); `/api/usage` answers `me` to everyone and asks the same function only
  from its company branch. Pinned by `PeopleAndUsageAgreeTests`: naming a different admin flips both
  routes for both people at once, and the two refusals are the one sentence with the route's name in it.
  The same round made the thirty-day chart count launches by (day, vendor) in ONE pass over the lines in
  range and build the dense rows as lookups — it used to re-scan each day's lines once per vendor — with
  the rows byte-identical, guarded by a several-vendors-over-several-days test. Its final round closed
  two more seams: the allow-list is applied by ONE method, `CallerFilter.Admits` — the gate's
  `Auth.RequireCaller` now takes it as the predicate instead of composing its own copy, and the roster
  already called it — pinned by a test in which one domain change refuses the raw token at the gate and
  drops the retained session from the roster together; and the chart's `DayDto.Vendors` and
  `DailyDto.Days` normalise to `[]` the way `UsageDto.Kinds` and `VendorTotal.Models` do, so a DTO
  built or deserialised without the list carries an empty one, never null.
- **The contract runner seeds one ledger line** (`http/run-contracts.mjs`), the developer's, stamped
  now: with an empty ledger `vendors` is `[]` and an assertion over each vendor's `models` passes over
  nothing. `http/people/people.http` mints its own session first for the same reason — the suite's
  personas are raw identity tokens with no session file — and withdraws it at the end. **Only the
  untagged requests depend on either fixture**, and they ask for `window=year` so a run straddling UTC
  midnight cannot miss a line stamped seconds earlier; every `@prod` request asserts the shape of
  whatever rows the live server has, because the post-deploy check sends exactly that subset at the
  deployed server (`common/http-contracts.md`, `# @prod`).

### The `http/` suite — and the bug only it could find

`http/` covers all eleven routes; `node http/run-contracts.mjs` builds the server, starts it on a free
port with a throwaway data directory, mints three personas through the `Local` scheme, runs httpyac
and tears everything down. The verdict is the exit code.

**It found a defect on its first cold start that 160 in-process tests could not see.** Request BODY
binding goes through the app's default `JsonSerializerOptions`, and with
`JsonSerializerIsReflectionEnabledByDefault=false` those have no resolver — so building the router
threw and the RELEASED binary answered 500 to everything, `/api/health` included. The tests never saw
it because the test host does not set that MSBuild property, so reflection is on there and binding
quietly works. `ConfigureHttpJsonOptions` now puts `ServerJsonContext` in the resolver chain.

That is the whole argument for this tier, and it arrived on the day it was written.

**The suite exercises the review flow for real** — 202, 200, 204 and the 403 for somebody else's —
because the stack has a vendor in the allowlist and no account signed in for it. The allowlist
accepts, the job queues, and the runner refuses to start it because there is nobody to run it as.
Without that fixture every submission was a 400 and those statuses were never exercised at all, so a
regression in queue acceptance or cancellation could ship with the suite green.

**The runner's own failures are classified as carefully as the API's.** Exit **1** is a contract
regression and nothing else; **3** is the machine (the build failed, the server never answered, the
harness was killed); **4** is a misconfigured suite. Reporting a missing httpyac as exit 1 would tell
whoever reads it that the API is broken when the harness is. The mapping lives in `http/verdict.mjs`, held by
`src_vs_code/src/test/httpContractVerdict.test.mjs` to the pinned httpyac's own codes: 6.16.7 exits **20** for a
failed assertion (its `testExitCode` hook), so until 2026-10-11 — when the runner knew only 1 — every real contract
regression was reported as exit 4, the misconfigured suite (seen by two agents' break-it runs on epic 4 and 5). A server that comes up and answers 500
to `/api/health` is reported as a CONTRACT failure at once, rather than being polled for forty
seconds and called an environment problem — which is what happened the first time, for the very
defect above.

**Three things about the runner cost an afternoon and are written down where they happened.** The
server writes to a FILE, never to a pipe: `spawnSync` blocks Node's event loop, so nothing drains a
piped stdout — the server fills it, blocks writing, stops answering, and the run wedges with every
assertion already passed. httpyac is a pinned local devDependency spawned as plain Node, because npx
on Windows puts a `cmd.exe` in between that does not exit. And the stack runs with a PATH holding no
vendor CLIs, so the catalog probe cannot start a `codex` that waits — the suite asserts `cliFound` is
a BOOLEAN, not that it is true, which is the same test on every machine. The whole run takes about
six seconds.

**An unknown `scope` is refused, not defaulted.** `?scope=compnay` used to answer 200 with the
caller's OWN total, and an admin reading that as the company's would decide from one person's
numbers. An empty `?window=` still means today: that is a client saying nothing, not naming something
wrong.

**No review ever reaches a vendor.** The suite's data directory is fresh, so no account is signed in,
the runner refuses to start a review on one, and every job stays queued — the submit/poll/cancel
contract is exercised at zero subscription cost. What that cannot reach is declared with
`# @uncovered` rather than faked: a review that actually ran, the queue-cap `429`, a failed session
delete, and the `426` — which is unreachable while `ContractVersion.Current` and the minimum are both
1, and gets its request the day the minimum is raised.

## Configuration

`Coai:AllowedDomains` (required unless `Coai:AllowAnyDomain`), `Coai:Admins`, `Coai:DataDir`,
`Coai:SessionTtlDays` (7), `Coai:MinimumClientContract`, `Coai:RequireForwardedHttps`,
`Coai:RateLimit:PermitLimit|WindowSeconds`, `Coai:TrustedProxies`, `Coai:LoginWaitSeconds`,
`Coai:LoginTimeoutSeconds`, `Coai:PerCallerQueued` (20), `Coai:PerCallerRunning` (3),
`Coai:MinimumClientContract` (1), `Coai:QueueWaitMinutes` (10 — how long a review waits for a free account, NOT how long the
vendor may take, which is the caller's own `timeoutSeconds`),
`Coai:ExtraRoles` (review roles this server will run BESIDE the five it ships with, comma separated)
and `Coai:AllowAnyRole` (accept any well-formed role id at all);
`Coai:AcceptClientSystemPrompt` (false — whether a client's system prompt is taken at all, contract 2) and
`Coai:MaxEffort` (empty — the highest effort a request may ask for; a level past it runs at it);
`Coai:DeadlineSafetyMarginSeconds` (5 — taken off a client's stated `remainingSeconds` at receipt; also the transit
allowance) and `Coai:MinStartSeconds` (10 — the least a launch's start-up needs; a job whose caller cannot wait that
long after the margin is ended at claim, never started — see *No start without budget* below);
`Auth:Microsoft:Tenant|Audiences|ClientScope`,
`Auth:Google:Enabled|Audiences`, `Auth:Local:SigningKey`. Environment form uses `__`.

**Startup refuses** when no scheme is configured, when a Microsoft tenant has no audiences, **when
Google is enabled with no audiences**, when the domain list is empty without the explicit override,
when a Local signing key is under 32 bytes, when `SessionTtlDays` is not positive, when `DataDir`
cannot be written, **when a `Coai:ExtraRoles` entry could never be a role id**, or when
`Coai:DeadlineSafetyMarginSeconds` is negative or `Coai:MinStartSeconds` is not positive
(`ClientBudgetPolicy.From`) — each with the sentence that names the cure. A misconfiguration that starts is a
server that answers 401 or 403 to everything with nothing in the log connecting the two.

### `AcceptedRoles`: which roles this server runs, decided once (2026-09-13)

`RoleCatalog.Builtin.Roles` was enumerated in TWO places answering the same question in their own
words — the unknown-role refusal in `ReviewEndpoints` and the missing-role refusal in `JobKinds`.
A configured list would have written the third, which is the shape plan 2 shipped with three of and
paid for. `AcceptedRoles` is that one place: constructed from configuration in `Program.cs` beside
the other keys, and registered as a singleton.

**Both gates read it, and a test fails when a third list appears.** `ReviewEndpoints`' unknown-role
refusal and `JobKinds`' missing-role refusal both ask this instance now, so a configured role cannot
be refused by one gate and listed by the other.

**The KIND is judged before the role, and that order is the fix for a contradiction.** A chat
carrying an unknown role used to be told *"'Invented' is not a review role. Accepted: …"* — so the
client picked one of the names it had just been handed, sent it, and was told *"a chat carries no
review role"*. Two refusals disagreeing one request apart. Whether a job may carry a role at all is a
question about the kind, and it is answered first. For a `review`, `JobKinds` then asks
`AcceptedRoles` about BOTH the missing role and the unknown one — taking the parameter and ignoring
it when a role was given was a seam that looked like validation and was not. An OLD client names no
kind, so that row judges nothing, and its role is checked in `ReviewEndpoints` instead: every client
is asked the question exactly once, on one side or the other. `OneAcceptedRoleListTests` scans the server's own
source and fails when any file but `AcceptedRoles.cs` enumerates `RoleCatalog.Builtin.Roles` — plan 2
is why that is a test rather than a note: it shipped with three independent counts of "which code
roles will run", and nothing was looking.

**The role is canonicalised ONCE, at the request boundary, before the idempotency fingerprint.**
`ReviewEndpoints.CanonicalRole` is gone; `Accepted` asks `AcceptedRoles.Canonical` and the result
feeds both the `JobRecord` and `Idempotency.Fingerprint`. Two clients disagreeing about the case of a
role therefore submit ONE job under one key, rather than two that a later ledger view has to merge.
**The role is TRIMMED, like the kind and the idempotency key beside it.** It was the one input at this boundary that was not, so a stray space made the shape rule refuse a perfectly good role and explain that a role id is latin and carries no hyphen. The ends only: a space in the middle is an id that could never be an environment variable. This is also what now catches a TRAILING newline — it is removed before anything looks at the shape — while the \A…\z anchors still refuse an interior one.

**Nothing is nothing, however it was spelled**: an absent role and one sent as three spaces both
canonicalise to empty, because returning `"   "` put whitespace into the record and the fingerprint
and made the same review two jobs depending on which way a client said nothing.

**`/api/catalog` says which roles this server will run.** `CatalogDto` carries `roles` — the list,
populated FROM the same `AcceptedRoles` the two gates refuse with, so what a client is told and what
the server accepts cannot be two answers — and `allowAnyRole`, a separate boolean.

**A separate boolean rather than a sentinel inside the list.** A marker such as `["*"]` was
considered and refused: `roles.includes(role)` is the obvious client code and it answers false for
every real role, so an entire server's configuration would be inverted by the one line anybody would
write. A boolean cannot be read wrongly by accident.

**And this is what makes a document review run here with no server change at all** (plan 5,
[PLAN_team_server_reviews_documents.md](PLAN_team_server_reviews_documents.md), 2026-09-14). The seed
gained `DocumentReview` and `DocumentSummary` in plan 4, so `AcceptedRoles`, both gates and
`/api/catalog` learned them the next time this project was compiled. Nothing downstream is
role-specific either: a job is a vendor CLI run against `job.Prompt` in a temp directory of its own,
and a document is simply what that prompt happens to contain — the document travels inside it exactly
as a plan does, with no new wire field, no upload and no artefact store on the box. `ADocumentRoleRunsHereTests`
names the two roles rather than deriving them from the seed like every other test here, so losing
them is a red test rather than a round that quietly stops asking, and runs one end to end from the
queue to an answer.

**Until the box is REDEPLOYED it runs the five it was built with, and says so.** The deploy is
manual (`workflow_dispatch`), so a tag does not put new roles on the machine: an old box answers
`/api/catalog` with its own list and `coai-mcp` excludes the document role by name, in that server's
own words. The one-call check before expecting otherwise is in [deploy/README.md](../deploy/README.md).

**And the seed's next role did NOT enter this way (2026-09-26, S2.1 of the feature-review plan).**
The seed gained `FeatureReview`, a role of a third stage, `feature`, and D10 says the Team server
takes no part in a feature review in this version. So `AcceptedRoles` now seeds the built-ins **by
stage** — the plan and result stages, `StagesRunHere` — and keeps the rest as `RunElsewhere`, a set
derived from the seed rather than listed, consulted in three places: `From` never seeds one,
`Guard` refuses one named in `Coai:ExtraRoles` at boot (an operator has configured a review this box
cannot run, which is the same class of mistake as a malformed id), and `Knows` refuses one BEFORE
`AllowAny` is consulted — "any role" means any role this server could run, never a review it knows
it cannot. The refusal names the stage and says where the feature gate runs. The client never sends
one (`ProviderSettings.Serves` excludes remote rows from the feature stage), so this is the second
line, not the first; `AcceptedRolesTests` pins all three, `AllowAny = true` included.

### The prompt is bounded here, not only by whoever sent it (2026-09-14)

`AcceptedRoles`' own remarks state the rule — *a client is not a boundary; anything reaching the
endpoints is checked here* — and the prompt was the field with no such check. `Refusal` asked whether
it was empty and nothing else, so the only thing between this box and a 30 MB body was nginx, which
refuses with an HTML page the shim reads as an unparseable vendor failure: a wall with no sentence,
on the endpoint whose whole design is that a refusal explains itself.

Two limits, answering two questions. **`ReviewEndpoints.MaxPromptBytes`** is 3 MiB, measured in UTF-8
bytes because that is what travels — a character count lets a document of Cyrillic or CJK through at
three times the size it claims — and the refusal names both numbers. **`MaxBodyBytes`** is that plus
an envelope allowance, set on `Kestrel.Limits.MaxRequestBodySize` in `Program.cs`, so an oversized
body is refused before it is read at all; a check after deserialisation has already buffered the
whole payload, which is a bound that protects nothing on a box limited to 1.5 GB. Both stay under
nginx's `client_max_body_size 4m`, so the edge and the application can never disagree about which of
them refuses. A document prompt cannot approach either: a document is capped at 256 KB before it is
ever composed, and `ADocumentSizedPromptIsFarBelowTheBound` is a test rather than arithmetic in a
comment, because arithmetic in a comment does not fail when somebody lowers the bound.

**The three bounds are a LADDER, and the top rung is read from the file that sets it.** Prompt <
body < edge, and each refusal is worse than the one below: a sentence, then a refusal without
reading, then an HTML page nothing can turn into either. `TheThreeBoundsAreALadderFromTheSentenceToTheWall`
parses `client_max_body_size` out of `deploy/nginx/coai` instead of repeating `4 * 1024 * 1024` — a
literal there is an assumption about another directory wearing an assertion's clothes, and somebody
lowering the edge to `2m` for an unrelated reason would leave the test green and the ladder inverted.
The headroom for JSON escaping is asserted as a fraction (at least a sixth) rather than left implicit;
it is deliberately not total, because a prompt of nothing but control characters escapes sixfold and
covering that would need a body limit above the edge. Two reviewers raised the relationship on plan
5's code round.

**And the 400 has a contract request.** `http/reviews/oversized.http` sends a prompt one byte past
the bound and one exactly at it, asserting both numbers appear in the refusal. Its payload is BUILT
in a pre-request script from the same arithmetic rather than written out — three megabytes in a
request file is not a request file anybody can read. The two bounds ABOVE this one have no contract
request and say so in that file's own header: neither refusal is the application's and neither
produces a body this suite could check.

**Absent means the five this product ships** — never "none", never "any". A server older than this
field sends no such property; a client reading that as an empty set would silently drop every
reviewer from every round, and reading it as "anything goes" would send custom roles to a server
certain to 400 them. An EMPTY list means the same as absent, because a server that HAS the field
always accepts at least five.

**The answer is re-asked, never remembered for ever.** `WarmRemoteRolesAsync` has no "already asked,
skip it" test, and the first version's did real harm: a 502 during a restart recorded `Unreachable`,
every later round saw a state that was no longer `NotAsked` and skipped the server, and that server's
custom roles stayed off for the life of the process — with the staleness running the other way too,
so an operator adding to `Coai:ExtraRoles` was never heard again. `RemoteProbe` already owns
freshness: it answers from its cache inside the window and backs off after a failure, so asking every
round costs nothing when the answer is fresh and is the only thing that can refresh it when it is
not. The servers are asked CONCURRENTLY, because five configured servers with three down used to mean
three timeouts in a row out of the round's own budget.

**Both clients ask now, and there are THREE answers rather than two.** `RemoteRoles` in coai-mcp and
`serverRoles.ts` in the extension read the same rule independently, and both distinguish a server
that ANSWERED without the field from one that could not be REACHED. Collapsing those two is how a
network blip becomes a silently smaller round: the fallback is identical — the five this product
ships, which every Team server has always run — but only one of them can honestly say why a role was
left out. `CanCarry` used to be `Catalog.ById(role)?.BuiltIn == true`, which is "the five this
product ships" written as though it were a fact about the server; it has been true of every Team
server until now and stops being true the moment an operator sets `Coai:ExtraRoles`.

**The exclusion says the server's own words.** It used to read *"it accepts the five this product
ships"* for every Team server; now it reads *"'Requirements we wrote' is not one of the roles this
Team server runs — it runs Architecture, Conventions"*, or names the older server, or says the
catalog could not be asked. The role is matched by its ID and SHOWN by the name the person gave it —
an existing test caught that when the first version used the id for both.

**And the panel says it BEFORE a round.** The Prompts section already holds every configured server's
catalog to draw its health, so each role carries a line naming any server that will not run it.
Silent when there are no Team servers, and silent when every server runs the role.

**Building it IS the boot guard.** `From` throws on a configured id that could never run, so an
operator who writes `My-Role` learns at startup rather than on every request. It is deliberately not
an eleventh parameter of `Startup.Guard`.

**An id is checked for SHAPE and for LENGTH.** `\A[A-Za-z][A-Za-z0-9_]*\z`, at most 48 characters —
the same bound the extension's `MAX_ROLE_ID_LENGTH` applies, so both halves refuse the same ids. The
anchors are `\A…\z` rather than `^…$` because **.NET's `$` also matches immediately before a trailing
newline**: `^[A-Za-z][A-Za-z0-9_]*$` accepts `"Requirements\n"`, which is an id carrying a line break
into an environment variable name, a ledger key and a log line. Caught by this type's own test before
it shipped; the client's copy of the expression has the same hole, recorded in the plan's open tail.

**One role is one ledger row, and `AllowAnyRole` no longer breaks that.** A recorded role is a KEY,
and a spelling passed through verbatim is how one role becomes two rows the day two clients disagree
about its case. A built-in takes the catalog's spelling and a configured role the operator's; under
`AllowAnyRole` there is no configured spelling, so the id is FOLDED — deterministic, needing no
configuration, and the same answer on every server. The plan's first draft wrote the split down as an
acceptable price and asked the operator about it; three reviewers refused that independently and one
named this answer.

**A refusal names the rule it broke.** A shape or length failure gets the rule; a well-formed id this
server does not know gets the accepted list. Answering a shape failure with "Accepted: PlanCritique,
…" under `AllowAnyRole` would tell an operator the server accepts five roles when it accepts any.

**The Google refusal was added on 2026-09-11 and is the same defect as the Microsoft one, one provider
over** (product audit of 2026-09-09, finding 9). The paragraph justifying the Microsoft guard had been
written, agreed and never carried across, so `Auth.cs` read `ValidateAudience = googleAudiences.Count > 0`
— a configuration mistake turning the check OFF instead of stopping the server. A Google ID token is
handed to every application a person signs into with Google, so without an audience check any
third-party app a colleague ever used could present that colleague here; issuer, signature, lifetime,
the allowed domain and `email_verified` stay checked, which is why it is a privilege path rather than
anonymous access and why it read as safe. `ValidateAudience` is unconditional now, because the guard
means there is no longer a state in which it could be false.

`coai.remsoft.dev` has Google disabled and Microsoft only, so this closed a door for the next
deployment rather than an open one here. What is NOT covered: no test presents a Google token with the
wrong `aud` and observes the 401 — the guard is tested, the enforcement is a request. The trigger is
written into the plan: that test is owed before Google is enabled anywhere.

## What is on disk

```
<DataDir>/
  vendors.json                     the operator's allowlist, edited by hand, hot-reloaded
  sessions/<sha256(token)>.json    one per server token; the raw token is never stored.
                                   Listed by GET /api/people as {email, displayName, lastUsedUtc}
                                   and nothing more — a read that never deletes; SessionSweeper
                                   removes the expired ones at boot and every hour
  accounts/<vendor>/<slot>/        used as HOME for a launch on that account
      .lock                        held with FileShare.None for the life of a job
      state.json                   cooldown, needs-sign-in, last used, consecutive cooldowns
      claude.token                 optional: a `claude setup-token` value instead of a sign-in
      .config/ .local/ .cache/     the XDG redirects, so nothing leaks between accounts
```

The account directories are `chmod 700` on creation, because they accumulate OAuth credentials and
default permissions make those readable by every other user on a shared host. A bind-mounted volume
owned by another uid cannot be chmod'ed by the server; that is the deployment check's job, and
failing to start over it would be worse than the exposure.

A running job has one directory outside `<DataDir>`: `coai-server-job-…` under the system temp, which
is its working directory and, since 2026-09-11, its `TMPDIR`/`TMP`/`TEMP` as well. It is created before
the launch and deleted in the launcher's `finally`, so a job's temporary files are gone with the job
rather than left in the one `/tmp` every other job on the box can read.

## A transitive package raised for an advisory (2026-12-10)

`Microsoft.IdentityModel.Tokens`, which the three JwtBearer schemes of `Auth` use, pulls
`Microsoft.Bcl.Cryptography` 10.0.2. GHSA-jhxf-6qff-p2jg (CVE-2026-128145, high) flags that version, and with
warnings as errors the NuGet audit (NU1903) failed every restore of the server and its tests. No published
JwtBearer or IdentityModel.Tokens needs a fixed version yet, so `CoaiServer.csproj` and `CoaiServer.Tests.csproj`
reference `Microsoft.Bcl.Cryptography` 10.0.16 DIRECTLY; the version and the reason are in
`Directory.Packages.props`. Transitive pinning is not used: it also pinned `xunit.v3.extensibility.core` onto the
server tests and broke their restore (NU1107). The regression check is the restore itself: the audit stays on and
fails the build again if a flagged version comes back. `AuthSchemeTests` (a valid token; alg none, another key,
expired, no email refused) pass on 10.0.16. Drop the two references when IdentityModel depends on 10.0.16 or later.

## Verification that matters

Tests drive the real app in-process (`WebApplicationFactory`), configured through **environment
variables** rather than `WithWebHostBuilder`: `Program.cs` reads its configuration before `Build()`,
so anything a factory adds later lands too late to be seen. That is the vault's own finding and its
harness came with it — which is also why every test class joins one non-parallel collection.

**The lock is proved by a second PROCESS, not a second call.** `SlotRegistryTests` holds an account
and then runs the real `coai-server login` binary, asserting it refuses with its own busy exit code.
An in-process test of this lock would prove the wrong thing entirely — the holder it must exclude
arrives via `docker compose exec`. Both lock tests were confirmed to have teeth by weakening
`FileShare.None` to `FileShare.ReadWrite`: the in-process one then reported the second acquire
succeeding, and the cross-process one reported `login` walking past the lock.

**A taken port is proved by the real binary too** (2026-10-02). `ATakenPortTests` holds a port and
starts the built `coai-server --urls` on it: the server must exit **75** (EX_TEMPFAIL) with one line
naming the address, never an unhandled exception — `TestServer` binds no socket, so only a process can
see this. Before the fix Kestrel's bind error escaped `RunAsync` as a crash; the decision now lives in
`BindFailure` (`src_mcp/service_defaults`), shared with `coai-bugs`, and the container's restart policy
retries a 75 like any transient failure.

**The endpoint filter changed no behaviour, and story 2.1's tests prove it** — all 37 of them pass
UNEDITED against the refactor, as do they against `SessionStore` moving onto the shared
`JsonFileStore`. That is what makes those two refactors checkable rather than asserted.

The suite covers what must never be accepted (no token, a foreign domain, `alg=none`, another key,
no email, expired, `email_verified:false`), the session's whole life (mint → use → revoke → refused;
a session cannot mint another; an expired one is refused and swept on sight; a removed domain stops
a live session), the startup refusals, and the one property the pipeline order exists for: two
callers behind one address do not spend each other's quota.

**Native AOT is analysed here and LINKED elsewhere.** `PublishAot` in the csproj makes the trim and
AOT analyzers run on every ordinary build, and they are clean — which is the check that matters
day to day, and the same one the vault server relies on. The native link is not run on a
developer's Windows box: cross-OS AOT is refused by the toolchain outright, and a local `win-x64`
publish needs a C++ linker that is not on this PATH. The real `linux-x64` publish belongs to the
image build (story 4.1) and to CI, and it is proved there rather than claimed here.

## Where it runs

Behind the **host** nginx on the CredsForDevs VM — not the vault's container, which binds loopback
and terminates no TLS. `coai.remsoft.dev` has its own site file and its own certificate; the app
binds `127.0.0.1:8090` and nothing else can reach it. See the plan's *Deployment* section for the
topology and for why the box's 3.8 GB of RAM is a design input rather than a footnote.

### The container image installs its CLIs checked (2026-10-11)

The image (`src_server/Dockerfile`, for a host that has no CLIs of its own — `coai.remsoft.dev` does not run it) installs
codex and claude through `src_server/install-cli.sh` (fetched to a file, accepted only behind a shebang, three bounded
attempts) and agy through `src_server/install-agy.sh`, which reads Google's release manifest
(`…us-central1.run.app/manifests/<platform>.json` → `{version, url, sha512}`), checks the tarball's SHA-512 and installs
the `antigravity` binary as `~/.local/bin/agy` — never the `antigravity.google` install page, which answered HTML on a
GitHub runner and broke a release (run 38075423539). Google's final `agy install` (shell start-up set-up) is not run: the
image sets `PATH` with `ENV`. Each CLI's `--version` runs in the build. `.github/workflows/server-image.yml` builds the
image (amd64 + arm64, no push, no cache) on pull requests that touch those files, so a runner proves the installs
before a release does. Detail and reasons: [PLAN_team_server.md](PLAN_team_server.md) *Deployment*; tests
`TheImageChecksEachInstallerTests` and `TheImageInstallsAgyFromItsManifestTests`.

**The job RUNS what it built (2026-10-12).** A build only proves three binaries start; each leg then loads the image
into the runner's docker (`load: true`, still no push) and runs `src_server/smoke-image.sh coai-server:smoke`:

- a throwaway data directory seeded as `http/run-contracts.mjs` seeds its own — one codex vendor in `vendors.json`, one
  ledger line for `dev@example.com` in `usage.jsonl`;
- the container started with that runner's Local sign-in configuration: a fresh random key per run
  (`Auth__Local__SigningKey`, passed by NAME from the environment, never on an argument list, masked on GitHub),
  `Coai__AllowedDomains=example.com`, `Coai__Admins=boss@example.com`, `Coai__RequireForwardedHttps=false`, Microsoft
  and Google off;
- `/api/health` waited for (60 s bound, early exit if the container is gone);
- a token minted the way the runner mints it (HS256, `iss: coai-local`, one hour), sent through a header file, and
  `GET /api/usage?window=year` asserted to carry the seeded launch (`scope: me`, vendor `codex`, model
  `gpt-5.6-luna`) — the server read its own ledger;
- `agy`, `codex` and `claude --version` run inside the running container as uid 10001.

The container runs with docker's own `--rm` and is stopped by id on every way out; its log is streamed to a file from the
start (a crashed `--rm` container takes its log with it) and printed on any failure. `TheImageSmokeUsesTheServerTests`
runs the parts that need no daemon: the key, the token and the seed against the real server in-process, the body check,
and — with a `docker` stub — the argument list, the log dump and the stop.

```mermaid
flowchart LR
  P["install-agy.sh<br/>platform linux_amd64 / linux_arm64 (+_musl)"] --> M["manifest JSON<br/>url + 128-hex sha512?"]
  M -- "no (page, missing): retry x3, show first bytes" --> F["build fails"]
  M -- yes --> D["download payload<br/>(retry x3)"]
  D --> H{"SHA-512 matches?"}
  H -- no --> F
  H -- yes --> X["extract antigravity<br/>install ~/.local/bin/agy 0755"]
  X --> V["Dockerfile: agy --version"]
```

```mermaid
sequenceDiagram
  participant J as server-image job (per arch)
  participant S as smoke-image.sh
  participant C as container (coai-server:smoke, --rm)
  J->>J: build, load: true, no push
  J->>S: bash src_server/smoke-image.sh coai-server:smoke
  S->>S: seed vendors.json + usage.jsonl, new random key
  S->>C: docker run -d --rm, key passed by name, data dir mounted
  loop until ok or 60 s
    S->>C: GET /api/health
  end
  S->>C: GET /api/usage?window=year (Bearer, minted HS256)
  C-->>S: scope me, vendor codex, model gpt-5.6-luna
  S->>C: docker exec --user 10001 agy / codex / claude --version
  S->>C: docker stop (log printed on failure)
```

### The server knows a chat from a review, and outlives the client that asked (2026-09-09)

Three fields and one expiry rule. No new endpoint and no second queue: a chat turn is a job, and
everything about how it is claimed, run, priced and recorded is unchanged.

**`kind` — and the nullable is the design, not an oversight.** The extension's chat shipped in
0.31.15 riding a validation GAP: `Refusal` skips the role enum check when the role is blank, so a
job with no role was accepted, and an ABSENCE was being read as a statement. The day somebody
tightened that check, every conversation on every machine would have stopped with a message about
roles. `JobKinds` is now that statement as a table:

| `kind` | role | verdict |
|---|---|---|
| absent | anything | a review — an OLD client, judged exactly as it was before the field existed |
| `review` | present | accepted |
| `review` | absent | refused, naming the roles: a client that made a claim is held to it |
| `chat` | absent | accepted |
| `chat` | present | refused — dropping a role silently is how a field comes to mean something else |
| `canary` | as `review` | judged exactly as a review — the deploy's own check, named apart (2026-10-10, below) |
| anything else | — | refused, naming the kinds |

The first row is why the field is `string?` rather than defaulted to `review`. A default collapses
*said nothing* into *said review* and refuses every installed copy of `coai-mcp --ask-remote` and of
the extension. The client half went first for exactly this reason — `CHAT_KIND` has shipped since
0.31.15, measured against the live server before the server knew the word: a body carrying `kind`
was accepted in 56 ms, exactly as one without.

The kind travels to `UsageEntry` (trailing and defaulted, so every line already on disk stays valid)
and comes back as `UsageDto.kinds` — one `KindTotal` per kind, folded through the SAME arithmetic
the vendor rows use, so an unknown price is never zero here either. That is the owner's *"счиатть,
отделять"*: "what did the gate cost me" and "what did asking cost me" are two questions, and one
total answers neither. **A line with no kind folds as a review**, because everything written before
the field existed was one — and a kind from a server NEWER than this one is also counted as a
review rather than dropped, since that line already happened and already cost money.

**`canary` (2026-10-10, story 3.5 of `research/PLAN_every_round_is_counted.md`).** The release script's canary — one real
`PlanCritique` review per vendor after a swap — was written as an ordinary `review`, told apart from a person's only by
its token's email. It now says `"kind":"canary"`: `JobKind.Canary` is judged exactly as a review (a role is required),
`UsageKinds.Canary` keeps the ledger's vocabulary level with the server's (the parity test), and `UsageDto.kinds`
reports it as its own row, which the extension names *deploy canaries* (`teamServerView.ts` `KIND_NAMES`). Keeping it
out of the ROUND count is epic 5's, when rounds exist here. **The script asks once more without the kind** when the
server answers 400 *"'canary' is not a kind of job"* — an older server refuses the word before any vendor starts, and
rolling back a healthy release over a field it did not know would be the canary failing for its own sake. Measured
against stubbed `curl` and `python3`: an old server gets two submits, the second plain; a new one gets one.

**Abandonment, on two clocks rather than one.** A client can die without saying so, and no promise
survives that — the extension's cancel-on-close is best-effort by construction. So a job nobody has
polled is dropped, and `LastPolledUtc` (defaulting to the submit) is the only evidence there is.

The two states are NOT the same question, which was the plan round's blocking finding. A queued job
has cost nothing, so three minutes is free — seven missed polls for the chattiest client. A running
one has ALREADY been billed for whatever it has done, so killing it for a network blip destroys work
somebody paid for and saves only the remainder: ten minutes, still far under the thirty a review may
ask for. `Expire` is one path from "expired" to "stopped", used by both the sweep and a poll, because
marking the record is not the half that matters — the vendor CLI goes on spending until its token is
fired.

**A poll that arrives too late does not revive the job.** `Polled` judges before it stamps. Stamping
first would let a client that vanished for five minutes resurrect a job the server was entitled to
drop, and whether it survived would depend on when the sweep timer last happened to fire.

**`idempotencyKey`.** A POST that reaches the server and whose response is lost leaves the client
believing there is no job; pressing send again makes a second one, on an account where a slot is the
scarcest thing there is. The lookup and the insert are inside `Submit`'s existing lock — two
simultaneous retries would otherwise both find nothing and both create a job, which is precisely the
duplicate the key exists to prevent. It is scoped to the CALLER, and it carries a **fingerprint** of
the request: a key repeated with a different question is a client bug, refused with 409, because
returning the first job for it would answer something nobody asked while looking exactly like
success. The mapping lives on the job RECORD rather than in an index beside it, so there is no
second lifetime to keep in step — the sweep forgets a finished job and the key goes with it.

## How it is released, and how it is deployed (2026-09-08)

A `server-v*` tag publishes **two shapes, because two deployments consume different things**:

| Artefact | Who it is for |
|---|---|
| `ghcr.io/<owner>/coai-server:<version>` + `:latest`, multi-arch | a container host — `deploy/update.sh` |
| six Native AOT archives, on a **GitHub Release** | this host, and anyone reading `…/releases` |

The binaries were missing until 2026-09-08, and the gap was not academic: the host runs the AOT
binary under systemd, so the one artefact the real deployment consumes was the only thing the tag
did not produce. **0.5.5 reached the internet built by hand on the box**, from a commit no tag
names, into a directory called `0.5.5-STAMP` — the version placeholder unsubstituted, which is how
far a number can drift from anything checkable.

The **Release** matters separately from the tag: the panel's update check reads
`api.github.com/repos/…/releases` and filters by prefix (`src_vs_code/src/installer.ts`), so a bare
`server-v*` tag is invisible to it and *latest published server* could never fire.

**The smoke is not the mcp job's.** `coai-mcp` answers `--version` and exits; this server has no
argument surface — the only way to ask a binary what it is, is to run it and read `/api/health`. So
the smoke starts the published binary on `127.0.0.1:5099` with `Auth:Local` and one allowed domain
(exactly what `Startup.Guard` demands), polls to a 60-second deadline, prints the captured output
on failure, and kills the process in a step that runs whatever happened. Every failure mode of a
server is a WAIT, and a matrix job that hangs fails eventually with no reason anywhere.

**Deploying** is [deploy-server.yml](../.github/workflows/deploy-server.yml), dispatched by hand,
gated on the `production` environment. It validates the version against a strict pattern *before*
anything reaches a root shell, refuses a release with no `linux-x64` archive before an approval is
spent, downloads the archive and checks its `.sha256`, and then **runs `deploy/systemd-release.sh
--from`** — it does not restart the unit, swap a symlink or judge health itself. Afterwards it
asserts that the public URL reports the deployed version, and rolls back through the same script
when it does not: the window between the script's canary and a person noticing used to be a live
server on an unproven release with only a red job to say so.

## Contract 2: a review carries its effort and its system prompt (2026-10-05, PLAN_one_model_catalog.md E2.5)

`ContractVersion.Current` is **2**; the minimum stays **1**, because the change is additive both ways: a contract-1
client sends neither field and reads past the notes. `ReviewRequestDto` gains `effort` and `systemPrompt`;
`ReviewAcceptedDto` gains `dropped` and `clamped` (`FieldNoteDto`: field + reason), left out when empty.

`ClientOptions.Take` (`src/Jobs/ClientOptions.cs`) decides what the server TAKES, and says what it did not:

- **Effort** is applied only where the vendor's runtime LISTS its levels in `shared/feature-availability.json`
  (claude today) and the level is one of them; past `Coai:MaxEffort` it is lowered to the cap (`clamped`). An
  unmeasured runtime's (codex) is `dropped` with its reason. The job carries it as `JobRecord.Effort`;
  `ReviewLauncher.Confined` sets `ReasoningEffort`, and the claude adapter adds `--effort`.
- **The system prompt** is taken only while `Coai:AcceptClientSystemPrompt` is on (off by default), at most
  `CatalogLimits.MaxPromptBytes` (8192) UTF-8 bytes, and placed before the prompt's own `## The finding contract`
  heading by `PersonInstruction.PlacedIn` — the same section text a local reviewer reads (core, shared with the
  client's `ReviewerPrompt`). A prompt with no such heading has the field dropped, never guessed at. The text is
  only in the in-memory `Prompt`; `JobRecord.SystemPromptSha` keeps its SHA-256; no log line names it.
- **The idempotency fingerprint** covers the prompt as composed and the effort taken (the effort joins only when
  there is one, so every older fingerprint is unchanged).
- **Timeout** keeps its bounds and its refusal: turning it into a clamp would change what a contract-1 client asked
  for without it knowing.

Tests: `ContractTwoTests` (src_server/tests) — the header, applied/dropped/clamped effort, the switch, the
placement and the hash, a prompt without the heading and one past the limit. Deploying a contract-2 server is the
operator's decision.

```mermaid
flowchart LR
  R["POST /api/reviews<br/>effort, systemPrompt"] --> T[ClientOptions.Take]
  T -->|"runtime lists the level"| E["JobRecord.Effort<br/>(lowered to Coai:MaxEffort)"]
  T -->|"unmeasured / unknown level"| D[dropped + reason]
  T -->|"switch on, ≤ 8192 B, heading found"| P["Prompt with the section<br/>before the finding contract"]
  P --> H[SystemPromptSha]
  T -->|"switch off / too long / no heading"| D
  E --> L["ReviewLauncher.Confined<br/>ReasoningEffort"]
  D --> A["202: dropped / clamped"]
```

## The round on the wire, as the server records it (2026-10-11, story 4.2 of `research/PLAN_every_round_is_counted.md`)

A request may carry three more fields, all optional and additive — **`ContractVersion` stays 2**, and a server older
than them skips them as unknown members (`ServerJsonContext` sets no `UnmappedMemberHandling`):

| Field | What the client sends (story 4.1) | Taken when | Kept as |
|---|---|---|---|
| `round` | the round's id: 128 random bits, 32 hex characters, the same on every launch of the round | a JSON string of exactly 32 hex characters, either case | `JobRecord.Round`, **lower case** — one round is never two in a count |
| `attempt` | `first` / `retry` / `repair` / `followUp` — what this request is inside the client's turn | one of those four words, as spelt (`RoundFields.ClientAttempts`; `rotated` is the server's own, not a client's) | `JobRecord.ClientAttempt` |
| `remainingSeconds` | the seconds left on the client's own deadline at submit — relative, never an instant | a JSON number that is a whole, positive `int` — no fraction, no exponent, no string | `JobRecord.StatedBudget` — `Absent`, `Stated(seconds)` or `Dropped(reason)` (`StatedBudget.cs`), and from a STATED one only `JobRecord.ClientDeadlineUtc` — the budget rule, *No start without budget* below (story 4.3) |

**Bound tolerantly, read by hand (risk amendment 3).** `ReviewRequestDto` binds the three as `JsonElement?`, and
`RoundFields.Take` (`src/Jobs/RoundFields.cs`) reads them. A typed `string?`/`int?` refuses `"oops"`, `{}`, `1.5` or an
overflow while the body is BOUND — measured on this story's first red run, the in-process host answered **500**
(`{"error":"internal error"}`) for each, before any note could be written — and took `"60"` as 60, because the web
serializer defaults read numbers from strings. Now every value is accepted:

- **Malformed → dropped with a note**, in the same `dropped` list `ClientOptions` fills (`FieldNoteDto`: field + reason),
  and stored empty (`""`; a dropped budget is `StatedBudget.Dropped` carrying the note's own reason — a different fact
  from an absent one, though neither makes a deadline: the epic-4 code round, the family rule that "not captured" and
  "empty" are never the same value). The note says what arrived — a short printable value quoted, anything longer than 40
  characters by its length, an object or an array by its shape — never a long value echoed back. Nothing is minted in
  place of a dropped round: a server-made id would count a round the client never had.
- **Absent, or JSON `null` → an old client**: stored empty, never defaulted, and **no note** (the same reading
  `effort: null` gets) — a client older than the fields would otherwise be told on every review that something it
  never sent was dropped. A `JsonElement?` receives JSON `null` as a C# `null`.
- **Not in the idempotency fingerprint**: a retry of a lost submit carries the same round and less time left, and it is
  the same request (`ARepeatedSubmit_WithLessTimeLeft_IsTheSameJob`).
- **Not echoed on `GET /api/reviews/{id}`**: the client minted the round and holds it; the status describes the JOB, and
  a field no client reads is wire surface without a reader.

**On the ledger.** `JobRunner.Ledger` writes `round` and `clientAttempt` (`RecordJob`'s two new trailing parameters,
`UsageEntry`'s two new trailing fields after `endCause`) on **every line of the job** — a requeued launch's and a
follow-up's included — so a round is counted once however many launches it took (story 5.1 counts by it). The client's
word sits BESIDE the server's own `attempt` (`first` / `rotated` / `followUp` inside the job), never over it: a client's
repair is a whole new job here, whose first launch is still the server's `first`, so one field cannot say both.
`UsageEntryDto`, `UsageLine.Round` / `UsageLine.ClientAttempt` and the extension's parser (`usage.ts`, `roundFields`)
read them back; a line older than the fields, and one whose request sent none, say nothing.

Tests: `TheServerRecordsTheRoundTests` (src_server/tests) — the value matrix through the real `POST /api/reviews`, the
job and its lines through the real `JobRunner`, the reader; `http/reviews/happy.http` — a well-formed set taken with
nothing dropped and a malformed one dropped with three notes, through the source-generated binding the in-process host
does not use.

```mermaid
flowchart LR
  R["POST /api/reviews<br/>round, attempt, remainingSeconds<br/>(bound as JsonElement?)"] --> T[RoundFields.Take]
  T -->|"absent / null"| E["stored empty — no note"]
  T -->|"well-formed"| J["JobRecord.Round (lower case)<br/>ClientAttempt, StatedBudget = Stated(s)"]
  T -->|"malformed"| D["stored empty + dropped note<br/>StatedBudget = Dropped(reason)"]
  D --> A["202: dropped"]
  J --> L["JobRunner.Ledger — every line:<br/>round, clientAttempt beside attempt"]
  J -->|"story 4.3"| B["ClientDeadlineUtc — the budget rule below"]
```

## No start without budget (2026-10-11, story 4.3 of `research/PLAN_every_round_is_counted.md`)

A job was claimed whenever an account came free, however long its caller had been gone: the shim gives up on its own
deadline and DELETEs, but a launch that won a slot a second before that DELETE ran on the company's account for an answer
nobody collected (symptom 6 of the plan). Now the server does not start a launch its caller can no longer wait for, and
says so in a form the client reads without matching a sentence.

**The rule, in three places, all the store's.**

1. **At submit** (`JobStore.Submit`): from the validated `remainingSeconds` (story 4.2), `ClientBudget.DeadlineOf`
   stamps `JobRecord.ClientDeadlineUtc = SubmittedUtc + min(remainingSeconds, timeoutSeconds + queue window) −
   Coai:DeadlineSafetyMarginSeconds`. `SubmittedUtc` is the endpoint's receipt stamp, from THIS process's clock; no
   instant a client sends is ever read, so a client clock ten minutes off gets the same deadline
   (`AClientClockTenMinutesOff_GetsTheSameDeadline` sends four of them in the body). The cap means a client cannot buy a
   longer-lived job than one without the field (`AHugeRemainingSeconds_IsCappedAtTheJobsOwnLifetime`: `int.MaxValue`
   becomes sixty seconds plus ten minutes). A request that stated none — an old client, or a dropped value — keeps no
   deadline, and the rule never touches it.
2. **At claim** (`JobStore.TryClaim`, under the claim's own lock): the vendor's queued jobs are walked oldest first; one
   whose caller's remaining time is **less than `Coai:MinStartSeconds`** is ENDED there — `FailureKind.NoBudget`, its
   reason interpolating the configured allowance (`ClientBudget.NoBudgetReason`), its poller woken, nothing launched —
   and the pass **moves on** to the next queued job, so a free account is not left idle for a tick. `TryClaim` answers
   a `ClaimOutcome(Job?, Token, Refused)`: the job it started, if any, and every job it ended on the way. The rule is
   "the caller can no longer wait", a small start-up allowance — **not** the plan's first "least useful run" of sixty
   seconds, which would have refused every healthy short review: a 60 s reviewer's shim advertises at most 50 s before
   any margin, a 30 s one at most 20 (the risk consultation for epic 4; measured in the break-it round — a fresh 30 s
   reviewer that advertised 19 s was refused under a 60 s floor).
3. **The run budget** of a claimed job is its own, capped at what is left before `ClientDeadlineUtc`
   (`JobTransitions.Start` → `ClientBudget.RunBudgetOf`); the record keeps the capped number, so the timeout's and the
   backstop's sentences name the budget that ran.

**The numbers.** `Coai:DeadlineSafetyMarginSeconds` (default 5) and `Coai:MinStartSeconds` (default 10), read in
`Program.cs` into `ClientBudgetPolicy.From`, which refuses a negative margin or a non-positive allowance at boot with the
cure in the sentence, and handed to the `JobStore`. In `deploy/docker-compose.yml` as `DEADLINE_SAFETY_MARGIN_SECONDS`
and `MIN_START_SECONDS`. The edge: a job is refused when `remainingSeconds − margin < minStart` at the claim and launches
at `remainingSeconds − margin ≥ minStart` (`AJobAtTheEdge_IsRefused_AndOneJustAboveItLaunches`: 14 s refused, 15 s
launched, on a fixed clock).

**Transit time is the margin's to absorb — a stated limit** (E4's plan round). The server anchors `remainingSeconds` at
RECEIPT and cannot see how long the request travelled; a client timestamp would bring clock skew back. So the margin is
the transit allowance as well as the safety margin: a request delayed in transit by MORE than the margin can still be
claimed after its caller gave up — and is then withdrawn by the caller's own DELETE, the existing withdrawal path
(`Cancelled` / `withdrawn`), which is what a claim-then-DELETE race already does today.

**The refusal is counted.** `JobRunner.RefusedForBudget` writes ONE ledger line per job the claim pass ended, from the
record the store ended: outcome `NoBudget`, `0/0` with no usage note (nothing launched, so nothing is uncaptured — a true
zero), `0` seconds, an empty `slot` (no account carried it), `attempt` `first` — or `rotated` when a rate-limited account
had handed the job back earlier — and the job's `kind`, `round`, `clientAttempt`, `turn` and `job` as every line of the
job carries them; no launch options, because nothing ran with anything. So the effect of the rule is visible in the same
ledger as what it saves.

**On the wire, by name.** `GET /api/reviews/{id}` answers `status: failed`, `failure: "no_budget"`, an empty `endCause`
(a refusal is not a cancellation) and the reason. The shim reads the NAME — `RemoteAsk.NoBudgetFailure` — into its own
exit, `RemoteAsk.NoBudget` (79), with `RemoteAsk.NoBudgetMessage`; a shim older than the name exits 70 with the name inside
its failure sentence, as it renders every name, and nothing throws ([module_runners.md](module_runners.md)). Neither
sentence, nor the server's reason, matches a phrase the client's rate-limit ladder reads
(`TheNoBudgetReason_MatchesNoRateLimitPhrase`), so a refusal that cannot clear is never waited out.

**What the rule does not do.** The sweep does not read `ClientDeadlineUtc`: a queued job past it waits for the next claim
pass on its vendor — where it is ended and counted — or its queue window ends it as before (`queueExpired`, no line); a
sweep that ended it would lose the count the story exists to make. A DELETE before the claim is still the zero-spend
path: the cancelled job is terminal and no claim pass sees it (`ADeleteBeforeTheClaim_LaunchesNothing`, through a
counting launcher). Nothing is logged for a refusal beyond the ledger line.

Tests: `NoStartWithoutBudgetTests` (the store's and the runner's half, a counting `IReviewLauncher`),
`TheCallerCanStillWaitTests` (the wire half: the real `--ask-remote` code in-process, its POST captured by `ShimCapture`
and replayed to the real `POST /api/reviews`, then claimed at once — the MUST LAUNCH set), the mcp side's
`TheServerRefusesForBudgetByNameTests` — listed in [module_tests.md](module_tests.md).

```mermaid
flowchart TD
  P["POST /api/reviews<br/>remainingSeconds (4.2: validated)"] --> S["JobStore.Submit<br/>ClientDeadlineUtc = SubmittedUtc + min(stated, timeout + queue window) − margin<br/>(none when nothing was stated)"]
  S --> Q[(queued)]
  Q --> C["JobStore.TryClaim — an account is free<br/>oldest first"]
  C -->|"no deadline, or MinStart or more left"| L["JobTransitions.Start<br/>RunBudget capped at what is left"]
  L --> R["JobRunner.RunAsync → the vendor"]
  C -->|"less than MinStart left"| N["ended: FailureKind.NoBudget<br/>poller woken, nothing launched"]
  N --> M["the pass moves on to the next queued job"]
  M --> C
  N --> G["JobRunner.RefusedForBudget<br/>one ledger line: NoBudget, 0/0, no note"]
  N --> W["GET /api/reviews/{id}: failure no_budget"]
  W --> H["shim: exit 79 by NAME<br/>(an old shim: 70, the name in its sentence)"]
```

## The server counts rounds (2026-10-11, story 5.1 of `research/PLAN_every_round_is_counted.md`)

`/api/usage` answers how many ROUNDS each vendor ran, not only how many launches, from the `round` and `clientAttempt`
story 4.2 put on every ledger line. Additive only: nothing an older client reads moved.

**Two trailing windows**, `5h` and `24h` (`UsageWindow.Names` is now `today, 5h, 24h, week, month, year`), trailing like
`week` — the range ends a second after now and reaches back five or twenty-four hours, so a run exactly at `now − span`
belongs to the window before (half-open, as every window here).

**Several windows, one scan.** `?windows=5h,24h,week` — comma-separated, trimmed, case-insensitive, an empty item
ignored, a repeat answered once (`UsageWindow.Several`, a closed `WindowsAsked` of `Read`/`Refused`) — adds a trailing
`windows[]` to the answer: per name, `{window, fromUtc, toUtc, vendors, people}` (people empty on a personal answer). The
answer's top is still the `window` asked (default `today`), and `UsageEndpoints.Answer` hands the reader the UNION of
every range it needs — the top's, the chart's (company) and each window's — so one parse of the ledger answers all of
them, each part applying its own range. One unknown name refuses the whole request with the same 400 an unknown
`window` gets, naming the legal ones; `?windows=` alone is no windows. **An answer to `?window=` alone is today's shape:**
`windows` is omitted (not `null`, as `daily` is on a personal answer), and every key the answer had keeps its order and
value — the counts are keys added to each vendor row (`TheWindowAnswerKeepsItsBytesTests` compares against text captured
from the server before the change). An older server ignores `windows` and answers 200 with its own range — the extension
judges it by the missing key (story 5.2, [module_extension.md](module_extension.md)).

**What a vendor row counts** (`UsageRounds.Of`, folded into every `VendorTotal` — `vendors[]` and `people[].vendors[]`
alike, top and windows):

| Field | Counts |
|---|---|
| `rounds` | DISTINCT non-empty `round` on the vendor's `review` lines. A chat carries none; the deploy **canary is not a round** (story 3.5). A line ended for want of budget still belongs to its round. |
| `runsWithoutRound` | `review` lines with no round — a client older than story 4.1 (or a line older than 4.2). Counted apart, never folded into a guess; the canary is not one. |
| `retries`, `repairs`, `followUps` | REQUESTS the client called `retry` / `repair` / `followUp` (`clientAttempt`), counted per **distinct job** (else turn, else the line itself): a retry whose job met a refusing account first writes two lines and is ONE retry. **The server's own `followUp` and `rotated` launches (its `attempt` word) are in none of the three** — they are launches inside one request, visible in `runs` and `launchesByKind`. |
| `cancelled`, `noBudget` | lines whose outcome is `Cancelled` / `NoBudget`, any kind. |
| `launchesByKind` | lines per kind (`review`, `chat`, `canary`, ordinal order) **except `NoBudget`**, which launched nothing; `runs` is still every line. |

```mermaid
flowchart LR
  Q["GET /api/usage?window=w&scope=s&windows=5h,24h,week"] --> R["Request: window, scope, Several(windows)<br/>400 on an unknown name"]
  R --> U["one UsageReader.Read over the union<br/>top ∪ chart (company) ∪ every window"]
  U --> T["top: w's lines → vendors (+ counts), people, kinds"]
  U --> D["daily (company)"]
  U --> W["windows[]: each name's lines → vendors (+ counts), people (company)"]
  T & D & W --> A["UsageDto — windows omitted when none asked"]
```

Tests: `RoundCountsTests`, `SeveralWindowsTests`, `RoundCountsEndpointTests`, `TheWindowAnswerKeepsItsBytesTests`, the
`http/usage/usage.http` requests over the round lines `http/run-contracts.mjs` seeds, and the seam suite's usage-counts
leg that reads the real server through the extension's parser — listed in [module_tests.md](module_tests.md).

## The vendor's own gauge, read inside the lease — and contained (2026-10-11, story 6.1a of `research/PLAN_every_round_is_counted.md`)

The Team server reads the codex gauge — `codex app-server` · `account/rateLimits/read`, the source story 1.1 found
(`RESULTS_vendor_quota_gauges.md` §2.2) — on each codex slot, after each job, INSIDE the job's own lease, and stores
the reading on the slot and on the job's ledger lines. Everything here follows from one fact: that read runs on the
slot's token set, and a refresh of that set while any other process uses it signs the company out
(`invalid_grant`). Story 6.1b, the same read on a person's machine, is deferred: no lock there excludes direct use of
the same `CODEX_HOME`.

### What codex 0.160.0 does on the read — inspected in its source, not run (2026-10-11)

Inspected at tag `rust-v0.160.0` (`79b1b666f2e8551f8abbbca34957227f67f3f553`), the version the measurement ran on
Windows; the host's installed version is whatever `/root/.local/bin/codex` is on the day, and is not pinned in this
repository — re-check `should_refresh_proactively` on an upgrade.

| Moment | What the code does | Where |
|---|---|---|
| start-up | `AuthManager::shared_from_config` loads `auth.json` into a cache. A read, no refresh. | `app-server/src/lib.rs:579`, `login/src/auth/manager.rs` (`new_from_auth_config` → `load_auth`) |
| every authenticated request | `auth()` calls `should_refresh_proactively`: with a readable access-token JWT, a refresh is made when **`exp ≤ now + 5 min`** (`CHATGPT_ACCESS_TOKEN_REFRESH_WINDOW_MINUTES`); only when the JWT's `exp` cannot be read does the second rule apply — `last_refresh` older than **8 days** (`TOKEN_REFRESH_INTERVAL`). A refresh goes to `https://auth.openai.com/oauth/token` and rewrites `auth.json`; a failed refresh is logged and the cached token is used. | `manager.rs:2393` (`auth`), `:3004` (`should_refresh_proactively`), `:2848` (`refresh_token`) |
| the rate-limits read | `get_account_rate_limits_response` → `auth_manager.auth_with_http_client_factory()` (the proactive rule above) → `BackendClient::from_auth` → `get_rate_limits_with_reset_credits()`; an HTTP error, a 401 included, becomes a JSON-RPC error `failed to fetch codex rate limits: …`. **No refresh-and-retry in this path**: `BackendClient` has no refresh, and `unauthorized_recovery` (`manager.rs:2813`) is the model-request path's, not this one's. | `app-server/src/request_processors/account_processor.rs:1115–1225`, `backend-client/src/client.rs:385` |
| external tokens | the server→client request `chatgptAuthTokens/refresh` (reason `unauthorized`) exists only for a client that supplied tokens at `initialize` (`ChatgptAuthTokens` mode, `app-server/src/external_auth.rs`). A file-backed slot (`chatgpt` mode) never receives it; the reader never answers one. | `external_auth.rs`, `auth_mode.rs` |

So on a file-backed slot the read rotates the token set in exactly one case this code can see: **the access token is
within five minutes of its expiry** (or has no readable expiry and is eight days stale). Not established from the
source: what the deployed host's version does if it differs from 0.160.0; whether a 401 on the read ever ends in a
rotation some layer above the backend client performs (none was found); the vendor's own behaviour when a refresh is
interrupted. The expired-token read itself stays **unmeasured**, as the 6.1 consultation decided — the copy method was
dropped as unsafe, and no disposable account exists.

### The containment, in the slot — the order is the design

The epic-6 risk consultation verified that a startup sweep alone cannot contain a reader: `AcquireAsync` handed back a
lease the moment the lock opened, `VendorLogin` took the same path, `ProcessLauncher` started a child before
`ProcessTracking.Record`, and `Sweep` killed without awaiting exit. So the reader's safety lives in the slot:

1. **The lock** (`SlotRegistry.AcquireAsync`, `FileShare.None` as before) — and now `AcquireAsync` answers a closed
   `Acquisition`: `Taken(lease)`, `Busy`, or **`Blocked(code)`**.
2. **Reconcile the previous holder's marker before the lease is usable** (`BehindTheBarrierAsync` →
   `ReconcileReaderAsync` → `ReaderReconcile.RunAsync`): every process the marker names is killed — its whole tree, by
   pid AND start time (`ProcessTree.Terminate`, `OrphanSweep.Same`'s slack) — and CONFIRMED gone, together with the
   live descendants of each member listed BEFORE the kill (`ProcessTree.DescendantsOf`: children started after the
   record are waited for too, and a Linux zombie counts as gone), within
   `ProcessTree.ConfirmationBound` (2 s, re-killing meanwhile). A marker that names nothing (`spawning`, or a record with
   no start time) blocks with `reader-identity-missing`; a member still alive at the bound blocks with
   `reader-termination-failed`. Blocked keeps the handle closed, persists `Blocked` on the slot, and is re-tried on
   EVERY later acquisition — so a block over a member that later dies lifts without a human, and one over a nameless
   reader does not (availability is the price of an ambiguous crash). `login` and the startup sweep take the same path.
3. **The fail-closed marker before the spawn** (`SlotRegistry.MarkReaderExpected`, phase `spawning`): no marker
   written, no spawn (`GaugeCodes.MarkerNotWritten`).
4. **The child's identity as it starts**: the reader is launched through a `ProcessLauncher` built around
   `SlotReaderTracker`, whose `Record` writes the pid and start time into the marker (phase `running`); a launcher whose
   record fails ends the child before it throws ([module_runners.md](module_runners.md)).
5. **Every descendant confirmed exited, then the marker cleared**: the reader is a request that ends its child on its
   answer (`ProcessRequest.EndsWhen`), so the launcher lists the descendants WHILE the reader runs (every 200 ms, `TreeWatch`) and
   records each in the marker as it appears, lists once more BEFORE the kill, kills the tree, and reports survivors; **a reader
   that exits by itself** (CodeRabbit, PR #790) is no exception — what was listed while it ran is killed and confirmed, and
   when its pipes were still held at the drain grace by something never listed, the launcher raises the same
   `ProcessTreeNotRecordedException` (inner `ProcessTreeUnlistedException`) and the slot is marked partial for a human; a survivor blocks the slot (`MarkBlocked`), none clears the marker
   (`ClearReader`) — and only then does the lease end. **A descendant the marker would not take** (epic 6's code round:
   the state file refused the write) no longer stops the end: the launcher still closes stdin, kills the whole tree and
   confirms it, then raises `ProcessTreeNotRecordedException`; the capture makes the marker **`partial`** — unidentified,
   so reconciling the root it does name can never clear it — and blocks the slot `reader-identity-missing`
   (`SlotRegistry.MarkReaderPartial`). The job's result is untouched. Should even that write fail, the `running` marker
   naming the root stays and the log says the block was not written.

**The startup sweep** is `GaugeReaderSweep`, a hosted service registered before the pump: it acquires every configured
slot for an instant (`AcquireAsync(slot, TimeSpan.Zero)`) and releases it — the acquisition IS the sweep. A slot another
process holds is skipped (its holder reconciled it); a blocked one is logged with its code. The release touches
`LastUsedUtc`, so the LRU order is level after a restart — accepted.

**Recovery.** Automatic: the next acquisition proves the recorded members gone. Manual, for `reader-identity-missing`:
stop the server, confirm on the box that no `codex app-server` runs with that slot's `CODEX_HOME`, remove the `reader`
object from the slot's `state.json`, start the server. `login` refuses a blocked slot with exit **76**
(`VendorLogin.BlockedExitCode`), saying so; `SlotSelector.Explain` says *every account is unavailable — a gauge reader of
a crashed server could not be proved gone*. The catalog counts a blocked slot as not ready.

### The capture (`GaugeCapture`, `JobRunner.RecordAsync`)

After the job and inside its lease, in this order: the job is made terminal in the store (`Finish`) — a caller polling
it is answered first and nothing the reader does changes what it is told; then the capture; then the ledger lines,
carrying the reading. A requeued attempt (rate-limited, rotated) is not the job's end: no read. The pre-spawn guards,
each a fixed `GaugeCodes` word in the log:

- a codex slot (`vendor.Runtime`): any other runtime has no gauge the server reads and is skipped as `no-gauge-for-runtime` — never as a slot that cannot be read, which is a different thing — before anything else is looked at;
- a slot not signed out, not blocked, capture not suspended (`slot-not-readable`);
- a platform that can list descendants — Linux and Windows; macOS refuses to spawn (`platform-unsupported`);
- **the expiry guard** (`CodexAuthExpiry.Of` → `GaugeCapture.Guard`): the access token's JWT `exp`, read from
  `<slot>/.codex/auth.json` — the one claim decoded, the token never kept or logged — must exceed now by more than
  `ReaderLifetime` (20 s) + `ExpiryMargin` (10 min — codex's five-minute window doubled for a clock a few minutes off);
  an unknown expiry (no file, not `chatgpt` mode, no `last_refresh` — codex's own precondition —, no token, not a JWT,
  no `exp`) skips. The guard NARROWS the risk and is not the safety boundary: the lease is.

The reader: `codex app-server`, confined (`InheritsEnvironment = false`), in the slot's own home
(`SlotEnvironment.For`), three stdin lines — `initialize`, `initialized`, `account/rateLimits/read` as request 2
(`GaugeProtocol.Requests`) — ended on the first line carrying `"id":2` or a request FROM the server, else at its
lifetime. Never `account/rateLimitResetCredit/consume`, never a login, never an answer to `chatgptAuthTokens/refresh`.

What comes back (`GaugeProtocol.Parse`): a result → `GaugeReadingDto` (below); an error whose message speaks of
authentication → **suspended** (`auth-refused`); `chatgptAuthTokens/refresh` or `account/login/*` → **suspended**
(`refresh-requested`, `login-requested`); any other error, an unreadable result, no answer, a timeout → `Failed(code)`,
the previous reading marked stale. A capture that threw marks the previous reading stale and clears a marker still in
`spawning` (nothing was recorded, and the launcher ended what it could not record); a marker that names the child is
kept for the next holder.

**Suspension is the slot's OWN state** — `GaugeSuspended` (the code) and `GaugeSuspendedUtc` on `state.json`, never
`NeedsSignIn`: the account still takes jobs, so the recovery launch stays schedulable. `MarkSucceeded` — a job that
finished on that token set without a refusal — lifts it; a failed job lifts nothing. While suspended, no reader is
spawned. **A capture failure never changes the finished job's result**: the job was terminal before the reader ran.

**The log** gets one line per capture — `gauge codex/a: read codex primary 40% of 10080 min, resets 2026-10-14T07:48:11Z`,
`gauge codex/a: skipped (token-near-expiry)`, `gauge codex/a: capture suspended (auth-refused)`,
`gauge codex/a: slot blocked (reader-termination-failed)` — the slot by its `vendors.json` name, numbers, codes, an
exception's type. Never a line of stdout or stderr: the raw stream carries the account id, an `account/updated`
notification and `remoteControl/status/changed`, which names the machine (RESULTS §2.6).

### What is stored, and where

| Where | What | Shape |
|---|---|---|
| `accounts/<vendor>/<slot>/state.json` (one overwritten snapshot, the existing atomic write) | `reader` — the marker: `phase`, `ownerPid`, `ownerStartedUtc`, `sinceUtc`, `tree[]` of `{pid, startedUtc}`; `blocked` — a code or empty; `gauge` — the reading; `gaugeSuspended`, `gaugeSuspendedUtc` | `SlotStateDto`'s five trailing fields; an older file binds them to null, read as none |
| the reading (`GaugeReadingDto`) | `observedUtc`, `planType`, `rateLimitReachedType`, `ordinaryUsageAllowed` (null when unsaid — never inferred), `resetCreditsAvailable` (`rateLimitResetCredits.availableCount`), `windows[]` — every window of every limit in `rateLimitsByLimitId` (else `rateLimits`), each `{limitId, kind, usedPercent, windowDurationMins, resetsAtUtc}` identified by limit identity + duration; `stale` | an absent window is absent — the measured plan reports no five-hour window, so there is one entry, never a 0 % |
| the job's ledger lines (`usage.jsonl`, every line of the job) | `gaugeObservedUtc`, `gaugePlan`, `gaugeWindows[]` — EVERY window of EVERY limit the reading reported, each `{limitId, kind, mins, usedPercent, resetsUtc}` (`GaugeOnLine` / `GaugeWindowOnLine`, `UsageEntry.WithGauge`, `GaugeReadingDto.OnLine`) | three trailing fields; the list is left off the line when empty (`JsonIgnore WhenWritingNull`), so an absent window is absent and an old line reads none; mirrored in `UsageEntryDto` (`GaugeWindowEntryDto`), `UsageLine.Gauge` and the extension's `usage.ts` (`gaugeWindowsOf`, which reads only a WHOLE window and never coerces a missing number to 0). Epic 6's code round replaced the first shape — one limit's two windows in nine flat fields — because a codex answer with several limits in `rateLimitsByLimitId` lost all but one on the line, and `RoundsPerPercent` could not derive the rest; nothing had shipped, so the shape changed in place |
| `GET /api/catalog` → `vendors[].slots.gauge` | the LATEST reading among the vendor's accounts by `observedUtc` — the reading only, never which account | nullable AND omitted when null, as `UsageDto.Daily`: an older server and a server that never read are the same absence, which story 6.2 renders as unavailable |

Story 6.2 derives rounds per 1 % from a baseline reading and the first later reading of one window instance whose percentage rose (6.2b: a plateau keeps its rounds) and renders all of this; 6.1a
stores and serves it. Growth: one object per slot, overwritten; ~+150 bytes per server ledger line that carries a reading.

```mermaid
sequenceDiagram
  participant P as JobPump
  participant R as SlotRegistry
  participant J as JobRunner
  participant G as GaugeCapture
  participant L as ProcessLauncher
  participant C as codex app-server
  P->>R: AcquireAsync(slot)
  R->>R: lock; reconcile the previous holder's marker (kill by pid+start, confirm) — or Blocked
  R-->>J: Taken(lease)
  J->>J: the job runs, Finish (terminal)
  J->>G: CaptureAsync — codex? not suspended? exp − now > 20 s + 10 min?
  G->>R: MarkReaderExpected (phase spawning)
  G->>L: RunAsync(app-server, EndsWhen id 2)
  L->>C: start; tracker.Record(pid, start) → marker running
  L->>C: initialize · initialized · account/rateLimits/read
  C-->>L: the answer (or an auth error / a refresh request)
  L->>L: list descendants → marker; kill the tree; confirm gone
  L-->>G: result + survivors
  G->>R: ClearReader (none) / MarkBlocked (survivors); SaveGauge / SuspendGauge / MarkGaugeStale
  J->>J: the ledger lines, with the reading
  J-->>R: release (Touch)
```

Tests: `GaugeCaptureTests`, `ReaderBarrierTests`, `GaugeReaderCrashHarnessTests` (the shipping proof, the real binary
as a child), `SlotSelectorTests` (+1), the catalog's two gauge cases in `GaugeCaptureTests`,
`http/catalog/catalog.http` (+1), `usagePricing.test.ts` (+1), the launcher's `AReaderIsEndedWithItsTreeTests` (mcp) —
listed with their RED messages in [module_tests.md](module_tests.md). The older-client check:
`npm run test:gauge-compat` (`scripts/live-gauge-compat.mjs`, needs the network — the released extension's own
`fetchCatalog` and `parseUsage` against this tree's server).

## Rounds per 1 % of a gauge window (2026-10-12, story 6.2 of `research/PLAN_every_round_is_counted.md`)

`/api/usage` answers, beside the round windows a client asked for, **`gauges[]`** — for each vendor and each gauge
window its ledger's readings name, how many rounds 1 % of that window bought. The figure is computed ONCE, in the shared
runners library (`RoundsPerPercent`, [module_runners.md](module_runners.md)); the server hands it its own ledger lines
(`UsageGauges.Of`, `src/Usage/UsageGauges.cs`), so the server and `coai-mcp --round-counts` cannot compute it two ways.

| Field | Meaning |
|---|---|
| `vendor`, `limitId`, `windowMins` | the window — identified by the vendor's limit identity AND its length, never by where the vendor filed it |
| `roundsPerPercent` | pooled — Σ rounds ÷ Σ rise over the last 10 usable intervals (story 6.2b; a plateau keeps its rounds) — or `null`, never 0 or infinity |
| `intervals` | how many usable intervals the figure was taken over (0 when null) |
| `unavailable` | empty when shown; else a fixed code: `too-few-readings`, `percent-did-not-rise`, `window-reset`, `stale-reading`, `missing-reading`, `run-without-round`, `no-rounds`, `consumer-not-counted` |
| `missingConsumer` | the known consumer coai cannot count that hides the figure — `direct-codex-use` for a codex account today (every window of it) — else empty |

- **Over every caller's lines, whatever the scope.** A gauge is the ACCOUNT's; every launch on it spent it, so counting
  one person's rounds against the account's whole rise would be a figure about nobody. The answer names a vendor, a
  window and a ratio — never a person, an account or an email. A budget refusal launched nothing and is left out.
- **Eight days back**, whatever windows were asked (`UsageGauges.Lookback`): the one scan is widened to it when windows
  are asked, so the figure never depends on which windows the client named. A weekly window is the longest any vendor
  reports; an older interval belongs to an instance that has already reset.
- **Absent unless asked.** Nullable AND omitted when null, exactly as `windows` is: an answer to `?window=` alone — every
  client older than story 5.2 — is today's shape; a request that asked windows over a ledger with no readings gets `[]`.
- **For codex the figure is hidden today — every window of the account.** Direct use of the account outside coai spends the same limit and writes no
  ledger line (RESULTS_vendor_quota_gauges.md §2.4, §6.3), so `roundsPerPercent` is null with `missingConsumer:
  direct-codex-use`. The observed gauge and its reset are still served — by the catalog (`slots.gauge`, story 6.1a) —
  and still shown. Showing the figure as an upper bound instead is the owner's call, not this story's.

```mermaid
flowchart LR
  L[usage.jsonl — each job's lines carry the reading taken after it] --> R[UsageReader]
  R --> U["UsageGauges.Of — 8 days, no NoBudget"]
  U --> D["RoundsPerPercent.Derive (shared runners library)"]
  D --> A["/api/usage … gauges[] (only with ?windows=)"]
  S["state.json — the slot's newest reading"] --> C["/api/catalog … slots.gauge"]
  A --> T[Team server tab — teamGauge.ts]
  C --> T
```

Tests: `RoundsPerPercentServedTests` (6) and `RoundsPerPercentEndpointTests` (1), server; `RoundsPerPercentTests` (49),
mcp; `http/usage/usage.http` (+3 assertions); the seam's gauge leg (`scripts/seam-gauge.mjs`, the real server over a
seeded slot and ledger, read and DRAWN by the extension's own code). The older-client check now also asks the released
client's `fetchUsage(company)`: `extension-v0.69.0` asks no windows and gets no `gauges`; `extension-v0.70.0` asks them,
gets `gauges` and still reads its round counts — both exit 0 (`npm run test:gauge-compat -- --extension-tag=…`). All
listed with their RED messages in [module_tests.md](module_tests.md).
