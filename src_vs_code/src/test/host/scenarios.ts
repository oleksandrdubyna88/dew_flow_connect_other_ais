import * as assert from 'node:assert/strict';
import * as fs from 'node:fs';
import * as path from 'node:path';
import * as vscode from 'vscode';

import { REVISION_SCHEME, RevisionDocuments, showCurrentFile } from '../../revisionOpen';
import { ChatPanels } from '../../chatPanels';
import { backToSource } from '../../chatReturnCommand';
import { conversationHooks } from '../../chatHooks';
import { signatureOf } from '../../renderAnswer';
import { threads, type Thread } from '../../chatThread';
import { ids } from '../idsOfTheShell';
import { until, registeredChat, activated } from './hostHelpers';
import { aClaudeLookingTabDoesNotTakeATerminalChat, backToATerminalInARealEditor } from './terminalReturnScenario';
import { aTerminalTakesBackItsConversationInARealEditor } from './terminalReattachScenario';
import { aRevisionInARealEditor } from './revisionScenario';
import { aDropAttachesAgainAndACleanEndDoesNotInARealEditor, anAttachRefusedTwiceEndsAttachedInARealEditor, anAttachThatCredsRefusesStopsTheTriesInARealEditor, anOldCredsIsTheUpdateStateInARealEditor, anotherNonZeroCodeAttachesNothingInARealEditor, exit127AfterAStartSaysClaudeWasNotFoundInARealEditor, resumeInARealEditor, theSessionsTreeCreateAndAttachInARealEditor } from './sessionsScenario';
import { aBugzCollectIsRefusedInARealEditor } from './bugzCollectScenario';
import { theDefaultPhrasesInARealEditor } from './defaultPhrasesScenario';
import { theMigrationKeysAreKnownInARealEditor } from './migrationKeysScenario';
import { theOnExhaustedMigrationCompletesInARealEditor } from './onExhaustedMigrationScenario';
import { MISSING_ROOT_LAUNCH, aFirstStartRaisesNoMissingPathNotice, aMissingNamedDataRootStaysAbsent } from './missingDataRootScenario';
import { aStillMissingPathIsSaidOnceAcrossSettingsChanges } from './missingPathSaidOnceScenario';
import { activationStampsThisSideInARealEditor } from './sideSeenScenario';
import { aTerminalPressTakesTheCopiedTextAndLeavesTheClipboard, theSkipListDefaultHoldsTheTerminalDoor } from './terminalCaptureScenario';
import { aPressOnACredsTerminalReachesTheBoundRoadOnce, theTerminalItemsFollowTheActiveTerminalAndTheAnswer } from './terminalDoorsScenario';
import { aWithdrawalOfAnotherWindowReachesTheOpenTab, aWriteIntoAFolderMadeAfterTheWatchStartedReachesTheOpenTab, theAccountsRoundRunsOnlyUnderThePermission, theIconOpensOneTabAndItsModelHoldsBothHosts, theWslPlacesAreInTheTabsModel } from './terminalAccountsScenario';
import { theConsentOfAHostIsKeptInTheRealGlobalState, theHostsStoreWritesTheListAndTheRefusalsFile, thePermissionIsGivenAndWithdrawnThroughTheRealStores } from './terminalHostsScenario';
import { theSkipListAddAppendsToTheUserSettingOnce } from './skipShellScenario';
import { twoCliPathFieldsKeepThisSidesValueInARealEditor } from './twoPathFieldsScenario';
import { theBackupSettingsReachTheServerInARealEditor } from './backupSettingsScenario';
import { aTypedPromptIsWrittenBeforeAPaintReadsIt } from './typedPromptScenario';
import { TYPING_LAUNCH, typingInTheRealSettingsPage } from './typingScenario';

/**
 * The scenarios that run INSIDE a real extension host, against the extension as it ships.
 *
 * <p><b>The gap this begins to close.</b> `research/module_tests.md` mentions an extension host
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

const FENCE = '```';

/**
 * An answer with two blocks in it, so "the whole answer" and "one block of it" are different strings.
 *
 * <p>If they were the same, a control wired to the wrong entry point would copy the right text by
 * accident and this whole file would prove nothing.</p>
 */
const ANSWER = [
  'Before the blocks.',
  '',
  `${FENCE}ts`,
  'const first = 1;',
  FENCE,
  '',
  `${FENCE}sh`,
  'echo second',
  FENCE,
].join('\n');

/** A sentinel that is on the clipboard BEFORE every press, so "nothing happened" is visible. */
const UNTOUCHED = 'coai-host-scenario: nothing was copied';

/**
 * A conversation the hooks can find, holding one question and one answer.
 *
 * <p>Cast rather than built whole: `Thread` has thirty-nine members and the copy path reads exactly
 * one of them, `messages`. `chatHost.test.ts` already does this (`{ title } as unknown as Thread`)
 * and this follows it rather than inventing a second shape. The cast is a promise to maintain by
 * hand, per the TypeScript doctrine — the promise here is small and stated: if the copy path ever
 * reads a second field, this scenario throws rather than lying.</p>
 */
function conversationHolding(messages: readonly { role: 'you' | 'model'; text: string }[]): object {
  const id = {};
  threads.set(id, { messages } as unknown as Thread);

  return id;
}

/**
 * Wait for the clipboard to stop saying the sentinel, or give up and say so.
 *
 * <p>The hooks return `void` — the copy is a promise the host consumes internally, and there is no
 * handle to await from out here. That is not a gap in the test: it is what a real press is, and
 * polling the clipboard is what a person watching the screen does. The deadline is what turns a
 * silent hang into a named failure.</p>
 */
async function copiedWithin(ms: number): Promise<string> {
  const until = Date.now() + ms;
  for (;;) {
    const held = await vscode.env.clipboard.readText();
    if (held !== UNTOUCHED) {
      return held;
    }
    if (Date.now() > until) {
      return UNTOUCHED;
    }
    await new Promise((settle) => { setTimeout(settle, 25); });
  }
}

/** Every press starts from a known clipboard, so what lands on it is this press and not the last one. */
async function pressing(act: () => void): Promise<string> {
  await vscode.env.clipboard.writeText(UNTOUCHED);
  act();

  return copiedWithin(5000);
}

/**
 * The same, for a press that must reach the clipboard NOT AT ALL.
 *
 * <p>Waiting for a change cannot prove an absence, so each attempt waits a fixed moment and reads
 * once. The window is generous next to a copy that lands in tens of milliseconds, and short enough
 * that a refusal does not cost five seconds of a run.</p>
 *
 * <p>It answers with the SENTENCE to fail with, or the empty string when nothing leaked — rather than
 * with the clipboard's contents — because the three outcomes are not one value: nothing happened, the
 * guard leaked, and somebody else wrote. A caller holding a string of text cannot tell them apart.</p>
 *
 * <p><b>And the scenario that uses this runs FIRST, which is part of the test rather than tidiness.</b>
 * `copyText.ts` re-asserts the newest text after a write it was overtaken during — a corrective write,
 * added because one could otherwise settle last and restore text already copied past. That means a
 * copier from an EARLIER scenario can still write after this one has laid down its sentinel, and it
 * did: an early run of this file had this scenario fail on a break that cannot reach it. A press that
 * is refused writes nothing at all, so with nothing copied before it there is no corrective write in
 * flight to race.</p>
 */
