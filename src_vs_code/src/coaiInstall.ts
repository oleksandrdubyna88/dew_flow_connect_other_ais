/**
 * Deciding what "Install the MCP Server…" downloads, and where it goes — the decisions ported
 * from creds' `credsInstall.ts`, because every one of them was learned there:
 *
 * - Into the extension's own storage, never onto the `PATH`: uninstall is a file delete, and the
 *   full path is what the config block hands out anyway.
 * - The installed version is ASKED OF THE BINARY (`coai-mcp --version`, since 0.12.3), because a
 *   remembered one belongs to whichever side pressed the button last: `globalState` is shared by a
 *   local and a remote window, the binary is not. The record survives only as a per-side fallback
 *   for a file the OS refuses to spawn — see {@link installedKey} and {@link serverStatus}.
 * - A platform the matrix does not build is refused BY NAME rather than guessed at: a nearby RID
 *   downloads a binary that cannot execute and then reports a network problem instead.
 *
 * Pure and `vscode`-free, so the shape is a unit test rather than a half-working download on
 * somebody's laptop.
 */

export type CoaiRid = 'win-x64' | 'win-arm64' | 'linux-x64' | 'linux-arm64' | 'osx-x64' | 'osx-arm64';

/**
 * Every build the release publishes, in one list.
 *
 * <p>It exists so the "no build for your platform" message cannot name a matrix that no longer
 * matches the workflow: the sentence is BUILT from this, and this is what `ridFor` maps onto.</p>
 */
export const COAI_RIDS: readonly CoaiRid[] = [
  'win-x64',
  'win-arm64',
  'linux-x64',
  'linux-arm64',
  'osx-x64',
  'osx-arm64',
];

/** The release line: tags `mcp-v0.1.0`, assets `coai-mcp-<version>-<rid>.(zip|tar.gz)`. */
export const TAG_PREFIX = 'mcp-v';

export const BINARY = 'coai-mcp';

export const RELEASES_REPO = 'oleksandrdubyna88/dew_flow_connect_other_ais';

/** The build for this machine, or `undefined` when the release matrix has none. */
export function ridFor(platform: string, arch: string): CoaiRid | undefined {
  // `darwin` is what node calls macOS and `osx` is what .NET calls it; the mapping is the whole
  // reason a Mac was told there was no build for it while the runtime had supported one all along.
  const os =
    platform === 'win32' ? 'win' : platform === 'linux' ? 'linux' : platform === 'darwin' ? 'osx' : undefined;
  const cpu = arch === 'x64' || arch === 'arm64' ? arch : undefined;
  if (os === undefined || cpu === undefined) {
    return undefined;
  }
  const rid = `${os}-${cpu}` as CoaiRid;
  return COAI_RIDS.includes(rid) ? rid : undefined;
}

/** The archive the release carries for one build — the name the workflow packages. */
export function assetNameFor(rid: CoaiRid, version: string): string {
  return `${BINARY}-${version}-${rid}${rid.startsWith('win-') ? '.zip' : '.tar.gz'}`;
}

/** The file inside that archive: the workflow puts the binary in a directory of the same name. */
export function entryPathIn(rid: CoaiRid, version: string): string {
  return `${BINARY}-${version}-${rid}/${binaryNameFor(rid)}`;
}

/** What the installed binary is called once it is in place. */
export function binaryNameFor(rid: CoaiRid): string {
  return rid.startsWith('win-') ? `${BINARY}.exe` : BINARY;
}

/**
 * Which of the archive's files travel beside the binary: all of them but the binary itself.
 *
 * <p>Pure, and separate from the copying, because this is the decision and the copy is plumbing —
 * and because the decision is what shipped wrong. Directories are skipped; the archive has none
 * today and a nested one would not be a companion.</p>
 */
export function companionsOf(entries: readonly (readonly [string, boolean])[], rid: CoaiRid): string[] {
  const binary = binaryNameFor(rid);

  return entries.filter(([name, isFile]) => isFile && name !== binary).map(([name]) => name);
}

/** What a copy pass did: what landed, and what did not and why. */
export interface Companions {
  readonly placed: string[];
  readonly failed: readonly { readonly name: string; readonly why: string }[];
}

