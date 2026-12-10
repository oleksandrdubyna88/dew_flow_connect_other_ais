import * as vscode from 'vscode';
import * as crypto from 'node:crypto';
import { hostname } from 'node:os';
import {
  COAI_RIDS,
  CoaiRid,
  RELEASES_REPO,
  ServerStatus,
  Side,
  assetNameFor,
  binaryNameFor,
  copyCompanions,
  requiredCompanionMissing,
  entryPathIn,
  installedKey,
  ridFor,
  newestServerTag,
  TEAM_SERVER_TAG_PREFIX,
  TAG_PREFIX,
  serverStatus,
  versionFromTag,
} from './coaiInstall';
import { notify } from './notify';
import { type Captured, askVersion, capture } from './versionProbe';

/**
 * Putting the published `coai-mcp` on this machine. The decisions are next door in
 * `coaiInstall.ts` (pure, tested); this half touches the network, the disk and a person.
 *
 * <p><b>The download is verified.</b> Every release publishes a `.sha256` beside each asset;
 * a mismatch refuses. A release without one is reported out loud rather than skipped silently —
 * a quiet skip is indistinguishable from a check that passed.</p>
 *
 * <p><b>Extraction runs `tar`.</b> Node ships gzip but no zip reader, and this extension keeps
 * zero runtime dependencies. Windows 10+ ships bsdtar as `tar.exe`, which reads a zip; the
 * alternative was hand-writing a zip reader to save one process launch that happens once.</p>
 */

export function binaryPath(storage: vscode.Uri, rid: CoaiRid): vscode.Uri {
  return vscode.Uri.joinPath(storage, binaryNameFor(rid));
}

/**
 * The binary this SIDE of the machine installs to, or nothing when the matrix has no build for it.
 *
 * <p>`globalStorageUri` is a path on the extension host that is running — the Windows profile
 * directory in a local window, `~/.vscode-server/…` in a WSL one. That is why every question here
 * is a question about one side and never about "this machine".</p>
 */
export function serverPath(storage: vscode.Uri): vscode.Uri | undefined {
  const rid = ridFor(process.platform, process.arch);

  return rid === undefined ? undefined : binaryPath(storage, rid);
}

/**
 * This side of the machine, as the running extension host can describe it.
 *
 * <p>`remoteAuthority` would have been one field instead of three, and it is not public API — so
 * the three that ARE public are folded together. See {@link installedKey}.</p>
 */
export function thisSide(storage: vscode.Uri): Side {
  return {
    remoteName: vscode.env.remoteName,
    distro: process.env['WSL_DISTRO_NAME'],
    hostname: hostname(),
    storagePath: storage.fsPath,
  };
}

/** What this side's record says it installed, or nothing. A fallback — never the truth. */
export function installedVersion(state: vscode.Memento, storage: vscode.Uri): string | undefined {
  return state.get<string>(installedKey(thisSide(storage)));
}

/**
 * The version of the binary on this side, as far as this window knows WITHOUT spawning anything.
 *
 * <p>The settings writer runs from a configuration listener — every keystroke in settings.json —
 * and cannot launch `--version` per write. What it can have is the answer the panel's probe last
 * cached for this side's path ({@link serverOnThisSide} fills it on every repaint), else the install
 * record, else nothing. Empty means unknown, and the one reader — the `api` runtime gate — treats
 * unknown as "not old" rather than guessing.</p>
 */
export function knownServerVersion(storage: vscode.Uri, state: vscode.Memento): string {
  const target = serverPath(storage);
  const fromProbe = target === undefined ? undefined : probed.get(target.fsPath)?.version;

  return firstNonEmpty(fromProbe, installedVersion(state, storage));
}

/** The first answer that says something, or empty. */
function firstNonEmpty(...answers: readonly (string | undefined)[]): string {
  return answers.find((answer) => answer !== undefined && answer.length > 0) ?? '';
}

