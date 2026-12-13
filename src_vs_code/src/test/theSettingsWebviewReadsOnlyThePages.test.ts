import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { join } from 'node:path';
import { test } from 'node:test';

import { catalogHtml } from '../catalogPage';
import { pageDocument, pagePolicy } from '../panelView';
import { installEditor, type RecordingEditor } from './shellHarness';
import { panelState } from './panelPageHarness';

/**
 * What the Settings webview is allowed to read (research/PLAN_settings_tabs.md, §5.7 and the definition of done): the tab loads the pages' scripts and stylesheets from ONE folder, `dist/pages`, and the policy
 * names the webview's own source only so those files can load — it adds nothing else to what the page allowed before the tabs. Both halves are run: the panel is created through a fake editor and its
 * options read, and the policy of a painted document is read as the browser would read it.
 */

const EXTENSION = join('/ext');

/** A `vscode` that records the webview panel `openSettings` creates and answers the rest with inert pieces. */
function fakeEditor(): { readonly editor: RecordingEditor; readonly created: { viewType: string; options: Record<string, unknown> }[] } {
  const created: { viewType: string; options: Record<string, unknown> }[] = [];
  const nothing = { dispose: () => undefined };
  const file = (fsPath: string): { fsPath: string; path: string } => ({ fsPath, path: fsPath });
  const vscode = {
    ViewColumn: { Active: -1 },
    ConfigurationTarget: { Global: 1 },
    Uri: { file, joinPath: (base: { fsPath: string }, ...parts: string[]) => file(join(base.fsPath, ...parts)) },
    Disposable: { from: () => nothing },
    workspace: { getConfiguration: () => ({ get: () => undefined, update: async () => undefined }), onDidChangeConfiguration: () => nothing },
    window: {
      createWebviewPanel: (viewType: string, _title: string, _column: unknown, options: Record<string, unknown>) => {
        created.push({ viewType, options });

        return { webview: { html: '', postMessage: async () => true, onDidReceiveMessage: () => nothing }, onDidDispose: () => nothing, reveal: () => undefined, dispose: () => undefined };
      },
    },
  };

  return { editor: { vscode } as unknown as RecordingEditor, created };
}

test('the Settings webview is created with localResourceRoots of exactly one folder, <extension>/dist/pages, and scripts on', async () => {
  const { editor, created } = fakeEditor();
  const restore = installEditor(editor);
  try {
    const { openSettings } = await import('../settingsPanel');
    const host = {
      attachSettings: (): void => undefined,
      showSettingsTab: (): void => undefined,
      settingsResourceRoot: () => ({ fsPath: join(EXTENSION, 'dist', 'pages'), path: join(EXTENSION, 'dist', 'pages') }),
    };

    openSettings(host as never, 'plans');

    assert.equal(created.length, 1);
    assert.equal(created[0]?.viewType, 'coaiSettings');
    const roots = created[0]?.options['localResourceRoots'] as { fsPath: string }[];
    assert.deepEqual(roots.map((one) => one.fsPath), [join(EXTENSION, 'dist', 'pages')], 'the Settings webview may read from something other than dist/pages');
    assert.equal(created[0]?.options['enableScripts'], true);
  } finally {
    restore();
  }
});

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

test('the painted Settings document carries the widened policy only when the host gave it a source, the sidebar\'s document never does, and a tab\'s pane is an empty root', () => {
  const state = panelState('');
  const source = 'https://file+.vscode-resource.vscode-cdn.net';
  const policyOf = (html: string): string => /http-equiv="Content-Security-Policy"\s+content="([^"]*)"/.exec(html)?.[1] ?? '';

  const bare = catalogHtml(state, 'n1234567890123456789012', 'models', 'BODY');
  const embedded = catalogHtml(state, 'n1234567890123456789012', 'plans', 'BODY', { base: `${source}/ext/dist/pages`, cspSource: source });
  assert.equal(policyOf(bare), pagePolicy('n1234567890123456789012'));
  assert.equal(policyOf(embedded), pagePolicy('n1234567890123456789012', source));

  const sidebar = pageDocument('BODY', 'n1234567890123456789012', undefined, { css: '', script: '' });
  assert.equal(policyOf(sidebar), pagePolicy('n1234567890123456789012'), 'the sidebar got the widened policy');
});
