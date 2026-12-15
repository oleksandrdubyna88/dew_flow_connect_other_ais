# PLAN — the Prompts tab and the Phrases tab put the caret back after a redraw

> Status: **plan only, nothing implemented yet, 2026-12-15.** Scope: `src_vs_code/pages/promptDetail.ts`, `src_vs_code/src/phrasesPage.ts`, `src_vs_code/src/phrasesPanel.ts`. A side finding of [PLAN_typing_keeps_the_text.md](../research/PLAN_typing_keeps_the_text.md).

## Symptom

No text is lost on either page, but a redraw takes the caret away.

- **Phrases tab.** Adding or removing a row calls `render()` (`src_vs_code/src/phrasesPanel.ts:82-90`), which assigns a new document to the panel; `settledWrites` has written the typed edits first, so the words are kept, but the box the person was in loses focus. The page has no focus report: its only listeners are the delegated `input` (`phrasesPage.ts:153-159`) and `click` (`phrasesPage.ts:160-166`).
- **Prompts tab.** The detail pane is drawn by `DetailPane.draw` (`pages/promptDetail.ts:296`); the box is built by `textOf` (`pages/promptDetail.ts:83-91`) with a class and an aria-label but no stable id and no `data-*` name, so the shared `focusKey` (`typingScript.ts`) names it `''` and restores nothing. The draft itself survives: every input is kept in the webview's saved state (`promptDetail.ts:324-331`).

## Change

1. Prompts: give the box `data-prompt-key="<key>"` in `textOf` (the open row's key is what `draw` already has) and teach `focusKey` in `src/typingScript.ts` to name it `prompts|<key>||text`; add that shape to `FOCUS_ID` in `src/focusSpot.ts` only if it does not already match.
2. Phrases: the page is its own document, not the shared page script, so it needs the report itself. Add to `phrasesHtml`'s script a delegated `focusin` / `focusout` that posts `{type:'focus', id, start, end}` for `[data-field]` boxes (the id is `phrases|<row id>||<field>`), and have `phrasesPanel.ts` keep the last one and put it back after `render()` through `focusRestoreScript` (`src/typingScript.ts`).
3. A removed row restores nothing: the id of a row that is gone is not in the new document.

## Build order

1. A page test for each page that fails first: the focused box and its caret are back after a redraw (`pages` DOM shim for Prompts, the harness of `phrasesPage` for Phrases), and a removed row restores nothing.
2. Prompts (steps 1), then Phrases (step 2).
3. Update the two rows of `research/module_extension.md` that name these pages.

## Definition of Done

Both page tests green; the shared typing report is not duplicated (the Phrases script posts the same message shapes as `typingScript.ts`); no extra write to settings.json.
