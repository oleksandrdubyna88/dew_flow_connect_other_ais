# PLAN — the Settings page and the sidebar do not replace text while a person types it

> Status: **IMPLEMENTED, 2026-12-15.** Kind: **bug** (data loss). Scope: `src_vs_code/src` — `surfaceSlot.ts`, `typingHold.ts`, `typingScript.ts`, `repaintQuestion.ts`, `typedWrite.ts`, `focusSpot.ts`, `panelView.ts`, `panelProvider.ts`, `settledWrites.ts`. Approved by the coai plan gate on 2026-12-15 (round 2). Deviations at the end.

## Symptom

Extension 2.5.0, Settings, Chat, Prompt presets: while typing or pasting into the large prompt box, pieces of the text disappear and later come back. If the person types on over the rolled-back text, that version is saved and text is lost for good.

## Cause

- A repaint assigns new html and replaces every field. `SurfaceSlot` withheld it while a control had focus, but only for `REPAINT_HOLD_MS` = 30 s from the FIRST focus. After that every render painted at once, also in mid-word.
- The Settings paint key is the page body (`panelProvider.pageFor`), which holds the saved preset text. Each settled write (`settledWrites.ts`, 300 ms) changed the key and repainted with text that was behind what was typed since.
- The caret came back only for `[data-setting]` controls. Preset (`data-chp-*`), role and command fields lost focus.

## What was built

1. **The hold lasts while a person types.** `withholdsRepaint(editingSince, now, lastKeyAt)` (`panelView.ts`) withholds while the last key is younger than `TYPING_QUIET_MS` (2 s, `typingHold.ts`), whatever the age of the focus. The 30 s limit stays for a focused control nobody types in.
2. **The page reports typing** (`typingScript.ts`) for every textarea and text, number and password input, paste included: the first key after a pause at once, then at most every 500 ms. An input-method composition counts as typing for as long as it lasts.
3. **The host asks before it paints under a focused text control** (`repaintQuestion.ts`, driven by `SurfaceSlot.paint`). `mayRepaint` carries a number; the page saves what it has not saved, then answers with the number and busy or clear. No answer in 1 s with the view visible: the document is kept and the question repeats on a bounded back-off (1, 2, 4, 8 s). A hidden or gone view: painted after the flush. A stale number is ignored; detach, blur and a paint cancel the question. A paint held back by typing also arms a timer for the end of the quiet time, so an outside edit appears at the latest after typing stops.
4. **Every paint settles first.** `renderNow` awaits the write queue and `settleEdits()` (the settling preset, role and command edits), rechecks the hold, then reads the settings. `settledWrites.settleForPaint` waits for the queue's WRITES only: the chain holds writes and nothing else, and a command's redraw starts after its own write and runs beside the next ones, so a paint made by a redraw never waits for itself and needs no exemption. The page flushes pending edits on blur and when it becomes hidden.
5. **A refused typed write paints nothing over the text** (`typedWrite.ts`). The refusal is said as before; the hold stays until focus leaves or a later write of that control is stored. Dropdowns release at once and snap back.
6. **Focus and caret come back for every text control** through one identity function (`focusKey`, `typingScript.ts`) used by the report and the restore. List items are named by their stable id, never by position; no stable id means no restore. Textareas also restore selection direction and `scrollTop`. A number input restores focus only (Chromium throws from `setSelectionRange`).
7. **The comments no longer claim nothing is lost.** The residual: keys pressed during the milliseconds of the document swap itself, after two quiet seconds.

Not done on purpose: keeping the typed text in `vscode.setState` and putting it back, which could overwrite a newer edit from another window. New messages carry no field value, only the control's name, the caret and numbers. No extra writes to `settings.json`.

## Tests

- `typingKeepsTheText.test.ts` — the regression (focus, 31 s, type, a settled write renders, type more: the box never goes back, the saved text is the typed one). **It fails on main**: "a sentence the person had just typed disappeared from the box", and the saved text was `The prompt. One. Three.` for `The prompt. One. Two. Three.`. Also: an outside edit waits and then shows while the box keeps what was typed; leaving the box inside the settle time rolls nothing back; a slow page is not painted over; a refused typed write, a valid one, a dropdown.
- `surfaceSlotTyping.test.ts` — the pure rule and the slot on a fake clock (asks after quiet, busy waits, clear paints, slow page back-off, hidden, stale number, detach, typing during the flush).
- `typingPage.test.ts` — the page script run in the DOM harness: busy within and after 2 s, password, composition, throttle and trailing report, the report carries no text, every field kind reports and restores, direction and scroll, a number field is never read, a reordered or removed preset is never misfocused.
- `src/test/host/typedPromptScenario.ts` — a real editor: a typed prompt reaches the real settings before a paint reads them. See *Deviations* for what a host cannot do.

## Other pages checked

- **`phrasesPage.ts` (the Phrases tab)** — not the same road. It is its own document, not the shared page; a text edit posts `edit` to `phrasesPanel.ts`, settles 300 ms and does NOT redraw (`phraseRepaints` is for add and remove only), and no slot or 30 s hold is involved. Adding or removing a row replaces the document after `settledWrites` drained the typed edits, so no text is lost; focus is not restored after that (a todo: `todo/PLAN_prompts_and_phrases_keep_the_caret_over_a_redraw.md`).
- **The Prompts tab (`pages/promptDetail.ts`)** — the same page, different store. Its box saves only on an explicit Save, and every input is kept in the webview's saved state as a draft before the handler returns, so its text survives a document swap by design. It is now covered by the typing report (a text area in the shared document), so the hold applies to it. It has no stable id for the box, so its caret is not restored (the same todo).

## Deviations

- The plan asked for a real-editor scenario that drives the actual Settings webview. **A host cannot reach a webview's DOM**: the extension API has no call that raises a key or input event in a webview, and every scenario in `src/test/host` says so (`revisionScenario.ts`, `defaultPhrasesScenario.ts`, `backupSettingsScenario.ts`). The scenario written covers what the host owns: a typed prompt, queued as the page's message is, is in the real user settings once the paint's settle (`settleChatPresetEdits`) has returned. It was written but could not be run on the author's machine (no `~/.vscode-test` and no Electron libraries); CI runs it. Typing across a delayed repaint is covered at the page level (DOM harness, real page script) and at the slot level (one clock for the page, the slot and the write queue).
- The refusal-of-a-typed-write bookkeeping lives in `typedWrite.ts` rather than in `panelProvider.ts` (kept small on purpose; `panelProvider.ts` is about 5,000 lines).
- `chatTabEmbed.ts` and `rolesEmbed.ts` no longer post their own focus messages; the shared script does it for them.