/**
 * What is on this side's disk, asked of the disk and then of the binary.
 *
 * <p><b>`stat` runs every time; only the PROBE is cached.</b> A cached `stat` would keep claiming a
 * file somebody deleted, and the probe is the expensive half — a process launch, which a panel that
 * repaints on every keystroke must not do per render.</p>
 *
 * <p><b>The cache stores failures too.</b> Every release up to 0.12.2 exits 64 on `--version`, so
 * caching only successes would re-spawn a doomed process on every five-second watcher tick for
 * exactly the binaries that need updating. Raised by Gemini in this plan's round.</p>
 */
export async function serverOnThisSide(
  storage: vscode.Uri,
  state: vscode.Memento,
  published: string,
): Promise<ServerStatus> {
  const remembered = installedVersion(state, storage) ?? '';
  const target = serverPath(storage);
  if (target === undefined) {
    return serverStatus({ fileExists: false, reported: '', remembered, published });
  }

  let stat: vscode.FileStat;
  try {
    stat = await vscode.workspace.fs.stat(target);
  } catch {
    return serverStatus({ fileExists: false, reported: '', remembered, published });
  }

  return serverStatus({
    fileExists: true,
    reported: await reportedVersion(target, stat),
    remembered,
    published,
  });
}

/**
 * What the probe answered for a file, keyed by path — and what it is answering right now.
 *
 * <p>Both halves came out of this change's gate. A single slot was clobbered by any second path
 * (a test, or a host that asks about more than one), and without the in-flight promise every render
 * started during the 8-second timeout of a HANGING binary launched a process of its own: ten
 * keystrokes, ten waits. Callers now join the one probe in flight.</p>
 */
const probed = new Map<string, { mtime: number; size: number; version: string }>();
const probing = new Map<string, Promise<string>>();

async function reportedVersion(target: vscode.Uri, stat: vscode.FileStat): Promise<string> {
  const path = target.fsPath;
  const cached = probed.get(path);
  if (cached?.mtime === stat.mtime && cached.size === stat.size) {
    return cached.version;
  }

  const running = probing.get(path);
  if (running !== undefined) {
    return running;
  }

  const attempt = askVersion(path)
    .then((version) => {
      // The FAILURE is stored too: a pre-0.12.3 binary must be asked once, not on every tick.
      probed.set(path, { mtime: stat.mtime, size: stat.size, version });
      return version;
    })
    .finally(() => probing.delete(path));
  probing.set(path, attempt);

  return attempt;
}

/**
 * Whether this side has the binary at all — the disk, and nothing else.
 *
 * <p>Separate from {@link serverOnThisSide} because the config block only needs to know whether the
 * path it hands out exists, and going through the full status would launch a `--version` process to
 * answer a question `stat` had already answered. (gemini, this change's gate.)</p>
 */
export async function serverExists(storage: vscode.Uri): Promise<boolean> {
  const target = serverPath(storage);
  if (target === undefined) {
    return false;
  }
  try {
    await vscode.workspace.fs.stat(target);
    return true;
  } catch {
    return false;
  }
}

