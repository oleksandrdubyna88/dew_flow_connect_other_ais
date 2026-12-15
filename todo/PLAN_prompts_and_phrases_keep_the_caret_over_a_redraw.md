# PLAN — the Prompts tab and the Phrases tab put the caret back after a redraw

> Status: **plan only, nothing implemented yet, 2026-12-15.** Scope: `pages/promptDetail.ts`, `phrasesPage.ts`, `phrasesPanel.ts`. A side finding of [PLAN_typing_keeps_the_text.md](../research/PLAN_typing_keeps_the_text.md).

## Symptom

No text is lost on either page, but a redraw takes the caret away. On the Phrases tab, adding or removing a row replaces the whole document (after the typed edits were written), and the box the person was in loses focus. On the Prompts tab, a repaint of the Settings document re-creates the detail pane; the draft is restored from the webview's saved state, but the box has no stable id, so focus and caret are not restored.

## Change

- Name the Prompts detail box by the open prompt's key and report and restore it with the shared `focusKey` (`typingScript.ts`).
- Give the Phrases page the same: remember the focused field's `id/field` and caret across `render()` in `phrasesPanel.ts`, and restore them after the document loads.

## Definition of Done

Page tests in the DOM harness for both pages: the focused box and its caret come back after a redraw, and a removed row restores nothing.
