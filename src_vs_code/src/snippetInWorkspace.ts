import * as vscode from 'vscode';
import { notifyAndAsk } from './notify';
import {
  ConventionsFill, SnippetFile, SnippetStatus, conventionsFill, copiedMessage, readLocations, renderSnippet, snippetEdits,
  snippetStatusOf,
} from './claudeSnippet';

/**
 * The VS Code half of the coai snippet: which generation this workspace carries, the copy, and the in-place update.
 *
 * <p>The panel and the copy command ask the same reader, so they cannot disagree about which files hold a block. Every
 * location in `SNIPPET_LOCATIONS` is read and judged — the snippet's home is `AGENTS.md`, and a second copy elsewhere is
 * reported when it is behind rather than hidden behind a current one.</p>
 *
 * <p>Only the workspace ROOT, and only files that exist. Walking a repository for a pasted block would be a filesystem
 * crawl on every repaint to answer a question about one paragraph.</p>
 */
export async function pastedSnippetStatus(conventionsSource: string): Promise<SnippetStatus> {
  const root = workspaceRoot();
  if (root === undefined) {
    return snippetStatusOf([]);
  }

  return snippetStatusOf(await readLocations((name) => readIfPresent(vscode.Uri.joinPath(root, name))), conventionsFill(conventionsSource));
}

/**
 * The copy command: the snippet with the source filled in onto the clipboard, and the sentence saying where it goes and
 * what this repository already has.
 */
export async function copySnippet(conventionsSource: string): Promise<{ readonly status: SnippetStatus; readonly message: string }> {
  const fill = conventionsFill(conventionsSource);
  const url = await urlToCommit(fill);
  await vscode.env.clipboard.writeText(renderSnippet(url));
  const status = await pastedSnippetStatus(conventionsSource);

  return { status, message: copiedMessage(status) + withoutUrlNote(fill, url) };
}

/**
 * "Update the snippet": every outdated block that carries both markers — and every current one naming another source —
 * replaced in place, exactly its marked span, in ONE workspace edit: undoable, and left unsaved for the person to look at
 * and save. A block without the closing marker (every paste before v21) is not edited: the snippet is copied and the
 * person is told to replace the whole old block.
 */
export async function updateSnippet(conventionsSource: string): Promise<string> {
  const root = workspaceRoot();

  return root === undefined
    ? 'Open the repository first: the snippet is updated in the workspace folder.'
    : updateIn(root, conventionsFill(conventionsSource), await pastedSnippetStatus(conventionsSource));
}

/** Which files the update edits in place, and which hold an old paste it can only hand a copy for. */
interface UpdatePlan {
  readonly updatable: readonly string[];
  readonly byHand: readonly string[];
}

function planOf(status: SnippetStatus): UpdatePlan {
  const updatable = status.kind === 'absent' ? [] : status.notes?.updatable ?? [];

  return { updatable, byHand: byHandOf(status, updatable) };
}

function byHandOf(status: SnippetStatus, updatable: readonly string[]): readonly string[] {
  return status.kind === 'older' ? status.behind.filter((name) => !updatable.includes(name)) : [];
}

async function updateIn(root: vscode.Uri, fill: ConventionsFill, status: SnippetStatus): Promise<string> {
  const plan = planOf(status);
  if (plan.updatable.length + plan.byHand.length === 0) {
    return 'Nothing to update: every coai snippet in this workspace is current.';
  }
  const url = await urlToCommit(fill);
  const said = [await inPlace(root, plan.updatable, fill, url), await copiedForHand(plan.byHand, url)];

  return said.filter((sentence) => sentence.length > 0).join(' ') + withoutUrlNote(fill, url);
}

async function inPlace(root: vscode.Uri, names: readonly string[], fill: ConventionsFill, url: string | undefined): Promise<string> {
  return names.length === 0 ? '' : replaceInPlace(root, names, fill, url);
}

/** An old paste with no closing marker is never edited: the snippet goes on the clipboard and the person replaces the block. */
async function copiedForHand(byHand: readonly string[], url: string | undefined): Promise<string> {
  if (byHand.length === 0) {
    return '';
  }
  await vscode.env.clipboard.writeText(renderSnippet(url));

  return `${byHand.join(', ')}: no closing marker, so not edited — the snippet is on your clipboard; `
    + 'replace the whole old coai block with the copied one.';
}

/** The edit itself: each file opened as a document (so unsaved text counts), each span replaced, applied once. */
async function replaceInPlace(root: vscode.Uri, names: readonly string[], fill: ConventionsFill, url: string | undefined): Promise<string> {
  const documents = await Promise.all(names.map((name) => vscode.workspace.openTextDocument(vscode.Uri.joinPath(root, name))));
  const changes = snippetEdits(names.map((name, i): SnippetFile => ({ name, text: documents[i].getText() })), fill, url);
  if (changes.length === 0) {
    return 'Nothing was replaced: the blocks changed since they were read.';
  }
  const edit = new vscode.WorkspaceEdit();
  for (const change of changes) {
    const document = documents[names.indexOf(change.name)];
    edit.replace(document.uri, new vscode.Range(document.positionAt(change.start), document.positionAt(change.end)), change.replacement);
  }

  return await vscode.workspace.applyEdit(edit) ? updatedSentence(changes.length, names) : 'VS Code refused the edit; nothing was changed.';
}

function updatedSentence(count: number, names: readonly string[]): string {
  return `Updated ${count} coai snippet block${count === 1 ? '' : 's'} in ${names.join(', ')} — review the change and save.`;
}

/**
 * The URL that may go into a repository: the default without a question, any other only when the person says yes —
 * it will be committed and read by everyone who works there. A local folder, `off` or a URL carrying a secret never.
 */
async function urlToCommit(fill: ConventionsFill): Promise<string | undefined> {
  if (fill.kind !== 'url') {
    return undefined;
  }
  if (fill.isDefault) {
    return fill.url;
  }
  const yes = 'Yes';
  const answer = await notifyAndAsk({
    as: 'warning',
    class: 'confirmation',
    source: 'claudeSnippet',
    code: 'snippet-conventions-url-consent',
    modal: true,
    title: `Put ${fill.url} into the snippet? It will be committed to the repository and read by everyone who works in it`,
    action: yes,
  });

  return answer === yes ? fill.url : undefined;
}

/** Why the copied text names no URL — so the person is not surprised by what they paste. */
function withoutUrlNote(fill: ConventionsFill, url: string | undefined): string {
  if (url !== undefined) {
    return '';
  }
  if (fill.kind === 'url') {
    return ' The snippet names no conventions URL, as you chose: the conventions reach the AI only through coai.';
  }

  return fill.why === 'unshareable'
    ? ' Your Conventions git URL is not one that may be shared (it carries a password, token, query or fragment), so the snippet names none.'
    : ' The snippet names no conventions URL: your Conventions git URL setting is a local folder or off, and a machine path never goes into a repository.';
}

function workspaceRoot(): vscode.Uri | undefined {
  return vscode.workspace.workspaceFolders?.[0]?.uri;
}

async function readIfPresent(uri: vscode.Uri): Promise<string> {
  try {
    return new TextDecoder().decode(await vscode.workspace.fs.readFile(uri));
  } catch {
    return ''; // an absent instruction file is the normal case, not a failure
  }
}
