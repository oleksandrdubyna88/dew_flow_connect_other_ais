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
  /** It is a tmux command, and the text cannot be read (a quote or a backslash that is not closed, or a stray semicolon): nothing is read from it, and no action is offered. */
  | { readonly kind: 'unreadable' }
  /** It starts or attaches a session of a tmux server of its own (`-L` or `-S`): an attach of creds goes to the default server, so it would be another session. */
  | { readonly kind: 'own-socket' };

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
  /** The word starts with an unquoted `NAME=` and may quote the value: `LANG='C'` is an assignment, `'LANG=C'` is not. */
  readonly assignment: boolean;
}

/** What a saved command is read into: its words, and whether the whole text was read (an unclosed quote, or a backslash that ends the text, is not). */
interface Scanned {
  readonly tokens: readonly Token[];
  readonly complete: boolean;
}

/** Inside double quotes a backslash escapes only a dollar sign, a backtick, a double quote, a backslash and a newline (which it removes); before any other character it stays. */
const unescapeDouble = (text: string): string => text.replace(/\\([$`"\\\n])/gu, (_escape, kept: string) => (kept === '\n' ? '' : kept));

/** A piece of a word that starts at a given place (sticky expressions): a double-quoted piece, a single-quoted piece, a backslash escape, or one plain letter. A quote that never closes, or a backslash that ends the text, matches none. */
interface PieceKind {
  readonly at: RegExp;
  readonly text: (found: RegExpExecArray) => string;
  /** Whether the piece is a quote or an escape (the word is then no operator). */
  readonly quoted: boolean;
}

const PIECES: readonly PieceKind[] = [
  { at: /"((?:[^"\\]|\\[\s\S])*)"/uy, text: (found) => unescapeDouble(found[1]), quoted: true },
  { at: /'([^']*)'/uy, text: (found) => found[1], quoted: true },
  // A backslash and a newline outside quotes are a line continuation: the shell removes both.
  { at: /\\([\s\S])/uy, text: (found) => (found[1] === '\n' ? '' : found[1]), quoted: true },
  { at: /[^\s"'\\]/uy, text: (found) => found[0], quoted: false },
];

/** What a word is made of so far. */
interface Part {
  readonly text: string;
  readonly end: number;
  readonly quoted: boolean;
}

/** The piece of a word that starts at `at`; `undefined` when it is not closed (a quote that never ends, a backslash that ends the text). */
function readPiece(command: string, at: number): Part | undefined {
  for (const kind of PIECES) {
    kind.at.lastIndex = at;
    const found = kind.at.exec(command);
    if (found !== null) {
      return { text: kind.text(found), end: at + found[0].length, quoted: kind.quoted };
    }
  }

  return undefined;
}

const isSpace = (letter: string): boolean => /\s/u.test(letter);

/** An operator that separates two commands, at a given place (sticky): it ends a word with no space before it. The `&` and the `|` of a redirection (`2>&1`, `&>file`, `>|file`) are no operators. */
const OPERATOR = /(?<![<>])(?:&&|\|\||;|\||&(?!>))/uy;

/** The operator that stands at `at`, outside quotes; `undefined` when there is none. */
function operatorAt(command: string, at: number): string | undefined {
  OPERATOR.lastIndex = at;

  return OPERATOR.exec(command)?.[0];
}

/** Whether the word that is being read ends at `at`: at the end of the text, at white space or at an operator. */
const endsWord = (command: string, at: number): boolean => at >= command.length || isSpace(command[at]) || operatorAt(command, at) !== undefined;

const ASSIGNMENT = /^[A-Za-z_][A-Za-z0-9_]*=/u;

/** The text of the pieces of a word up to the first quote or escape. */
function plainHead(parts: readonly Part[]): string {
  const end = parts.findIndex((one) => one.quoted);

  return parts.slice(0, end < 0 ? parts.length : end).map((one) => one.text).join('');
}

/** The word that starts at `from` (no white space and no operator), up to white space or an operator outside quotes; `undefined` when a piece of it is not closed. */
function readWord(command: string, from: number): { readonly token: Token; readonly end: number } | undefined {
  const parts: Part[] = [];
  let at = from;
  while (!endsWord(command, at)) {
    const part = readPiece(command, at);
    if (part === undefined) {
      return undefined;
    }
    parts.push(part);
    at = part.end;
  }

  return { token: { text: parts.map((one) => one.text).join(''), quoted: parts.some((one) => one.quoted), assignment: ASSIGNMENT.test(plainHead(parts)) }, end: at };
}

/** The word that separates two commands: an operator that was written outside quotes. */
const SEPARATORS: ReadonlySet<string> = new Set(['&&', '||', ';', '|', '&']);

const isSeparator = (token: Token): boolean => !token.quoted && SEPARATORS.has(token.text);

/** A newline outside quotes ends a command, as a semicolon does. */
const NEWLINE_TOKEN: Token = { text: ';', quoted: false, assignment: false };

/** The word or the operator that starts at `at` (no white space), with where it ends; `undefined` when a piece of the word is not closed. */
function readToken(command: string, at: number): { readonly token: Token; readonly end: number } | undefined {
  const operator = operatorAt(command, at);

  return operator === undefined ? readWord(command, at) : { token: { text: operator, quoted: false, assignment: false }, end: at + operator.length };
}

/** Where white space, a line continuation or a comment that starts at `at` ends; `undefined` when none does. A continuation at the start of a word is no word (inside a word it joins the halves); an unquoted # at the start of a word is a comment up to the newline. */
function skippedAt(command: string, at: number): number | undefined {
  if (isSpace(command[at])) {
    return at + 1;
  }

  return command[at] === '#' ? commentEnd(command, at) : command.startsWith('\\\n', at) ? at + 2 : undefined;
}

/** Where the comment that starts at `at` ends: at its newline (which is not part of it), or at the end of the text. */
function commentEnd(command: string, at: number): number {
  const newline = command.indexOf('\n', at);

  return newline < 0 ? command.length : newline;
}

/** What the reading found at `at`: a word, an operator (or white space, with no token) and where it ends; `undefined` when a piece of a word is not closed. */
function stepAt(command: string, at: number): { readonly token: Token | undefined; readonly end: number } | undefined {
  if (command[at] === '\n') {
    return { token: NEWLINE_TOKEN, end: at + 1 };
  }
  const skipped = skippedAt(command, at);

  return skipped === undefined ? readToken(command, at) : { token: undefined, end: skipped };
}

/** The words of a command: split at white space and at operators outside quotes (an operator is a word of its own, a newline is a ';' word); a quote pair is removed, and a backslash keeps the next character. No expansion of any kind. The reading stops at a piece that is not closed. A trailing ';' (a newline at the end of the text) is no word. */
function scan(command: string): Scanned {
  const tokens: Token[] = [];
  let at = 0;
  while (at < command.length) {
    const step = stepAt(command, at);
    if (step === undefined) {
      return { tokens: withoutTrailingSemicolons(tokens), complete: false };
    }
    if (!pushed(tokens, step.token)) {
      return { tokens: withoutTrailingSemicolons(tokens), complete: false };
    }
    at = step.end;
  }

  return { tokens: withoutTrailingSemicolons(tokens), complete: true };
}

/** Adds the token of a step (none for white space); `false` for a stray ';', which ends the reading. */
function pushed(tokens: Token[], token: Token | undefined): boolean {
  if (token === undefined) {
    return true;
  }
  if (isStraySemicolon(token, tokens)) {
    return false;
  }
  tokens.push(token);

  return true;
}

/** A ';' that was written (not a newline, not quoted). */
const isWrittenSemicolon = (token: Token): boolean => token !== NEWLINE_TOKEN && !token.quoted && token.text === ';';

/** No command stands before: the start of the text, or right after a separator. */
const afterNoCommand = (before: readonly Token[]): boolean => before.length === 0 || isSeparator(before[before.length - 1]);

/** A written ';' with no command before it: at the start, or right after another separator (`claude;;`, `a && ;`). Bash refuses such text as a syntax error and runs nothing, so it is not read. */
const isStraySemicolon = (token: Token, before: readonly Token[]): boolean => isWrittenSemicolon(token) && afterNoCommand(before);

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

/**
 * Where a word stands before its command: not at the start of a command ('no'); at the start, where an assignment is a prefix ('any': the beginning,
 * after a separator, after `env` or an assignment); or after `exec` or `command`, where an assignment-shaped word is the command itself
 * (`exec LANG=C tmux` runs a program named `LANG=C`, and Bash ends with 127); or after `env` ('afterEnv'), where an assignment is a prefix but
 * `exec` and `command` are programs that `env` looks for, not the shell's builtins (`env exec tmux` fails before tmux).
 */
type Start = 'no' | 'any' | 'noAssignments' | 'afterEnv';

const SHELL_WRAPPERS: readonly string[] = ['exec', 'command', 'env'];

/** `exec`, `command` or `env`, unquoted; after `env` only `env` again, because `env` runs programs, not builtins. */
const isWrapperWord = (token: Token, start: Start): boolean => !token.quoted && (start === 'afterEnv' ? token.text === 'env' : SHELL_WRAPPERS.includes(token.text));

const takesAssignments = (start: Start): boolean => start === 'any' || start === 'afterEnv';

/** A word before the command that does not change which command it is: a variable assignment (`FOO=1`) where one is a prefix, `exec`, `command` or `env` (then its assignments, then the command). */
const isWrapper = (token: Token, start: Start): boolean => isWrapperWord(token, start) || (takesAssignments(start) && token.assignment);

/** Where the word after a wrapper stands. */
const startAfter = (wrapper: Token, start: Start): Start =>
  !isWrapperWord(wrapper, start) ? start : wrapper.text === 'env' ? 'afterEnv' : 'noAssignments';

/** What a word is, by where it stands: a separator of commands, a wrapper before a command, the command itself, or an argument of it. */
type WordRole = 'separator' | 'wrapper' | 'command' | 'argument';

function roleOf(token: Token, start: Start): WordRole {
  if (isSeparator(token)) {
    return 'separator';
  }

  return start === 'no' ? 'argument' : isWrapper(token, start) ? 'wrapper' : 'command';
}

/** Where the word after this one stands. */
function nextStart(role: WordRole, token: Token, start: Start): Start {
  if (role === 'separator') {
    return 'any';
  }

  return role === 'wrapper' ? startAfter(token, start) : 'no';
}

/** The places of the words that are commands: a command starts at the beginning, or after a separator (&&, ||, ;, |, &, a newline), and after the wrappers. */
function commandPlaces(tokens: readonly Token[]): readonly number[] {
  const places: number[] = [];
  let start: Start = 'any';
  for (const [at, token] of tokens.entries()) {
    const role = roleOf(token, start);
    if (role === 'command') {
      places.push(at);
    }
    start = nextStart(role, token, start);
  }

  return places;
}

/** Where the first command of the words that is tmux is, or -1. `tmux` as an ARGUMENT (`echo tmux new`) is no command. */
const tmuxCommandAt = (tokens: readonly Token[]): number => commandPlaces(tokens).find((at) => isTmux(tokens[at].text)) ?? -1;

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
    for (const flag of cluster.flags) {
      flags.push(flag);
    }
    at += cluster.used;
  }

  return { flags, next: at };
}

interface Subcommand {
  readonly spec: { readonly name: string; readonly valued: ReadonlySet<string> };
  /** Where the flags of the sub-command start. */
  readonly flagsFrom: number;
  /** Whether tmux's own options name a socket (`-L name`, `-S path`). */
  readonly ownSocket: boolean;
}

/** The sub-command of the first tmux COMMAND of the words, after tmux's own options; `undefined` when there is no tmux command or the sub-command starts no session. */
function subcommandOf(tokens: readonly Token[]): Subcommand | undefined {
  const start = tmuxCommandAt(tokens);
  if (start < 0) {
    return undefined;
  }
  const words = tokens.map((token) => token.text);
  const global = scanFlags(words, start + 1, GLOBAL_VALUED);
  const spec = SUBCOMMANDS.get(words[global.next]);

  return spec === undefined ? undefined : { spec, flagsFrom: global.next + 1, ownSocket: global.flags.some(([flag]) => flag === 'L' || flag === 'S') };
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

  return sub.ownSocket ? { kind: 'own-socket' } : nameOf(scanned.tokens, sub);
}

/** The session that the sub-command names. */
function nameOf(tokens: readonly Token[], sub: Subcommand): TmuxReading {
  const words = tokens.map((token) => token.text);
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
