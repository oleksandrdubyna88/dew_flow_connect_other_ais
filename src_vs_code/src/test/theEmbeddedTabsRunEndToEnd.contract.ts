import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { chmodSync, cpSync, existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';

import { EmbeddedPages } from '../embeddedPages';
import { createRuntime } from '../runtimeState';
import { coaiMcpBinary, REPOSITORY } from './coaiMcpBinary';
import { world } from './embeddedWorld';
import { fakeEditor, loadPagesModule, pagesContext } from './pagesHarness';
import { compileScript } from './mappedScript';
import { pageBundleMapped } from './runPage';
import type { DomElement } from './pageDom';

/**
 * Both Settings tabs that were pages, against the REAL host and the REAL server (research/PLAN_settings_tabs.md, §5.9). Everything between the person and the disk is the shipped code: the shipped Prompts and
 * Plans page bundles run in the DOM of `pageDom.ts`, mounted by the Settings page's own embedded-tab script (`embeddedPageScript.ts`); what they post goes through `EmbeddedPages` — the module
 * `panelProvider.receive` uses — into the shipped `pages` module (real registry, real `PromptsHost` and `PlansHost`, real ports), which starts the coai-mcp this repository just built, over a temporary data
 * folder and a temporary workspace holding a fixture plan. What the module answers goes back through the same envelope. It lives with the other legs that need the built server (`npm run test:contract`,
 * run by the dotnet job after the build) because the extension's own test job builds no server; it FAILS — never skips — when no binary is built. A real webview, its policy and its roots are the real-editor
 * scenarios' and `theSettingsWebviewReadsOnlyThePages.test.ts`.
 *
 * <p>It fails when the prompt list or the plan tree is empty, when a message is dropped (the page stays on "Reading…"), when the file or the read-back differs from what was saved, and when the channel
 * carried a `failed` message.</p>
 */

const WAIT_MS = 45_000;
/** The git of the operating system, by absolute path: the leg runs only on Linux, and a PATH that a caller can extend never picks the executable (Sonar S4036). */
const GIT = ['/usr/bin/git', '/usr/local/bin/git'].find((one) => existsSync(one)) ?? '';
const FIXTURE_PLAN = join(REPOSITORY, 'src_mcp', 'tests', 'fixtures', 'plan-status', 'plan');

async function until(what: string, ready: () => boolean, seen: () => string = () => ''): Promise<void> {
  const began = Date.now();
  while (!ready()) {
    if (Date.now() - began > WAIT_MS) {
      throw new Error(`gave up waiting for ${what}; what the page and the channel held: ${seen()}`);
    }
    await new Promise((resolve) => { setTimeout(resolve, 25); });
  }
}

void test('the Prompts tab lists the real prompts and commands, a Save reaches the override file and reads back twice; the Plans tab draws the fixture plan; nothing failed', async () => {
  assert.notEqual(process.platform, 'win32', 'this leg writes a launcher script for the built server; it runs on the Linux job that builds it');
  const binary = coaiMcpBinary();
  assert.ok(binary.length > 0, 'no coai-mcp build found. Run: dotnet build src_mcp/src/CoaiMcp.csproj — a check that quietly passes without its binary is the green tick this file exists to refuse');
  assert.ok(existsSync(FIXTURE_PLAN), `the fixture plan is gone: ${FIXTURE_PLAN}`);

  const root = mkdtempSync(join(tmpdir(), 'coai-embedded-e2e-'));
  const storage = join(root, 'global');
  const data = join(root, 'data');
  const work = join(root, 'work');
  mkdirSync(storage, { recursive: true });
  mkdirSync(data, { recursive: true });
  cpSync(FIXTURE_PLAN, join(work, 'fixture plan'), { recursive: true });
  assert.notEqual(GIT, '', 'no git at /usr/bin/git or /usr/local/bin/git; the server reads a plan only inside a git checkout');
  // The server reads a plan only inside a git checkout (exit 65 otherwise), as a plan of a real workspace is.
  execFileSync(GIT, ['init', '-q', work]);
  const server = join(storage, 'coai-mcp');
  writeFileSync(server, `#!/bin/sh\nexec dotnet ${JSON.stringify(binary)} "$@"\n`);
  chmodSync(server, 0o755);
  const before = { COAI_DATA_DIR: process.env['COAI_DATA_DIR'] };
  process.env['COAI_DATA_DIR'] = data;
  const holder = globalThis as unknown as Record<symbol, unknown>;
  const runtime = createRuntime();
  holder[Symbol.for('coai.shell')] = { runtime: () => runtime, module: () => Promise.reject(new Error('no module here')) };
  let pages: EmbeddedPages | undefined;
  try {
    const editor = fakeEditor();
    const uri = (editor.vscode['Uri'] as { file: (path: string) => unknown }).file;
    const noop = { dispose: () => undefined };
    editor.vscode['workspace'] = {
      workspaceFolders: [{ uri: uri(work) }],
      getConfiguration: () => ({ get: () => undefined }),
      createFileSystemWatcher: () => ({ onDidChange: () => noop, onDidCreate: () => noop, onDidDelete: () => noop, dispose: () => undefined }),
    };
    editor.vscode['RelativePattern'] = class { constructor(readonly base: unknown, readonly pattern: string) {} };
    editor.vscode['env'] = { remoteName: undefined, clipboard: { writeText: async () => undefined } };
    const kept: Record<string, unknown> = {};
    const context = { ...pagesContext(), globalStorageUri: uri(storage), workspaceState: { get: (key: string, fallback: unknown) => kept[key] ?? fallback, update: async (key: string, value: unknown) => { kept[key] = value; } } };
    const module = await loadPagesModule(editor, false);
    const door = module.embedded(context);

    // The channel: the page's post goes to the host as `panelProvider.receive` hands it on; the host's answer goes back to the page through the envelope, recorded.
    const carried: Record<string, unknown>[] = [];
    let toTab: (message: Record<string, unknown>) => void = () => undefined;
    pages = new EmbeddedPages({
      load: () => Promise.resolve(door),
      post: (message) => { carried.push({ ...message }); toTab(message); },
      active: () => 'plans',
      log: (message, error) => { carried.push({ type: 'failed', text: `${message}: ${String(error)}` }); },
    });
    const w = world({ onPost: (message) => { void pages?.hear(message['page'], message['message']); } });
    toTab = (message) => { w.hear(message); };
    for (const id of ['prompts', 'plans']) {
      const bundle = pageBundleMapped(id);
      compileScript(bundle.text, ['document', 'window', 'acquireVsCodeApi'], bundle.url)(w.document, w.win, () => { throw new Error('a page must never call acquireVsCodeApi'); });
    }

    // ----- the Prompts tab
    w.host.show('prompts');
    w.loadAll('prompts');
    const prompts = w.paneRoot('prompts');
    const dataRows = (): DomElement[] => prompts.querySelectorAll('tr[data-kit-row]').filter((row) => row.closest('[hidden]') === null);
    await until('the prompt list', () => dataRows().length > 0, () => `${prompts.textContent.slice(0, 400)} | ${JSON.stringify(carried).slice(0, 800)}`);
    assert.ok(dataRows().length >= 5, `the real server listed only ${dataRows().length} prompts`);
    assert.equal(prompts.textContent.includes('Reading the list from the server'), false, 'the page still waits for the server');

    const inDetail = (tag: string): DomElement[] => prompts.querySelector('.coai-detail')?.querySelectorAll(tag) ?? [];
    const editable = ((): DomElement => {
      for (const row of dataRows()) {
        row.click();
        if (inDetail('textarea').length > 0) {
          return row;
        }
      }
      throw new Error('no prompt of the real server is editable');
    })();
    const idText = /\((?<id>[a-z0-9._-]+)\)/.exec(prompts.querySelector('.coai-detail__title')?.textContent ?? '')?.groups?.['id'] ?? '';
    assert.notEqual(idText, '', `the open row names no id: ${editable.textContent}`);
    const saved = `An override written by the end-to-end check ${String(Date.now())}\nSecond line.`;
    const box = inDetail('textarea')[0] as DomElement;
    box.value = saved;
    w.document.dispatch('input', box);
    const save = inDetail('button').find((one) => one.textContent === 'Save') as DomElement;
    save.click();
    await until('the Saved sentence', () => /Saved\./.test(prompts.querySelector('.coai-detail')?.textContent ?? ''));

    const file = join(data, 'prompts', `${idText}.md`);
    assert.equal(readFileSync(file, 'utf8'), saved, 'the override file differs from what was saved');
    const again: Record<string, unknown>[] = [];
    await door.hear('prompts', { type: 'ready' }, (message) => { again.push(message); });
    const answer = again.find((one) => one['type'] === 'data') as { prompts: { prompts: { id: string; effective: string; source: string }[] } } | undefined;
    const row = answer?.prompts.prompts.find((one) => one.id === idText);
    assert.equal(row?.effective, saved, 'a fresh ready did not read the saved text back from the server');
    assert.equal(row?.source, 'override');

    // ----- the Plans tab
    w.host.show('plans');
    w.loadAll('plans');
    const plans = w.paneRoot('plans');
    await until('the plan tree', () => plans.textContent.includes('A plan whose status follows the rule'), () => `${plans.textContent.slice(0, 400)} | ${JSON.stringify(carried).slice(0, 800)}`);
    assert.ok(plans.querySelectorAll('tr').length > 1, 'the plan tree has no rows');

    assert.deepEqual(carried.filter((one) => one['type'] === 'failed' || one['failed'] === true || (one['message'] as { type?: string } | undefined)?.type === 'failed'), [], 'the channel carried a failure');
  } finally {
    pages?.dispose();
    holder[Symbol.for('coai.shell')] = undefined;
    if (before.COAI_DATA_DIR === undefined) { delete process.env['COAI_DATA_DIR']; } else { process.env['COAI_DATA_DIR'] = before.COAI_DATA_DIR; }
    rmSync(root, { recursive: true, force: true });
  }
});
