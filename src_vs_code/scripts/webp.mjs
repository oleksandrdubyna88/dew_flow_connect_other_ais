/** The blocks of a WebP file, and a moving WebP made of still ones: what the browser cannot write itself (issue #1275). */
const chunk = (name, body) => {
  const head = Buffer.alloc(8);
  head.write(name, 0, 'latin1');
  head.writeUInt32LE(body.length, 4);

  return Buffer.concat([head, body, Buffer.alloc(body.length % 2)]);
};
const u24 = (n) => Buffer.from([n & 255, (n >> 8) & 255, (n >> 16) & 255]);

export function blocksOf(file) {
  if (file.toString('latin1', 0, 4) !== 'RIFF' || file.toString('latin1', 8, 12) !== 'WEBP') { throw new Error('not a WebP file'); }
  const blocks = [];
  for (let at = 12; at + 8 <= file.length;) {
    const size = file.readUInt32LE(at + 4);
    blocks.push({ name: file.toString('latin1', at, at + 4), body: file.subarray(at + 8, at + 8 + size) });
    at += 8 + size + (size % 2);
  }

  return blocks;
}

const container = (blocks) => { const body = Buffer.concat([Buffer.from('WEBP', 'latin1'), ...blocks]); return Buffer.concat([chunk('RIFF', body).subarray(0, 8), body]); };

/** A still with its image alone: the browser adds a colour profile, and a picture says nothing about where it was made. Without one it is sRGB, which the page draws in. */
export function bare(file) {
  const image = blocksOf(file).filter(({ name }) => ['VP8 ', 'VP8L'].includes(name)).map(({ name, body }) => chunk(name, body));
  if (image.length !== 1) { throw new Error('not one still picture'); }

  return container(image);
}

/** One moving picture of `frames` ({ file, ms }), all of one size, that starts again at its end. */
export function moving(frames, width, height) {
  const anmf = frames.map(({ file, ms }) => {
    const image = blocksOf(file).filter(({ name }) => ['VP8 ', 'VP8L', 'ALPH'].includes(name)).map(({ name, body }) => chunk(name, body));

    return chunk('ANMF', Buffer.concat([u24(0), u24(0), u24(width - 1), u24(height - 1), u24(ms), Buffer.from([2]), ...image]));
  });

  return container([chunk('VP8X', Buffer.concat([Buffer.from([2, 0, 0, 0]), u24(width - 1), u24(height - 1)])), chunk('ANIM', Buffer.from([255, 31, 31, 31, 0, 0])), ...anmf]);
}
