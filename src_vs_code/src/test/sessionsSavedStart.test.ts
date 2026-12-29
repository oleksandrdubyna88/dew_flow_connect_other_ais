import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { readSavedStart, readTmux, wordsOf, type SavedStart } from '../sessionsTmux';

/**
 * What a saved command starts (creds plan section 16, epoch 4 E2): the saved text is READ into the structured fields of creds' `start` request, and never sent as a command line.
 * A new tmux session may start Claude Code, with an id to resume and a folder to start in; anything else the command says is "other" and starts nothing.
 */

const ID = '123e4567-e89b-12d3-a456-426614174000';

test('a saved command that starts claude is read into the program, the folder and the id; the id is lower case', () => {
  const table: ReadonlyArray<readonly [string, SavedStart]> = [
    ['tmux new-session -A -s work claude', { kind: 'claude' }],
    [`tmux new-session -A -s work claude --resume ${ID}`, { kind: 'claude', resume: ID }],
    [`tmux new-session -A -s work claude --resume ${ID.toUpperCase()}`, { kind: 'claude', resume: ID }],
    ["tmux new-session -A -s work -c '/home/dev/my project' -- claude", { kind: 'claude', folder: '/home/dev/my project' }],
    [`tmux new -As work -c/srv/app -- claude --resume ${ID}`, { kind: 'claude', folder: '/srv/app', resume: ID }],
    ['tmux new-session -A -s work -c "/srv/app" claude', { kind: 'claude', folder: '/srv/app' }],
  ];
  for (const [command, expected] of table) {
    assert.deepEqual(readSavedStart(command), expected, command);
  }
});

test('a saved command that attaches, or names no program, starts nothing', () => {
  for (const command of ['tmux attach -t work', 'tmux new -As claude-1', 'tmux new-session -s work -c /srv/app', '', 'ls -la']) {
    assert.deepEqual(readSavedStart(command), { kind: 'none' }, command);
  }
});

test('a saved command with any other program, or any other word after claude, is "other": nothing of it is sent', () => {
  const others = [
    'tmux new-session -A -s work bash',
    'tmux new-session -A -s work claude --dangerously-skip-permissions',
    'tmux new-session -A -s work claude --resume',
    `tmux new-session -A -s work claude --resume ${ID} extra`,
    'tmux new-session -A -s work claude --resume not-an-id',
    'tmux new-session -A -s work -- claude; rm -rf /',
    'tmux new-session -A -s work /usr/bin/claude',
    'tmux new-session -A -s work claude && echo hi',
  ];
  for (const command of others) {
    assert.deepEqual(readSavedStart(command), { kind: 'other' }, command);
  }
});

test('a folder is carried as the saved text says it, with no quoting added and none taken away from what the text says; its alphabet is judged by the contract, not here', () => {
  assert.deepEqual(readSavedStart("tmux new-session -A -s work -c '/tmp/a b;c' -- claude"), { kind: 'claude', folder: '/tmp/a b;c' });
});

test('backslashes: inside double quotes only \\$ \\` \\" \\\\ and a newline are escapes, so \\q stays \\q and the folder is not another folder; outside quotes a backslash keeps the next character', () => {
  const folderOf = (command: string): string | undefined => {
    const start = readSavedStart(command);

    return start.kind === 'claude' ? start.folder : undefined;
  };

  const BS = '\\';
  const at = (folder: string): string | undefined => folderOf(`tmux new-session -A -s work -c ${folder} claude`);

  assert.equal(at(`"/srv/a${BS}q"`), `/srv/a${BS}q`, 'a double-quoted backslash-q keeps its backslash: the shell passes it on');
  assert.equal(at(`"/srv/a${BS}${BS}q"`), `/srv/a${BS}q`, 'a double-quoted pair of backslashes is one backslash');
  assert.equal(at(`"/srv/a${BS}"q"`), '/srv/a"q', 'a double-quoted backslash-quote is a quote');
  assert.equal(at(`"/srv/a${BS}$q"`), '/srv/a$q', 'a double-quoted backslash-dollar is a dollar sign');
  assert.equal(at(`/srv/a${BS}q`), '/srv/aq', 'the control: an unquoted backslash keeps the next character');
  assert.equal(at(`'/srv/a${BS}q'`), `/srv/a${BS}q`, 'the control: single quotes keep everything');
});

