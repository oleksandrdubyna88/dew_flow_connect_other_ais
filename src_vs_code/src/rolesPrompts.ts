/**
 * Where a prompt's TEXT lives, and the one function that turns an id into that path.
 *
 * <p><b>A body is a file, not a setting.</b> `<dataDir>/prompts/<id>.md` is where `RolePrompts` on
 * the server has read overrides from since before roles were data — `Has`, `Text` and `FileToWrite`
 * all name it, and deleting the file is how a shipped prompt goes back to what it ships with. The
 * extension writes the same path, as it already writes the Team-server token file into the same
 * directory: the *one interface neither container owns* pattern `architecture.md` records twice.</p>
 *
 * <p>Keeping the body out of the setting matters for a reason a person feels. Twenty-five prompts of
 * prose in `settings.json` would be copied into every `mcpServers` block they paste, mirrored into
 * every settings file, and shown to them in the settings editor as a wall of JSON with their own
 * writing inside it.</p>
 *
 * <p><b>An id reaches a path here, so this is a boundary.</b> The page generates slugs and
 * `RoleComposition` refuses anything else, which makes a bad id unreachable in theory — and this is
 * the place that actually opens the file, so it refuses one itself. The same argument the server's
 * `FileOf` records for its own guard: a rule held up only by another rule is one rename from
 * neither.</p>
 */

/** A prompt id is a slug: lower-case, digits and hyphens, starting with a letter or a digit. */
const PROMPT_ID = /^[a-z0-9][a-z0-9-]*$/;

/**
 * Names Windows will not give a file, whatever the extension. Mirrors the server own list.
 *
 * <p>Exported: `roleDeletionStore` writes into a sibling directory and needs the same refusal, and
 * a second copy of a 22-entry list is a list that drifts. (antigravity, the deletion code round.)</p>
 */
export const RESERVED_FILE_NAMES = new Set([
  'con', 'prn', 'aux', 'nul',
  'com1', 'com2', 'com3', 'com4', 'com5', 'com6', 'com7', 'com8', 'com9',
  'lpt1', 'lpt2', 'lpt3', 'lpt4', 'lpt5', 'lpt6', 'lpt7', 'lpt8', 'lpt9',
]);

/** The folder's name under the data directory — what a watcher based at the data directory globs under. */
export const PROMPTS_FOLDER = 'prompts';

/** The folder the server reads overrides from, under the data directory. */
export function promptsDir(dataDir: string): string {
  return `${dataDir}/${PROMPTS_FOLDER}`;
}

/**
 * The files of one id family under {@link promptsDir}, as a glob — a watcher's half of {@link promptFile}'s naming,
 * kept beside it so a change to one cannot leave the other watching names that no longer exist.
 */
export function promptFilesGlob(idPrefix: string): string {
  return `${idPrefix}*.md`;
}

/**
 * The file this prompt's text belongs in — or nothing, for an id that may not become a path.
 *
 * <p>Nothing rather than a sanitised path: a caller holding an id this refuses is a caller whose id
 * came from somewhere it should not have, and quietly writing `....escaped.md` would hide that.</p>
 */
export function promptFile(dataDir: string, promptId: string): string | undefined {
  return promptFileIn(promptsDir(dataDir), promptId);
}

/**
 * The file of a prompt the server ships or a person wrote: an id of {@link promptFile}, or several joined by dots, as the server's own `coder.codex`.
 * Every part passes the same guard, so an empty one (`..`, a dot at either end) is refused like any other bad id.
 */
export function overridePath(dataDir: string, id: string): string | undefined {
  return id.split('.').every((part) => promptFile('.', part) !== undefined) ? `${promptsDir(dataDir)}/${id}.md` : undefined;
}

/** {@link promptFile} for a caller that already holds the prompts folder — the same rule, never a second copy of it. */
export function promptFileIn(folder: string, promptId: string): string | undefined {
  if (!PROMPT_ID.test(promptId) || RESERVED_FILE_NAMES.has(promptId)) {
    return undefined;
  }

  return `${folder}/${promptId}.md`;
}
