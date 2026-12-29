import { randomBytes } from 'node:crypto';
import { IMAGE_FORMATS, type ImageFormat } from './clipboardImage';

/**
 * The script that keeps a pasted image where a session runs (issue #1187): one private file in a private folder of the session's own user.
 *
 * <p>It is sent WHOLE on the stdin of `/bin/sh`, image included, so no byte of the image is in an argv (other accounts of a machine can read that). Only three values are put into it, each checked here:
 * a random name, a format of four, and a number.</p>
 *
 * <p>The folder is `~/.coai-images`: a symlink, or a folder of somebody else, is refused; the script works inside it by relative names. An image is written under a `.part` name, its size is compared,
 * and only then it gets its name. Before each new image, files of OUR names that are a day old go; nothing else in the folder is touched. Claude Code reads an image when its path is pasted, so a day is
 * more than enough; the last image stays until the next one is sent.</p>
 */

/** The folder of the images, in the home of the session's user. */
export const IMAGE_FOLDER = '.coai-images';

const NAME = /^[0-9a-f]{32}$/u;

/** A new random name: 32 hex digits. */
export const imageName = (): string => randomBytes(16).toString('hex');

/** `find`'s pattern of our names with one ending. */
const patternOf = (ending: string): string => `-name '${'[0-9a-f]'.repeat(32)}.${ending}'`;

const OURS = [...IMAGE_FORMATS, 'part'].map(patternOf).join(' -o ');

/** The word before the path of a stored image. */
const STORED = 'coai-image-stored ';

/** The whole script for `/bin/sh`. Throws for a name or a format that is not of its class: no other text reaches a shell. */
export function storeScript(image: { readonly format: ImageFormat; readonly bytes: Buffer }, name: string): string {
  if (!NAME.test(name) || !IMAGE_FORMATS.includes(image.format)) {
    throw new Error('An image is stored only under a random name and a known format.');
  }

  return `umask 077
LC_ALL=C; export LC_ALL
part=${name}.part; file=${name}.${image.format}
no() { echo "coai-image-failed $1"; exit 1; }
cd -P -- "\${HOME:?}" || no home
[ ! -L ${IMAGE_FOLDER} ] || no folder
[ -d ${IMAGE_FOLDER} ] || mkdir -m 700 ${IMAGE_FOLDER} || no folder
home=$(pwd -P)
cd -P ./${IMAGE_FOLDER} || no folder
here=$(pwd -P)
[ "$here" = "\${home%/}/${IMAGE_FOLDER}" ] || no folder
me=$(id -u)
[ -n "$(find . ! -name . -prune -o -user "$me" -print)" ] || no owner
case $here in *[!A-Za-z0-9/._@+-]*) no path;; esac
chmod 700 . || no folder
find . ! -name . -prune -type f -user "$me" -links 1 -mtime +0 \\( ${OURS} \\) -exec rm -f -- {} +
trap 'rm -f -- "$part"' EXIT
trap 'exit 1' HUP INT TERM
set -C
base64 -d > "$part" <<'COAI_IMAGE_END' || no decode
${image.bytes.toString('base64').replace(/.{76}/gu, '$&\n')}
COAI_IMAGE_END
[ "$(($(wc -c < "$part")))" -eq ${image.bytes.length} ] || no size
[ ! -e "$file" ] && mv -- "$part" "$file" || no name
echo "${STORED}$here/$file"
`;
}

/** The class of a path that may be pasted: absolute, letters, digits and `/ . _ @ + -` only (so no control character, no Enter, no space), no `..`, and the ending of the format. */
const PATH = /^\/[A-Za-z0-9/._@+-]{1,1023}$/u;

/** Whether `path` is one that may be pasted into a terminal for an image of `format`. */
export const isImagePath = (path: unknown, format: ImageFormat): path is string =>
  typeof path === 'string' && PATH.test(path) && !path.split('/').includes('..') && path.endsWith(`.${format}`);

/** The path that the script printed, when it is the file it was asked for. */
export function storedPath(stdout: string, name: string, format: ImageFormat): string | undefined {
  const line = stdout.split('\n').find((one) => one.startsWith(STORED));
  const path = line?.slice(STORED.length).trimEnd();

  return isImagePath(path, format) && path.endsWith(`/${IMAGE_FOLDER}/${name}.${format}`) ? path : undefined;
}