async function pressingCopiesNothing(act: () => void, mustNotBe: string): Promise<string> {
  // THREE ATTEMPTS, because the clipboard is one per MACHINE and this is the only scenario asserting
  // that nothing reached it. Any write by anyone inside the window breaks that — a clipboard manager,
  // a person pressing Ctrl+C, or a second `npm run test:host` from another checkout, which is what
  // actually happened. Measured 2026-09-18: one run passes and two pass; THREE concurrent runs
  // reproduce it, and this is the only one of the three clipboard scenarios that breaks, because the
  // other two wait for a change they can RECOGNISE and this one waited for a change that must not
  // come from anywhere.
  //
  // So interference is RETRIED and a leak is not. A refused press writes nothing, so a re-press costs
  // nothing and the next attempt usually lands in a quiet window. What must never be retried away is
  // the real defect, which is why the answer's own text fails on sight.
  let interference = '';
  for (let attempt = 0; attempt < 3; attempt += 1) {
    await vscode.env.clipboard.writeText(UNTOUCHED);
    act();
    await new Promise((settle) => { setTimeout(settle, 1500); });
    const held = await vscode.env.clipboard.readText();
    if (held === UNTOUCHED) {
      return '';
    }
    if (held === mustNotBe) {
      return 'a press whose answer had gone still reached the clipboard, so the guard is not in the path';
    }
    interference = held.slice(0, 50);
  }

  // Three windows in a row spoiled. NOT passed — a scenario that cannot observe anything must not
  // report success, which is what a green tick over nothing looks like. Named so the reader re-runs it
  // alone instead of going to look at the guard.
  return 'could not be measured here: something outside this run wrote to the clipboard in all three '
    + `attempts (${interference}). Another test:host, or a clipboard manager. Run it alone.`;
}

/**
 * The settings file's text, or `undefined` in the instant it is being replaced.
 *
 * <p><b>Why a scenario needs this.</b> The thing under test is a writer whose whole job is to
 * REPLACE this file, and it publishes by renaming over it. `vscode.workspace.fs.rename(…,
 * { overwrite: true })` is not documented as atomic — the note in `extension.ts` beside the lock
 * says the disk provider checks for existence and then renames — so a reader can land in the
 * instant between. A bare `readFileSync` then throws `ENOENT` and the whole scenario fails with a
 * raw errno instead of an assertion, which is what it did on 2026-09-18 and what has been resetting
 * the twenty-run promotion streak this job is counting towards.</p>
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

/** Every scenario, named explicitly. A glob that matches nothing is a pass, which is the whole trap. */

/** The throwaway folder this run was launched against — never anybody's own workspace. */
function workspaceRoot(): string {
  const folder = vscode.workspace.workspaceFolders?.[0];
  assert.ok(folder !== undefined, 'the host was launched without a workspace folder');

  return folder.uri.fsPath;
}

