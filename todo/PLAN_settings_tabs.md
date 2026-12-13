# PLAN — the Prompts and Commands page and the Plans page become tabs of the Settings page

> Status: **plan only, nothing implemented yet, 2026-12-13 — asked by the owner the same day, "right away".** Scope: `src_vs_code` only (no server, no wire change).

Parent design: [research/architecture.md](../research/architecture.md) (the extension, the shell, the lazy modules) and the
pages module of v2 epoch 4 (E4 the kit pages, E5 the Plans page; `v2/architecture/extension.md`). Paths below are in `src_vs_code/` unless
they start with another folder.

## 1. Goal

The panel's title bar has two buttons that each open an editor page of their own: "CoAI: Prompts and Commands"
(`coai.openPromptsPage`) and "CoAI: show the plans" (`coai.showPlans`). The owner wants both inside the Settings page, as tabs.
After this change:

- the Settings tab strip has two more tabs, **Prompts & Commands** and **Plans**;
- the two toolbar buttons are gone, and the two commands, the palette and a person's own keybinding still land on the right tab;
- the Settings start cost does not grow: a tab's code is read from disk only when the tab is first opened.

## 2. How things are today (verified in the tree of `origin/main` 62f7dc2c)

- The Settings page is one webview made by `src/settingsPanel.ts` (`localResourceRoots: []`, `retainContextWhenHidden: true`, `:65`) and painted by
  `panelProvider.ts` (`attachSettings :1194`, `receive :1224`, the `tab` message `:1256`) as `catalogHtml` → `pageDocument` (`src/panelView.ts:618`).
  Its content policy is `default-src 'none'; style-src 'unsafe-inline'; script-src 'nonce-…'` (`panelView.ts:625`): no file of the extension can load.
- Tabs are DATA: `CATALOG_TABS` (`src/catalogPlaces.ts:23`), a place is `tab` or `tab/sub`, `placeOf` takes any request and keeps the held place for junk, `OLD_TAB_PLACES` (`:54`)
  takes old ids to places. The page script (`src/catalogPageScript.ts`, `placesScript :39`, `showPlace :58`) opens a place and tells the host (`{type:'tab'}`); the host
  answers `showTab`. `coai.openSettings <place>` goes through `openSettings` (`settingsPanel.ts`) and `extension.ts:524`.
- Old commands that open Settings at a place are `editorRedirects` (`src/editorRedirects.ts`: `EDITOR_PLACES`), registered in `extension.ts:486`.
- The two pages are a different system: `shell/modules/pages/` (a `PageHost` that makes one editor panel per page id, its own html and policy, `host.ts`, `pageHtml.ts`),
  their bundles `dist/pages/prompts.js` and `dist/pages/plans.js` (`pages/prompts.ts`, `pages/plans.ts`, rows `page-prompts` 32 KiB and `page-plans` 64 KiB in
  `scripts/bundle-entries.json`), and two hosts that name no `vscode`: `src/promptsPageHost.ts`, `src/plansPageHost.ts`. The shell registers `coai.openPage`,
  `coai.openPromptsPage`, `coai.showPlans` (`shell/ids.ts` `PAGE_COMMANDS`, routed to the `pages` module by `moduleOf`) and the `coaiPage` serializer (`shell/entry.ts:74`).
- Each page script runs at load: it takes `#root`, calls `acquireVsCodeApi()` once (`pages/connect.ts`) and posts `ready`. Plans reads its own panel's `visible`
  (`PlansHost.track`, `plansPageHost.ts:233-270`) to run the file watcher and the 30 s poll (`POLL_MS`) only while shown.
- `thePagesRunFromTheirOwnModule.test.ts` and `scenarios.ts:287` read `PAGE_COMMANDS` from `shell/ids.ts` (`idsOfTheShell`); the real-editor scenario "the old activation hands the
  shell a handler for every command" derives the list the legacy module must adopt from it.

## 3. Design

### D1. A tab may name a lazy module (the generic part)

