/**
 * The `.wslconfig` and WSL-banner rules, as PURE functions — the half of the WSL network help that a page may import.
 *
 * <p>Split from `wslNetwork.ts` (2026-12-11): that file starts a Windows program through the launcher (`interop`), and a module a page
 * bundle imports must not be able to reach `child_process`. These helpers touch no process and no file, so a bundle that wants one of
 * them gets it without the launcher, `node:path` or `node:os`. `src/test/pageBundlesStayOffTheLauncher.test.ts` fails when a page bundle
 * reaches the launcher again. The functions that DO touch a process or a file stay in `wslNetwork.ts`.</p>
 */

/** What `.wslconfig` currently asks for, as far as this product is concerned. */
export type NetworkingMode = 'mirrored' | 'nat';

/** The mode a file names, or `none` when it names nothing this build manages. */
export type ConfiguredMode = NetworkingMode | 'none';

/** The result of merging a mode into an existing file — including the case of refusing to. */
export interface WslconfigMerge {
  /** The merged text, or the original verbatim when nothing changed or the merge was refused. */
  readonly text: string;
  readonly changed: boolean;
  /** Empty when the merge is safe; otherwise why this file must not be rewritten. */
  readonly refused: string;
}

const SECTION = '[wsl2]';
const KEY = 'networkingMode';

/**
 * Whether this kernel is WSL, from the banner Microsoft builds into it.
 *
 * <p>The distinction is the whole point and it is not "am I on Linux": a native Linux box told to
 * edit <c>%USERPROFILE%\.wslconfig</c> and run <c>wsl --shutdown</c> has been given instructions for
 * a machine it is not. Raised by Gemini 3.7 Flash against the first draft of this plan, which had
 * exactly that bug written into it.</p>
 */
export function isWsl(procVersion: string): boolean {
  return /microsoft|wsl/i.test(procVersion);
}

/**
 * Whether the banner is a WSL2 kernel — the narrower question Vibe's host rule asks (DL1 of
 * research/PLAN_kimi_and_vibe_on_linux.md). {@link isWsl} is right for the networking cure, which holds for both generations;
 * it is wrong for "measured on WSL2", because a WSL1 kernel (`4.4.0-…-Microsoft`) is a syscall translation layer with no
 * real process tree. The same rule as the server's `NamesWsl2`: the banner holds `WSL2` or `microsoft-standard`, any case.
 */
export function namesWsl2(procVersion: string): boolean {
  return /WSL2|microsoft-standard/i.test(procVersion);
}

/** The `networkingMode` set in the `[wsl2]` section, or `none`. */
export function networkingModeOf(text: string): ConfiguredMode {
  const value = valueInSection(text.split(/\r?\n/)).toLowerCase();

  return value === 'mirrored' || value === 'nat' ? value : 'none';
}

/**
 * The file with `networkingMode` set to `mode`, or a refusal.
 *
 * <p>Three rules, each of which is a way a naive rewrite damages a file that is global to every
 * distro on the machine:</p>
 * <ul>
 *   <li>The key goes INSIDE `[wsl2]`, not at the end of the file — appended after a following
 *       `[experimental]` it would be ignored, and the person would restart WSL for nothing.</li>
 *   <li>The file's own line endings are used. A `\n` inserted into a CRLF file is a file Notepad
 *       shows as a single line.</li>
 *   <li>A file that did not arrive as UTF-8 text is refused rather than merged. PowerShell's
 *       redirection still writes UTF-16, which reaches this function as NULs between the
 *       characters; "merging" that writes back rubbish.</li>
 * </ul>
 */
export function wslconfigWith(existing: string, mode: NetworkingMode): WslconfigMerge {
  const refused = unreadable(existing);
  if (refused.length > 0) {
    return { text: existing, changed: false, refused };
  }
  if (networkingModeOf(existing) === mode) {
    return { text: existing, changed: false, refused: '' };
  }

  const eol = existing.includes('\r\n') ? '\r\n' : '\n';
  const lines = existing.length > 0 ? existing.split(/\r?\n/) : [];
  const merged = withKey(lines, mode);
  const text = merged.join(eol);

  return { text: text.endsWith(eol) ? text : `${text}${eol}`, changed: true, refused: '' };
}

/**
 * The path WSL reads a Windows path through, or nothing when it is not one.
 *
 * <p>Nothing rather than a guess: a UNC path has no mount point, and inventing one would send a
 * write somewhere nobody asked for.</p>
 */
export function mountPathOf(windowsPath: string): string {
  const drive = /^([A-Za-z]):[\\/](.*)$/.exec(windowsPath);
  if (drive === null) {
    return '';
  }
  const rest = drive[2].replace(/\\/g, '/').replace(/\/+$/, '');

  return `/mnt/${drive[1].toLowerCase()}${rest.length > 0 ? `/${rest}` : ''}`;
}

/** The one line this product adds, for the message that shows it before anything is written. */
export function mirroredLines(mode: NetworkingMode): string {
  return `${SECTION}\n${KEY}=${mode}`;
}

/**
 * A file as a confirmation dialog can show it: whole when it is small, honestly cut when it is not.
 *
 * <p>The dialog used to show only the two lines being added, which cannot answer the question
 * somebody actually has before approving a change to a file every distro reads — do my other
 * settings survive this. So it shows the merged file. The bound is there because a modal is not a
 * text editor, and a cut that says it was cut is better than one that does not.</p>
 */
export function previewOf(text: string, maxLines = 40): string {
  const lines = text.replace(/\r\n/g, '\n').replace(/\n+$/, '').split('\n');

  return lines.length <= maxLines
    ? lines.join('\n')
    : `${lines.slice(0, maxLines).join('\n')}\n… ${lines.length - maxLines} more lines, unchanged`;
}

function unreadable(existing: string): string {
  return existing.includes('\u0000') || existing.includes('\uFFFD')
    ? 'this .wslconfig is not UTF-8 text (PowerShell writes UTF-16), so it is left untouched'
    : '';
}

/** The value of the key inside `[wsl2]`, or empty. Sections other than `[wsl2]` are not it. */
function valueInSection(lines: readonly string[]): string {
  const start = headerIndex(lines);
  if (start < 0) {
    return '';
  }
  for (let i = start + 1; i < lines.length && !isHeader(lines[i]); i += 1) {
    const found = /^\s*networkingMode\s*=\s*(.*?)\s*$/i.exec(lines[i]);
    if (found !== null) {
      return found[1];
    }
  }

  return '';
}

function withKey(lines: readonly string[], mode: NetworkingMode): string[] {
  const start = headerIndex(lines);
  if (start < 0) {
    const separator = lines.length > 0 && lines[lines.length - 1].trim().length > 0 ? [''] : [];

    return [...lines, ...separator, SECTION, `${KEY}=${mode}`];
  }

  const copy = [...lines];
  for (let i = start + 1; i < copy.length && !isHeader(copy[i]); i += 1) {
    if (/^\s*networkingMode\s*=/i.test(copy[i])) {
      copy[i] = `${/^\s*/.exec(copy[i])?.[0] ?? ''}${KEY}=${mode}`;

      return copy;
    }
  }
  copy.splice(start + 1, 0, `${KEY}=${mode}`);

  return copy;
}

function headerIndex(lines: readonly string[]): number {
  return lines.findIndex((line) => line.trim().toLowerCase() === SECTION);
}

function isHeader(line: string): boolean {
  return line.trim().startsWith('[');
}
