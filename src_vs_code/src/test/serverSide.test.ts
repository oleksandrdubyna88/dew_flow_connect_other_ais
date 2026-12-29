import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { serverStatus } from '../coaiInstall';

test('the binary\'s own answer wins over the record', () => {
  const status = serverStatus({
    fileExists: true,
    reported: '0.12.1',
    remembered: '0.12.2',
    published: '0.12.2',
  });

  assert.equal(status.kind, 'known');
  assert.equal(status.version, '0.12.1', 'the file is the only source that cannot belong to another machine');
  assert.equal(status.remembered, false);
  assert.equal(status.updateOffered, true, '0.12.2 is published over the 0.12.1 that is here');
});
