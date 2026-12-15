import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { readSavedStart, type SavedStart } from '../sessionsTmux';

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

  assert.equal(folderOf(String.raw`tmux new-session -A -s work -c "/srv/a\q" claude`), String.raw`/srv/a\q`, 'a double-quoted \q keeps its backslash: the shell passes /srv/a\q');
  assert.equal(folderOf(String.raw`tmux new-session -A -s work -c "/srv/a\\q" claude`), String.raw`/srv/a\q`, 'a double-quoted \\ is one backslash');
  assert.equal(folderOf(String.raw`tmux new-session -A -s work -c "/srv/a\"q" claude`), '/srv/a"q', 'a double-quoted \" is a quote');
  assert.equal(folderOf(String.raw`tmux new-session -A -s work -c "/srv/a\$q" claude`), '/srv/a$q', 'a double-quoted \$ is a dollar sign');
  assert.equal(folderOf(String.raw`tmux new-session -A -s work -c /srv/a\q claude`), '/srv/aq', 'the control: an unquoted backslash keeps the next character');
  assert.equal(folderOf(String.raw`tmux new-session -A -s work -c '/srv/a\q' claude`), String.raw`/srv/a\q`, 'the control: single quotes keep everything');
});