// ── SESSIONS-9, 10 and 11: the reading of the saved text is complete, or it answers "other" ────────────────────────────────────────────────────────────────

const BACKSLASH = '\\';
const NEWLINE = '\n';
const folderIn = (command: string): string | undefined => {
  const start = readSavedStart(command);

  return start.kind === 'claude' ? start.folder : undefined;
};

test('SESSIONS-9: a backslash and a newline inside double quotes are removed, as the shell removes them, so the folder is one folder; \\q stays \\q', () => {
  const at = (folder: string): string | undefined => folderIn(`tmux new-session -A -s work -c ${folder} claude`);

  assert.equal(at(`"/srv/a${BACKSLASH}${NEWLINE}b"`), '/srv/ab');
  assert.equal(at(`"/srv/a${BACKSLASH}q"`), `/srv/a${BACKSLASH}q`, 'the control: a double-quoted backslash-q keeps its backslash');
  assert.equal(at(`/srv/a${BACKSLASH}${NEWLINE}b`), '/srv/ab', 'outside quotes a backslash and a newline are a line continuation, which the shell removes too');
  assert.deepEqual(readTmux(`tmux new -s "wo${BACKSLASH}${NEWLINE}rk" claude`), { kind: 'named', name: 'work' });
  assert.deepEqual(wordsOf(`a "b${BACKSLASH}${NEWLINE}c"`), ['a', 'bc']);
});

test('SESSIONS-10: syntax that the reader does not consume to its end (an unclosed quote, a trailing backslash) is not read: no Claude start is guessed from the words before it, and the tmux reading says so', () => {
  for (const command of ['tmux new -s work "claude', "tmux new -s work 'claude", `tmux new -s work claude${BACKSLASH}`, 'tmux new -s work -c "/srv/app claude']) {
    assert.deepEqual(readSavedStart(command), { kind: 'other' }, command);
    assert.deepEqual(readTmux(command), { kind: 'unreadable' }, command);
  }
  assert.equal(wordsOf('tmux new -s work "claude'), undefined, 'the words of an unclosed quote are not a list of words');
  assert.deepEqual(readSavedStart('tmux new -s work "claude"'), { kind: 'claude' }, 'the control: the same words with the quote closed');
  assert.deepEqual(readTmux('echo "no tmux in this one'), { kind: 'none' }, 'broken text that does not start tmux is not a tmux session either');
  assert.deepEqual(readSavedStart('tmux attach -t work "x'), { kind: 'other' });
});

test('SESSIONS-11: tmux is a command, not the argument of another command: "echo tmux new -s work claude" is no session and starts nothing; the supported ways to reach tmux still are', () => {
  for (const command of ['echo tmux new -s work claude', "echo '&&' tmux new -s work claude", 'echo hi; echo tmux new -s work claude', 'printf %s tmux new -s work claude', 'ls tmux attach -t work']) {
    assert.deepEqual(readTmux(command), { kind: 'none' }, command);
    assert.deepEqual(readSavedStart(command), { kind: 'none' }, command);
  }
  const named = (name: string) => ({ kind: 'named', name });
  const reached: readonly (readonly [string, unknown])[] = [
    ['cd work && tmux new -s work claude', named('work')],
    ['cd work || tmux new -s work claude', named('work')],
    ['cd work ; tmux new -s work claude', named('work')],
    [`cd work${NEWLINE}tmux new -s work claude`, named('work')],
    ['FOO=1 tmux new -s work claude', named('work')],
    ['exec tmux new -s work claude', named('work')],
    ['env TERM=xterm tmux new -s work claude', named('work')],
    ['/usr/bin/tmux new -s work claude', named('work')],
    [`tmux new -s work claude${NEWLINE}`, named('work')],
  ];
  for (const [command, reading] of reached) {
    assert.deepEqual(readTmux(command), reading, command);
  }
  assert.deepEqual(readSavedStart('cd work && tmux new -s work claude'), { kind: 'claude' });
  assert.deepEqual(readSavedStart(`tmux new -s work claude${NEWLINE}`), { kind: 'claude' }, 'a newline at the end of the text is not another command');
  assert.deepEqual(readSavedStart(`tmux new -s work claude${NEWLINE}rm -rf x`), { kind: 'other' }, 'a second command line is not part of the first');
});

