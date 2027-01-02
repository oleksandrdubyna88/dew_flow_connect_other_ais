import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { asText } from './asText';

/**
 * The help as the build made it: `dist/help/<lang>.json`, one file per language, from `shared/help` (issue #1275,
 * `scripts/prepare-help.mjs`). Only the language that is shown is read, and only when the help is opened.
 */

export const HELP_LANGUAGES = ['en', 'ru', 'uk', 'de', 'es'] as const;
export type HelpLanguage = (typeof HELP_LANGUAGES)[number];

export const HELP_LANGUAGE_LABELS: Readonly<Record<HelpLanguage, string>> = {
  en: 'English',
  ru: 'Русский',
  uk: 'Українська',
  de: 'Deutsch',
  es: 'Español',
};

export const HELP_SECTIONS = ['whatItIs', 'why', 'setup', 'usage', 'whatCanGoWrong'] as const;
export type HelpSection = (typeof HELP_SECTIONS)[number];

/** One article's text in one language: every section, in one fixed order. */
export type HelpBody = Readonly<Record<HelpSection | 'title', string>> & { readonly words: readonly string[] };

/** What the page knows of a picture before it is loaded; `moving` has a still beside it. */
export interface HelpPicture {
  readonly width: number;
  readonly height: number;
  readonly moving?: boolean;
}

export interface HelpArticle {
  readonly id: string;
  readonly group: string;
  /** Ids that led to this text before. */
  readonly oldIds: readonly string[];
  readonly pictures: Readonly<Record<string, HelpPicture>>;
  /** True when the language has no text of its own yet and `body` is the English one. */
  readonly fallback: boolean;
  readonly body: HelpBody;
}

/** One thing that goes wrong, for the article that an AI reads too. */
export interface HelpError {
  readonly id: string;
  readonly seen: string;
  readonly means: string;
  readonly check: string;
  readonly do: string;
  readonly askPersonWhen: string;
  readonly article: string;
}

export interface HelpCatalog {
  readonly groups: ReadonlyArray<{ readonly id: string; readonly title: string }>;
  readonly errors: readonly HelpError[];
  readonly articles: readonly HelpArticle[];
}

/** The build checks every article; here it is only told from a file that is something else. */
function catalogOf(read: unknown): HelpCatalog {
  const { groups, errors, articles } = Object(read) as Partial<HelpCatalog>;
  if (![groups, errors, articles].every((list) => Array.isArray(list) && list.length > 0)) { throw new Error('it holds no articles'); }

  return read as HelpCatalog;
}

/** The catalog of one language, or in words why there is none: a help page that is empty says nothing. */
export function readHelp(extensionFolder: string, language: HelpLanguage): HelpCatalog | { readonly problem: string } {
  const file = join(extensionFolder, 'dist', 'help', `${language}.json`);
  try {
    return catalogOf(JSON.parse(readFileSync(file, 'utf8')));
  } catch (error) {
    return { problem: `The text of the help could not be read (${asText(error)}). Install the extension again: its file ${file} is not there or is damaged.` };
  }
}
