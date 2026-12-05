import { join } from 'node:path';
import type { Phrase } from './phrases';

/**
 * The phrase file of the coai band (v2 epoch 4, E3 s2 t1; `v2/epoch-4/e3-claude-mod/SPEC.md` section B).
 *
 * <p>The phrases stay in the VS Code user setting `coai.phrases` — that is where a person edits them, and
 * `phrases.ts` reads them. The Claude mod's band is drawn by `coai-mcp --band-json`, a program with no editor, so the
 * extension keeps a copy for it: `<data dir>/phrases.json`, replaced whole each time, never appended (about 60 KB at the
 * most: 30 phrases of 2000 characters). The server reads it (`BandJsonMode.cs`) and never writes it. The shape and the
 * limits are one fact written down twice, so both sides read `shared/band-phrases-vectors.json` in their tests.</p>
 *
 * <p><b>When it is written.</b> When the phrases change, and one time after the sidebar said `menuReady`. NEVER during
 * activation: the activation has a 2 second budget, and a disk write is not part of it — building a {@link PhrasesFile}
 * touches nothing, and the two entry points are called by the editor's own events.</p>
 *
 * <p><b>Nothing here throws.</b> The writes run one after another on a chain, each its own unit: one that fails is logged
 * and the next one still runs. A failed write leaves the "last written" text unset, so the next change (or the same list
 * again) tries again.</p>
 */

/**
 * The value a setting has for the PERSON: the user-level value, else the default — never the workspace or the folder value. The phrase file is the person's, one for every Claude session on the machine, and a
 * repository can carry a `.vscode/settings.json`: its value must not become buttons in a session of another folder (E3S-2). `inspect` of the configuration gives the three layers apart.
 */
export function userLevelSetting(inspected: { readonly globalValue?: unknown; readonly defaultValue?: unknown } | undefined): unknown {
  return inspected?.globalValue ?? inspected?.defaultValue;
}

/** The file, inside the data directory. */
export const PHRASES_FILE_NAME = 'phrases.json';

/** The most phrases the band gets. The server reads the same number. */
export const MAX_PHRASES = 30;

/** The longest phrase the band gets, in characters (code points, not UTF-16 units). The server reads the same number. */
export const MAX_PHRASE_CHARACTERS = 2000;

/** Whether `text` has at most {@link MAX_PHRASE_CHARACTERS} characters — counted by code point, and stopped early on a huge text. */
function isShortEnough(text: string): boolean {
  let count = 0;
  for (const _character of text) {
    count += 1;
    if (count > MAX_PHRASE_CHARACTERS) {
      return false;
    }
  }

  return true;
}

/**
 * The file's text: `{"phrases":[{"id","text"}, …]}` on one line.
 *
 * <p>The first {@link MAX_PHRASES} phrases whose text is at most {@link MAX_PHRASE_CHARACTERS} characters, in the order
 * of the setting. A longer phrase is LEFT OUT rather than cut: the band's button pastes the exact text, and half a
 * phrase would be a different phrase. The text is written exactly as the setting holds it.</p>
 */
export function phrasesFileText(phrases: readonly Phrase[]): string {
  const kept = phrases
    .filter((one) => isShortEnough(one.text))
    .slice(0, MAX_PHRASES)
    .map((one) => ({ id: one.id, text: one.text }));

  return JSON.stringify({ phrases: kept });
}

/** Everything the writer touches outside itself, so the order and the once-ness are tested without an editor. */
export interface PhrasesFilePorts {
  /** The phrases as the setting holds them NOW — read at the moment of a write, never remembered. */
  readonly phrases: () => readonly Phrase[];
  /** The data directory the server reads. */
  readonly dataDir: () => string;
  /** The atomic writer (`atomicFile.ts`). */
  readonly write: (path: string, text: string) => Promise<void>;
  /** The console: a failed write is for the log, not for the person. */
  readonly log: (message: string, error?: unknown) => void;
}

export class PhrasesFile {
  /** Writes follow one another: two never overlap, and the last request leaves its list in the file. */
  private chain: Promise<void> = Promise.resolve();
  /** The text the file holds now, as far as this activation knows; `undefined` until a write succeeded. */
  private written: string | undefined;
  private isReady = false;

  constructor(private readonly ports: PhrasesFilePorts) {}

  /** The setting changed. Writes the list unless the file already holds exactly that text. */
  changed(): Promise<void> {
    return this.queue(false);
  }

  /** The sidebar said `menuReady`: the one write of this activation that does not wait for a change. Later calls do nothing. */
  ready(): Promise<void> {
    if (this.isReady) {
      return this.chain;
    }
    this.isReady = true;

    return this.queue(true);
  }

  private queue(isForced: boolean): Promise<void> {
    this.chain = this.chain.then(() => this.write(isForced));

    return this.chain;
  }

  private async write(isForced: boolean): Promise<void> {
    const path = join(this.ports.dataDir(), PHRASES_FILE_NAME);
    try {
      const text = phrasesFileText(this.ports.phrases());
      if (!isForced && text === this.written) {
        return;
      }
      await this.ports.write(path, text);
      this.written = text;
    } catch (error) {
      this.ports.log(`coai: the phrase file ${path} could not be written`, error);
    }
  }
}
