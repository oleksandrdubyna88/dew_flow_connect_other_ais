/**
 * Which tmux session a saved command starts (epoch 4 E2, story s2, task t3): a READING of the text the person saved in a creds
 * `terminal` entry. Nothing here runs a command, builds one or sends one anywhere; the result only says what to show.
 *
 * <p>The command is split into words the way a shell splits it for plain words and quotes (no expansion, no substitution) and the
 * first word that is `tmux` starts the reading: its global options, its sub-command (`new`, `new-session`, `attach`,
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
  | { readonly kind: 'named'; readonly name: string };

/** tmux's global options that take a value (`-L socket`, `-S path`, `-f file`, `-c shell-command`, `-T features`). */
const GLOBAL_VALUED: ReadonlySet<string> = new Set(['L', 'S', 'f', 'c', 'T']);

/** The sub-commands that start or attach a session, with the flag that names it and the flags that take a value. */
const NEW_FLAGS = { name: 's', valued: new Set(['c', 'e', 'f', 'F', 'n', 's', 't', 'x', 'y']) };
const ATTACH_FLAGS = { name: 't', valued: new Set(['c', 'f', 't']) };
/** A Map and not an object: a word like `constructor` is no sub-command. */
const SUBCOMMANDS: ReadonlyMap<string, { readonly name: string; readonly valued: ReadonlySet<string> }> = new Map([
  ['new', NEW_FLAGS], ['new-session', NEW_FLAGS], ['attach', ATTACH_FLAGS], ['attach-session', ATTACH_FLAGS], ['a', ATTACH_FLAGS],
]);

/** One word of a shell command: plain characters, quoted pieces and backslash escapes, up to white space outside quotes. An unterminated quote is no piece. */
const WORD = /(?:"(?:[^"\\]|\\.)*"|'[^']*'|\\.|[^\s"'\\])+/gu;

/** A piece of a word that has to be unquoted: a double-quoted piece, a single-quoted piece or a backslash escape. */
const PIECE = /"((?:[^"\\]|\\.)*)"|'([^']*)'|\\(.)/gu;

/** Inside double quotes a backslash escapes only a dollar sign, a backtick, a double quote, a backslash and a newline (which it removes); before any other character it stays. */
const unescapeDouble = (text: string): string => text.replace(/\\([$`"\\\n])/gu, (_escape, kept: string) => (kept === '\n' ? '' : kept));

const unquotePiece = (_piece: string, double: string | undefined, single: string | undefined, escaped: string | undefined): string =>
  (double !== undefined ? unescapeDouble(double) : (single ?? escaped ?? ''));

/** The words of a command: split at white space outside quotes; a quote pair is removed, and a backslash keeps the next character. No expansion of any kind. */
export const wordsOf = (command: string): readonly string[] => (command.match(WORD) ?? []).map((word) => word.replace(PIECE, unquotePiece));

const isTmux = (word: string): boolean => /(?:^|[\\/])tmux(?:\.exe)?$/u.test(word);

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

/** The sub-command of the first tmux in the words, after tmux's own options; `undefined` when there is no tmux or the sub-command starts no session. */
function subcommandOf(words: readonly string[]): Subcommand | undefined {
  const start = words.findIndex(isTmux);
  if (start < 0) {
    return undefined;
  }
  const at = scanFlags(words, start + 1, GLOBAL_VALUED).next;
  const spec = SUBCOMMANDS.get(words[at]);

  return spec === undefined ? undefined : { spec, flagsFrom: at + 1 };
}

const readingOf = (name: string | undefined): TmuxReading => (name === undefined || name === '' ? { kind: 'unnamed' } : { kind: 'named', name });

/** What the saved command says about tmux; see the file's remark. */
export function readTmux(command: string): TmuxReading {
  const words = wordsOf(command);
  const sub = subcommandOf(words);
  if (sub === undefined) {
    return { kind: 'none' };
  }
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
  const words = wordsOf(command);
  const sub = subcommandOf(words);

  return sub === undefined || sub.spec !== NEW_FLAGS ? { kind: 'none' } : startOfNew(words, sub);
}
