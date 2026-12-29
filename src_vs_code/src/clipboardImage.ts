import { win32 } from 'node:path';
import { argvFor } from './selectionCapture';

/**
 * The image on the clipboard of the person's Windows computer (issue #1187). The editor's own clipboard API is text only, so one fixed PowerShell script reads it, for an extension host on Windows and
 * for one inside WSL.
 *
 * <p>The image is a screenshot, so it is private: it comes back on stdout only. No file is written on this computer, nothing of it is logged, and the script gets no value from anywhere (it is one
 * constant, sent encoded). What the script says is not believed: {@link imageOf} looks at the bytes again.</p>
 */

/** The formats Claude Code reads, by the extension their file gets. */
export const IMAGE_FORMATS = ['png', 'jpg', 'gif', 'webp'] as const;
export type ImageFormat = (typeof IMAGE_FORMATS)[number];

/** The largest image that is sent: 3 MiB, which is 4 MiB of base64. */
export const MAX_IMAGE_BYTES = 3 * 1024 * 1024;

/** The largest copied file that is opened at all (a bigger picture is made smaller as a JPEG). */
const MAX_FILE_BYTES = 32 * 1024 * 1024;

/** The ceilings of the script: its time, and its answer (the base64 of the largest image and the status word). */
export const CLIPBOARD_MS = 20_000;
export const CLIPBOARD_CHARS = Math.ceil(MAX_IMAGE_BYTES / 3) * 4 + 1024;

export interface ClipboardImage {
  readonly format: ImageFormat;
  readonly bytes: Buffer;
}

/** What the clipboard came to: an image, or the sentence that says why there is none. */
export type ClipboardAnswer = { readonly kind: 'image'; readonly image: ClipboardImage } | { readonly kind: 'none'; readonly sentence: string };

/**
 * The functions of the script. `Answer` takes a data object, so they can be tried with a made picture and without the clipboard of anybody. A picture over the limit is drawn once as a JPEG on white; WebP has
 * no decoder in GDI+, so a large WebP is `large`.
 */
export const CLIPBOARD_FUNCTIONS = `
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$max = ${MAX_IMAGE_BYTES}
$maxFile = ${MAX_FILE_BYTES}
function Say([string]$word) { [Console]::Out.Write('coai-image ' + $word) }
function IsImage([byte[]]$b) {
  if ($b.Length -lt 12) { return $false }
  $h = [BitConverter]::ToString($b, 0, 12)
  return $h.StartsWith('89-50-4E-47-0D-0A-1A-0A') -or $h.StartsWith('FF-D8-FF') -or $h.StartsWith('47-49-46-38') -or ($h.StartsWith('52-49-46-46') -and $h.EndsWith('57-45-42-50'))
}
function Encoded([System.Drawing.Image]$image, [bool]$jpeg) {
  $out = New-Object System.IO.MemoryStream
  if (-not $jpeg) { $image.Save($out, [System.Drawing.Imaging.ImageFormat]::Png); return ,$out.ToArray() }
  $flat = New-Object System.Drawing.Bitmap $image.Width, $image.Height, ([System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
  $draw = [System.Drawing.Graphics]::FromImage($flat)
  $draw.Clear([System.Drawing.Color]::White)
  $draw.DrawImage($image, 0, 0, $image.Width, $image.Height)
  $draw.Dispose()
  $codec = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq 'image/jpeg' }
  $with = New-Object System.Drawing.Imaging.EncoderParameters 1
  $with.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter ([System.Drawing.Imaging.Encoder]::Quality), ([long]85)
  $flat.Save($out, $codec, $with)
  $flat.Dispose()
  return ,$out.ToArray()
}
function Fit([byte[]]$b) {
  if (-not (IsImage $b)) { Say 'not-an-image'; return }
  if ($b.Length -gt $max) {
    try { $b = Encoded ([System.Drawing.Image]::FromStream((New-Object System.IO.MemoryStream (,$b)))) $true } catch { Say 'large'; return }
  }
  if ($b.Length -gt $max) { Say 'large'; return }
  Say ('ok ' + [Convert]::ToBase64String($b))
}
function FromFile([string]$path) {
  if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { Say 'not-an-image'; return }
  if ((Get-Item -LiteralPath $path -Force).Length -gt $maxFile) { Say 'large'; return }
  Fit ([System.IO.File]::ReadAllBytes($path))
}
function Answer($data) {
  if ($null -eq $data) { Say 'none'; return }
  $png = $data.GetData('PNG')
  if ($png -is [System.IO.MemoryStream]) { Fit $png.ToArray(); return }
  $files = $data.GetData([System.Windows.Forms.DataFormats]::FileDrop)
  if ($null -ne $files) {
    if (@($files).Count -ne 1) { Say 'many'; return }
    FromFile @($files)[0]
    return
  }
  $bitmap = $data.GetData([System.Windows.Forms.DataFormats]::Bitmap)
  if ($bitmap -is [System.Drawing.Image]) { Fit (Encoded $bitmap $false); return }
  Say 'none'
}
`;

