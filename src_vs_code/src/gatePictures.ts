/**
 * The screenshots of a gate's note (issue #1255): what may be added, what goes to the server, and what it may answer.
 *
 * <p>The person pastes them in the panel. Their bytes live in the extension's memory until the panel is closed or the file is decided elsewhere (`gatePanel.ts`), and
 * travel through stdin only: no file is written on the way. `coai-mcp` checks them again and keeps them beside the gate file, where the agent reads them.</p>
 */
import { pastedImage } from './chatImage';
import { chooseResult, type GateChooseResult } from './gateChoose';
import { EX_UNKNOWN_MODE, type GateRow } from './gatesList';

const MB = 1024 * 1024;
/** The same limits as the server's (`GateImages.cs`). */
export const MOST_PICTURES = 5;
export const MOST_PICTURE_BYTES = 5 * MB;
export const MOST_BYTES_TOGETHER = 12 * MB;

/** A picture of the note: its number, which it keeps until the note is sent, and its bytes. */
export interface GatePicture {
  readonly n: number;
  readonly type: string;
  readonly base64: string;
}

/** A picture with the words that the person wrote under it. */
export interface GateSentPicture extends GatePicture {
  readonly text: string;
}

/** Why a picture was not added; each is a word of `gatePanelWords.ts`. */
export type PictureProblem = 'notPicture' | 'tooLarge' | 'tooMany' | 'tooLargeTogether';

const bytesIn = (base64: string): number => Math.floor(base64.length / 4) * 3 - (/=*$/.exec(base64)?.[0].length ?? 0);

/** How each type begins, in hex. A file that only says it is a picture is not one. */
const STARTS: Readonly<Record<string, RegExp>> = {
  'image/png': /^89504e470d0a1a0a/,
  'image/jpeg': /^ffd8ff/,
  'image/gif': /^474946383[79]61/,
  'image/webp': /^52494646.{8}57454250/,
};
const startsAs = (type: string, base64: string): boolean => STARTS[type]?.test(Buffer.from(base64.slice(0, 24), 'base64').toString('hex')) === true;

/** The type of a file's bytes, for a picture that is read back. */
export const typeOf = (bytes: Buffer): string | undefined => Object.keys(STARTS).find((type) => STARTS[type]!.test(bytes.subarray(0, 16).toString('hex')));

const NUMBERS: readonly number[] = Array.from({ length: 99 }, (_one, at) => at + 1);

/** The next number: a picture keeps its own when another one goes, because the note may name it. */
function nextNumber(pictures: readonly GatePicture[]): number {
  const next = Math.max(0, ...pictures.map((one) => one.n)) + 1;

  return next <= 99 ? next : NUMBERS.find((n) => pictures.every((one) => one.n !== n))!;
}

function problemOf(pictures: readonly GatePicture[], others: readonly GatePicture[], { type, base64 }: Pick<GatePicture, 'type' | 'base64'>): PictureProblem | undefined {
  const together = [...pictures, ...others].reduce((sum, one) => sum + bytesIn(one.base64), bytesIn(base64));
  const rules: readonly (readonly [boolean, PictureProblem])[] = [
    [!startsAs(type, base64), 'notPicture'], [bytesIn(base64) > MOST_PICTURE_BYTES, 'tooLarge'], [pictures.length >= MOST_PICTURES, 'tooMany'], [together > MOST_BYTES_TOGETHER, 'tooLargeTogether'],
  ];

  return rules.find(([broken]) => broken)?.[1];
}

/**
 * The pictures of a note with one more, or why it cannot be added.
 *
 * @param others the pictures that are sent together with these (the other answers of a round of manual tests): they share the numbers and the size, not the count
 */
export function withPicture(pictures: readonly GatePicture[], dataUrl: unknown, others: readonly GatePicture[] = []): { readonly added: GatePicture } | { readonly problem: PictureProblem } {
  const pasted = pastedImage(String(dataUrl));
  if (pasted === undefined) {
    return { problem: 'notPicture' };
  }
  const problem = problemOf(pictures, others, pasted);

  return problem === undefined ? { added: { n: nextNumber([...pictures, ...others]), ...pasted } } : { problem };
}

/** What the page says it sends: the numbers and the words. Nothing when it names a picture that is not here, or says it otherwise. */
export function sentPictures(pictures: readonly GatePicture[], said: unknown): readonly GateSentPicture[] | undefined {
  const named = Array.isArray(said) ? said : [];
  const sent = named.flatMap((raw: unknown) => {
    const { n, text } = Object(raw) as { n?: unknown; text?: unknown };
    const one = pictures.find((picture) => picture.n === n);

    return one === undefined ? [] : [{ ...one, text: typeof text === 'string' ? text : '' }];
  });

  return sent.length === named.length ? sent : undefined;
}

export const dataUrl = ({ type, base64 }: Pick<GatePicture, 'type' | 'base64'>): string => `data:${type};base64,${base64}`;

/** How long a choice with pictures may take: they may go over a slow line. */
export const PICTURES_MS = 120_000;

/** A mode of its own, so that a `coai-mcp` that does not know it records nothing. */
export const choosePicturesArgs = (row: GateRow, choice: string): string[] =>
  ['--gate-choose-images', '--file', row.fileId, '--sha256', row.sha256, '--choice', choice, '--in', '-'];

/** What goes to its stdin. */
export const choosePicturesInput = (note: string, images: readonly GateSentPicture[]): string =>
  JSON.stringify({ note, images: images.map(({ n, type, base64, text }) => ({ n, type, base64, text })) });

/** What it answered. An older server recorded nothing, so the pictures stay; a call that was cut off may have recorded the choice, and then only the next listing knows. */
export function choosePicturesResult(code: number, output: string): GateChooseResult {
  const said = chooseResult(code, output);
  if (code === EX_UNKNOWN_MODE) {
    return { ...said, done: false, say: 'oldServer' };
  }

  return code < 0 ? { ...said, say: 'notKnown' } : said;
}