const SCENARIOS: readonly Scenario[] = [
  {
    // research/PLAN_paths_per_side.md E5.7, the first-start guarantee: an existing named data directory raises no
    // missing-path notice. FIRST, before any scenario below names a path that is not there — the revision scenario's
    // `D:\old\claude.exe` is rightly said as missing, and a ledger read after it would blame the first start for that.
    // What it does and does not drive is in `missingDataRootScenario.ts`.
    name: 'a first start with an existing named data directory raises no setting-path-missing',
    run: aFirstStartRaisesNoMissingPathNotice,
  },
  {
    name: 'the extension activates, and every command its manifest declares is really registered',
    run: async (): Promise<void> => {
      const extension = vscode.extensions.getExtension('remsoftdev.connect-other-ais');

      assert.ok(extension !== undefined,
        'the extension under test is not installed in this host, so nothing below is about it');
      await activated(extension);
      assert.equal(extension.isActive, true, 'the extension did not activate');

      // WHAT THE MANIFEST PROMISES, against what the host actually has. A command declared and never
      // registered is a menu item that does nothing, and no test outside a host can see the
      // difference: the manifest parses, the source contains a `registerCommand`, and the two can
      // still be about different names. `module_tests.md` has carried "the command through a real
      // extension host — NOT covered" on row after row for exactly this.
      const manifest = JSON.parse(
        fs.readFileSync(path.join(extension.extensionPath, 'package.json'), 'utf8'),
      ) as { contributes?: { commands?: readonly { readonly command: string }[] } };
      const declared = (manifest.contributes?.commands ?? []).map((one) => one.command);
      const registered = new Set(await vscode.commands.getCommands(true));

      assert.ok(declared.length > 0, 'the manifest declares no commands at all, so this proves nothing');
      const missing = declared.filter((name) => !registered.has(name));

      assert.deepEqual(missing, [],
        `declared in the manifest and never registered, so the menu item does nothing: ${missing.join(', ')}`);
    },
  },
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
      // The three page commands (coai.openPage, coai.openPromptsPage, coai.showPlans) are redirects to the Settings page since research/PLAN_settings_tabs.md: the old activation owns Settings, so it hands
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
    // The gear, pressed for real (research/PLAN_settings_page.md, S3). Twice without waiting, because "one tab
    // per window" is a claim about the SECOND press; then closed and pressed again, because a host that
    // kept a disposed panel would reveal nothing. What is on the tab is the page tests' business — a host
    // cannot read a webview's DOM — so this asserts only what the host owns: how many tabs, and which.
    name: 'the gear opens ONE Settings tab, however often it is pressed, and opens it again once closed',
    run: async (): Promise<void> => {
      const settingsTabs = (): vscode.Tab[] => vscode.window.tabGroups.all
        .flatMap((group) => group.tabs)
        .filter((one) => one.input instanceof vscode.TabInputWebview && one.input.viewType.endsWith('coaiSettings'));

      const first = vscode.commands.executeCommand('coai.openSettings');
      const second = vscode.commands.executeCommand('coai.openSettings', 'gate');
      await Promise.all([first, second]);
      // The tab model follows a created panel asynchronously, so the tab is WAITED for — and then given a
      // moment in which a second one could land, because "exactly one" is a claim about that moment too.
      await until(() => settingsTabs().length > 0, 'the gear opened no Settings tab at all');
      await new Promise((resolve) => setTimeout(resolve, 500));
      assert.equal(settingsTabs().length, 1, 'a second press opened a second Settings tab');
      assert.equal(settingsTabs()[0]?.label, 'ConnectOtherAIs — Settings');

      await vscode.window.tabGroups.close(settingsTabs());
      await until(() => settingsTabs().length === 0, 'the Settings tab did not close');
      await vscode.commands.executeCommand('coai.openSettings', { not: 'a tab' });
      await until(() => settingsTabs().length === 1, 'after closing, the gear opened nothing: the host kept a disposed panel');
      await vscode.window.tabGroups.close(settingsTabs());
    },
  },
  {
    // The two pages that became Settings tabs (research/PLAN_settings_tabs.md, S-A..S-D), pressed for real. A host cannot read a webview's DOM, so what is asserted is what a host owns: which tabs exist, which
    // commands the manifest puts in the panel's title bar, and that the old commands still run. What a tab DRAWS and does is the page tests' (embeddedPageScript, promptsPage, plansPage).
    name: 'the old Prompts and Plans commands open the ONE Settings tab, never a coaiPage panel; the panel title bar has neither button; the three commands stay declared',
    run: async (): Promise<void> => {
      const tabsOf = (viewType: string): vscode.Tab[] => vscode.window.tabGroups.all
        .flatMap((group) => group.tabs)
        .filter((one) => one.input instanceof vscode.TabInputWebview && one.input.viewType.endsWith(viewType));
      const extension = vscode.extensions.getExtension('remsoftdev.connect-other-ais');
      assert.ok(extension !== undefined, 'the extension under test is not installed in this host');
      await activated(extension);
      const manifest = JSON.parse(fs.readFileSync(path.join(extension.extensionPath, 'package.json'), 'utf8')) as { contributes: { commands: readonly { readonly command: string }[]; menus: Record<string, readonly { readonly command: string }[]> } };
      const bar = (manifest.contributes.menus['view/title'] ?? []).map((one) => one.command);
      for (const command of ['coai.openPromptsPage', 'coai.showPlans']) {
        assert.ok(!bar.includes(command), `the panel title bar still has a button for ${command}`);
        assert.ok(manifest.contributes.commands.some((one) => one.command === command), `${command} is no longer declared, so a keybinding or the palette loses it`);
      }

      for (const command of ['coai.openPromptsPage', 'coai.showPlans', 'coai.openPage']) {
        await vscode.commands.executeCommand(command, command === 'coai.openPage' ? 'plans' : undefined);
        await until(() => tabsOf('coaiSettings').length > 0, `${command} opened no Settings tab`);
        await new Promise((resolve) => setTimeout(resolve, 300));
        assert.equal(tabsOf('coaiSettings').length, 1, `${command} opened a second Settings tab`);
        assert.equal(tabsOf('coaiPage').length, 0, `${command} opened a separate page`);
      }
      await assert.rejects(async () => vscode.commands.executeCommand('coai.openPage', 'demo'), /legal pages: prompts, plans/);
      assert.equal(tabsOf('coaiPage').length, 0);
      await vscode.window.tabGroups.close(tabsOf('coaiSettings'));
      await until(() => tabsOf('coaiSettings').length === 0, 'the Settings tab did not close');
    },
  },
  {
    // The Question consultant, in a real editor (todo/PLAN_question_consultant.md, S4 acceptance 6). A host
    // cannot read a webview's DOM — what the tab DRAWS is the page tests' (qconsultSection, activeQuestions,
    // the bundled Questions tab) — so this drives what only a host can: the gear opening the Settings tab ON
    // the Question consultant section, a row written in this editor reaching the file the server reads, and
    // Show review rounds opening the page that holds the Questions tab.
    name: 'the Question consultant tab opens, a row set in this editor reaches the server, and the log page opens',
    run: async (): Promise<void> => {
      const tabsOf = (viewType: string): vscode.Tab[] => vscode.window.tabGroups.all
        .flatMap((group) => group.tabs)
        .filter((one) => one.input instanceof vscode.TabInputWebview && one.input.viewType.endsWith(viewType));
      const extension = vscode.extensions.getExtension('remsoftdev.connect-other-ais');
      assert.ok(extension !== undefined, 'the extension under test is not installed in this host');
      await activated(extension);

      await vscode.commands.executeCommand('coai.openSettings', 'questionconsultant');
      await until(() => tabsOf('coaiSettings').length === 1, 'the gear did not open the Settings tab on the Question consultant section');

      const home = process.env['COAI_DATA_DIR'] ?? '';
      assert.ok(home.length > 0, 'the launcher did not give this host a data directory of its own');
      const file = path.join(home, 'settings.json');
      const config = (): vscode.WorkspaceConfiguration => vscode.workspace.getConfiguration('coai');
      const row = { id: 'host-row', vendor: 'claude', runtime: 'claude', model: 'sonnet', baseUrl: '', executablePath: '', key: '', prompt: 'question-disk', enabled: true };
      try {
        await config().update('qconsultRows', [row], vscode.ConfigurationTarget.Global);
        await settingsUntil(file, (text) => text.includes('COAI_CONSASK_ROWS') && text.includes('host-row'),
          'a question-consultant row set in this editor never reached the file the server reads');
      } finally {
        await config().update('qconsultRows', undefined, vscode.ConfigurationTarget.Global);
      }
      await settingsUntil(file, (text) => !text.includes('COAI_CONSASK_ROWS'), 'removing the row left it in the file');
      await vscode.window.tabGroups.close(tabsOf('coaiSettings'));

      await vscode.commands.executeCommand('coai.showRounds');
      await until(() => tabsOf('coaiRoundsLog').length === 1, 'Show review rounds opened no page, so no Questions tab can be reached');
      await vscode.window.tabGroups.close(tabsOf('coaiRoundsLog'));
    },
  },
  {
    // The guard, wired. `answerCopy.test.ts` proves it refuses; this proves the refusal is what the
    // real press reaches. A hook that called the decision and then copied anyway would pass every
    // test in that file.
    name: 'a press on an answer the conversation has moved past copies nothing at all',
    run: async (): Promise<void> => {
      // The message at index 1 is the PERSON's turn now, which is the race the guard exists for: the
      // conversation moved on while the press was queued.
      const id = conversationHolding([
        { role: 'you', text: 'ask' },
        { role: 'you', text: 'and one more thing' },
      ]);
      const hooks = conversationHooks(new ChatPanels());

      // The second argument is what a LEAKING guard would have put there — the person's own turn.
      // Anything else on the clipboard came from outside this run; see `pressingCopiesNothing`.
      const wrong = await pressingCopiesNothing(() => {
        hooks.onCopyAnswer?.(id, 1, signatureOf(ANSWER));
      }, 'and one more thing');

      assert.equal(wrong, '', wrong);
    },
  },
  {
    // THE WIRING, which is the one thing no test outside a host can reach. `answerCopy.test.ts`
    // proves both entry points behave, and `chatHooks.ts` cannot be imported by that suite at all —
    // it takes `vscode` on line 3 — so which hook calls which entry point was covered by NOTHING.
    // Swapping them is a compile error since the entries stopped taking the same arguments, but a
    // type is not a test: a hook that resolved the wrong INDEX, forgot to call the copier, or
    // dropped the promise would compile perfectly and copy the wrong thing or nothing at all.
    //
    // In here `vscode` is real, so `conversationHooks` can simply be called, and the clipboard it
    // writes to is the actual system clipboard rather than a fake.
    name: 'a press on the ANSWER control puts that whole answer on the real clipboard',
    run: async (): Promise<void> => {
      const id = conversationHolding([{ role: 'you', text: 'ask' }, { role: 'model', text: ANSWER }]);
      const hooks = conversationHooks(new ChatPanels());

      const held = await pressing(() => {
        hooks.onCopyAnswer?.(id, 1, signatureOf(ANSWER));
      });

      assert.equal(held, ANSWER,
        'the answer control did not put the whole answer on the clipboard — it is wired to the wrong '
        + 'decision, or it resolved the wrong message');
    },
  },
  {
    name: 'a press on a BLOCK control puts only that block on the real clipboard',
    run: async (): Promise<void> => {
      const id = conversationHolding([{ role: 'you', text: 'ask' }, { role: 'model', text: ANSWER }]);
      const hooks = conversationHooks(new ChatPanels());

      // Block 1, the SECOND fence, deliberately — block 0 is what a handler that ignored the ordinal
      // would copy, so asking for the second is the only version of this that can fail.
      const held = await pressing(() => {
        hooks.onCopyBlock?.(id, 1, 1, signatureOf(ANSWER));
      });

      assert.equal(held, 'echo second',
        'the block control copied something other than the block it was pressed on');
      assert.notEqual(held, ANSWER,
        'the block control copied the WHOLE answer, which is what being wired to the other control '
        + 'looks like from the clipboard');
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
    name: 'a deletion the mirror carries takes the prompt text with it, in a real host',
    run: async (): Promise<void> => {
      // The flow this story owns, driven where it actually lives. Everything decidable about a
      // deletion is a value and is RUN against a map and an injected clock; what no value can
      // answer is whether the REAL mirror, in a REAL editor, tells the REAL coordinator — the
      // configuration listener, the schedule, the terminal callback, the claim on a real
      // filesystem, and the unlink.
      //
      // What it does NOT drive is the webview press, and the FAILURE path. A stood-down mirror
      // inside a real host needs a second build's stamp in the settings file, and that is a
      // scenario of its own.
      const home = process.env['COAI_DATA_DIR'] ?? '';

      assert.ok(home.length > 0, 'the launcher did not give this host a data directory of its own');
      const extension = vscode.extensions.getExtension('remsoftdev.connect-other-ais');

      assert.ok(extension !== undefined, 'the extension under test is not installed in this host');
      await activated(extension);

      const role = 'HostRole';
      const prompt = path.join(home, 'prompts', 'hostrole-general.md');
      const tombstone = path.join(home, 'deletions', `${role}.json`);
      const settings = path.join(home, 'settings.json');
      const config = (): vscode.WorkspaceConfiguration => vscode.workspace.getConfiguration('coai');

      fs.mkdirSync(path.dirname(prompt), { recursive: true });
      fs.mkdirSync(path.dirname(tombstone), { recursive: true });
      fs.writeFileSync(prompt, 'Prose a person wrote.', 'utf8');
      fs.writeFileSync(tombstone, JSON.stringify({
        roleId: role,
        name: 'A host role',
        promptIds: ['hostrole-general'],
        askedAt: new Date().toISOString(),
        nonce: 'scenario',
        reason: '',
        failedAt: '',
      }), 'utf8');

      try {
        // The row goes in first, so the payload the mirror carries mentions it and the deletion is
        // refused — which is the guard, exercised rather than assumed.
        await config().update('roles', [{
          id: role,
          name: 'A host role',
          stage: 'code',
          programmingTask: true,
          active: false,
          prompts: [{ id: 'hostrole-general', label: 'General', purpose: '' }],
        }], vscode.ConfigurationTarget.Global);
        await until(
          () => fs.existsSync(settings) && fs.readFileSync(settings, 'utf8').includes(role),
          'the role never reached the file the server reads, so nothing below is about a deletion',
        );

        assert.ok(fs.existsSync(prompt),
          'the text was deleted while the server still had the role, which is the incident itself');

        // And now the removal: the row leaves, the mirror carries it, and the coordinator is told.
        await config().update('roles', [], vscode.ConfigurationTarget.Global);
        await until(
          () => !fs.existsSync(prompt),
          'the mirror carried the removal and the prompt text was never deleted',
        );
        await until(() => !fs.existsSync(tombstone), 'the deletion finished and left its tombstone behind');
      } finally {
        await config().update('roles', undefined, vscode.ConfigurationTarget.Global);
        fs.rmSync(prompt, { force: true });
        fs.rmSync(tombstone, { force: true });
      }
    },
  },
  {
    name: 'the file at its revision opens read-only, under this product\'s own scheme, naming the commit',
    run: async (): Promise<void> => {
      // The half of story 3.1 that only a real editor can answer. Outside a host, the provider, the
      // scheme and the read-only promise are pinned by reading the source — which cannot see whether
      // VS Code accepts the registration, whether the tab names the revision, or whether a person
      // can type into what is supposed to be a historical file. (Code round, codex.)
      const extension = vscode.extensions.getExtension('remsoftdev.connect-other-ais');
      assert.ok(extension !== undefined, 'the extension under test is not installed in this host');
      await activated(extension);

      const documents = RevisionDocuments.register({ subscriptions: [] } as unknown as vscode.ExtensionContext);
      const asReviewed = 'public int GetOrAdd(int n)\n{\n    return n + 1;\n}\n';
      await documents.show({ sha: 'aaaa111bbbb', file: 'src/Totals.cs', text: asReviewed, line: 3 });

      const shown = vscode.window.activeTextEditor;
      assert.ok(shown !== undefined, 'nothing was opened, so the button opens nothing');
      assert.equal(shown.document.uri.scheme, REVISION_SCHEME,
        'a historical file must not arrive as a file:// document, or saving it writes over the working tree');
      assert.equal(shown.document.getText(), asReviewed, 'the text VS Code shows is the text that was read');
      assert.equal(shown.document.isUntitled, false,
        'an untitled buffer is dirty and Ctrl+S offers to write it somewhere — which is why this is a provider');
      // The editor labels a tab with the last path segment, so the SHORT sha goes there and the
      // full one into the query: `Totals@aaaa111.cs` says which revision at a glance and keeps the
      // extension for language detection. The first version of this assertion looked for the full
      // sha in the path and went red here, which is what a scenario is for.
      assert.match(shown.document.uri.path, /Totals@aaaa111\.cs$/u,
        'the tab must name the revision it is of, and keep the extension');
      assert.match(shown.document.uri.query, /sha=aaaa111bbbb/u,
        'and the URI must carry the full coordinates, so it is self-describing');
      assert.equal(shown.selection.active.line, 2, 'the cursor is on the finding\'s line, counted from zero here');

      // WHAT READ-ONLY ACTUALLY MEANS HERE, measured rather than assumed. The first version of this
      // scenario asserted that `applyEdit` is refused, because the module's docblock said a document
      // of a registered scheme is 'read-only by construction'. It is not: the edit APPLIES. What
      // holds is the promise that matters — there is nowhere for it to be written, because the URI is
      // not a file. So both are pinned, and the docblock now says the narrower true thing.
      const edit = new vscode.WorkspaceEdit();
      edit.insert(shown.document.uri, new vscode.Position(0, 0), 'somebody typing into history');
      const applied = await vscode.workspace.applyEdit(edit);
      assert.equal(applied, true,
        'a programmatic edit does apply to a provider buffer — recorded because the comment claimed otherwise');
      assert.equal(await shown.document.save(), false,
        'and it can never be SAVED, which is the promise: Ctrl+S has nowhere to write, so the working tree is safe');
      assert.notEqual(shown.document.uri.scheme, 'file',
        'the guarantee is the scheme, not an editor flag');
    },
  },
  {
    // ------------------------------------------------------------------------------------------
    // Two more of story 3.3's plan findings, measured rather than argued. Both change the design if
    // they hold, and neither could be settled by reading.
    // ------------------------------------------------------------------------------------------
    name: 'a call hierarchy needs the symbol COLUMN, and answers for a file nobody opened',
    run: async () => {
        const where = path.join(workspaceRoot(), 'hierarchy2');
        fs.mkdirSync(where, { recursive: true });

        // An INDENTED method, which is what almost every real method is.
        const indented = path.join(where, 'indented.ts');
        fs.writeFileSync(indented, [
          'export class Totals {',
          '    public counted(): number { return 1; }',
          '}',
          'export function uses(t: Totals): number { return t.counted(); }',
          '',
        ].join('\n'), 'utf8');

        // A second file the test NEVER opens, whose method the first file calls.
        const unopened = path.join(where, 'unopened.ts');
        fs.writeFileSync(unopened, [
          'export function neverOpened(): number { return 7; }',
          '',
        ].join('\n'), 'utf8');
        const caller = path.join(where, 'caller.ts');
        fs.writeFileSync(caller, [
          "import { neverOpened } from './unopened';",
          'export function callsIt(): number { return neverOpened(); }',
          '',
        ].join('\n'), 'utf8');

        const prepareAt = async (file: string, line: number, character: number, open: boolean)
          : Promise<{ readonly items: number; readonly name: string }> => {
          const uri = vscode.Uri.file(file);
          if (open) {
            await vscode.window.showTextDocument(await vscode.workspace.openTextDocument(uri), { preview: false });
          }
          const items = await vscode.commands.executeCommand<vscode.CallHierarchyItem[] | undefined>(
            'vscode.prepareCallHierarchy', uri, new vscode.Position(line, character));

          return { items: items?.length ?? -1, name: items?.[0]?.name ?? '' };
        };

        // Warm the language service on this folder by opening the one file the review would open.
        await prepareAt(indented, 1, 0, true);

        const atColumnZero = await prepareAt(indented, 1, 0, false);
        const atTheSymbol = await prepareAt(indented, 1, 11, false);
        console.log(`[3.3] indented method: column0=${atColumnZero.items} ('${atColumnZero.name}') `
          + `atSymbol=${atTheSymbol.items} ('${atTheSymbol.name}')`);

        // The file nobody opened. Only its CALLER is opened, which is the ordinary case: the review
        // row names a method in a file the person has not visited.
        await vscode.window.showTextDocument(
          await vscode.workspace.openTextDocument(vscode.Uri.file(caller)), { preview: false });
        const closed = await prepareAt(unopened, 0, 16, false);
        let incomingForClosed = -1;
        if (closed.items > 0) {
          const items = await vscode.commands.executeCommand<vscode.CallHierarchyItem[] | undefined>(
            'vscode.prepareCallHierarchy', vscode.Uri.file(unopened), new vscode.Position(0, 16));
          const calls = await vscode.commands.executeCommand<vscode.CallHierarchyIncomingCall[] | undefined>(
            'vscode.provideIncomingCalls', items![0]);
          incomingForClosed = calls?.length ?? -1;
        }
        console.log(`[3.3] file never opened: prepared=${closed.items} ('${closed.name}') `
          + `incoming=${incomingForClosed}`);

        // A deleted file, which the plan must tell from "no provider". It does not answer empty:
        // it THROWS. That is a third measured fact and a welcome one — a file that is gone is
        // distinguishable from a provider that is absent without either of them guessing.
        let threwForAMissingFile = false;
        try {
          await prepareAt(path.join(where, 'gone.ts'), 0, 0, false);
        } catch {
          threwForAMissingFile = true;
        }
        console.log(`[3.3] a file that does not exist: threw=${threwForAMissingFile}`);

        assert.ok(atTheSymbol.items > 0 && atTheSymbol.name.length > 0,
          'asking at the SYMBOL must prepare an item, or nothing in this story can work');
        assert.ok(closed.items > 0,
          'a provider must answer for a file in the workspace that nobody opened, or this feature '
          + 'would be blank for almost every review row');
        assert.equal(incomingForClosed, 1,
          'and it must find the caller in another file, which is the whole question');
        assert.equal(threwForAMissingFile, true,
          'a file that is gone must be distinguishable from a provider that is absent');
        assert.notEqual(atColumnZero.name, atTheSymbol.name,
          'column 0 lands on the ENCLOSING symbol, not the method — which is why the column is found '
          + 'and why the prepared name is checked against the one the row records');
    },
  },
  {
    // ------------------------------------------------------------------------------------------
    // Story 3.3's GATE. Not a guarantee about shipped behaviour — nothing of 3.3 is built — but a
    // MEASUREMENT of the one fact that decides whether it can be built as the plan describes:
    // whether "no provider" is distinguishable from "no callers". It stays as a test because the
    // day it stops being true is the day the feature starts lying, and nothing else would notice.
    // ------------------------------------------------------------------------------------------
    name: 'a call hierarchy can tell NO PROVIDER from NO CALLERS, which is what story 3.3 rests on',
    run: async () => {
        const where = path.join(workspaceRoot(), 'hierarchy');
        fs.mkdirSync(where, { recursive: true });

        // TypeScript has a provider built in, so it answers with no extensions installed. One
        // function called twice, one called never — the two ends of "how many call this".
        const ts = path.join(where, 'calls.ts');
        fs.writeFileSync(ts, [
          'export function called(): number { return 1; }',
          'export function nobodyCalls(): number { return 2; }',
          'export function first(): number { return called(); }',
          'export function second(): number { return called() + 1; }',
          '',
        ].join('\n'), 'utf8');

        // A language VS Code has no built-in provider for. With `--disable-extensions` this is the
        // honest stand-in for "a language whose provider is not installed", which the plan names as
        // the case that must not read as zero.
        const cs = path.join(where, 'Totals.cs');
        fs.writeFileSync(cs, [
          'namespace X;',
          'public static class Totals',
          '{',
          '    public static int Counted() => 1;',
          '    public static int Uses() => Counted();',
          '}',
          '',
        ].join('\n'), 'utf8');

        const prepared = async (file: string, line: number, character: number): Promise<number> => {
          const opened = await vscode.workspace.openTextDocument(vscode.Uri.file(file));
          await vscode.window.showTextDocument(opened, { preview: false });
          // The language service needs a moment after the first open of a file; this is the cold
          // path the plan asks to be timed, and the number is reported rather than asserted.
          const items = await vscode.commands.executeCommand<vscode.CallHierarchyItem[] | undefined>(
            'vscode.prepareCallHierarchy', opened.uri, new vscode.Position(line, character));

          return items === undefined ? -1 : items.length;
        };

        const incoming = async (file: string, line: number, character: number): Promise<number> => {
          const opened = await vscode.workspace.openTextDocument(vscode.Uri.file(file));
          const items = await vscode.commands.executeCommand<vscode.CallHierarchyItem[] | undefined>(
            'vscode.prepareCallHierarchy', opened.uri, new vscode.Position(line, character));
          if (items === undefined || items.length === 0) {
            return -1;
          }
          const calls = await vscode.commands.executeCommand<vscode.CallHierarchyIncomingCall[] | undefined>(
            'vscode.provideIncomingCalls', items[0]);

          return calls === undefined ? -1 : calls.length;
        };

        const started = Date.now();
        const tsPrepared = await prepared(ts, 0, 16);
        const cold = Date.now() - started;

        const again = Date.now();
        const tsCalled = await incoming(ts, 0, 16);
        const warm = Date.now() - again;

        const tsNever = await incoming(ts, 1, 16);
        const csPrepared = await prepared(cs, 3, 22);
        const csCalled = await incoming(cs, 3, 22);

        // REPORTED, not asserted: these are the numbers story 3.3 needs on the record, and a
        // threshold invented here would be a preference dressed as a measurement.
        console.log(`[3.3] typescript: prepared=${tsPrepared} cold=${cold}ms warm=${warm}ms `
          + `calledTwice=${tsCalled} calledNever=${tsNever}`);
        console.log(`[3.3] no-provider language: prepared=${csPrepared} incoming=${csCalled}`);

        // The GATE itself. Everything above is context for it.
        assert.ok(tsPrepared > 0, 'a language with a provider must prepare an item');
        assert.equal(tsCalled, 2, 'and must count the methods that call it');
        assert.equal(tsNever, 0,
          'a method nobody calls must answer ZERO — not the same value as "nobody could be asked"');
        assert.ok(csPrepared <= 0,
          'a language with NO provider must not prepare an item, or the two cases are one number');
        assert.equal(csCalled, -1,
          'so "unavailable" is reachable, and story 3.3 can distinguish it from a genuine zero');
    },
  },
  {
    name: 'the CURRENT file opens from the checkout, at the recorded line',
    run: async (): Promise<void> => {
      // The other action, and the one that touches the live filesystem. Its guard is unit-tested to
      // death; what a host adds is that `showTextDocument` really opens THAT file and puts the cursor
      // where the finding said.
      const folder = vscode.workspace.workspaceFolders?.[0];
      assert.ok(folder !== undefined, 'the harness opens a workspace, and this scenario needs it');

      const file = path.join(folder.uri.fsPath, 'Totals.cs');
      fs.writeFileSync(file, 'line one\nline two\nline three\n', 'utf8');
      await showCurrentFile(file, 2);

      const shown = vscode.window.activeTextEditor;
      assert.ok(shown !== undefined, 'nothing was opened');
      assert.equal(shown.document.uri.scheme, 'file', 'the CURRENT file is the real one, from disk');
      assert.equal(shown.document.uri.fsPath.toLowerCase(), file.toLowerCase());
      assert.equal(shown.selection.active.line, 1, 'the recorded line, counted from zero');
    },
  },
  {
    // Issue #314. The recipe — focus the group, open the editor at the tab's index, wait for the tab to
    // say it is active — is the editor's own and is exercised nowhere else: a unit test can only assert
    // which command NAMES were chosen, not that `openEditorAtIndex` takes that argument and brings THAT
    // tab forward. Here the tab is a real one and so is the editor that moves it.
    name: 'back to where a chat came from brings the tab it was opened from to the front',
    run: async (): Promise<void> => {
      const folder = vscode.workspace.workspaceFolders?.[0];
      assert.ok(folder !== undefined, 'the harness opens a workspace, and this scenario needs it');
      const source = path.join(folder.uri.fsPath, 'BackFrom.txt');
      const other = path.join(folder.uri.fsPath, 'Elsewhere.txt');
      fs.writeFileSync(source, 'the chat was opened from here\n', 'utf8');
      fs.writeFileSync(other, 'somewhere else\n', 'utf8');
      await vscode.window.showTextDocument(vscode.Uri.file(source), { preview: false });
      await vscode.window.showTextDocument(vscode.Uri.file(other), { preview: false });
      const tab = vscode.window.tabGroups.activeTabGroup.tabs.find((one) => one.label === 'BackFrom.txt');
      assert.ok(tab !== undefined, 'the source document has no tab to go back to');
      assert.equal(tab.isActive, false, 'the source tab is already in front, so this would prove nothing');

      const panels = new ChatPanels();
      const id = registeredChat(panels, tab, 'host-back-to-tab', { kind: 'none' });
      assert.ok(id !== undefined);
      await backToSource(panels, { webview: 'coaiChat', coaiConversation: 'host-back-to-tab' });

      assert.equal(vscode.window.tabGroups.activeTabGroup.activeTab?.label, 'BackFrom.txt',
        'the command ran and the tab the chat came from is not the one in front');
    },
  },
  {
    // Our own code review: when the editor's groups change, the Tab object a chat was registered under
    // may stop being one of the tabs while the tab itself is still on screen. MEASURED here on VS Code
    // 1.139: a group added beside it and removed again leaves the object in place — but MOVING the tab
    // to another group makes it a new one, and the old key then names no tab. The way back must still
    // find it there, rather than opening the file a second time in whatever group is active.
    name: 'a tab moved to another group is still the one a chat goes back to',
    run: async (): Promise<void> => {
      const folder = vscode.workspace.workspaceFolders?.[0];
      assert.ok(folder !== undefined, 'the harness opens a workspace, and this scenario needs it');
      const source = path.join(folder.uri.fsPath, 'MovedFrom.txt');
      const other = path.join(folder.uri.fsPath, 'StaysPut.txt');
      fs.writeFileSync(source, 'the chat was opened from here\n', 'utf8');
      fs.writeFileSync(other, 'somewhere else\n', 'utf8');
      await vscode.commands.executeCommand('workbench.action.closeAllEditors');
      await vscode.window.showTextDocument(vscode.Uri.file(other), { preview: false });
      await vscode.window.showTextDocument(vscode.Uri.file(source), { preview: false });
      const tab = vscode.window.tabGroups.activeTabGroup.tabs.find((one) => one.label === 'MovedFrom.txt');
      assert.ok(tab !== undefined, 'the source document has no tab');

      const panels = new ChatPanels();
      registeredChat(panels, tab, 'host-back-after-move', { kind: 'file', uri: vscode.Uri.file(source).toString() });
      await vscode.commands.executeCommand('workbench.action.moveEditorToRightGroup');
      assert.equal(vscode.window.tabGroups.all.length, 2, 'moving the tab did not make a second group');
      console.log(`      the registered Tab object is still one of the tabs after the move: ${String(
        vscode.window.tabGroups.all.flatMap((group) => group.tabs).includes(tab))}`);
      await vscode.window.showTextDocument(vscode.Uri.file(other), { preview: false, viewColumn: vscode.ViewColumn.One });
      await backToSource(panels, { webview: 'coaiChat', coaiConversation: 'host-back-after-move' });

      const active = vscode.window.tabGroups.activeTabGroup;
      assert.equal(active.activeTab?.label, 'MovedFrom.txt', 'the tab the chat came from is not in front');
      assert.equal(active.viewColumn, vscode.ViewColumn.Two,
        'the file was opened again in the other group instead of its own tab being brought forward');
      assert.equal(vscode.window.tabGroups.all.flatMap((group) => group.tabs).filter((one) => one.label === 'MovedFrom.txt').length, 1,
        'a second tab of the same file was opened');
    },
  },
  {
    // codex and gemini, the code round: a right-click names ITS conversation, and an id that no longer
    // names one here must be refused — not swapped for whichever chat is active, which would send the
    // person to a different conversation's source.
    name: 'a right-click naming a conversation that is gone goes nowhere, not to the active chat’s source',
    run: async (): Promise<void> => {
      const folder = vscode.workspace.workspaceFolders?.[0];
      assert.ok(folder !== undefined, 'the harness opens a workspace, and this scenario needs it');
      const theirs = path.join(folder.uri.fsPath, 'SomebodyElses.txt');
      fs.writeFileSync(theirs, 'another conversation recorded this\n', 'utf8');
      await vscode.commands.executeCommand('workbench.action.closeAllEditors');

      const panels = new ChatPanels();
      registeredChat(panels, {}, 'host-the-active-one', { kind: 'file', uri: vscode.Uri.file(theirs).toString() }, true);
      await backToSource(panels, { webview: 'coaiChat', coaiConversation: 'host-a-chat-that-was-closed' });

      assert.equal(vscode.window.activeTextEditor?.document.uri.fsPath.toLowerCase() === theirs.toLowerCase(), false,
        'a stale right-click opened the ACTIVE chat’s source instead of refusing');

      // And the chord, which hands no argument at all, is exactly where the active chat IS the answer.
      await backToSource(panels, undefined);
      assert.equal(vscode.window.activeTextEditor?.document.uri.fsPath.toLowerCase(), theirs.toLowerCase(),
        'the chord did not act on the active chat');
    },
  },
  {
    // The other arm a host can reach without Claude Code installed: a chat restored after a reload has
    // no tab of its own any more, only the source it recorded. `showTextDocument` is real here.
    name: 'a chat with no tab of its own goes back to the file it recorded',
    run: async (): Promise<void> => {
      const folder = vscode.workspace.workspaceFolders?.[0];
      assert.ok(folder !== undefined, 'the harness opens a workspace, and this scenario needs it');
      const recorded = path.join(folder.uri.fsPath, 'Recorded.txt');
      fs.writeFileSync(recorded, 'the conversation recorded this file\n', 'utf8');

      const panels = new ChatPanels();
      registeredChat(panels, {}, 'host-back-to-file', { kind: 'file', uri: vscode.Uri.file(recorded).toString() });
      await backToSource(panels, { webview: 'coaiChat', coaiConversation: 'host-back-to-file' });

      const shown = vscode.window.activeTextEditor;
      assert.ok(shown !== undefined, 'nothing was opened');
      assert.equal(shown.document.uri.fsPath.toLowerCase(), recorded.toLowerCase());
    },
  },
  {
    // E1.S2. The way back for a chat opened from a terminal: its own terminal, then the ONE of its name, never a guess.
    // What it drives is in `terminalReturnScenario.ts`.
    name: 'back to where a chat came from brings its terminal forward: its own, then by name, and never a guess',
    run: backToATerminalInARealEditor,
  },
  {
    // E1.S2. A tab that looks like Claude Code's and is named like a terminal conversation does not take it. What it drives
    // is in `terminalReturnScenario.ts`.
    name: 'a tab that looks like Claude\u2019s and is named like a terminal conversation does not take it',
    run: aClaudeLookingTabDoesNotTakeATerminalChat,
  },
  {
    // E3.S1. A terminal that opens takes back the conversation of its name; a second terminal of the name takes it off again. What it
    // drives is in `terminalReattachScenario.ts`.
    name: 'a terminal that opens takes back the conversation of its name, and a second terminal of the name undoes it',
    run: aTerminalTakesBackItsConversationInARealEditor,
  },
  {
    // Epoch 4 E2 s3 t3: the saved sessions against the fake creds MCP. What it drives is in `sessionsScenario.ts`.
    name: 'the saved sessions: the tree finds the VM, the user and the session; a session is created and attached with the host entry, the session name and the mode of the creds contract',
    run: theSessionsTreeCreateAndAttachInARealEditor,
  },
  {
    name: 'a dropped session (code 255) is attached again (attach only) after the first delay, a clean end (code 0) is not, and ten drops end with one message',
    run: aDropAttachesAgainAndACleanEndDoesNotInARealEditor,
  },
  {
    name: 'an attach that fails two times for a reason a retry may mend and then succeeds ends attached, with the first two delays between the tries',
    run: anAttachRefusedTwiceEndsAttachedInARealEditor,
  },
  {
    name: 'an attach that creds refuses is not tried again: the machine stops at once and says why, once',
    run: anAttachThatCredsRefusesStopsTheTriesInARealEditor,
  },
  {
    name: 'a close with a code that is neither 0 nor 255 attaches nothing by itself and says why',
    run: anotherNonZeroCodeAttachesNothingInARealEditor,
  },
  {
    name: 'exit 127 of a session that was opened with a start says that claude was not found on the host, and is never retried',
    run: exit127AfterAStartSaysClaudeWasNotFoundInARealEditor,
  },
  {
    name: 'resume with a known session id starts Claude with that id in a new session; with no id it attaches and says so',
    run: resumeInARealEditor,
  },
  {
    name: 'an older creds (no session, no start, or a window that did not start Claude) is the update state, and no terminal opens for a plain shell',
    run: anOldCredsIsTheUpdateStateInARealEditor,
  },
  {
    // E5.1's code round, finding 6: a stranded Bugz pick, and none, written to the real settings and refused by the
    // collect's own decision, which starts nothing. What it does and does not drive is in `bugzCollectScenario.ts`.
    name: 'a Bugz collect with a stranded pick, or none, read from the real settings, is refused and starts nothing',
    run: aBugzCollectIsRefusedInARealEditor,
  },
  {
    // research/PLAN_default_phrases.md, its plan round's finding 1: the seven defaults read with nothing saved, an emptied
    // list read back EMPTY, and a person's own list left alone — through the real configuration layers.
    name: 'the default phrases appear with nothing saved, and an emptied or own list is left alone',
    run: theDefaultPhrasesInARealEditor,
  },
  {
    // research/PLAN_catalog_migration_waits_for_its_settings.md, its plan round's findings 1 and 2: the registry signal the
    // migration waits on, read from the real editor. What it does and does not drive is in `migrationKeysScenario.ts`.
    name: 'every key the catalog migration writes is known to the real settings registry, and an undeclared one is not',
    run: theMigrationKeysAreKnownInARealEditor,
  },
  {
    // research/PLAN_auto_never_asks_a_person_E2_S2_spec.md T31 (D16): the one-time reset of When the rounds run out completes in the real
    // editor — the witness setting known to the registry, the record complete and told, the settings file holding the witness.
    // What it does and does not drive is in `onExhaustedMigrationScenario.ts`.
    name: 'the one-time reset of When the rounds run out completes, and a real settings file takes its witness',
    run: theOnExhaustedMigrationCompletesInARealEditor,
  },
  {
    // research/PLAN_paths_per_side.md E2.4 (E0.2's release requirement): activation stamps this window's side into the shared
    // globalState, read back through what activation returns. What it does and does not drive is in `sideSeenScenario.ts`.
    name: 'activation leaves a coai.sideSeen record for this window\'s side, fresh, with its family and its name',
    run: activationStampsThisSideInARealEditor,
  },
  {
    // research/PLAN_paths_per_side.md E4.5: two CLI-path fields switched on, Settings › Models open, the other side's value saved
    // through the one vendor write — and this side's server still handed this side's. What it does and does not drive is in
    // `twoPathFieldsScenario.ts`.
    name: 'with two CLI-path fields, saving the other side\'s value leaves this side\'s server with this side\'s own',
    run: twoCliPathFieldsKeepThisSidesValueInARealEditor,
  },
  {
    // E4.S3 of research/PLAN_data_folder_backup.md: the two backup settings reach the file the server reads, and the defaults write nothing.
    // What it does and does not drive is in `backupSettingsScenario.ts`.
    name: 'the backup schedule and folder reach the server\'s settings file, and the defaults write nothing',
    run: theBackupSettingsReachTheServerInARealEditor,
  },
  {
    // research/PLAN_typing_keeps_the_text.md point 4: what a person typed into a prompt is written before a paint reads the settings. What it
    // drives and why it cannot type into the webview is in `typedPromptScenario.ts`. It cannot run on a machine without libnss3; CI runs it.
    name: 'a prompt typed into the Chat tab is written to the real settings before a paint reads them',
    run: aTypedPromptIsWrittenBeforeAPaintReadsIt,
  },
  {
    // R7 of research/PLAN_one_model_catalog.md (epic 5 prerequisite (a)), its code round's finding 0: the shipped migration
    // moving a preset and NOT moving an older build's edit of it, and each choice on the conflict landing in the real
    // settings. What it does and does not drive is in `revisionScenario.ts`. Last, because it rewrites the catalog's keys.
    name: 'an older build\'s edit after the move is raised once, and each choice on it lands in the real settings',
    run: aRevisionInARealEditor,
  },
  {
    // research/PLAN_paths_per_side.md E5.3 in a real editor: the storm the first host run of E5 showed — sixteen ledger rows
    // for one CLI path, one per settings change. What it drives is in `missingPathSaidOnceScenario.ts`.
    name: 'a path still missing is said once per window run, however many settings changes follow',
    run: aStillMissingPathIsSaidOnceAcrossSettingsChanges,
  },
  {
    // S1r-H1 of the E1 stories document (the chat opens from a terminal): a terminal press takes what the person copied, through the
    // real clipboard. What it drives is in `terminalCaptureScenario.ts`. It cannot run on a machine without libnss3; CI runs it.
    name: 'a terminal press takes the text the person copied, leaves the clipboard as it is, and an empty clipboard says so',
    run: aTerminalPressTakesTheCopiedTextAndLeavesTheClipboard,
  },
  {
    // S3-H1 of the E1 stories document (the chat opens from a terminal): the host reports `coai.askFromTerminal` in the default of
    // `terminal.integrated.commandsToSkipShell`, so Ctrl+Alt+A in a terminal reaches the extension and not the shell.
    // What it reads is in `terminalCaptureScenario.ts`. It cannot run on a machine without libnss3; CI runs it.
    name: 'the skip list of the terminal holds the terminal door by default, so its chord is not sent to the shell',
    run: theSkipListDefaultHoldsTheTerminalDoor,
  },
  {
    // S3-H1 of the E2 stories document (the chat reads the remote Claude session): the per-host consent through the real `globalState` —
    // a remembered "no" stops a press with its own sentence and no ssh, a "yes" reaches the run seam. What it drives is in
    // `terminalHostsScenario.ts`. It cannot run on a machine without libnss3; CI runs it.
    name: 'the consent of a host is kept in globalState: a "no" refuses a terminal press before any ssh, and a "yes" reaches the run seam',
    run: theConsentOfAHostIsKeptInTheRealGlobalState,
  },
  {
    // A1-H1 of the accounts plan (E1.S1, as the cut leaves it): the hosts store in a real editor — a host with no answer stays not-asked and no automatic row is written, a person's no in the list and in the real refusals file, the Stop, and a profile put back as found.
    name: 'the hosts store writes no automatic yes, keeps the refusal in the list and in the refusals file, and the Stop, and leaves the profile as it was found',
    run: theHostsStoreWritesTheListAndTheRefusalsFile,
  },
  {
    // E2S1-H1 (E2.S1): the permission through the real globalState and the real folder — no permission, an Allow, a withdrawal file on the disk and its copy in the state row, and an Allow again that leaves its floor file. CI only: it cannot start here.
    name: 'the permission is given and withdrawn through the real globalState and the real folder, and the door follows it',
    run: thePermissionIsGivenAndWithdrawnThroughTheRealStores,
  },
  {
    // E2S4-H1 (E2.S4): the round under the permission in a real editor — with no permission four terminals, a tick and two presses call nothing and arm no timer; after an Allow through the keeper one call for each of two hosts and none for wsl. CI only: it cannot start here.
    name: 'the accounts round calls nothing and arms no timer without the permission, and after an Allow reads each host once and never wsl',
    run: theAccountsRoundRunsOnlyUnderThePermission,
  },
  {
    // E2S3-H1 (E2.S3): the icon opens one tab, a second press shows the same one, and the model it holds has both hosts of two terminals, one call each. CI only: it cannot start here.
    name: 'the accounts icon opens one tab, a second press shows it again, and the tab\'s model holds both hosts',
    run: theIconOpensOneTabAndItsModelHoldsBothHosts,
  },
  {
    // E3S3-H1 (E3.S3): one `Creds: wsl / s1` terminal with the WSL port replaced through the test door (no wsl.exe starts): two distros of which one is stopped, root and two users — the tab's model holds the wsl block with the stopped distro's line and the three places. CI only: it cannot start here.
    name: 'the tab\'s model holds the wsl block with the stopped distro\'s line and the three WSL places of a replaced port',
    run: theWslPlacesAreInTheTabsModel,
  },
  {
    // F1-H1 (F1 of the follow-ups plan after R12): the real watch of the editor tells this window of a withdrawal written by another window — the open tab says "no permission" within 5 s and the timer would no longer be armed. CI only: it cannot start here.
    name: 'the open tab follows a withdrawal written by another window, through the real watch of the hosts folder',
    run: aWithdrawalOfAnotherWindowReachesTheOpenTab,
  },
  {
    // F1-H2 (the measurement of 3.6): the same, with the hosts folder removed before the watch started and an Allow of another window as the change — does a watch under the parent see a folder made after it started? CI answers.
    name: 'the open tab follows a write of another window into a hosts folder that was made after the watch started',
    run: aWriteIntoAFolderMadeAfterTheWatchStartedReachesTheOpenTab,
  },
  {
    // S3-H1 of the E3 stories document (the chat opens from a terminal): through the test door of the BOUND skip-shell check, with the offer replaced by a
    // fake that answers Add — the person's own user list gets the missing ids after their entries, once, and a second check asks nobody; the editor's
    // user setting and the memory key are put back. What it drives is in `skipShellScenario.ts`. It cannot run on a machine without libnss3; CI runs it.
    name: 'the skip-list Add appends the missing ids to the user setting once, keeps the person\'s entries first, and is not asked again',
    run: theSkipListAddAppendsToTheUserSettingOnce,
  },
  {
    // S4-H1 of the E2 stories document: the context key `coai.terminalReadsSession` of the bound wiring follows the active terminal and the host's
    // answer in the real globalState. What it drives is in `terminalDoorsScenario.ts`. It cannot run on a machine without libnss3; CI runs it.
    name: 'the terminal items follow the active terminal and the host answer: shown for a Creds terminal that is not answered no, hidden for any other',
    run: theTerminalItemsFollowTheActiveTerminalAndTheAnswer,
  },
  {
    // S4-H1 of the E2 stories document, the press: *CoAI: take the question* on a Creds terminal reaches the BOUND road exactly once,
    // and its refusal is said as a notice (or the chat's own readiness stops it first, and the road is not reached).
    name: 'a press of take the question on a Creds terminal reaches the bound road once, and says the road\'s refusal',
    run: aPressOnACredsTerminalReachesTheBoundRoadOnce,
  },
];

