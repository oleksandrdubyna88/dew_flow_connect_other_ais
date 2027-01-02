import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { mkdirSync, rmSync, symlinkSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';
import { promptPath, promptTexts, readPromptOrAbsent } from '../configPromptFiles';
import { configFile, importedConfig } from '../configTransfer';
import { ownedTemp } from './ownedTemp';

/**
 * The prompt files an export reads and an import touches — issue #467, the code round (our own reviewer,
 * gemini, codex). Real directories, because every finding here was about what a real one can hold.
 */

function folder(): string {
  return ownedTemp('coai-prompts');
}

test('a symbolic link in the prompts folder is not read into an export', async (t) => {
  // It could point anywhere, and the export is a file meant to be shared. (codex, the code round.)
  const dir = folder();
  try {
    writeFileSync(join(dir, 'secret.txt'), 'private');
    try {
      symlinkSync(join(dir, 'secret.txt'), join(dir, 'linked.md'));
    } catch {
      t.skip('this machine does not let a test make a symbolic link');

      return;
    }

    assert.deepEqual(await promptTexts(dir), {});
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

test('the prompt of the server with a dot in its id is exported and imported back, and a name that could leave the folder is not', async () => {
  const data = folder();
  const dir = join(data, 'prompts');
  try {
    mkdirSync(dir);
    writeFileSync(promptPath(data, 'coder.codex'), 'mine');
    writeFileSync(join(dir, '..md'), 'no id');
    const texts = await promptTexts(dir);
    assert.deepEqual(texts, { 'coder.codex': 'mine' });

    const back = importedConfig(JSON.stringify(configFile({}, { ...texts, '..': 'x', 'a..b': 'x', 'a.': 'x', '../a.b': 'x', 'a.con': 'x', 'con.a': 'x' }, 'x')), {});
    assert.ok(back.ok);
    assert.deepEqual(back.prompts, { 'coder.codex': 'mine' });
    assert.equal(back.refused.length, 6);
    assert.throws(() => promptPath(data, '..'));
  } finally {
    rmSync(data, { recursive: true, force: true });
  }
});

test('a prompt that is not there is ABSENT, and one that cannot be read is an error — never "absent"', async () => {
  // "Absent" is what a rollback DELETES. A file that exists but failed to read, taken as absent, would be
  // deleted by the restore that was meant to protect it. (our own reviewer, the code round.)
  const dir = folder();
  try {
    assert.equal(await readPromptOrAbsent(join(dir, 'missing.md')), undefined);
    writeFileSync(join(dir, 'there.md'), 'text');
    assert.equal(await readPromptOrAbsent(join(dir, 'there.md')), 'text');
    mkdirSync(join(dir, 'unreadable.md'));
    await assert.rejects(readPromptOrAbsent(join(dir, 'unreadable.md')));
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});
