/**
 * Which tmux session a saved command starts (epoch 4 E2, story s2, task t3): a READING of the text the person saved in a creds
 * `terminal` entry. Nothing here runs a command, builds one or sends one anywhere; the result only says what to show.
 *
 * <p>The command is split into words the way a shell splits it for plain words and quotes (no expansion, no substitution; a backslash and a newline are a line continuation). A text that is not
 * read to its end (a quote that never closes, a backslash that ends the text) is not guessed from: it is `unreadable` as a tmux command and `other` as a start. The first word that is the
 * `tmux` COMMAND (at the start, after `&&`, `||`, `;`, `|`, `&` or a newline, and after `FOO=1`, `exec`, `command` or `env`; `echo tmux new` is no tmux command) starts the reading: its global options, its sub-command (`new`, `new-session`, `attach`,
 * `attach-session`, `a`) and its flags are read the way tmux's own option parser reads them, up to the first word that is not a
 * flag or the value of one (after that comes the shell command of the window).</p>
 *
 * <p>No import, so the tree and the tests read it freely.</p>
 */

/** What a saved command says about tmux. */
export type TmuxReading =
  /** The command does not start or attach a tmux session (no tmux, or `tmux ls`, `tmux kill-session` and so on). */
  | { readonly kind: 'none' }
  /** It starts or attaches a tmux session and names none (`tmux attach` takes the most recent one). */
  | { readonly kind: 'unnamed' }
  /** It starts or attaches the tmux session called `name`, as the command wrote it. */
  | { readonly kind: 'named'; readonly name: string }
  /** It is a tmux command, and the text has a quote or a backslash that is not closed: nothing is read from it, and no action is offered. */
  | { readonly kind: 'unreadable' };

/** tmux's global options that take a value (`-L socket`, `-S path`, `-f file`, `-c shell-command`, `-T features`). */
const GLOBAL_VALUED: ReadonlySet<string> = new Set(['L', 'S', 'f', 'c', 'T']);

/** The sub-commands that start or attach a session, with the flag that names it and the flags that take a value. */
const NEW_FLAGS = { name: 's', valued: new Set(['c', 'e', 'f', 'F', 'n', 's', 't', 'x', 'y']) };
const ATTACH_FLAGS = { name: 't', valued: new Set(['c', 'f', 't']) };
/** A Map and not an object: a word like `constructor` is no sub-command. */
const SUBCOMMANDS: ReadonlyMap<string, { readonly name: string; readonly valued: ReadonlySet<string> }> = new Map([
  ['new', NEW_FLAGS], ['new-session', NEW_FLAGS], ['attach', ATTACH_FLAGS], ['attach-session', ATTACH_FLAGS], ['a', ATTACH_FLAGS],
]);

/** One word of a shell command, as it was written: its text with the quotes and escapes taken out, and whether any quote or escape was in it (a quoted '&&' is a word, not an operator). */
interface Token {
  readonly text: string;
  readonly quoted: boolean;
}

/** What a saved command is read into: its words, and whether the whole text was read (an unclosed quote, or a backslash that ends the text, is not). */
interface Scanned {
  readonly tokens: readonly Token[];
  readonly complete: boolean;
}

/** Inside double quotes a backslash escapes only a dollar sign, a backtick, a double quote, a backslash and a newline (which it removes); before any other character it stays. */
const DOUBLE_ESCAPES = new Set(['$', '`', '"', '\\', '\n']);

/** The text of a double-quoted piece that starts after the opening quote at `from`, and where it ends (after the closing quote); `undefined` when the quote is never closed. */
function readDouble(command: string, from: number): { readonly text: string; readonly end: number } | undefined {
  let text = '';
  for (let at = from; at < command.length; at += 1) {
    const letter = command[at];
    if (letter === '"') {
      return { text, end: at + 1 };
    }
    if (letter === '\\' && DOUBLE_ESCAPES.has(command[at + 1])) {
      text += command[at + 1] === '\n' ? '' : command[at + 1];
      at += 1;
    } else {
      text += letter;
    }
  }

  return undefined;
}

/** The text of a single-quoted piece (everything up to the next single quote, no escape), and where it ends; `undefined` when the quote is never closed. */
function readSingle(command: string, from: number): { readonly text: string; readonly end: number } | undefined {
  const close = command.indexOf("'", from);

  return close < 0 ? undefined : { text: command.slice(from, close), end: close + 1 };
}

/** Where a word that has an open piece goes on. */
interface Part {
  readonly text: string;
  readonly end: number;
  readonly quoted: boolean;
}