`CatalogTab` gains an optional `module?: string`: the id of an embedded page (`prompts`, `plans`). A tab with a module has no sub-tabs and is one empty pane
(`<section data-pane="plans" data-module="plans">`) — the placeholder is a few bytes of markup, so the paint key (the body) hardly grows. Everything else about a place is unchanged:
`placeOf`, `canonical`, `placeLabel`, the held place, `coai.openSettings plans`. `CATALOG_TABS` gets two rows at the end: `{ id: 'prompts', label: 'Prompts & Commands' }` and
`{ id: 'plans', label: 'Plans' }`. A later tab or block (the Backup block of `docs/plan-data-folder-backup` E4, which sits in `setup/mcp`, or a new tab) uses the same
two lines: a row in `CATALOG_TABS`, and, for a lazy one, a `module` and an entry in the page list. Nothing in the mechanism names prompts or plans.

### D2. The page script mounts a module on its first display

`catalogPageScript.ts` gets a small `embeddedScript()` beside `placesScript()`. When `showPlace` shows a pane with `data-module` for the first time in this document, it makes the
pane's root, and loads `<base>/<id>.js` (plus `kit.css` and the scoped `pages.css`, once) as a `<script>`/`<link>` element. The loaded bundle does not run by itself any more: it registers
`window.coaiEmbedded[id] = { mount(root, connection, saved) }`, and the script calls it. `connection` is the existing `Connection` shape of `pages/connect.ts` (`post`, `onMessage`),
built by the Settings script, not by `acquireVsCodeApi` (which the Settings document already called):

- `post(m)` sends `{ type: 'embedded', page: id, message: m }` through the Settings page's own `vscode.postMessage`;
- `onMessage` hears `{ type: 'embedded', page: id, message }` from the host, with the same origin and source check as `connect.ts`'s `isOuterFrame`.

`pages/prompts.ts` and `pages/plans.ts` stop starting themselves (`start(root)` at load, `connect(...)`, the `setState` of `{page}`) and export `mount(root, connection, saved)`.
Their inner code (`createTabs`, `createList`, `PlansPage`) stays. The bundles are still the IIFE rows `page-prompts` and `page-plans`, with the same budgets.

Content policy for the Settings document: the only change is that `pageDocument` takes an optional `csp` addition, and the Settings tab (only) passes `webview.cspSource` for `script-src` and `style-src`,
and `settingsPanel.ts` sets `localResourceRoots: [<extension>/dist/pages]` (today `[]`). Nothing else gets a wider policy: the sidebar and every other page keep theirs. The scripts and
stylesheets still come from one folder of the extension. (If the plan gate objects to widening the Settings policy, the fallback is that the host reads the two files on the first
press and sends the text with the `nonce` of the page's script; it is more code and an executable string in a message, so it is not the first choice.)

`pages/pages.css` has a global `body { … }` rule meant for a page of its own. For the embedded use it is scoped: the rule is dropped (the Settings body styles itself) and the `.coai-*` classes
stay; a test reads the built stylesheet for any rule that is not a `.coai-*` or `.kit-*` class, so a global rule cannot come back.

### D3. Messages: one envelope, checked by the pages module

The Settings host (`panelProvider.receive`) gets one branch: `m.type === 'embedded'` → the envelope goes to the pages module through the shell's loader
(`ShellHandle.module('pages')`, the same road the legacy sidebar uses for the chat), which is loaded on this first message and never earlier. The module's `PageHost` loses its panels and keeps what
a page host is for: `legalIds`, `checkMessage` and the failure sentence. A new `PageHost.hear(id, raw, send)` runs `checkMessage(page.messages, raw)` and `page.handle` exactly as `hear` does today, with
`send` posting `{type:'embedded', page, message}` to the Settings tab. An unknown page id or a message that is not in the page's list does nothing (the same refusal as today), so a page still cannot say anything its definition
does not list. The page definitions (`promptsPage`, `plansPage`, `PROMPTS_MESSAGES`, `PLANS_MESSAGES`) and the two hosts (`promptsPageHost.ts`, `plansPageHost.ts`) are not changed.

### D4. Plans refreshes only while its tab is shown

Today the Plans host asks its panel whether it is visible. In Settings the panel is visible while ANOTHER tab is open, so the panel's flag is not enough. `PlansHost.track(panel)` becomes
`PlansHost.shown(visible: boolean)` (and the `Tracked` set goes): the Settings host calls it, but only if the pages module is already loaded, whenever the answer to "the Settings panel is visible AND
the held place is `plans`" changes — on `panel.onDidChangeViewState`, on the `tab` message, on `showTab`, and on the panel's disposal. The existing logic behind it (`viewChanged`, `arm`, `disarm`,
`owed`, `skipped`) is unchanged, so the file watcher and the 30 s poll start when the tab is shown and stop when it is left, and a search stopped by hiding runs again at the next show.
The Prompts host has no timer and no watcher; it only needs `ready` (the page asks again on every mount).

