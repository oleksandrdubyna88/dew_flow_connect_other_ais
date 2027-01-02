import { SMALL_ANSWER_MS } from './fetchLimit';
import { Platform } from './hostSide';

/**
 * Which version of a reviewer's CLI is installed, which one the vendor publishes, and therefore
 * whether the update button has anything to offer.
 *
 * <p><b>There is no "update command" here, and that is a finding rather than an omission.</b> Every
 * vendor this build ships updates by re-running its own installer: OpenAI's page prints the same
 * `curl … install.sh | sh` under *Install Codex* and under *Update Codex*; Anthropic's native
 * install is the same `install.sh` / `install.ps1`; `agy` has no `update` subcommand at all
 * (checked against the binary's own `--help`, not assumed). So the button reuses
 * {@link vendorInstall} verbatim, and the only new knowledge needed is the pair of version
 * numbers.</p>
 *
 * <p><b>Every source below was checked at the vendor's own site on 2026-09-01.</b> That is the
 * standing rule for anything this panel offers to run — and it is not ceremony: the last vendor
 * fact taken on trust here ("Antigravity publishes no Linux CLI") was false, shipped, and held in
 * place by a test written from the same belief.</p>
 */

/** What `process.arch` reports, for the two the vendors actually build for. */
export type Arch = 'x64' | 'arm64';

/** Where a runtime's newest published version can be read from. */
export type VersionSource =
  | { readonly kind: 'npm'; readonly package: string }
  | { readonly kind: 'manifest'; readonly url: string }
  | { readonly kind: 'pypi'; readonly package: string };

/** The npm package each CLI publishes — queried live, not recalled. */
const NPM_PACKAGE: Record<string, string> = {
  codex: '@openai/codex',
  gemini: '@google/gemini-cli',
  claude: '@anthropic-ai/claude-code',
  // The version SOURCE only: Moonshot's installer script is what installs, and its binaries are the same release line as this
  // package (the 2.1.1 manifest's `tag` is `@moonshot-ai/kimi-code@2.1.1`; `code.kimi.com/kimi-code/latest` and npm's `latest`
  // both answered 2.2.0 on 2026-10-14). `vendorTerminal.ts`'s PACKAGE has no kimi, so the update command is never npm.
  kimi: '@moonshot-ai/kimi-code',
};

/**
 * The PyPI package a CLI is installed from — Vibe is not on npm.
 *
 * <p>`mistral-vibe` is the package both of Mistral's own routes install: `uv tool install mistral-vibe` on Windows,
 * and `mistral.ai/vibe/install.sh` on Linux and macOS, which runs the same `uv tool install` (and `uv tool upgrade`
 * when one is there). Its PyPI JSON (`pypi.org/pypi/mistral-vibe/json`, read 2026-10-13: name `mistral-vibe`, author
 * Mistral AI, homepage github.com/mistralai/mistral-vibe, `info.version` 2.26.1 — the version installed here) is
 * therefore the index the update button installs from, not a mirror of it.</p>
 */
const PYPI_PACKAGE: Record<string, string> = {
  vibe: 'mistral-vibe',
};

/**
 * Antigravity's release manifest, which is Google's own auto-updater endpoint.
 *
 * <p>Line 99 of `antigravity.google/cli/install.sh` builds
 * `$DOWNLOAD_BASE_URL/manifests/$platform.json` and reads `.version` from it. Same base, same
 * naming — `${os}_${arch}`, with `amd64` rather than `x64` and `windows` rather than `win32` —
 * so this cannot drift from what the install button installs. All six were fetched and all six
 * answered.</p>
 */
const ANTIGRAVITY_MANIFESTS = 'https://antigravity-cli-auto-updater-974169037036.us-central1.run.app/manifests';

const MANIFEST_OS: Record<Platform, string> = {
  linux: 'linux',
  darwin: 'darwin',
  win32: 'windows',
};

const MANIFEST_ARCH: Record<Arch, string> = {
  x64: 'amd64',
  arm64: 'arm64',
};