export async function installLatest(
  storage: vscode.Uri,
  state: vscode.Memento,
): Promise<vscode.Uri> {
  const rid = ridFor(process.platform, process.arch);
  if (rid === undefined) {
    throw new Error(
      // The list is BUILT from the RIDs rather than typed, so the sentence cannot name a matrix
      // that has moved on — which is exactly what it did the day macOS was added.
      `there is no published build for ${process.platform}/${process.arch} — ` +
        `the release matrix builds ${COAI_RIDS.join(', ')}.`,
    );
  }

  const tag = await latestTag();
  const version = versionFromTag(tag);
  if (version === undefined) {
    throw new Error(`the latest release is tagged '${tag}', which is not this product's line`);
  }

  await vscode.workspace.fs.createDirectory(storage);
  const scratch = vscode.Uri.joinPath(storage, `.download-${Date.now()}`);
  await vscode.workspace.fs.createDirectory(scratch);
  try {
    const asset = assetNameFor(rid, version);
    const base = `https://github.com/${RELEASES_REPO}/releases/download/${tag}`;
    const archive = vscode.Uri.joinPath(scratch, asset);
    const bytes = await download(`${base}/${asset}`);
    await verify(bytes, `${base}/${asset}.sha256`, asset);
    await vscode.workspace.fs.writeFile(archive, bytes);

    await extract(archive, scratch);
    const extracted = vscode.Uri.joinPath(scratch, ...entryPathIn(rid, version).split('/'));
    const target = binaryPath(storage, rid);
    // The COMPANIONS first, then the binary. The gate found the order: placing the binary first and
    // then throwing on a missing SQLite library left the new executable in place with the old
    // library beside it and the recorded version untouched, so the next launch ran a new server
    // against a library it was not built with — a worse state than either version alone.
    await placeCompanions(vscode.Uri.joinPath(scratch, entryPathIn(rid, version).split('/')[0]!), storage, rid);
    await vscode.workspace.fs.copy(extracted, target, { overwrite: true });
    await makeExecutable(target);
    await state.update(installedKey(thisSide(storage)), version);
    // The new file has a new mtime, so the cache would miss anyway — but saying so beats relying on
    // a filesystem's timestamp resolution for correctness.
    probed.delete(target.fsPath);
    return target;
  } finally {
    await vscode.workspace.fs.delete(scratch, { recursive: true, useTrash: false });
  }
}

/**
 * The newest published SERVER version, or undefined when GitHub cannot be reached.
 *
 * <p>The list endpoint, not <c>/releases/latest</c>: that one answers with the newest release of
 * ANY tag shape, and this repository publishes extension releases too. An extension release was
 * therefore answering "is there a newer server" with a tag that is not a server version, so the
 * update check concluded no — every time, silently, since the day the extension line started.</p>
 */
export async function latestServerVersion(): Promise<string | undefined> {
  try {
    return versionFromTag(await latestTag());
  } catch {
    return undefined; // an offline machine is not an error worth showing
  }
}

/**
 * The newest published TEAM server version, or undefined when there is none or GitHub is away.
 *
 * <p>Read-only, and shown to admins only. A Team server is DEPLOYED rather than downloaded — there
 * is no button here and there could not be one, because updating it means touching somebody's
 * machine. The panel's job is to say that a newer one exists, which is the whole request.</p>
 *
 * <p>`undefined` covers two different states on purpose: no `server-v*` release has been cut yet,
 * and GitHub could not be reached. Neither is worth a sentence in a panel — an admin who sees
 * nothing here learns nothing false.</p>
 */
export async function latestTeamServerVersion(): Promise<string | undefined> {
  try {
    return versionFromTag(await latestTag(TEAM_SERVER_TAG_PREFIX), TEAM_SERVER_TAG_PREFIX);
  } catch {
    return undefined;
  }
}

async function latestTag(prefix: string = TAG_PREFIX): Promise<string> {
  const response = await fetch(`https://api.github.com/repos/${RELEASES_REPO}/releases?per_page=30`, {
    headers: { accept: 'application/vnd.github+json' },
  });
  if (!response.ok) {
    throw new Error(`GitHub answered ${response.status} for the release list`);
  }
  const body = (await response.json()) as { tag_name?: string }[];
  const tags = Array.isArray(body)
    ? body.map((r) => r.tag_name).filter((t): t is string => typeof t === 'string')
    : [];
  const newest = newestServerTag(tags, prefix);
  if (newest === undefined) {
    throw new Error('no server release is published yet');
  }
  return newest;
}

async function download(url: string): Promise<Uint8Array> {
  const response = await fetch(url);
  if (!response.ok) {
    throw new Error(`downloading ${url} answered ${response.status}`);
  }
  return new Uint8Array(await response.arrayBuffer());
}

async function verify(bytes: Uint8Array, sumUrl: string, asset: string): Promise<void> {
  const response = await fetch(sumUrl);
  if (!response.ok) {
    throw new Error(
      `${asset} has no published checksum (${response.status}) — refusing to install an ` +
        'unverified binary. A release cut before checksums existed needs a newer one.',
    );
  }
  const published = (await response.text()).trim().split(/\s+/)[0]?.toLowerCase();
  const actual = crypto.createHash('sha256').update(bytes).digest('hex');
  if (published !== actual) {
    throw new Error(`${asset} failed its checksum — expected ${published}, got ${actual}`);
  }
}