### D5. A repaint remounts; what was typed survives

Settings repaints its whole document when its state changes (`catalogKey`), and a new document has no mounted module. On the next display of a module tab (or at once, when the held place is a
module tab), the script mounts it again and the page posts `ready`; both hosts already answer `ready` as a fresh start (`PlansHost.start` forgets what it sent and rescans). What is local to the page
and costs the person something to lose — the open row and the unsaved text of the Prompts detail, the selected plan, the folded rows and the filter of Plans — is handed back through `saved`:
the mounted module keeps a small record under `vscode.getState().embedded[id]` (the Settings script already keeps `subs` there), written on change and given to `mount` on the next mount.

### D6. The old commands become redirects; the separate pages go

- `coai.openPromptsPage` → `openSettings(panel, 'prompts')`, `coai.showPlans` → `openSettings(panel, 'plans')`: two more rows in `EDITOR_PLACES`. `coai.openPage <id>`
  stays as a command with the same legal ids (`prompts`, `plans`; anything else is refused with the list, as `PageHost.refused` does today) and redirects to the same place. Their
  titles stay in the palette (`package.json` `contributes.commands`), and `helpCoverage.test.ts` texts say "opens Settings on the … tab".
- All three leave `PAGE_COMMANDS` (`shell/ids.ts`) and so are run by the legacy module, which owns Settings, as `coai.editRoles` is. The `pages` module no longer has `command`; it keeps
  `restorePanel` and the embedded host.
- The two `view/title` entries (`package.json` ~`:1121` and ~`:1137`) are removed. The `navigation@3` and `@4` slots are left free; nothing renumbers.
- **The separate editor pages are removed, not kept.** Nothing else needs them: no other command or page opens a `coaiPage` panel (`registry.ts` lists exactly these two), and `page-demo` is a test bundle.
  Deleted: the panel-making half of `PageHost` (`openPage`, `adopt`, `restore`, `createPanel`), `pageHtml.ts`, `realPorts` in `shell/modules/pages/index.ts`, the `data-page` and `setState({page})` of `connect.ts`.
  `PANEL_PAGE` and the `coaiPage` serializer stay for one release, as `editorRedirects` did for the roles and chat commands: a `coaiPage` tab restored after a reload is closed and Settings is opened on its
  tab (once). The `page-demo` test page and `pagesHarness` are moved to the embedded road, not kept as a second way to open a page.

### D7. Growth budget

Nothing here grows by volume: no table, cache, directory or process is added. The module registry holds two entries; the one process is the Plans poll that exists today and now runs less often
(only while the tab is shown, not while the page is open behind another tab). The start budget (research/RESULTS_v2_start.md: no module `pages`, no page bundle and no kit stylesheet before `menuReady`) holds,
because opening Settings loads none of them either; it is held by a new test (§5), not by a number.

## 4. Files to change

| Area | Files |
|---|---|
| Tab data and redirects | `src/catalogPlaces.ts` (`module`, two rows, labels), `src/editorRedirects.ts` (`EDITOR_PLACES`, a table for `coai.openPage`), `src/extension.ts` (register the three), `shell/ids.ts` (`PAGE_COMMANDS`, `moduleOf`) |
| Settings page | `src/catalogPage.ts` (module pane), `src/catalogPageScript.ts` (`embeddedScript`), `src/panelView.ts` (`pageDocument` accepts a policy addition), `src/settingsPanel.ts` (resource root), `src/panelProvider.ts` (`embedded` branch, visibility to the plans host, `showTab`) |
| Pages module | `shell/modules/pages/host.ts` (`hear`, drop panels), `index.ts` (embedded entry, `restorePanel` redirect, no `command`), `plansPage.ts`, `registry.ts`, delete `pageHtml.ts`; `shell/lazy.ts` (`PagesModule` type), `shell/entry.ts` |
| Pages | `pages/prompts.ts`, `pages/plans.ts` (`mount`), `pages/connect.ts` (an embedded connection), `pages/pages.css` (no global rule), `pages/demo.ts` |
| Plans host | `src/plansPageHost.ts` (`shown` instead of `track`) |
| Manifest and docs | `package.json` (two `view/title` entries), `README.md:219-231` and `ARCHITECTURE.md:318` (the entries are now Settings tabs), `research/module_extension.md` (pages module section) |
| Guards | `scripts/bundle-entries.json` (budgets re-measured: the `pages` row shrinks, the page rows may change by a few bytes), `notification-sites.json` (re-generated only if a count moves; none is expected) |

