// Regenerates src/gateMap.generated.ts from shared/gate-map.json (issue #1274).
//
// An installed VSIX has no `shared/` directory, so the extension gets a generated copy, as it does of the built-in roles.
//   node scripts/generate-gate-map.mjs            writes the file
//   node scripts/generate-gate-map.mjs --check    writes nothing; exits 1 if it is behind (`generatedFilesAreCurrent.test.ts`)
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
export const SOURCE = path.resolve(here, '../../shared/gate-map.json');
export const OUTPUT = path.resolve(here, '../src/gateMap.generated.ts');

export function generated() {
  const { stops, transitions } = JSON.parse(fs.readFileSync(SOURCE, 'utf8'));

  return `// GENERATED FILE — do not edit by hand.
//
// Written by \`node scripts/generate-gate-map.mjs\` from \`shared/gate-map.json\`: the stops of the map of the gates, and what the
// server's RoundMachine really does between them (its test writes and compares that part).

export const GATE_MAP = ${JSON.stringify({ stops, transitions }, null, 2)} as const;
`;
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  if (!process.argv.includes('--check')) {
    fs.writeFileSync(OUTPUT, generated());
  } else if (!fs.existsSync(OUTPUT) || fs.readFileSync(OUTPUT, 'utf8').replaceAll('\r\n', '\n') !== generated()) {
    console.error('src/gateMap.generated.ts is behind shared/gate-map.json: run node scripts/generate-gate-map.mjs');
    process.exitCode = 1;
  }
}
