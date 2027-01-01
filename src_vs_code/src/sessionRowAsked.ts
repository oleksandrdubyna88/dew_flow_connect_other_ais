import type { SessionsController } from './sessionsController';

/** A saved session that another page names by its record (“Go to …” of a gate file, issue #1254), not by a row of the view. */
interface NamedRecord {
  readonly hostEntryId: string;
  readonly sessionName: string;
}

const isNamedRecord = (asked: unknown): asked is NamedRecord => {
  const { hostEntryId, sessionName } = Object(asked) as Partial<Record<keyof NamedRecord, unknown>>;

  return typeof hostEntryId === 'string' && typeof sessionName === 'string';
};

/** The row that a command is for. The view may never have been shown in this window: then its rows are read first. */
export async function rowAsked(controller: Pick<SessionsController, 'rowKeyOf' | 'items'>, asked: unknown): Promise<unknown> {
  if (!isNamedRecord(asked)) {
    return asked;
  }
  const row = (): string | undefined => controller.rowKeyOf(asked.hostEntryId, asked.sessionName);
  if (row() === undefined) {
    await controller.items();
  }

  return { id: row() };
}