test('an operator outside quotes ends a word with no space around it, as a shell reads it: the tmux command after it is found, and the session name does not swallow it', () => {
  const claude = { kind: 'claude' };
  const work = { kind: 'named', name: 'work' };
  for (const command of ['cd /srv; tmux new -s work claude', 'cd /srv;tmux new -s work claude', 'cd /srv&&tmux new -s work claude', 'tmux new -s work claude;']) {
    assert.deepEqual([readTmux(command), readSavedStart(command)], [work, claude], command);
  }
  assert.deepEqual(readTmux('tmux attach -t work||tmux new -s work claude'), work, 'the name ends at the operator');
});

test('an operator that is quoted, escaped or a part of a redirection is no operator', () => {
  for (const command of ["tmux new -s 'a;b' claude", String.raw`tmux new -s a\;b claude`]) {
    assert.deepEqual(readTmux(command), { kind: 'named', name: 'a;b' }, command);
  }
  // "echo" writes these words: a redirection must not make the word after its "&" a command.
  for (const command of ['echo 2>&tmux new -s work claude', 'echo &>tmux new -s work claude', "echo 'x;' tmux new -s work claude"]) {
    assert.deepEqual(readTmux(command), { kind: 'none' }, command);
  }
  // More commands after the start are not "Claude alone": no start is guessed.
  for (const command of ['tmux new -s work claude; exit', 'tmux new -s work claude 2>&1', String.raw`tmux new -s work claude \; split-window`]) {
    assert.deepEqual(readSavedStart(command), { kind: 'other' }, command);
  }
});

// ── READER-1 to 4: a continuation, a comment, a quoted assignment value and a very long flag word ──────────────────────────────────────────────────────

test('READER-1: a backslash and a newline between two words is white space, not an empty word: the sub-command after it is read; an explicit empty quoted word stays a word', () => {
  const work = { kind: 'named', name: 'work' };
  for (const command of [`tmux ${BACKSLASH}${NEWLINE}  new -s work claude`, `tmux${BACKSLASH}${NEWLINE} new -s work claude`, `tmux new -s work ${BACKSLASH}${NEWLINE}claude`, `tmux new -s work claude ${BACKSLASH}${NEWLINE}`]) {
    assert.deepEqual([readTmux(command), readSavedStart(command)], [work, { kind: 'claude' }], command);
  }
  assert.deepEqual(wordsOf(`a ${BACKSLASH}${NEWLINE}b`), ['a', 'b']);
  assert.deepEqual(wordsOf(`a${BACKSLASH}${NEWLINE}b`), ['ab'], 'inside a word it joins the two halves');
  assert.deepEqual(wordsOf("a '' b"), ['a', '', 'b'], 'the control: an explicit empty word is a word');
  assert.deepEqual(readTmux("tmux '' new -s work claude"), { kind: 'none' }, 'the control: an empty word before the sub-command is not skipped');
});