/**
 * Where to read the newest published version of one runtime, or nothing when this build does not
 * know the vendor.
 *
 * <p>Nothing rather than a guess. An unknown runtime rides the Codex CLI for REVIEWS, which is a
 * deliberate fallback — but "which version is installed" is a different question, and answering it
 * with codex's number for a vendor that is not codex would be a confident lie.</p>
 */
export function versionSourceFor(runtime: string, platform: Platform, arch: Arch): VersionSource | undefined {
  if (runtime === 'antigravity') {
    return { kind: 'manifest', url: `${ANTIGRAVITY_MANIFESTS}/${MANIFEST_OS[platform]}_${MANIFEST_ARCH[arch]}.json` };
  }
  const pypiPackage = PYPI_PACKAGE[runtime];
  if (pypiPackage !== undefined) {
    return { kind: 'pypi', package: pypiPackage };
  }
  const npmPackage = NPM_PACKAGE[runtime];

  return npmPackage === undefined ? undefined : { kind: 'npm', package: npmPackage };
}

/** .NET's words for a platform, whose middle part (`musl`) says nothing about where a version is published. */
const DOTNET_PLATFORM = /^(linux|osx|win)-(?:.*-)?(x64|arm64)$/;
const SYSTEMS: Readonly<Record<string, Platform>> = { linux: 'linux', osx: 'darwin', win: 'win32' };

/**
 * The same for a CLI on a Team server, whose platform is named in .NET's words: `linux-x64`, `linux-musl-arm64`.
 *
 * <p>Claude and codex publish one number for every platform, so an older server, which does not name its own, still gets an answer for those.</p>
 */
export function versionSourceOn(platform: string, runtime: string): VersionSource | undefined {
  const named = DOTNET_PLATFORM.exec(platform);
  if (named !== null) {
    return versionSourceFor(runtime, SYSTEMS[named[1]!]!, named[2] as Arch);
  }
  const source = versionSourceFor(runtime, 'linux', 'x64');

  return source?.kind === 'manifest' ? undefined : source;
}

/**
 * The version out of whatever a CLI prints for `--version`.
 *
 * <p>Every one of them says it differently: `codex-cli 0.152.0`, a bare `1.1.23`,
 * `2.1.211 (Claude Code)`. The node banner is excluded by name because a node CLI that FAILS prints
 * its own version last, and taking it would report the runtime's version as the vendor's — the same
 * trap the reviewer summaries already learned, where `exit 1: Node.js v20.20.2` hid the real
 * cause.</p>
 */
export function parseCliVersion(output: string): string {
  const withoutNodeBanner = output
    .split('\n')
    .filter((line) => !/node\.js/i.test(line))
    .join('\n');

  return /\d+\.\d+\.\d+/.exec(withoutNodeBanner)?.[0] ?? '';
}

/**
 * Whether the published version is newer than the installed one.
 *
 * <p>Compared as NUMBERS. As text `'0.9.0' > '0.10.0'`, so a `<` here would have shipped a button
 * that goes grey exactly when an update matters most.</p>
 *
 * <p>An unknown version on either side is never an update: a button that lights up because a fetch
 * failed is worse than one that never lights up.</p>
 */
export function updateAvailable(installed: string, latest: string): boolean {
  if (installed.length === 0 || latest.length === 0) {
    return false;
  }
  const here = parts(installed);
  const there = parts(latest);
  for (let i = 0; i < Math.max(here.length, there.length); i += 1) {
    const a = here[i] ?? 0;
    const b = there[i] ?? 0;
    if (a !== b) {
      return b > a;
    }
  }

  return false;
}

function parts(version: string): number[] {
  return version.split('.').map((p) => Number.parseInt(p, 10) || 0);
}

/**
 * The newest version the vendor publishes, or an empty string when it cannot be read.
 *
 * <p>Empty rather than an error: an offline machine is not a failure worth showing, which is how
 * the server's own update check already behaves.</p>
 */