/**
 * The SECOND launch's one scenario (research/PLAN_paths_per_side.md E5.7): its `COAI_DATA_DIR` names a folder that is not
 * there, so none of the ordinary scenarios — which read and write that directory — can run in it, and this one cannot
 * run in theirs. The launcher sets `MISSING_ROOT_LAUNCH` for it.
 */
const MISSING_ROOT_SCENARIOS: readonly Scenario[] = [
  {
    name: 'a missing named data directory is still absent after activation and after the notice has settled, and the mirror resumes once it exists',
    run: aMissingNamedDataRootStaysAbsent,
  },
];

/**
 * The THIRD launch's one scenario (research/PLAN_typing_keeps_the_text.md): the editor is started with a remote-debugging port, which is how a key is pressed in a
 * webview. It runs alone because it takes minutes and owns the Settings tab. The launcher sets `TYPING_LAUNCH` for it.
 */
const TYPING_SCENARIOS: readonly Scenario[] = [
  {
    name: 'text typed into a prompt preset in the real Settings page is never taken away by a repaint, and the box, the setting and the focus are right when the typing stops',
    run: typingInTheRealSettingsPage,
  },
];

/** The scenarios this launch runs: the ordinary list, or the missing-root launch's own, or the typing launch's. */
function scenariosForThisLaunch(): readonly Scenario[] {
  if (process.env[TYPING_LAUNCH] === '1') {
    return TYPING_SCENARIOS;
  }

  return process.env[MISSING_ROOT_LAUNCH] === '1' ? MISSING_ROOT_SCENARIOS : SCENARIOS;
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
