import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import test from 'node:test';
import {
  
  ACCOUNTS_SCRIPT
  ,
} from '../remoteAccountsScript';

// ───────────────── A2-T25: the script keeps its own rules ─────────────────

const CALL = '{ </dev/null 2>/dev/null coai_accounts "$@"; printf \'COAI-ACCOUNTS-END\\n\'; }';
const count = (text: string, needle: string): number => text.split(needle).length - 1;
const matches = (text: string, pattern: RegExp): number => (text.match(pattern) ?? []).length;
const linesOf = (text: string): readonly string[] => text.split('\n');

/** The eight lines of `coai_manager`: its function body, from its first line to its closing one. */
const managerLines = (text: string): readonly string[] => {
  const lines = linesOf(text);
  const from = lines.indexOf('  coai_manager() {');
  const to = lines.indexOf('  }', from);

  return from < 0 || to < 0 ? [] : lines.slice(from + 1, to);
};

/** Each rule is a name and a test that is true when the text BREAKS it. */
type Rule = readonly [string, (text: string) => boolean];

const SHAPE_RULES: readonly Rule[] = [
  ['the first line is coai_accounts() {', (t) => linesOf(t)[0] !== 'coai_accounts() {'],
  ['the last line is the one brace group', (t) => linesOf(t).at(-2) !== CALL],
  ['the call stands in no other line', (t) => count(t, 'coai_accounts "$@"') !== 1 || count(t, 'COAI-ACCOUNTS-END') !== 1],
  ['every other line is empty, } or starts with two spaces', (t) => {
    const inner = linesOf(t).slice(1, -2);

    // The one exception is the line that closes the quote of `nl='` (a literal line feed), and it follows that line.
    return inner.some((line, index) => line !== '' && line !== '}' && !line.startsWith('  ') && !(line === '\'' && inner[index - 1] === '  nl=\''));
  }],
  ['the text ends with a line end and holds no CR and no character over 127', (t) => !t.endsWith('\n') || t.includes('\r') || /[^\n\u0020-\u007e]/u.test(t)],
];

const NO_WRITE_RULES: readonly Rule[] = [
  ['no here-document', (t) => t.includes('<<')],
  ['no backtick', (t) => t.includes('`')],
  ['no eval and no trap', (t) => /\b(eval|trap)\b/u.test(t)],
  ['no line that starts with ~', (t) => linesOf(t).some((line) => line.trimStart().startsWith('~'))],
  ['every > is the start of >/dev/null', (t) => /(?<![0-9])>(?!\/dev\/null)/u.test(t.replaceAll('2>/dev/null', ''))],
  ['no & that is not &&', (t) => t.replaceAll('&&', '').includes('&')],
  ['one cd, and it is cd /', (t) => matches(t, /\bcd /gu) !== 1 || !t.includes('  cd / || ')],
  ['one export, and it is export PATH', (t) => matches(t, /\bexport\b/gu) !== 1 || !t.includes('  export PATH\n')],
  ['one TZ=, on the usage line', (t) => count(t, 'TZ=') !== 1 || !t.includes('TZ=UTC timeout -k 1 8 claude -p "/usage"')],
  ['every LC_ALL=C stands before grep or sed, or before timeout and then sed or grep', (t) => matches(t, /LC_ALL=C/gu) !== matches(t, /LC_ALL=C (?:grep|sed|timeout -k 1 \d+ (?:sed|grep))\b/gu)],
  ['no sudo, install, upgrade or add as a word', (t) => /\b(sudo|install|upgrade|add)\b/u.test(t)],
  ['the package managers stand only in the eight lines of coai_manager', (t) => {
    const named = linesOf(t).filter((line) => /\b(?:apt-get|dnf|yum|apk)\b/u.test(line));
    const tests = managerLines(t).filter((line) => /^ {4}(?:if|elif) \[ -x \/(?:usr\/bin|sbin)\/(?:apt-get|dnf|yum|apk) \]; then$/u.test(line));
    const prints = managerLines(t).filter((line) => /^ {6}printf '(?:apt-get|dnf|yum|apk)'$/u.test(line));

    return named.length !== 8 || tests.length !== 4 || prints.length !== 4;
  }],
];

