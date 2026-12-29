import * as assert from 'node:assert/strict';
import * as fs from 'node:fs';
import * as path from 'node:path';
import * as vscode from 'vscode';

import { ids } from '../idsOfTheShell';
import { until, activated } from './hostHelpers';
import { thePermissionIsGivenAndWithdrawnThroughTheRealStores } from './terminalHostsScenario';

/**
 * The scenarios that run INSIDE a real extension host, against the extension as it ships.
 *
 * <p><b>The gap this begins to close.</b> the tests module notes mentions an extension host
 * fourteen times, and twelve of those are table rows ending <i>"NOT covered … which is the row
 * below"</i>. That row says there is no harness here, calls it the largest single gap in the
 * repository, and names `@vscode/test-electron` as what would close it. This is that.</p>
 *
 * <p><b>What a scenario is FOR.</b> Not for anything a value can answer — this repository's
 * architecture is decisions-as-values with a thin host layer, and `sonarExclusions.test.ts` asserts
 * that half stays a small minority. A scenario earns its seconds only where a value cannot reach:
 * a control actually drawn, an event actually raised, an extension actually activated. Anything a
 * pure function can answer stays a pure function, or this suite gets slower for nothing.</p>
 *
 * <p><b>Why `node:test` is not used here.</b> The runner inside an extension host has to hand a
 * pass/fail back to the launcher through a thrown error, and it runs inside Electron's main-world
 * module system rather than a plain Node process. The fifteen lines below are a way of REPORTING,
 * not a second test framework: there is still exactly one runner in this repository, and the
 * Definition of Done in the tail plan pins that `@vscode/test-cli` — which would have brought mocha
 * — was not added.</p>
 */

type Scenario = { readonly name: string; readonly run: () => Promise<void> };

/**
 * The settings file's text, or `undefined` in the instant it is being replaced.
 *
 * <p><b>Why a scenario needs this.</b> The thing under test is a writer whose whole job is to
 * REPLACE this file, and it publishes by renaming over it. `vscode.workspace.fs.rename(…,
 * { overwrite: true })` is not documented as atomic — the note in `extension.ts` beside the lock
 * says the disk provider checks for existence and then renames — so a reader can land in the
 * instant between. A bare `readFileSync` then throws `ENOENT` and the whole scenario fails with a
 * raw errno instead of an assertion, which is what it did on 2026-09-18 and what turned this job red
 * on runs whose code was fine.</p>
 *
 * <p>An absent file is NEVER "ready", in either direction. That is the property that keeps this from
 * weakening anything: were it read as empty text, the final wait — that the marker is GONE — would
 * be satisfied by the file simply not being there for a moment, which is the opposite of what it
 * asserts.</p>
 */
function settingsTextNow(file: string): string | undefined {
  try {
    return fs.readFileSync(file, 'utf8');
  } catch (reason) {
    if ((reason as NodeJS.ErrnoException).code === 'ENOENT') {
      return undefined;
    }

    throw reason;
  }
}

/** Waits for the settings file to EXIST and to say something, and hands back what it said. */
async function settingsUntil(
  file: string,
  ready: (text: string) => boolean,
  whatDidNotHappen: string,
): Promise<string> {
  let seen = '';
  await until(() => {
    const text = settingsTextNow(file);
    if (text === undefined) {
      return false;
    }

    seen = text;

    return ready(text);
  }, whatDidNotHappen);

  return seen;
}

