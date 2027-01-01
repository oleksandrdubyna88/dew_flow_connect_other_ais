/** The pictures of a sent note, read back from this side's data folder for the panel (issue #1255). */
import { lstat, readFile } from 'node:fs/promises';
import { dirname, join } from 'node:path';
import type { GateNotePicture, GateRow } from './gatesList';
import { dataUrl, MOST_PICTURE_BYTES, MOST_PICTURES, typeOf } from './gatePictures';

/** A picture for the page; without `src` its file is missing, or is no picture. */
export interface ShownPicture {
  readonly n: number;
  readonly src?: string;
}

/** Only a plain file in the `note-images` folder beside the gate page, whatever a listing says, and no folder that a link stands for. */
async function isOwnPicture(row: GateRow, path: string): Promise<boolean> {
  const own = join(dirname(row.path), 'note-images');

  return dirname(path) === own && (await lstat(own)).isDirectory();
}

/** The bytes of a picture, or none for what this page does not show. */
async function bytesOf(row: GateRow, path: string): Promise<Buffer> {
  if (!(await isOwnPicture(row, path))) {
    return Buffer.alloc(0);
  }
  const file = await lstat(path);

  return file.isFile() && file.size <= MOST_PICTURE_BYTES ? readFile(path) : Buffer.alloc(0);
}

async function srcOf(row: GateRow, path: string): Promise<string | undefined> {
  const bytes = await bytesOf(row, path);
  const type = typeOf(bytes);

  return type === undefined ? undefined : dataUrl({ type, base64: bytes.toString('base64') });
}

async function shown(row: GateRow, one: GateNotePicture): Promise<ShownPicture> {
  const src = await srcOf(row, one.path ?? '').catch(() => undefined);

  return src === undefined ? { n: one.n } : { n: one.n, src };
}

export const picturesOnDisk = (row: GateRow): Promise<readonly ShownPicture[]> => Promise.all((row.side === undefined ? row.images ?? [] : []).slice(0, MOST_PICTURES).map((one) => shown(row, one)));
