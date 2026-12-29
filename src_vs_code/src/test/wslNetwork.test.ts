import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { wslconfigWith } from '../wslConfig';

test('an existing wsl2 section keeps every key it had', () => {
  const existing = '[wsl2]\nmemory=16GB\nprocessors=8\n';
  const merged = wslconfigWith(existing, 'mirrored');

  assert.equal(merged.changed, true);
  assert.match(merged.text, /memory=16GB/);
  assert.match(merged.text, /processors=8/);
  assert.match(merged.text, /networkingMode=mirrored/);
});

test('a file this build cannot read as text is refused, not merged', () => {
  // PowerShell's `>` still writes UTF-16LE. Read as UTF-8 that arrives as NULs between the
  // characters — and a "merge" of it would write a global networking file back as rubbish.
  const utf16 = '[\u0000w\u0000s\u0000l\u00002\u0000]\u0000';
  const merged = wslconfigWith(utf16, 'mirrored');

  assert.notEqual(merged.refused, '');
  assert.equal(merged.changed, false);
  assert.equal(merged.text, utf16, 'a refusal leaves the original exactly as it was');
});