/**
 * Copies every companion the archive brought, and reports both halves.
 *
 * <p>Separate from the `vscode` calls it drives so that the POLICY has a test: a file that cannot be
 * copied is not fatal — the binary is already in place, and a companion that fails degrades a
 * feature rather than stopping the server. That policy is only visible when one of several copies
 * fails, which is exactly the case no manual check performs.</p>
 *
 * <p>The failures are RETURNED rather than swallowed. The review gate was right that an empty catch
 * hides which archive entry degraded, and it costs the caller its best sentence: the reason a copy
 * failed is usually "another process holds this file open", which is the one thing the reader can
 * act on.</p>
 *
 * <p>Each copy gets ONE second attempt after a short pause, because the common failure is transient
 * by nature — a server shutting down still holds its files for a moment. A second failure is
 * reported; a third attempt would just be a slower way to report the same thing.</p>
 */
export async function copyCompanions(
  entries: readonly (readonly [string, boolean])[],
  rid: CoaiRid,
  copy: (name: string) => Thenable<void>,
  pause: (ms: number) => Promise<void> = (ms) => new Promise((done) => setTimeout(done, ms)),
): Promise<Companions> {
  const placed: string[] = [];
  const failed: { name: string; why: string }[] = [];
  for (const name of companionsOf(entries, rid)) {
    const why = await attempt(name, copy, pause);
    if (why.length === 0) {
      placed.push(name);
    } else {
      failed.push({ name, why });
    }
  }

  return { placed, failed };
}

/** Empty when it landed, the reason when it did not — after one retry. */
async function attempt(
  name: string,
  copy: (name: string) => Thenable<void>,
  pause: (ms: number) => Promise<void>,
): Promise<string> {
  try {
    await copy(name);

    return '';
  } catch {
    await pause(RETRY_MS);
  }

  try {
    await copy(name);

    return '';
  } catch (error) {
    return error instanceof Error ? error.message : String(error);
  }
}

/** Long enough for a process that is exiting to let go, short enough that nobody waits on it. */
const RETRY_MS = 400;

/**
 * The SQLite library this platform needs, when it is not in place beside the binary.
 *
 * <p>Derived from the RID rather than from what the archive happened to carry, and that distinction is
 * the whole point: the 0.18.1 archive was PUBLISHED without the library, so an installer that required
 * only what it was given would install that archive successfully and leave a server that throws
 * `DllNotFoundException` the first time anything touches the database — silently, because that write
 * is best-effort by design. Raised by the review gate on this very change, and it was right: the
 * release job's check protects future archives and can do nothing for one that already exists.</p>
 *
 * <p>Everything else the archive brings stays best-effort: a missing extra degrades a feature, while
 * this one is the difference between a server that records and a server that only appears to.</p>
 */
export function requiredCompanionMissing(placed: readonly string[], rid: CoaiRid): string {
  const needed = sqliteNameFor(rid);

  return placed.includes(needed) ? '' : needed;
}

/** One name per platform, and the loader will accept no other. */
export function sqliteNameFor(rid: CoaiRid): string {
  if (rid.startsWith('win-')) {
    return 'e_sqlite3.dll';
  }

  return rid.startsWith('osx-') ? 'libe_sqlite3.dylib' : 'libe_sqlite3.so';
}

/**
 * `mcp-v0.1.0` → `0.1.0`; any other tag line yields nothing rather than a wrong version.
 *
 * <p><b>The prefix is a parameter</b> because this repository publishes three release lines from
 * one tag list — `mcp-v*`, `extension-v*` and `server-v*` — and each reader wants exactly one of
 * them. Answering with the newest tag of ANY shape is the defect this whole pair exists to prevent
 * (see {@link newestServerTag}); a second copy of the same filter for the Team server would be the
 * same defect written twice.</p>
 */
export function versionFromTag(tag: string, prefix: string = TAG_PREFIX): string | undefined {
  return tag.startsWith(prefix) && tag.length > prefix.length
    ? tag.slice(prefix.length)
    : undefined;
}

/** Newer / same / older by numeric parts; a malformed part compares as 0 rather than throwing. */
export function compareVersions(a: string, b: string): number {
  const pa = a.split('.').map((p) => Number.parseInt(p, 10) || 0);
  const pb = b.split('.').map((p) => Number.parseInt(p, 10) || 0);
  for (let i = 0; i < Math.max(pa.length, pb.length); i++) {
    const diff = (pa[i] ?? 0) - (pb[i] ?? 0);
    if (diff !== 0) {
      return diff;
    }
  }
  return 0;
}

