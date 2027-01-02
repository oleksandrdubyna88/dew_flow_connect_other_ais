#!/usr/bin/env node
/** After `npm run bundle`: fails when the package would leave out a language of the help or a picture that an article shows (issue #1275). */
import { spawnSync } from 'node:child_process';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

import { LANGUAGES, readHelp } from './prepare-help.mjs';

const EXTENSION = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const listed = spawnSync(process.execPath, [path.join(EXTENSION, 'node_modules/@vscode/vsce/vsce'), 'ls', '--no-dependencies'], { cwd: EXTENSION, encoding: 'utf8' });
if (listed.status !== 0) { console.error(`help-in-package: vsce did not list the package: ${listed.stderr.slice(0, 500)}`); process.exit(1); }
const packed = new Set(listed.stdout.split(/\r?\n/).map((name) => name.trim().replaceAll('\\', '/')));
const needed = [
  ...LANGUAGES.map((lang) => `dist/help/${lang}.json`),
  ...readHelp(path.resolve(EXTENSION, '..')).flatMap(({ id, meta }) => Object.entries(meta.pictures ?? {}).flatMap(([name, { moving }]) => [`media/help/${id}/${name}.webp`, ...(moving ? [`media/help/${id}/${name}.moving.webp`] : [])])),
];
const missing = needed.filter((name) => !packed.has(name));
console.log(missing.length === 0 ? `help-in-package: all ${needed.length} files of the help are packed` : `help-in-package: not packed:\n  ${missing.join('\n  ')}`);
process.exitCode = missing.length === 0 ? 0 : 1;
