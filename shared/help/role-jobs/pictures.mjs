import { createRequire } from 'node:module';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

import { madeUp } from '../plans/pictures.mjs';

/** The table of Settings › Setup › Role models, with the lists that coai comes with (`shared/role-defaults.json`). */
const DEFAULTS = createRequire(import.meta.url)(path.join(path.dirname(fileURLToPath(import.meta.url)), '../../role-defaults.json'));

export async function pictures(kit) {
  const { readRoleModels } = kit.from('roleModels.js');
  const shipped = DEFAULTS.mainAi.claude;
  const answer = { roles: Object.fromEntries(Object.entries(shipped.roles).map(([role, models]) => [role, { models }])), complexityBands: shipped.complexityBands };

  const page = kit.settings('setup/roles', { settings: madeUp(kit), roleModels: readRoleModels(0, JSON.stringify(answer)) });

  // A little room above the table, so that the line over it is not in the picture.
  return { table: { html: page.replace('</head>', '<style nonce="render">table[data-role-models] { margin-top: 24px !important; }</style></head>'), width: 820, height: 900, cut: 'table[data-role-models]' } };
}