/** Whether the published tag is an update over what this machine recorded installing. */
export function updateAvailable(installed: string | undefined, publishedTag: string): boolean {
  const published = versionFromTag(publishedTag);
  if (published === undefined) {
    return false;
  }
  return installed === undefined || compareVersions(published, installed) > 0;
}

/**
 * The newest SERVER tag out of a release list.
 *
 * <p>This repository publishes two tag shapes — <c>mcp-v*</c> and <c>extension-v*</c> — and the
 * update check used to ask GitHub for "the latest release", which is the newest of EITHER. An
 * extension release therefore answered the question "is there a newer server", produced a tag
 * that is not a server version, and the check quietly concluded no. It never fired once.</p>
 */
export function newestServerTag(
  tags: readonly string[],
  prefix: string = TAG_PREFIX,
): string | undefined {
  return tags
    .filter((t) => versionFromTag(t, prefix) !== undefined)
    .sort((a, b) => compareVersions(versionFromTag(b, prefix)!, versionFromTag(a, prefix)!))[0];
}

/** The Team server's own release line. Deployed rather than downloaded — the tag is all we read. */
export const TEAM_SERVER_TAG_PREFIX = 'server-v';

/**
 * What to DO about an install that failed, when the failure is one we recognise.
 *
 * <p>Overwriting a binary that is RUNNING is refused by Windows, and an MCP client holding
 * `coai-mcp.exe` open is the normal case at the exact moment somebody presses Update — the client
 * was started by the server they are updating. The raw error is an errno; what a person needs is
 * the sentence naming which program to quit.</p>
 *
 * <p>Empty for anything else: dressing an unrelated failure up as a lock would send the reader to
 * close a program that was never the problem.</p>
 */
export function installFailureHint(message: string, code = ''): string {
  if (!onTheBinary(message)) {
    return '';
  }

  if (SHARING_VIOLATION.includes(code) || message.includes('used by another process')) {
    return `${binaryNameFor('win-x64')} is in use — quit or restart the MCP client that is running it (it holds the file open), then press Update again.`;
  }

  return ACCESS_DENIED.includes(code)
    ? `${binaryNameFor('win-x64')} could not be replaced: writing to it was denied. If an MCP client is running it, quit that client; otherwise check the file's permissions — it may be read-only.`
    : '';
}

/**
 * Unambiguous: something HAS the file open. Nothing else produces these on a copy.
 *
 * <p>Windows' own sentence is listed with them at the call site because it is the one case that
 * carries no machine-readable code — it arrives inside the message of a wrapped error.</p>
 */
const SHARING_VIOLATION = ['EBUSY', 'ETXTBSY', 'Unavailable'];

/**
 * Ambiguous, and the reason these are separated at all.
 *
 * <p>Overwriting a running executable on Windows can surface as `EPERM`, and so can a read-only
 * attribute or an ACL on the same file with no process holding it. Both reviewers named the cost
 * of collapsing the two: somebody is sent to close a program that was never the problem, retries
 * fail with the same confident sentence, and the real cause — a permission on disk — is hidden by
 * the message that was supposed to explain it. So this branch names BOTH possibilities instead of
 * asserting one.</p>
 */
const ACCESS_DENIED = ['EPERM', 'EACCES', 'NoPermissions'];

/** The hint is only ever about the target binary; a failure on the scratch directory is not this. */
function onTheBinary(message: string): boolean {
  return message.includes(binaryNameFor('win-x64')) || message.includes(BINARY);
}

/** What an extension host knows about the side of a machine it is running on. */
export interface Side {
  /** `vscode.env.remoteName` — `wsl`, `ssh-remote`, … or nothing in a local window. */
  readonly remoteName?: string | undefined;
  /** `WSL_DISTRO_NAME`, which the subsystem sets inside every distro. */
  readonly distro?: string | undefined;
  /** `os.hostname()` — the discriminator for remotes that are not WSL. */
  readonly hostname?: string | undefined;
  /** `context.globalStorageUri.fsPath`: the directory the binary is actually written to. */
  readonly storagePath: string;
}