/** The piece of a word that starts at `at`: a quoted piece, a backslash escape or one plain letter; `undefined` when it is not closed (a quote that never ends, a backslash that ends the text). */
function readPiece(command: string, at: number): Part | undefined {
  const letter = command[at];
  if (letter === '"' || letter === "'") {
    const read = letter === '"' ? readDouble(command, at + 1) : readSingle(command, at + 1);

    return read === undefined ? undefined : { ...read, quoted: true };
  }
  if (letter !== '\\') {
    return { text: letter, end: at + 1, quoted: false };
  }
  const escaped = command[at + 1];

  // A backslash and a newline outside quotes are a line continuation: the shell removes both.
  return escaped === undefined ? undefined : { text: escaped === '\n' ? '' : escaped, end: at + 2, quoted: true };
}

/** The word that starts at `from` (a letter that is not white space), up to white space outside quotes; `undefined` when a piece of it is not closed. */
function readWord(command: string, from: number): { readonly token: Token; readonly end: number } | undefined {
  let text = '';
  let quoted = false;
  let at = from;
  while (at < command.length && !/\s/u.test(command[at])) {
    const part = readPiece(command, at);
    if (part === undefined) {
      return undefined;
    }
    text += part.text;
    quoted = quoted || part.quoted;
    at = part.end;
  }

  return { token: { text, quoted }, end: at };
}

/** The word that separates two commands: an operator that was written outside quotes. */
const SEPARATORS: ReadonlySet<string> = new Set(['&&', '||', ';', '|', '&']);

const isSeparator = (token: Token): boolean => !token.quoted && SEPARATORS.has(token.text);

/** A newline outside quotes ends a command, as a semicolon does. */
const NEWLINE_TOKEN: Token = { text: ';', quoted: false };

/** The words of a command: split at white space outside quotes (a newline is a ';' word); a quote pair is removed, and a backslash keeps the next character. No expansion of any kind. The reading stops at a piece that is not closed. A trailing ';' (a newline at the end of the text) is no word. */
function scan(command: string): Scanned {
  const tokens: Token[] = [];
  let at = 0;
  while (at < command.length) {
    if (command[at] === '\n') {
      tokens.push(NEWLINE_TOKEN);
      at += 1;
    } else if (/\s/u.test(command[at])) {
      at += 1;
    } else {
      const word = readWord(command, at);
      if (word === undefined) {
        return { tokens: withoutTrailingSemicolons(tokens), complete: false };
      }
      tokens.push(word.token);
      at = word.end;
    }
  }

  return { tokens: withoutTrailingSemicolons(tokens), complete: true };
}

function withoutTrailingSemicolons(tokens: readonly Token[]): readonly Token[] {
  let end = tokens.length;
  while (end > 0 && !tokens[end - 1].quoted && tokens[end - 1].text === ';') {
    end -= 1;
  }

  return tokens.slice(0, end);
}

/** The words of a command, or `undefined` when the text is not read to its end (an unclosed quote or a trailing backslash): such a text has no words, and nothing is guessed from the part that was read. */
export function wordsOf(command: string): readonly string[] | undefined {
  const scanned = scan(command);

  return scanned.complete ? scanned.tokens.map((token) => token.text) : undefined;
}

const isTmux = (word: string): boolean => /(?:^|[\\/])tmux(?:\.exe)?$/u.test(word);

/** A word before the command that does not change which command it is: a variable assignment (`FOO=1`), `exec`, `command` or `env` (then its assignments, then the command). */
const isWrapper = (token: Token): boolean => !token.quoted && (/^[A-Za-z_][A-Za-z0-9_]*=/u.test(token.text) || ['exec', 'command', 'env'].includes(token.text));

/** Where the first command of the words that is tmux is: a command starts at the beginning, or after a separator (&&, ||, ;, |, &, a newline), and after the wrappers. `tmux` as an ARGUMENT (`echo tmux new`) is no command. */
function tmuxCommandAt(tokens: readonly Token[]): number {
  let atStart = true;
  for (const [at, token] of tokens.entries()) {
    if (isSeparator(token)) {
      atStart = true;
    } else if (atStart && !isWrapper(token)) {
      if (isTmux(token.text)) {
        return at;
      }
      atStart = false;
    }
  }

  return -1;
}

const isFlagWord = (word: string | undefined): word is string => word !== undefined && /^-[A-Za-z]+/u.test(word);

/** A flag with its value (`undefined` for a flag that takes none). */
type Flag = readonly [string, string | undefined];

/**
 * The flags of ONE word, read as getopt reads a cluster (`-As name`, `-sname`, `-uv`): the flags before the first one that takes a value take none,
 * that one takes the rest of the word or else the next word. `used` is how many words it took.
 */
function readCluster(words: readonly string[], at: number, valued: ReadonlySet<string>): { readonly flags: readonly Flag[]; readonly used: number } {
  const letters = [...words[at].slice(1)];
  const first = letters.findIndex((letter) => valued.has(letter));
  if (first < 0) {
    return { flags: letters.map((letter) => [letter, undefined]), used: 1 };
  }
  const rest = letters.slice(first + 1).join('');
  const value = rest !== '' ? rest : words[at + 1];
  const before: readonly Flag[] = letters.slice(0, first).map((letter) => [letter, undefined]);

  return { flags: [...before, [letters[first], value]], used: rest !== '' ? 1 : 2 };
}

