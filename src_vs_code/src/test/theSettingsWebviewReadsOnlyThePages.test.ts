import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { pagePolicy } from '../panelView';

/** The directives of a policy, by name. */
const directives = (policy: string): Map<string, string> => new Map(policy.split(';').map((part) => part.trim()).filter((part) => part !== '').map((part) => [part.split(' ')[0] ?? '', part.split(' ').slice(1).join(' ')]));

test('the Settings policy is what it was plus exactly the webview\'s own source, in script-src and style-src and nowhere else; with no source it is byte for byte what it was', () => {
  const nonce = 'abcdefghijklmnopqrstuv';
  const was = `default-src 'none'; style-src 'unsafe-inline'; script-src 'nonce-${nonce}';`;
  const source = 'https://file+.vscode-resource.vscode-cdn.net';

  assert.equal(pagePolicy(nonce), was, 'a page that names no source got a different policy');
  assert.equal(pagePolicy(nonce, ''), was);
  const wide = directives(pagePolicy(nonce, source));
  const old = directives(was);
  assert.deepEqual([...wide.keys()], [...old.keys()], 'a directive was added or removed');
  assert.equal(wide.get('default-src'), "'none'");
  assert.equal(wide.get('style-src'), `'unsafe-inline' ${source}`);
  assert.equal(wide.get('script-src'), `'nonce-${nonce}' ${source}`);
  assert.ok(!/unsafe-eval|\*|data:|https?:\/\/(?!file\+)/.test(pagePolicy(nonce, source).replace(source, '')), 'the widened policy allows more than the one source');
});