## 5. Tests

Unit and page tests (run with the memory cap, MTP / `npm test` as the project says):

1. `catalogPlaces.test.ts`: the tab ids literally (`…,'prompts','plans'`), `placeOf('plans','')`, `placeOf('prompts/x','models')` keeps the held place, `placeLabel('plans')`, junk argument leaves the held place.
2. `editorRedirects.test.ts`: every row, now including `coai.openPromptsPage` → `prompts`, `coai.showPlans` → `plans`, and `coai.openPage 'plans'` / `'nonsense'` (refused with the legal ids).
3. `bundledPage.test.ts` style (the page is RUN against the DOM shim, no source assertions, per `.agents/PROJECT.md`): the Settings document with the two tabs; pressing `plans` loads the bundle once (a second
   press and a repaint-less re-show load nothing again), mounts it, posts `ready` inside the envelope; a host message of another page id is not heard; a message from a foreign origin is not heard; the nested kit tabs of Prompts (`Prompts`/`Commands`) do not move the Settings strip
   (their markup must not carry `data-tab`/`data-pane`/`data-goto`) — the test presses them and asserts the held place is unchanged.
4. `pagesModule.test.ts`: `PageHost.hear` — a legal message reaches the handler, a message not in the list or with an extra field does nothing, a handler that throws gets `FAILED_TEXT`, an unknown page id does nothing.
5. `plansPageHost.test.ts`: `shown(false)` stops the watcher and the poll (the fake `every` is disposed), `shown(true)` restarts them and runs an owed search; the existing tests are moved from `track` to `shown`.
   A new test: the Settings host passes `visible AND place == plans` (on view state, on `tab`, on `showTab`, on dispose).
6. `thePagesRunFromTheirOwnModule.test.ts`: `PAGE_COMMANDS` no longer lists the three; opening Settings loads neither `pages` nor any bundle; the first `embedded` message loads `pages` once; a restored `coaiPage` panel is disposed and
   Settings is opened on its tab.
7. A stylesheet test (extends `pagesStylesheets.test.mjs`): no rule of `pages.css` outside `.coai-*` / `.kit-*`; the Settings document's policy equals today's plus exactly the `cspSource` and nothing else, and the sidebar's is unchanged.
8. `promptsPage.test.ts`, `plansPage.test.ts` (existing DOM tests): run through `mount(root, fakeConnection)`; one new case each for `saved` (a draft and a selected plan survive a remount).
9. Existing guards stay green: `entryPurity`, `entry-firewall`, `shellIds.test.ts` (COMMANDS vs `package.json`), `helpCoverage.test.ts` (texts), the notification-sites guard, `catalogTabsInPlace`, `theSettingsTabKeepsWhatWasTyped`.

