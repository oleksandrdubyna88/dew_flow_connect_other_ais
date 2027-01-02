/**
 * What a person has answered to a round of manual tests and not sent yet (issue #1264): on the disk of this PC, so that a closed panel or a restarted window loses nothing. Checking may
 * take a day. A folder for each round, by its number and the hash of its text; the pictures are files of their own, so a typed word does not write them again.
 */
import { createHash } from 'node:crypto';
import { mkdir, readdir, readFile, rename, rm, stat, writeFile } from 'node:fs/promises';
import { join } from 'node:path';
import type { GateSentPicture } from './gatePictures';

export interface DraftAnswer {
  /** One of the answers, or '' for none. */
  readonly answer: string;
  readonly words: string;
  readonly pictures: readonly GateSentPicture[];
}

export type ManualDraft = Readonly<Record<string, DraftAnswer>>;

export const NO_ANSWER: DraftAnswer = { answer: '', words: '', pictures: [] };
/** A draft that nobody sent is kept this long after its last change. */
export const DRAFT_DAYS = 30;
const DAY_MS = 24 * 60 * 60 * 1000;
const FILE = 'draft.json';
const pictureFile = (n: number): string => `picture-${n}.txt`;

interface Stored {
  readonly answer: string;
  readonly words: string;
  readonly pictures: readonly { readonly n: number; readonly type: string; readonly text: string }[];
}

export class ManualDrafts {
  /** One change after another: the last one wins on the disk as on the page. */
  private writes: Promise<unknown> = Promise.resolve();

  constructor(private readonly folder: string, private readonly now: () => number = Date.now) {}

  private folderOf(key: string): string {
    return join(this.folder, createHash('sha256').update(key).digest('hex'));
  }

  /** The draft of a round; empty when there is none or it cannot be read. */
  async read(key: string): Promise<ManualDraft> {
    await this.writes.catch(() => undefined);
    const folder = this.folderOf(key);
    try {
      const stored = JSON.parse(await readFile(join(folder, FILE), 'utf8')) as Record<string, Stored>;

      return Object.fromEntries(await Promise.all(Object.entries(stored).map(async ([id, one]) => [id, await withPictures(folder, one)] as const)));
    } catch {
      return {};
    }
  }

  /** Keeps the draft. It rejects when the disk refuses, so that the page can say it. */
  write(key: string, draft: ManualDraft): Promise<void> {
    return this.next(() => this.keep(this.folderOf(key), draft));
  }

  drop(key: string): Promise<void> {
    return this.next(() => rm(this.folderOf(key), { recursive: true, force: true }));
  }

  /** Takes away the drafts that nobody touched for {@link DRAFT_DAYS} days. */
  prune(): Promise<void> {
    return this.next(async () => {
      const names = await readdir(this.folder).catch(() => []);
      await Promise.all(names.map((name) => this.pruneOne(join(this.folder, name))));
    });
  }

  private async pruneOne(folder: string): Promise<void> {
    const at = await stat(join(folder, FILE)).catch(() => stat(folder));
    if (this.now() - at.mtimeMs > DRAFT_DAYS * DAY_MS) {
      await rm(folder, { recursive: true, force: true });
    }
  }

  private next(work: () => Promise<void>): Promise<void> {
    const mine = this.writes.catch(() => undefined).then(work);
    this.writes = mine;

    return mine;
  }

  private async keep(folder: string, draft: ManualDraft): Promise<void> {
    await mkdir(folder, { recursive: true, mode: 0o700 });
    const there = new Set(await readdir(folder));
    const pictures = Object.values(draft).flatMap((one) => one.pictures);
    // A picture is never changed, only added or taken away; its number may come back for another one after the first has gone from the disk.
    await Promise.all(pictures.filter((one) => !there.has(pictureFile(one.n))).map((one) => writeFile(join(folder, pictureFile(one.n)), one.base64, { mode: 0o600 })));
    const stored = Object.fromEntries(Object.entries(draft).map(([id, one]) => [id, { ...one, pictures: one.pictures.map(({ n, type, text }) => ({ n, type, text })) }]));
    await writeFile(join(folder, `${FILE}.new`), JSON.stringify(stored), { mode: 0o600 });
    await rename(join(folder, `${FILE}.new`), join(folder, FILE));
    const kept = new Set([FILE, ...pictures.map((one) => pictureFile(one.n))]);
    await Promise.all([...there].filter((name) => !kept.has(name)).map((name) => rm(join(folder, name), { force: true })));
  }
}

/** The answer with the bytes of its pictures; one whose file is gone is left out. */
async function withPictures(folder: string, { answer, words, pictures }: Stored): Promise<DraftAnswer> {
  const read = await Promise.all(pictures.map(async ({ n, type, text }) => {
    const base64 = await readFile(join(folder, pictureFile(n)), 'utf8').catch(() => '');

    return base64 === '' ? [] : [{ n, type, base64, text }];
  }));

  return { answer, words, pictures: read.flat() };
}
