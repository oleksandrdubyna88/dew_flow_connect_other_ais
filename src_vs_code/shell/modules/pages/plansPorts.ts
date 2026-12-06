// The editor's side of the Plans page host (v2 epoch 4 E5 s2 t1): every `vscode` object, the disk, git and the server, behind the ports `src/plansPageHost.ts` takes. Each port reaches for the
// editor only when it is CALLED, so making these ports (when the pages module first serves the page) touches nothing; and a folder is only ever one element of an argument list.
import { readdir } from 'node:fs/promises';
import { relative, sep } from 'node:path';
import * as vscode from 'vscode';
import { serverEnv } from '../../../src/dataDir';
import { serverPath } from '../../../src/installer';
import type { Entry, PlansPorts } from '../../../src/plansPageHost';
import { runPlanTree } from '../../../src/plansServerRun';
import { capture } from '../../../src/versionProbe';

const KEPT_KEY = 'coai.plans.kept';
/** Git's answer is a list of names; a tree this wide has been cut long before it matters. */
const GIT_MS = 10_000;

/** The entries of a folder. A link is not followed (a link to a parent would make a loop), and a folder that cannot be read has none. */
async function listFolder(folder: string): Promise<readonly Entry[]> {
  const found = await readdir(folder, { withFileTypes: true }).catch(() => []);

  return found.map((one) => ({ name: one.name, directory: one.isDirectory() }));
}

/** The names of `candidates` that git ignores, asked with ONE `git check-ignore --stdin -z` run in `root`. Git missing, or `root` not in a repository, ignores nothing. */
async function ignoredBy(root: string, candidates: readonly string[]): Promise<ReadonlySet<string>> {
  const asked = candidates.map((one) => relative(root, one).split(sep).join('/') + '/');
  const answer = await capture('git', ['-C', root, 'check-ignore', '-z', '--stdin'], false, GIT_MS, undefined, undefined, asked.join('\0') + '\0');
  if (answer.code !== 0) {
    return new Set();
  }
  const named = new Set(answer.output.split('\0').filter((one) => one.length > 0).map((one) => one.replace(/\/$/u, '')));

  return new Set(candidates.filter((one) => named.has(relative(root, one).split(sep).join('/'))));
}

const keptOf = (context: vscode.ExtensionContext): readonly string[] => {
  const saved = context.workspaceState.get<unknown>(KEPT_KEY, []);

  return Array.isArray(saved) ? saved.filter((one): one is string => typeof one === 'string') : [];
};

export function realPlansPorts(context: vscode.ExtensionContext): PlansPorts {
  return {
    roots: () => (vscode.workspace.workspaceFolders ?? []).map((one) => one.uri.fsPath),
    list: listFolder,
    ignored: ignoredBy,
    executable: () => serverPath(context.globalStorageUri)?.fsPath ?? '',
    run: (executable, args, ms) => runPlanTree(executable, args, ms, serverEnv()),
    kept: () => keptOf(context),
    keep: async (folders) => { await context.workspaceState.update(KEPT_KEY, [...folders]); },
    chooseFolder: async () => (await vscode.window.showOpenDialog({ canSelectFolders: true, canSelectFiles: false, canSelectMany: false, openLabel: 'Open this plan' }))?.[0]?.fsPath,
    watch: (folder, onChange) => {
      const watcher = vscode.workspace.createFileSystemWatcher(new vscode.RelativePattern(vscode.Uri.file(folder), '**/*.{yaml,yml}'));
      const hooks = [watcher.onDidChange(onChange), watcher.onDidCreate(onChange), watcher.onDidDelete(onChange)];

      return { dispose: () => { for (const hook of hooks) { hook.dispose(); } watcher.dispose(); } };
    },
    every: (ms, fire) => { const id = setInterval(fire, ms); return { dispose: () => { clearInterval(id); } }; },
    after: (ms, fire) => { const id = setTimeout(fire, ms); return { dispose: () => { clearTimeout(id); } }; },
    log: (message, error) => { console.error(`ConnectOtherAIs: ${message}`, error); },
  };
}
