// The Prompts and Commands page, as the `pages` module hosts it (v2 epoch 4 E4 s3 t1, t2): its id, the messages its script may post and the real ports of the host that answers them.
// What is DECIDED (what may be written, what the server says) is `src/promptsPageHost.ts`, which names no `vscode`; this file is the one place that gives it a real server, a real disk
// and a real clipboard. The page's own script is `pages/prompts.ts` (`dist/pages/prompts.js`).
import * as vscode from 'vscode';
import { rm } from 'node:fs/promises';
import { writeFileAtomically } from '../../../src/atomicFile';
import { chatPromptPresetsFrom } from '../../../src/chatPresets';
import { coaiDataDir } from '../../../src/dataDir';
import { serverPath } from '../../../src/installer';
import { MAX_PROMPT_KIB } from '../../../src/promptCap';
import { PromptsHost, type PromptsPorts } from '../../../src/promptsPageHost';
import { spawnServer } from '../../../src/setupClients';
import type { PageDefinition } from './host';

export const PROMPTS_PAGE = 'prompts';

/** One reader process is short (it reads files and writes one object); a generous ceiling for a cold start, and no more. */
const RUN_CAP_MS = 20_000;
export const NOT_INSTALLED = 'The server is not installed on this side: install it from the sidebar menu, then open this page again.';

const ID_FIELD = { kind: 'string', max: 120 } as const;
/** The name the page gives one Save or Restore; the host's answer to it carries the same name back. */
const REF_FIELD = { kind: 'string', max: 40 } as const;

function realPorts(context: vscode.ExtensionContext): PromptsPorts {
  return {
    run: (args) => {
      const binary = serverPath(context.globalStorageUri);
      if (binary === undefined) {
        return Promise.reject(new Error(NOT_INSTALLED));
      }

      return spawnServer(binary.fsPath)(args, RUN_CAP_MS);
    },
    presets: () => {
      const config = vscode.workspace.getConfiguration('coai');
      const legacy = config.get('chatPrompt');

      return chatPromptPresetsFrom(config.get('chatPromptPresets'), typeof legacy === 'string' ? legacy : '').map((one) => ({ id: one.id, name: one.name, text: one.text }));
    },
    dataDir: coaiDataDir,
    write: writeFileAtomically,
    remove: (path) => rm(path, { force: true }),
    copy: (text) => Promise.resolve(vscode.env.clipboard.writeText(text)),
    openSetting: () => Promise.resolve(vscode.commands.executeCommand('coai.editChatPresets')).then(() => undefined),
  };
}

export function promptsPage(context: vscode.ExtensionContext): PageDefinition {
  const host = new PromptsHost(realPorts(context));

  return {
    id: PROMPTS_PAGE,
    title: 'Prompts and Commands',
    messages: {
      ready: {},
      save: { id: ID_FIELD, text: { kind: 'string', max: MAX_PROMPT_KIB * 1024 }, ref: REF_FIELD },
      restore: { id: ID_FIELD, ref: REF_FIELD },
      copy: { kind: { kind: 'string', max: 10 }, id: ID_FIELD },
      openSetting: {},
    },
    handle: (message, send) => host.handle(message, send),
  };
}