/**
 * Which SIDE of a machine a remembered version belongs to.
 *
 * <p><b>This is the whole defect this key shape exists to fix.</b> `globalState` is the CLIENT's
 * storage — one database, shared by every window of a profile, remote windows included — while
 * `globalStorageUri`, where the binary is written, is a path on the extension host that is running.
 * So on a machine with a Windows window and a WSL window there is one record and two disks:
 * measured 2026-09-03, the WSL side ran 0.12.1 while the panel there read the record a Windows
 * press had left at 0.12.2, said "you are up to date", and hid the only button that could have
 * fixed it.</p>
 *
 * <p><b>Three ingredients, and each is here because the ones before it are not enough.</b> The
 * plan's round said to key this on `vscode.env.remoteAuthority` — right about the collision it was
 * worried about, wrong about the cure, because that property is not in the public API. The storage
 * path alone is not enough either: two WSL distros with the same user name mount the same
 * `/home/<user>/.vscode-server/…`, which is exactly the two-distro collision the finding named. So
 * the remote KIND, the distro (or the hostname, for remotes that have no distro) and the storage
 * path are folded together.</p>
 *
 * <p>A local window uses the storage path alone: it is this machine, and folding a hostname in
 * would discard the record every time the machine is renamed.</p>
 *
 * <p>Case and separators are folded, so one directory cannot produce two keys on a filesystem that
 * reports either.</p>
 */
export function installedKey(side: Side): string {
  return `coai.installedVersion@${sideKey(side)}`;
}

/**
 * One side of a machine, as a key component — shared by everything that must be kept per side.
 *
 * <p>Extracted from {@link installedKey} rather than written twice. Its three ingredients were each
 * argued for in review, and the argument holds for any per-side record: two WSL distros with the
 * same user name mount the same `/home/<user>/.vscode-server/…`, so the storage path alone would
 * merge two companies' settings, which is the same defect as merging two installed versions.</p>
 */
export function sideKey(side: Side): string {
  const remote = (side.remoteName ?? '').trim();
  const target = ((side.distro ?? '').trim().length > 0 ? side.distro : side.hostname) ?? '';
  const parts = remote.length === 0 ? ['local', side.storagePath] : [remote, target, side.storagePath];

  return parts.map(escapeComponent).join('|');
}

/**
 * Where this side's own settings live in `globalState`, when the per-side switch is on.
 *
 * <p>`globalState` is the CLIENT's storage, one database shared by every window of the profile —
 * which is why the key has to name the side, and why this is the only storage available: VS Code
 * resolves `window`-scoped settings from the client's `settings.json` and hands the same values to
 * every extension host, and there is no API that writes a remote host's machine settings.</p>
 */
export function overlayKey(side: Side): string {
  return overlayKeyOf(sideKey(side));
}

/**
 * {@link overlayKey} for a side known only by its `sideKey` — the side registry's records (`sidesSeen.ts`) carry the key,
 * not the `Side`, so another side's overlay is found through it (the "paths per side" plan E3.4).
 */
export function overlayKeyOf(key: string): string {
  return `coai.settingsOverlay@${key}`;
}


/**
 * One identity component, escaped so that no two different components can produce one key.
 *
 * <p>The first attempt folded everything to a slug — lowercased, non-alphanumerics collapsed to a
 * hyphen — and codex's reviewer took it apart with two pairs that would have shared a record:
 * `Ubuntu-Dev` against `Ubuntu Dev`, and `/x/a-b` against `/x/a/b`. A lossy identity is the same
 * defect this whole change is about, one layer down.</p>
 *
 * <p>Percent-encoding is the cheapest injective escape: `%` itself goes first, then the separator
 * and anything outside a small readable set. The key stays legible in a state inspector, which
 * matters the next time somebody has to work out which side a record belongs to.</p>
 */
function escapeComponent(value: string): string {
  return value.replace(/[^A-Za-z0-9._~/:+-]/g, (c) =>
    [...c].map((ch) => `%${ch.charCodeAt(0).toString(16).toUpperCase().padStart(2, '0')}`).join(''),
  );
}

/**
 * The side, named the way VS Code's own remote indicator names it — empty for a local window.
 *
 * <p>Empty is deliberate: somebody on a plain Windows machine has one side and does not need to
 * read the word for it. A remote kind this build does not recognise is printed VERBATIM rather than
 * prettified into something that might be wrong.</p>
 *
 * <p>The distro comes from `WSL_DISTRO_NAME`, which the subsystem sets inside every distro — the
 * one cheap way to say `WSL: Ubuntu` rather than `WSL`, since `remoteName` is only ever `wsl`.</p>
 */
export function sideLabel(remoteName: string | undefined, distro: string | undefined = ''): string {
  const kind = (remoteName ?? '').trim();
  const target = (distro ?? '').trim();
  if (kind.length === 0) {
    return '';
  }
  if (kind === 'wsl') {
    return target.length === 0 ? 'WSL' : `WSL: ${target}`;
  }

  return kind === 'ssh-remote' ? 'SSH' : kind;
}