test('READER-2: a # at the start of a word, outside quotes, starts a comment up to the newline; a quoted # and a # inside a word are text', () => {
  assert.deepEqual(readTmux('echo ok # ; tmux new -s work claude'), { kind: 'none' });
  assert.deepEqual(readTmux('echo ok;# tmux new -s work claude'), { kind: 'none' });
  assert.deepEqual(readSavedStart('echo ok # ; tmux new -s work claude'), { kind: 'none' });
  assert.deepEqual(readTmux(`tmux new -s work claude # a comment "with a quote${NEWLINE}`), { kind: 'named', name: 'work' }, 'an unclosed quote in a comment is no unclosed quote');
  assert.deepEqual(readTmux(`echo ok # a comment${NEWLINE}tmux new -s work claude`), { kind: 'named', name: 'work' }, 'the newline ends the comment');
  assert.deepEqual(wordsOf("echo '#' a#b \"#\" \\# $#"), ['echo', '#', 'a#b', '#', '#', '$#']);
  assert.deepEqual(readTmux('tmux new -s a#b claude'), { kind: 'named', name: 'a#b' });
});

test('READER-3: the value of an assignment may be quoted; a quoted name or equals sign is no assignment', () => {
  const work = { kind: 'named', name: 'work' };
  for (const command of ["LANG='C' tmux new -s work claude", 'LANG="C" tmux new -s work claude', 'LANG=C\\ x tmux new -s work claude', "env LANG='C' tmux new -s work claude"]) {
    assert.deepEqual(readTmux(command), work, command);
  }
  for (const command of ["'LANG=C' tmux new -s work claude", "LANG'=C' tmux new -s work claude", 'LANG\\=C tmux new -s work claude']) {
    assert.deepEqual(readTmux(command), { kind: 'none' }, command);
  }
});

test('READER-4: a flag word of 300,000 letters is read, and the saved sessions are not lost to a RangeError', () => {
  const flags = 'd'.repeat(300_000);

  assert.deepEqual(readTmux(`tmux new -${flags}s work claude`), { kind: 'named', name: 'work' });
  assert.deepEqual(readSavedStart(`tmux new -${flags}s work claude`), { kind: 'claude' });
});

test('READER-5: a written ";" with no command before it (`claude;;`, a leading ";", `&& ;`) is a syntax error in Bash, which runs nothing: the text is not read; one ";" and newlines at the end still are', () => {
  for (const command of ['tmux new -s work claude;;', 'tmux new -s work claude; ;', `tmux new -s work claude${NEWLINE};`]) {
    assert.deepEqual(readTmux(command), { kind: 'unreadable' }, command);
    assert.deepEqual(readSavedStart(command), { kind: 'other' }, command);
  }
  for (const command of ['; tmux new -s work claude', 'cd work && ; tmux new -s work claude']) {
    assert.deepEqual(readTmux(command), { kind: 'none' }, `${command}: the reading stops before tmux, as with any broken text that does not start tmux`);
    assert.notDeepEqual(readSavedStart(command), { kind: 'claude' }, command);
  }
  for (const command of ['tmux new -s work claude;', `tmux new -s work claude;${NEWLINE}${NEWLINE}`, "tmux new -s work claude ';;'"]) {
    assert.notEqual(readTmux(command).kind, 'unreadable', command);
  }
  assert.deepEqual(readSavedStart('tmux new -s work claude;'), { kind: 'claude' }, 'the control: one ";" at the end');
});

test('READER-6: after exec or command an assignment-shaped word is the command itself (Bash runs a program named LANG=C and ends with 127), so no tmux is found, and after env exec and command are programs env looks for, not builtins; after env, and at the start, an assignment is still a prefix', () => {
  for (const command of ['exec LANG=C tmux new -s work claude', 'command LANG=C tmux new -s work claude', 'exec command LANG=C tmux new -s work claude', 'env exec tmux new -s work claude', 'env command tmux new -s work claude', 'env LANG=C exec tmux new -s work claude']) {
    assert.deepEqual(readTmux(command), { kind: 'none' }, command);
    assert.deepEqual(readSavedStart(command), { kind: 'none' }, command);
  }
  const work = { kind: 'named', name: 'work' };
  for (const command of ['LANG=C tmux new -s work claude', 'env LANG=C tmux new -s work claude', 'exec env LANG=C tmux new -s work claude', 'LANG=C exec tmux new -s work claude', 'command tmux new -s work claude', 'env env tmux new -s work claude']) {
    assert.deepEqual(readTmux(command), work, command);
  }
});
