/** What the map of the gates (issue #1274) has of this window: its settings, the databases of rounds, and the pages that its buttons open. */
import * as vscode from 'vscode';

import type { GateMapHost } from './gateMapPanel';
import { helpLanguage, setHelpLanguage } from './helpPanel';
import { serverExists } from './installer';
import type { PanelProvider } from './panelProvider';
import { OWN } from './roundStores';
import { settingWritten } from './settingWrite';

export const gateMapHost = (context: vscode.ExtensionContext, { roundStores }: Pick<PanelProvider, 'roundStores'>, settings: GateMapHost['settings']): GateMapHost => ({
  settings,
  language: helpLanguage,
  keepLanguage: (language) => settingWritten(setHelpLanguage(language), 'map of the gates'),
  count: async (args, call) => {
    const asked = await roundStores.askForTheMap(args, call);
    const missing = asked.run.code !== 0 && asked.store.key === OWN && !(await serverExists(context.globalStorageUri));

    return missing ? 'missing' : asked;
  },
  openSettings: (place) => { void vscode.commands.executeCommand('coai.openSettings', place); },
  openLog: (place) => { void vscode.commands.executeCommand('coai.showRounds', place); },
  install: async () => { await vscode.commands.executeCommand('coai.installServer'); },
});