/** What the panel can say about the server binary on the side it is running on. */
export type ServerStatusKind =
  /** No file at the path this side installs to. Whatever any record says. */
  | 'absent'
  /** A file, and a version for it. */
  | 'known'
  /** A file that cannot state its version — every release up to 0.12.2 exits 64 on `--version`. */
  | 'unknown'
  /** The disk and the binary have not answered yet (issue #1291): nothing may be said about them, neither "not installed" nor "old". */
  | 'reading'
  /** The same question, and no answer within its time: the file may be there. Nothing is offered that would need the answer. */
  | 'silent';

export interface ServerStatus {
  readonly kind: ServerStatusKind;
  /** Empty unless `kind` is `known`. */
  readonly version: string;
  /** The version came from the RECORD rather than from the binary. */
  readonly remembered: boolean;
  /** Whether there is something newer to install over what is there. */
  readonly updateOffered: boolean;
}

export interface ServerFacts {
  /** `stat` said there is a file at this side's install path. */
  readonly fileExists: boolean;
  /** What `coai-mcp --version` printed, or empty when it could not be asked. */
  readonly reported: string;
  /** What this SIDE's record says, or empty. A fallback, never the truth. */
  readonly remembered: string;
  /** The newest published version, or empty when GitHub could not be read. */
  readonly published: string;
}

/**
 * What the MCP server tab states, from what is actually on this side's disk.
 *
 * <p><b>Ordering, and why it is this way round.</b> The binary's own answer wins, because it is the
 * only source that cannot belong to another machine. The record is consulted ONLY when the file is
 * there but could not be asked — a binary the OS refuses to spawn, which Smart App Control does to
 * a freshly written executable — and it is marked as remembered when it is used. A file with no
 * answer and no record is `unknown`, which offers an update rather than claiming currency.</p>
 *
 * <p><b>`absent` never offers an update</b>, and that is not cosmetic: `offerUpdate` runs at
 * activation, so a fresh machine would otherwise be told to "update" something it does not have.
 * Installing is the panel's button, not a notification. (Gemini, plan round 1.)</p>
 */
export function serverStatus(facts: ServerFacts): ServerStatus {
  if (!facts.fileExists) {
    return { kind: 'absent', version: '', remembered: false, updateOffered: false };
  }

  const version = facts.reported.length > 0 ? facts.reported : facts.remembered;
  if (version.length === 0) {
    // A file that cannot say what it is IS a candidate for replacing — but only when there is
    // something to replace it with. Offline, `offerUpdate` would otherwise announce "a newer
    // coai-mcp is published" on the strength of nothing, and the install it offers would fail on
    // the same dead network. (gemini, this change's gate.)
    return { kind: 'unknown', version: '', remembered: false, updateOffered: facts.published.length > 0 };
  }

  return {
    kind: 'known',
    version,
    remembered: facts.reported.length === 0,
    updateOffered: facts.published.length > 0 && compareVersions(facts.published, version) > 0,
  };
}

/**
 * One run at a time, however many callers ask.
 *
 * <p>The panel's Update button and the ⋯ menu invoke the same command, and a download takes long
 * enough that a second click lands mid-flight. Two installs racing on one destination path is a
 * corrupt binary or a checksum that fails for a reason nobody could reconstruct — and pressing a
 * button twice because the first press seemed to do nothing is exactly the habit this button
 * taught its users.</p>
 *
 * <p>The second caller JOINS the first rather than being refused: they asked for the same thing,
 * and an error telling somebody their own click was too fast is noise.</p>
 *
 * <p><b>The reference is cleared whether the work succeeded or threw</b>, which is the half both
 * reviewers went looking for: a download that fails on a dropped connection must not leave every
 * later click joining that same rejected promise until the window is reloaded. A retry after a
 * failure is the most likely next thing a person does.</p>
 */
export class SingleFlight<T> {
  private inFlight: Promise<T> | undefined;

  public get isRunning(): boolean {
    return this.inFlight !== undefined;
  }

  public async run(work: () => Promise<T>): Promise<T> {
    if (this.inFlight !== undefined) {
      return this.inFlight;
    }

    this.inFlight = work();
    try {
      return await this.inFlight;
    } finally {
      this.inFlight = undefined;
    }
  }
}