const SCENARIOS: readonly Scenario[] = [
  {
    // THE SHELL'S HAND-OVER (v2 E2 S1). The shell registers every command, the sidebar view provider and the chat serializer;
    // the old activation runs on first use and must give each of them a handler instead of registering it a second time.
    // A command the shell owns and the old code never registered is a menu item that throws on first press, and the
    // test above cannot see it: the shell registered the name, so the host has it.
    name: 'the old activation hands the shell a handler for every command, the sidebar view and the chat serializer',
    run: async (): Promise<void> => {
      const extension = vscode.extensions.getExtension<{ readonly shell?: { readonly adoptedCommands: () => readonly string[]; readonly adoptedViewAndSerializer: () => boolean } }>('remsoftdev.connect-other-ais');
      assert.ok(extension !== undefined, 'the extension under test is not installed in this host');
      const first = await activated(extension);
      const again = await activated(extension);
      assert.ok(first.shell !== undefined, 'the legacy module offers no test door, so nothing below can be read');
      assert.equal(again.shell?.adoptedCommands().length, first.shell.adoptedCommands().length, 'a second start changed what was adopted');
      const manifest = JSON.parse(fs.readFileSync(path.join(extension.extensionPath, 'package.json'), 'utf8')) as { contributes: { commands: readonly { readonly command: string }[] } };
      // The commands of the sessions module (epoch 4 E2) are run by that module, which the old activation never loads; the shell itself registers them. The list is `SESSIONS_COMMANDS` of
      // shell/ids.ts, read from the extension under test, never a copy here.
      const sessionsModuleCommands = ids(extension.extensionPath).SESSIONS_COMMANDS;
      assert.ok(sessionsModuleCommands.includes('coai.createSession'), `SESSIONS_COMMANDS was not read from ${extension.extensionPath}/shell/ids.ts`);
      // The three page commands (coai.openPage, coai.openPromptsPage, coai.showPlans) are redirects to the Settings page since the "settings tabs" plan: the old activation owns Settings, so it hands
      // the shell a handler for them like for every other command, and only the sessions commands are left out.
      const declared = manifest.contributes.commands.map((one) => one.command).filter((one) => !sessionsModuleCommands.includes(one)).sort((a, b) => a.localeCompare(b));
      for (const command of ['coai.openPage', 'coai.openPromptsPage', 'coai.showPlans']) {
        assert.ok(declared.includes(command), `package.json declares no ${command}`);
      }

      assert.deepEqual([...first.shell.adoptedCommands()].sort((a, b) => a.localeCompare(b)), declared, 'the old activation and the manifest disagree about which commands exist');
      assert.equal(first.shell.adoptedViewAndSerializer(), true, 'the old activation gave the shell no sidebar view provider or no chat serializer');
    },
  },
  {
    name: 'a changed setting reaches the file the server reads, written by the extension itself',
    run: async (): Promise<void> => {
      // THE FLOW THIS STORY OWNS, end to end in a real editor. Everything else about the mirror is
      // tested as a value - the schedule against an injected clock, the payload against a pure
      // builder - and the one thing no value can answer is whether a person changing a setting in
      // THIS editor makes this extension write the file. That is the whole chain: the configuration
      // listener, the schedule, the lock, the rename. The 2026-09-16 incident lived inside it.
      const home = process.env['COAI_DATA_DIR'] ?? '';

      assert.ok(home.length > 0, 'the launcher did not give this host a data directory of its own');
      const extension = vscode.extensions.getExtension('remsoftdev.connect-other-ais');

      assert.ok(extension !== undefined, 'the extension under test is not installed in this host');
      await activated(extension);

      const file = path.join(home, 'settings.json');
      const config = (): vscode.WorkspaceConfiguration => vscode.workspace.getConfiguration('coai');

      // Activation mirrors once, so the file is the proof that the mirror ran at all.
      const before = await settingsUntil(
        file, () => true, 'the extension never wrote a settings file at all');

      assert.ok(!before.includes('COAI_MAX_CONCURRENCY'), 'the setting this scenario changes is already on');
      try {
        await config().update('maxConcurrency', 5, vscode.ConfigurationTarget.Global);
        await settingsUntil(
          file,
          (text) => text.includes('COAI_MAX_CONCURRENCY'),
          'the setting was changed and the file the server reads never followed, which is '
          + 'the defect of this story, in the one place no unit test can look',
        );
      } finally {
        await config().update('maxConcurrency', undefined, vscode.ConfigurationTarget.Global);
      }
      await settingsUntil(
        file,
        (text) => !text.includes('COAI_MAX_CONCURRENCY'),
        'returning the setting to its default left the old value in the file',
      );
    },
  },
  {
    // E2S1-H1 (E2.S1): the permission through the real globalState and the real folder — no permission, an Allow, a withdrawal file on the disk and its copy in the state row, and an Allow again that leaves its floor file. CI only: it cannot start here.
    name: 'the permission is given and withdrawn through the real globalState and the real folder, and the door follows it',
    run: thePermissionIsGivenAndWithdrawnThroughTheRealStores,
  },
];

/** The scenarios this launch runs. */
function scenariosForThisLaunch(): readonly Scenario[] {
  return SCENARIOS;
}

/**
 * The SETUP inside the editor, before any scenario (issue #1180): the extension under test is loaded into this host and activates.
 *
 * <p>A host without the extension, or one whose activation throws, would otherwise show up as every scenario failing at once — read as
 * a dozen regressions when it is one broken setup. So it fails here first, with a sentence that starts `setup:` and is printed before
 * the throw, so the log says it even when the launcher only reports "Test run failed".</p>
 */
async function theExtensionIsLoadedAndActivates(): Promise<void> {
  const id = 'remsoftdev.connect-other-ais';
  const extension = vscode.extensions.getExtension(id);
  let problem: string | undefined;
  if (extension === undefined) {
    problem = `setup: the extension did not load into the editor: ${id} is not among its ${vscode.extensions.all.length} extensions`;
  } else {
    try {
      await activated(extension);
    } catch (reason) {
      problem = `setup: the extension did not activate: ${reason instanceof Error ? reason.message : String(reason)}`;
    }
  }
  if (problem !== undefined) {
    console.error(problem);
    throw new Error(problem);
  }
  console.log(`  setup: ${id} ${extension?.packageJSON?.version ?? ''} is loaded and active`);
}

/**
 * Run them, and FAIL LOUDLY when there is nothing to run.
 *
 * <p>The launcher decides pass or fail by whether this throws. A suite that quietly finds no
 * scenarios would therefore report success — a green tick over nothing, which is the exact shape of
 * the rate-limited review check this repository has already been caught by. So an empty list is an
 * error, not a pass.</p>
 */
export async function run(): Promise<void> {
  const scenarios = scenariosForThisLaunch();
  assert.ok(scenarios.length > 0, 'no scenario was discovered, and an empty run is not a pass');
  await theExtensionIsLoadedAndActivates();

  const failures: string[] = [];
  for (const scenario of scenarios) {
    try {
      await scenario.run();
      console.log(`  ok  ${scenario.name}`);
    } catch (reason) {
      failures.push(`${scenario.name}: ${reason instanceof Error ? reason.message : String(reason)}`);
      console.log(`  FAIL ${scenario.name}`);
    }
  }
  console.log(`  ${scenarios.length - failures.length}/${scenarios.length} scenarios passed`);
  if (failures.length > 0) {
    throw new Error(`extension-host scenarios failed:\n  - ${failures.join('\n  - ')}`);
  }
}