/** Where a vendor's newest version is read from. Exported for the test that pins the escaping. */
export function registryUrlFor(source: VersionSource): string {
  switch (source.kind) {
    case 'npm':
      // Every slash, not the first: a scoped name has exactly one, so the two are equivalent today,
      // and CodeQL (js/incomplete-sanitization, 2026-09-05) is right that a sanitiser which handles
      // the first occurrence is a sanitiser that fails the moment the input has a second.
      return `https://registry.npmjs.org/${source.package.replaceAll('/', '%2f')}/latest`;
    case 'pypi':
      return `https://pypi.org/pypi/${encodeURIComponent(source.package)}/json`;
    default:
      return source.url;
  }
}

/**
 * The version a registry answered with, or `''`. npm's `/latest` and the antigravity manifest carry it at the top;
 * PyPI's JSON API keeps it under `info` (and a top-level `version` there is not its answer).
 */
export function versionFrom(source: VersionSource, body: unknown): string {
  const holder = source.kind === 'pypi' ? fieldOf(body, 'info') : body;
  const version = fieldOf(holder, 'version');

  return typeof version === 'string' ? version : '';
}

function fieldOf(value: unknown, name: string): unknown {
  return typeof value === 'object' && value !== null ? (value as Record<string, unknown>)[name] : undefined;
}

export async function latestCliVersion(source: VersionSource): Promise<string> {
  const url = registryUrlFor(source);
  try {
    const response = await fetch(url, { headers: { accept: 'application/json' }, signal: AbortSignal.timeout(SMALL_ANSWER_MS) });
    if (!response.ok) {
      return '';
    }

    return versionFrom(source, await response.json());
  } catch {
    return '';
  }
}

/**
 * The names to try when asking a CLI its version, in order.
 *
 * <p>On Windows an npm global is a `.cmd` shim — `codex` is `codex.cmd` — and `spawn` without a
 * shell does no PATHEXT resolution, so a bare name finds nothing. The panel reported "could not be
 * read" for a CLI that answers perfectly from a terminal, which is the same trap this project met
 * driving vendor CLIs from code: on Windows, PATHEXT is yours to apply.</p>
 *
 * <p>A path that already names its extension is left alone: it is an answer, not a guess.</p>
 */
export function versionProbeCandidates(executable: string, platform: Platform): string[] {
  if (platform !== 'win32' || /\.[a-z]{2,4}$/i.test(executable)) {
    return [executable];
  }

  return [`${executable}.cmd`, `${executable}.exe`, executable];
}

/**
 * Whether asking this executable for its version needs a shell.
 *
 * <p><b>Measured, node 24 on this machine:</b> `spawn('codex.cmd', ['--version'], { shell: false })`
 * throws `EINVAL` — synchronously, not as an `error` event. Node refuses to launch a `.cmd` or
 * `.bat` without a shell since the 2024 argument-injection fix (CVE-2024-27980), because the shim is
 * interpreted by `cmd.exe` and node cannot make its argument escaping safe there.</p>
 *
 * <p>So a shim is the ONE case that gets a shell, and everything else must not have one: a shell for
 * `claude.exe` would buy nothing and put a command interpreter between us and a binary that answers
 * perfectly without it.</p>
 */
export function needsShell(executable: string, platform: Platform): boolean {
  // **Gated on Windows, and that gate is the whole safety of it.** A file called `report.cmd` on
  // Linux or macOS is an ordinary executable, and routing it through `/bin/sh` would hand a path to
  // a shell whose metacharacters this file does not filter — `$(…)` and backticks are not in the
  // refusal list below, because they mean nothing to cmd.exe. Two reviewers of this change caught it
  // independently, one of them as Blocking; the plan had promised POSIX paths keep `shell: false`
  // and the code had not implemented that promise.
  return platform === 'win32' && /\.(cmd|bat)$/i.test(executable);
}

/**
 * A path with its enclosing quotes removed — what Explorer's *Copy as Path* puts on the clipboard.
 *
 * <p>`"C:\Program Files\npm\codex.cmd"` is what a person pastes into the executable setting, and
 * every consumer here would then fail: the shell branch refuses it for containing a quote, and the
 * plain branch asks the OS for a file whose name starts with one. Only a BALANCED pair is removed,
 * so a path with one stray quote is still refused rather than silently repaired into something
 * else. (gemini, this change's round.)</p>
 */