/** The whole script. */
export const CLIPBOARD_SCRIPT = `${CLIPBOARD_FUNCTIONS}
Answer ([System.Windows.Forms.Clipboard]::GetDataObject())
`;

/** Windows PowerShell from inside WSL. */
const POWERSHELL_FROM_WSL = '/mnt/c/Windows/System32/WindowsPowerShell/v1.0/powershell.exe';

/** The window, as far as its clipboard goes (`LocalWindow` of `sessionsLocal.ts`, which stores the image and so imports this file). */
type ClipboardWindow = { readonly kind: 'windows'; readonly system32: string } | { readonly kind: 'wsl' | 'unix' };

/** The program and the words that read the clipboard from this window, or `undefined` when this extension host is on no Windows computer. */
export function clipboardRun(window: ClipboardWindow): { readonly file: string; readonly args: readonly string[] } | undefined {
  const file = window.kind === 'windows' ? win32.join(window.system32, 'WindowsPowerShell', 'v1.0', 'powershell.exe') : POWERSHELL_FROM_WSL;

  return window.kind === 'unix' ? undefined : { file, args: ['-Sta', ...argvFor(CLIPBOARD_SCRIPT)] };
}

const ascii = (bytes: Buffer, from: number, to: number): string => bytes.toString('latin1', from, to);

/** The signature of each format. */
const SIGNATURES: readonly (readonly [ImageFormat, (bytes: Buffer) => boolean])[] = [
  ['png', (bytes) => ascii(bytes, 0, 8) === '\x89PNG\r\n\x1a\n'],
  ['jpg', (bytes) => ascii(bytes, 0, 3) === '\xff\xd8\xff'],
  ['gif', (bytes) => /^GIF8[79]a$/u.test(ascii(bytes, 0, 6))],
  ['webp', (bytes) => ascii(bytes, 0, 4) === 'RIFF' && ascii(bytes, 8, 12) === 'WEBP'],
];

/** The format of an image, by its bytes; `undefined` for anything else. */
export const formatOf = (bytes: Buffer): ImageFormat | undefined => SIGNATURES.find(([, fits]) => fits(bytes))?.[0];

const none = (sentence: string): ClipboardAnswer => ({ kind: 'none', sentence });

export const NO_IMAGE = 'The clipboard holds no image. Take a screenshot or copy one picture, then press the button again.';
export const NOT_AN_IMAGE = 'What was copied is not a PNG, JPEG, GIF or WebP image, so nothing was sent.';
export const TOO_LARGE = 'The image is larger than 3 MB, also as a JPEG, so nothing was sent. Copy a smaller part of it.';
export const ONE_FILE = 'More than one file was copied. Copy one picture, then press the button again.';
export const UNREADABLE = 'The clipboard could not be read, so nothing was sent. Copy the image again and press the button again.';
export const NOT_SUPPORTED = 'coai can read an image from the clipboard only in a window on Windows, or in a WSL window of that computer. Nothing was sent.';

/** The sentence of each status word that is not an image. */
const WORDS: ReadonlyMap<string, string> = new Map([['none', NO_IMAGE], ['not-an-image', NOT_AN_IMAGE], ['large', TOO_LARGE], ['many', ONE_FILE]]);

/** The image in bytes that somebody calls an image: its format by the bytes, and a size in the limit; else the refusal. */
export function imageOf(bytes: Buffer): ClipboardAnswer {
  const format = formatOf(bytes);
  if (format === undefined) {
    return none(NOT_AN_IMAGE);
  }

  return bytes.length > MAX_IMAGE_BYTES ? none(TOO_LARGE) : { kind: 'image', image: { format, bytes } };
}

/** Reads what the script wrote. Its bytes are looked at again, whatever its word says. */
export function clipboardAnswer(stdout: string): ClipboardAnswer {
  const image = /^coai-image ok ([A-Za-z0-9+/=]+)\s*$/u.exec(stdout);
  if (image !== null) {
    return imageOf(Buffer.from(image[1], 'base64'));
  }

  return none(WORDS.get(stdout.replace(/^coai-image /u, '').trim()) ?? UNREADABLE);
}