const COMMAND_LINES = [
  'timeout -k 1 3 claude auth status --json',
  'timeout -k 1 2 claude --version',
  'TZ=UTC timeout -k 1 8 claude -p "/usage" --output-format json --no-session-persistence --strict-mcp-config --setting-sources ""',
  'timeout -k 1 2 agy --version',
  'timeout -k 1 4 agy -p /quota --output-format json',
  'timeout -k 1 4 codex app-server',
] as const;

const VENDOR_RULES: readonly Rule[] = [
  ['the six vendor command lines are there, each once, word for word', (t) => COMMAND_LINES.some((line) => count(t, line) !== 1)],
  ['claude follows timeout -k 1 <n> three times, agy twice and codex once', (t) => matches(t, /timeout -k 1 \d+ claude /gu) !== 3 || matches(t, /timeout -k 1 \d+ agy /gu) !== 2 || matches(t, /timeout -k 1 \d+ codex /gu) !== 1],
  ['no command is claude, agy or codex at the start of a line', (t) => linesOf(t).some((line) => /^\s*(?:claude|agy|codex)\s/u.test(line))],
  ['the only codex in a command is codex app-server (and coai_vendor codex)', (t) => /codex/u.test(t.replaceAll('timeout -k 1 4 codex app-server', '').replaceAll('coai_vendor codex', '').replaceAll(/COAI-(?:VENDOR|USAGE) codex/gu, '').replaceAll('.codex', '').replaceAll('coai_codex', '').replaceAll('jq_codex', ''))],
  ['no credential file of Claude or agy is named; cli.log once, as the log whose tail is searched', (t) => ['.credentials.json', '.claude.json'].some((name) => t.includes(name))
    || count(t, 'cli.log') !== 1 || !t.includes('logf=$HOME/.gemini/antigravity-cli/cli.log') || !t.includes('tail -c 1048576 "$logf"')],
  ['auth.json (in the two places Codex is found) and the agy token are named as the argument of coai_sign_in', (t) => count(t, 'auth.json') !== 2 || count(t, 'antigravity-oauth-token') !== 1
    || !t.includes('coai_sign_in "$HOME/.codex/auth.json"') || !t.includes('coai_sign_in "$HOME/.gemini/antigravity-cli/antigravity-oauth-token"')],
  ['no jq program holds a word that prints a whole value, a key list or the environment', (t) => /\b(?:tojson|to_entries|input_filename|debug|keys)\b|(?<!\/)\benv\b|@json|@text|\$ENV/u.test(t)],
];

const JQ_RULES: readonly Rule[] = [
  ['no jq program uses a regular expression, so a jq built without one still gives the quota', (t) => /\b(?:test|match|capture|scan|splits|sub|gsub)\(/u.test(t)],
];

const COMPANION_RULES: readonly Rule[] = [
  ['</dev/null 2>/dev/null is there once', (t) => count(t, '</dev/null 2>/dev/null') !== 1],
  ['|| return 0 is there seventeen times', (t) => count(t, '|| return 0') !== 17],
  ['the first set is set -f, and there is no set +f: nothing is globbed any more', (t) => {
    const lines = linesOf(t);
    const first = lines.find((line) => /^\s*set /u.test(line));

    return first?.trim() !== 'set -f' || lines.some((line) => line.trim() === 'set +f');
  }],
];

const RULES: readonly Rule[] = [...SHAPE_RULES, ...NO_WRITE_RULES, ...VENDOR_RULES, ...JQ_RULES, ...COMPANION_RULES];
const broken = (text: string): readonly string[] => RULES.filter(([, rule]) => rule(text)).map(([name]) => name);

test('A2-T25: the script keeps its own rules', () => {
  assert.deepEqual(broken(ACCOUNTS_SCRIPT), []);
});