export function unquoted(executable: string): string {
  const trimmed = executable.trim();

  return trimmed.length > 1 && trimmed.startsWith('"') && trimmed.endsWith('"')
    ? trimmed.slice(1, -1)
    : trimmed;
}

/**
 * The command line for a shim, or EMPTY when this path must not be handed to a shell at all.
 *
 * <p>The executable can be a path somebody TYPED into the settings, so this is the boundary where a
 * string becomes something `cmd.exe` interprets — the exact hazard node's refusal exists to prevent.
 * The rules, each for a reason cmd.exe gives it:</p>
 * <ul>
 *   <li>The path is wrapped in double quotes, which makes `&`, `|`, `(`, `)` and `^` literal — that
 *       is what lets `C:\Program Files (x86)\…` work at all.</li>
 *   <li>A path containing `"` is refused: it would close the quoting and the rest would be a
 *       command. No Windows path can contain one, so nothing legitimate is lost.</li>
 *   <li>`%` and `!` are refused: they are still expanded INSIDE double quotes (`%PATH%`, and `!x!`
 *       under delayed expansion), so a quoted path is not enough to make them inert.</li>
 *   <li>Newlines and control characters are refused: a newline ends the command line.</li>
 * </ul>
 *
 * <p>The ARGUMENT is a literal in this file and never composed from anything a person typed, which
 * is the other half of why this is safe: the only variable part is the path, and it is quoted.</p>
 */
export function shimCommandLine(executable: string): string {
  return expandedByTheShell(executable) ? '' : `"${executable}" --version`;
}

/**
 * Whether `cmd.exe` would still read something in this text when it is wrapped in double quotes: a `"` that closes
 * the quoting, `%` and `!` that it expands inside quotes, or a control character that ends the line. The one rule for
 * every string handed to a shim — the executable here, a chat's arguments in `cliChatLaunch`.
 */
export function expandedByTheShell(text: string): boolean {
  // eslint-disable-next-line no-control-regex
  return /["%!]|[\u0000-\u001f]/.test(text);
}

/** What the panel shows for one vendor's CLI. Both empty means "could not tell", which is grey. */
export interface CliStatus {
  readonly installed: string;
  readonly latest: string;
  /** What is still being asked (issue #1291): an empty version is then "not known yet", never "could not be read". */
  readonly reading?: 'installed' | 'latest' | undefined;
}

export const UNKNOWN_CLI: CliStatus = { installed: '', latest: '' };

/** What the tooltip says while one of the two numbers is still being asked. */
function cliReadingNote(id: string, { installed, reading }: CliStatus): string {
  if (reading === 'installed') {
    return `Reading which ${id} version is installed…`;
  }

  return `${installed.length === 0 ? `The installed version of the ${id} CLI could not be read on this machine.` : `${id} ${installed} is installed.`} Reading which version is published…`;
}

/** The tooltip, which is where the two numbers actually reach a person. */
export function cliStatusNote(id: string, status: CliStatus): string {
  return status.reading === undefined ? cliReadNote(id, status) : cliReadingNote(id, status);
}

function cliReadNote(id: string, status: CliStatus): string {
  if (status.installed.length === 0) {
    return `Update the ${id} CLI. Its installed version could not be read on this machine — the button runs the vendor's own installer, which is also how every one of them updates.`;
  }
  if (status.latest.length === 0) {
    return `${id} ${status.installed} is installed. The published version could not be read just now (offline, or the vendor's endpoint did not answer), so this button cannot say whether there is anything newer.`;
  }

  return updateAvailable(status.installed, status.latest)
    ? `${id} ${status.installed} is installed and ${status.latest} is published. Press to open a terminal with the vendor's own installer typed — re-running it IS the update, for every CLI here.`
    : `${id} ${status.installed} is the newest version published. Nothing to update.`;
}
