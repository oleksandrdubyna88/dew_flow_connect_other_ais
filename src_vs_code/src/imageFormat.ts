/** What an image is for "Paste image into Claude session" (issue #1187): the formats, by their bytes, and the largest size. */

/** The formats Claude Code reads, by the extension their file gets. */
export const IMAGE_FORMATS = ['png', 'jpg', 'gif', 'webp'] as const;
export type ImageFormat = (typeof IMAGE_FORMATS)[number];

/** The largest image that is sent: 3 MiB, which is 4 MiB of base64. */
export const MAX_IMAGE_BYTES = 3 * 1024 * 1024;

/** An image that was looked at: its format is the one of its bytes. */
export interface SessionImage {
  readonly format: ImageFormat;
  readonly bytes: Buffer;
}

const ascii = (bytes: Buffer, from: number, to: number): string => bytes.toString('latin1', from, to);

/** The signature of each format. */
const SIGNATURES: readonly (readonly [ImageFormat, (bytes: Buffer) => boolean])[] = [
  ['png', (bytes) => ascii(bytes, 0, 8) === '\x89PNG\r\n\x1a\n'],
  ['jpg', (bytes) => ascii(bytes, 0, 3) === '\xff\xd8\xff'],
  ['gif', (bytes) => /^GIF8[79]a$/u.test(ascii(bytes, 0, 6))],
  ['webp', (bytes) => ascii(bytes, 0, 4) === 'RIFF' && ascii(bytes, 8, 12) === 'WEBP'],
];

/** The image in `bytes`, whatever somebody calls it: its format by the bytes, and a size in the limit; else why not. */
export function imageIn(bytes: Buffer): SessionImage | 'not-an-image' | 'large' {
  const format = SIGNATURES.find(([, fits]) => fits(bytes))?.[0];
  if (format === undefined) {
    return 'not-an-image';
  }

  return bytes.length > MAX_IMAGE_BYTES ? 'large' : { format, bytes };
}