Real-editor scenarios (`src/test/host/scenarios.ts`; a host cannot read a webview's DOM, so they assert what the host owns):

- S-A: `coai.showPlans` and `coai.openPromptsPage` each open exactly ONE Settings tab (the existing "one tab per window" claim, pressed twice without waiting), and `coai.openSettings 'plans'` after them reveals the same tab; no `coaiPage` panel exists at any time.
- S-B: the scenario "the old activation hands the shell a handler for every command" is rewritten from `idsOfTheShell` (`PAGE_COMMANDS` is now only what the pages module still owns, which is nothing; the three commands are in the adopted list).
- S-C: the manifest's `view/title` for `coai.panel` lists neither command, and both are still declared and registered (the "declared and never registered" scenario, `scenarios.ts:~260`).
- S-D: after pressing the Plans tab, the Settings panel is closed and reopened: the held place is `plans` and the pages module is asked for the plan again (the host's `ready` count is 2).

## 6. Order of work

1. Tab data, redirects, ids, manifest and the tests of §5.1-§5.2, §5.6 first (RED, then green); the commands already land on the right place with an empty pane.
2. The embedded envelope and `PageHost.hear` (§5.4), then `mount` in the two page scripts and `embeddedScript` (§5.3, §5.8), then the policy and the resource root (§5.7).
3. The visibility of Plans (`shown`, §5.5), then `saved` (D5).
4. Removal of the panel code and `pageHtml.ts`, the serializer redirect, the docs, the budgets.
5. Real-editor scenarios; then the plan gate on the code, and the post-deploy check in a real editor of a built vsix (the two tabs open, a plan refreshes at 30 s on its tab and not on another).

One pull request is enough (about 25 files, most of them small); the extension release is the owner's word.

## 7. Risks

1. **Widening the Settings policy.** A Settings document that may load scripts from one folder of the extension is less closed than today's. Mitigation: only `dist/pages`, only `script-src` and `style-src`, a test that the rest of the policy is
   byte-equal, and the fallback in D2. Review this point first.
2. **A repaint loses the open row.** Settings repaints on any state change. Mitigation: D5 (`saved`) and its tests; the remaining loss is only what the person typed in the same second as a repaint.
3. **Style leaks.** The kit and `pages.css` meet the Settings stylesheet (`.settings .pane { max-width: 760px }`, the `button` rules of the shared sheet, which draws every button full width). The tables of Plans are wide. Mitigation: scoped
   `pages.css`, an embedded root class, and a look at both tabs in a real editor (light, dark, the Settings zoom); the width limit is lifted for a module pane only.
4. **Event collisions.** The Settings script has document-wide click handlers (`[data-tab]`, `[data-goto]`, `[data-asks]`) and shared `send`. The kit's own tabs must not use those names: test 3 presses them.
5. **A second `acquireVsCodeApi`.** It throws; the embedded pages must never call it. A test greps nothing: it mounts with a connection whose `acquireVsCodeApi` is a tripwire.
6. **The pages module's tests move with it.** `pagesHarness`, `pagesModule.test.ts` and the `fakePanel` fixtures assume panels; they are rewritten, which is the largest part of the diff, not new behaviour.
7. **Coordination.** `docs/plan-data-folder-backup` (its E4) adds a Backup block to the Settings page; this change goes to main first and that branch merges main afterwards. The overlap is small and
   named: `catalogPlaces.ts` (this change appends two rows at the END of `CATALOG_TABS`), `catalogPage.ts`/`catalogSections.ts` (the Backup block lives in `setup/mcp`, which this change does not touch), and
   `package.json` (different entries). If Backup wants its own tab it adds one row; if it wants lazy code it sets `module`.
8. **Extension release.** Removing two toolbar buttons is visible: it needs a line in the release notes, and the old commands must keep working (§6 step 1 and S-A).

## Definition of Done

- The Settings page has the tabs **Prompts & Commands** and **Plans**; `coai.openSettings prompts|plans` opens them; both work with the real server data (prompts list and a save; the plan tree).
- `coai.openPromptsPage`, `coai.showPlans` and `coai.openPage 'prompts'|'plans'` open Settings on that tab, once per window, from the palette and a keybinding; no `coaiPage` panel is ever made; a restored `coaiPage` tab becomes Settings.
- The title bar of the panel has neither button.
- Opening Settings loads neither the `pages` module nor a page bundle nor the kit stylesheet (test §5.6); the first display of a tab loads them once.
- The Plans watcher and 30 s poll run only while the Plans tab is the shown tab of a visible Settings panel (§5.5), and a plan shown again after another tab is read again.
- A draft in the Prompts detail and the selected plan survive a Settings repaint (§5.8).
- The Settings document's policy differs from today's by `cspSource` in `script-src` and `style-src` only (§5.7); no global rule in `pages.css`.
- `entry-firewall`, the budgets in `scripts/bundle-entries.json`, `shellIds`, `helpCoverage`, the notification-sites guard and all tests of §5 are green on Linux and Windows; the real-editor scenarios S-A to S-D pass.
- README and ARCHITECTURE say "tab of Settings", not "entry in the title bar"; the plan is promoted to `research/` with its deviations in the same task.

## Changes

- (none yet)