/** The flags from word `from` on, up to the first word that is not a flag or the value of one; `next` is where that word is. */
function scanFlags(words: readonly string[], from: number, valued: ReadonlySet<string>): { readonly flags: readonly Flag[]; readonly next: number } {
  const flags: Flag[] = [];
  let at = from;
  while (isFlagWord(words[at])) {
    const cluster = readCluster(words, at, valued);
    flags.push(...cluster.flags);
    at += cluster.used;
  }

  return { flags, next: at };
}

interface Subcommand {
  readonly spec: { readonly name: string; readonly valued: ReadonlySet<string> };
  /** Where the flags of the sub-command start. */
  readonly flagsFrom: number;
}

/** The sub-command of the first tmux COMMAND of the words, after tmux's own options; `undefined` when there is no tmux command or the sub-command starts no session. */
function subcommandOf(tokens: readonly Token[]): Subcommand | undefined {
  const start = tmuxCommandAt(tokens);
  if (start < 0) {
    return undefined;
  }
  const words = tokens.map((token) => token.text);
  const at = scanFlags(words, start + 1, GLOBAL_VALUED).next;
  const spec = SUBCOMMANDS.get(words[at]);

  return spec === undefined ? undefined : { spec, flagsFrom: at + 1 };
}

const readingOf = (name: string | undefined): TmuxReading => (name === undefined || name === '' ? { kind: 'unnamed' } : { kind: 'named', name });

/** What the saved command says about tmux; see the file's remark. */
export function readTmux(command: string): TmuxReading {
  const scanned = scan(command);
  const sub = subcommandOf(scanned.tokens);
  if (sub === undefined) {
    return { kind: 'none' };
  }
  if (!scanned.complete) {
    return { kind: 'unreadable' };
  }
  const words = scanned.tokens.map((token) => token.text);
  const named = scanFlags(words, sub.flagsFrom, sub.spec.valued).flags.filter(([flag]) => flag === sub.spec.name);

  return readingOf(named.at(-1)?.[1]);
}

/**
 * What the saved command starts in a NEW tmux session, as the fields of creds' `start` request (creds plan section 16): `claude` with the id it resumes and the folder it starts in,
 * `none` when nothing is started (an attach, or a session with no program), or `other` when the command runs anything else. The command is only READ: no word of it is sent, and a
 * word that is not exactly `claude` or `--resume <id>` makes it `other`. The folder is the text of `-c` as it stands; its alphabet is judged where it is sent.
 */
export type SavedStart =
  | { readonly kind: 'claude'; readonly resume?: string; readonly folder?: string }
  | { readonly kind: 'none' }
  | { readonly kind: 'other' };

const RESUME_ID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/iu;

/** The words after the flags of `new-session`, without a leading `--`. */
const programWords = (words: readonly string[], from: number): readonly string[] => (words[from] === '--' ? words.slice(from + 1) : words.slice(from));

const isClaudeAlone = (program: readonly string[]): boolean => program.length === 1 && program[0] === 'claude';

const isClaudeResume = (program: readonly string[]): boolean => program.length === 3 && program[0] === 'claude' && program[1] === '--resume' && RESUME_ID.test(program[2]);

/** `claude` alone, or `claude --resume <id>`: the id in lower case. `undefined` when the words are anything else. */
function claudeOf(program: readonly string[]): { readonly resume?: string } | undefined {
  if (isClaudeAlone(program)) {
    return {};
  }

  return isClaudeResume(program) ? { resume: program[2].toLowerCase() } : undefined;
}

/** The folder of the last `-c` of the flags, as a field that is there only when the flag is. */
function folderField(flags: readonly Flag[]): { readonly folder?: string } {
  const folder = flags.filter(([flag]) => flag === 'c').at(-1)?.[1];

  return folder === undefined ? {} : { folder };
}

/** What `new-session` with its flags and the words after them starts. */
function startOfNew(words: readonly string[], sub: Subcommand): SavedStart {
  const scanned = scanFlags(words, sub.flagsFrom, sub.spec.valued);
  const program = programWords(words, scanned.next);
  const claude = claudeOf(program);
  if (program.length === 0) {
    return { kind: 'none' };
  }

  return claude === undefined ? { kind: 'other' } : { kind: 'claude', ...claude, ...folderField(scanned.flags) };
}

/** What the saved command starts; see {@link SavedStart}. */
export function readSavedStart(command: string): SavedStart {
  const scanned = scan(command);
  const sub = subcommandOf(scanned.tokens);
  if (sub === undefined) {
    return { kind: 'none' };
  }

  // A text that was not read to its end is not guessed from: it starts "other", which sends no start at all.
  return !scanned.complete ? { kind: 'other' } : sub.spec === NEW_FLAGS ? startOfNew(scanned.tokens.map((token) => token.text), sub) : { kind: 'none' };
}
