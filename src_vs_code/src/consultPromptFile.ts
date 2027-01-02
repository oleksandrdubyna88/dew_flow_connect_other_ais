import * as vscode from 'vscode';
import { CONSULT_PROMPT_PATH, type ConsultPromptWrite, consultPromptWrite } from './consultPrompt';
import { sayPromptFileChange } from './promptFilesChanged';
import { notify } from './notify';
import { writeFileAtomically } from './atomicFile';

/**
 * The consultant's prompt override, as a file on disk — read at paint, written on a keystroke pause.
 *
 * <p><b>The third extraction from `panelProvider.ts`</b>, per
 * the "panel provider is too big" plan. One field, three methods, and one thing reached
 * outside the cluster: `dataDir`, which is taken in under its own name so every line that uses it
 * stays a proven move.</p>
 *
 * <p>Its shape is the FIRST extraction's, not the second's: all three methods are private and the
 * panel calls two of them from three places, so they leave the class outright and those three call
 * sites point here instead. Nothing delegates.</p>
 */
export class ConsultPromptFile {
  /** The last reason a prompt write failed, so one unwritable disk is one message. */
  private promptWriteFailed = '';

  private readonly dataDir: vscode.Uri;

  /**
   * Widened, not copied (S4): the question consultant's three shipped prompts
   * are override files of exactly this kind, one per prompt id, so the file and the words its failure says are
   * parameters. The consultant's own prompt is the default and nothing about it changed.
   */
  constructor(dataDir: vscode.Uri, private readonly path: readonly string[] = CONSULT_PROMPT_PATH, private readonly what = "The consultant's prompt") {
    this.dataDir = dataDir;
  }

  async readConsultPrompt(): Promise<string> {
    try {
      return new TextDecoder().decode(
        await vscode.workspace.fs.readFile(vscode.Uri.joinPath(this.dataDir, ...this.path)),
      );
    } catch (error) {
      if (isNotThere(error)) {
        return ''; // no override, which is the ordinary state and means the shipped prompt
      }
      // A file that IS there and cannot be read is not "the shipped prompt": an empty box would be typed into and saved over it (issue #1291).
      throw error;
    }
  }

  /**
   * Writes what is in the box to the server's prompt override, or takes the override away.
   *
   * <p>Not `config.update`: the server reads its prompts from its own data directory, override-first,
   * so the file IS the setting. Writing a `coai.*` key beside it would have given one prompt two
   * homes, and the hand-edit the server has always supported would have been reverted by whichever
   * window mirrored next.</p>
   *
   * <p><b>Written beside it and renamed over it</b>, the way the settings file and an answered
   * escalation already are. `writeFile` truncates before it fills, so a host killed between the two
   * leaves the SERVER reading a half-written prompt — and the server reads its prompts override-first
   * without a second opinion, so a truncated one is simply what the consultant is asked. Raised by two
   * reviewers on this story's plan round.</p>
   *
   * <p>A failure is swallowed the way the settings write's is, and for the same reason: this runs
   * from a keystroke pause, and a disk that will not take a file is not something a panel can fix by
   * interrupting somebody about it. Nothing claims the prompt was saved — the box is repainted from
   * the FILE, so a write that did not land shows as the words coming back on the next paint.</p>
   */
  async saveConsultPrompt(value: unknown): Promise<void> {
    await this.savePromptWrite(consultPromptWrite(value));
  }

  /** The write a caller has already DECIDED — the question prompts decide theirs against the shipped words. */
  async savePromptWrite(write: ConsultPromptWrite): Promise<void> {
    const target = vscode.Uri.joinPath(this.dataDir, ...this.path);
    try {
      if (write.kind === 'remove') {
        // Removing an override that was never written is the ORDINARY case, not an error — and it is
        // the ONLY one this swallows. It used to swallow every rejection, so a permission failure or
        // a provider error left the old prompt in force while the panel cleared its warning and the
        // restore looked as though it had worked. (CodeRabbit, on the pull request.)
        try {
          await vscode.workspace.fs.delete(target);
        } catch (error) {
          if (!(error instanceof vscode.FileSystemError) || error.code !== 'FileNotFound') {
            throw error;
          }
        }
        this.written('');
        return;
      }
      // The shared atomic write: beside it and renamed over it, the temporary removed on a failure, and — never the
      // missing NAMED data root (E5.0/E5.7 of paths per side) — the guard asked and the folder made through the one
      // maker, which never makes a named root. It replaced VS Code's write and rename here, which make missing parent
      // folders: a root removed after the guard was made again by the write.
      await writeFileAtomically(target.fsPath, write.text);
      this.written(write.text);
    } catch (e) {
      this.reportPromptFailure(e instanceof Error ? e.message : String(e));
    }
  }

  /** The file is what was asked for. The situation of an earlier failure is over, so one after this is news rather than a repeat; and the pages are told. */
  private written(text: string): void {
    this.promptWriteFailed = '';
    sayPromptFileChange({ id: (this.path.at(-1) ?? '').replace(/\.md$/u, ''), text });
  }

  /**
   * Says, ONCE per distinct reason, that the consultant's prompt is not on disk.
   *
   * <p>The durable-status rule pointed at a text box: an action that failed must not look like one
   * that succeeded, and this one used to be swallowed entirely — a read-only data directory left a
   * person typing into a box whose words no consultation would ever read. Once per reason, and
   * cleared by the next successful write, because this runs from a keystroke PAUSE: a message per
   * pause over one unwritable disk is the other way to make it unusable. Raised twice on this
   * story's code round, in two roles.</p>
   */
  private reportPromptFailure(why: string): void {
    if (this.promptWriteFailed === why) {
      return;
    }
    this.promptWriteFailed = why;
    void notify({
      as: 'warning',
      class: 'failure',
      source: 'consultant',
      code: 'consultant-prompt-not-saved',
      title: `${this.what} could not be saved, so the previous one is still in use: ${why}`,
      detail: why,
    });
  }
}

/** VS Code's name for a missing file, and Node's. */
const NOT_THERE: ReadonlySet<unknown> = new Set(['FileNotFound', 'ENOENT']);

export const isNotThere = (error: unknown): boolean => NOT_THERE.has((error as { readonly code?: unknown } | undefined)?.code);