/**
 * Every other file the archive brought, put beside the binary.
 *
 * <p>The binary itself is copied by name because that name is what the panel launches; everything
 * else is copied because the archive would not carry it otherwise. Today that is one native SQLite
 * library per platform (`e_sqlite3.dll`, `libe_sqlite3.so`, `libe_sqlite3.dylib`) — copying the
 * archive's CONTENTS rather than a file known by name means the next native dependency needs no
 * change here at all.</p>
 *
 * <p>Which files those are, and what a failed copy means, are decided in `coaiInstall`, where a test
 * can reach them. This is the `vscode` half and nothing else.</p>
 */
async function placeCompanions(from: vscode.Uri, storage: vscode.Uri, rid: CoaiRid): Promise<void> {
  const entries = (await vscode.workspace.fs.readDirectory(from))
    .map(([name, kind]) => [name, kind === vscode.FileType.File] as const);
  const { placed, failed } = await copyCompanions(entries, rid, (name) =>
    vscode.workspace.fs.copy(
      vscode.Uri.joinPath(from, name), vscode.Uri.joinPath(storage, name), { overwrite: true }));

  const missing = requiredCompanionMissing(placed, rid);
  if (missing.length > 0) {
    const why = failed.find((one) => one.name === missing)?.why ?? 'the archive did not carry it';

    throw new Error(
      `${missing} could not be placed beside the server: ${why}. It is what the server opens its `
      + 'database through, and the release before this one shipped without it — so the install stops '
      + 'here rather than leaving a server that silently records nothing. Quit whatever is running '
      + 'the server and press Update again.');
  }

  // The rest stay best-effort, and are NAMED. A companion nobody hears about is a feature that
  // quietly is not there, which is the shape of the defect this whole change exists to undo.
  if (failed.length > 0) {
    void notify({
      as: 'warning',
      class: 'failure',
      source: 'installer',
      code: 'companions-not-copied',
      title: `coai-mcp is installed, but ${failed.map((one) => one.name).join(', ')} could not be copied `
        + `beside it (${failed[0]!.why}). The server runs; anything that needed those files will not.`,
      // Every one of them, not only the first: the toast names the first because a toast has room
      // for one, and the ledger is where the rest stop being lost.
      detail: failed.map((one) => `${one.name}: ${one.why}`).join('\n'),
    });
  }
}

/** How long `tar` or `chmod` may take: the archive is a few megabytes and `chmod` is instant; a tool that is still running then is wedged. */
const TOOL_CAP_MS = 120_000;

/**
 * One helper program of the install, through the shared launcher (`processLauncher.ts` via `capture`): exe + argv, no shell, a ceiling, and on
 * a timeout the whole tree ended before the answer (`common/security.md`). It was an `execFile` with no timeout at all.
 */
async function runTool(program: string, args: readonly string[], what: string): Promise<void> {
  const done = await capture(program, args, false, TOOL_CAP_MS, undefined, undefined, '', {});
  if (done.code !== 0) {
    throw new Error(`${what} failed: ${whyNot(done)}`);
  }
}

/** How a tool did not finish: its end (`timeout`, `not-started`) or its exit code, then what it said. */
function whyNot(done: Captured): string {
  return [done.ended ?? `exit ${done.code}`, (done.stderrTail ?? '').trim()].filter((part) => part !== '').join(': ');
}

function extract(archive: vscode.Uri, into: vscode.Uri): Promise<void> {
  return runTool('tar', ['-xf', archive.fsPath, '-C', into.fsPath], 'extracting the archive');
}

async function makeExecutable(target: vscode.Uri): Promise<void> {
  if (process.platform === 'win32') {
    return;
  }
  await runTool('chmod', ['+x', target.fsPath], 'chmod +x');
}
