# Epoch 4 E4 (local pages): open points

## Follow-ups

- **Verify the origin of a message in the six older pages (SonarCloud `typescript:S2819`).** `pages/connect.ts` now drops every message that is not from the extension host (its
  `origin` is the page's own origin, its `source` is the outer webview frame and neither `null` nor this window; the evidence is written at `connect`). Six pages of `src_vs_code/src`
  still hand every `message` event to their handler without a check, as `connect` did before. They are not new code of this pull request and were not changed here. Each one needs the
  same four-part check (`event.origin !== window.origin`, `window.origin === 'null'`, `event.source === null`, `event.source === window`) and a test that delivers a message from a foreign
  origin and sees the page unchanged:
  - `src/textTone.ts:133`
  - `src/phrasesPage.ts:171`
  - `src/roundsLog.ts:2300`
  - `src/busyMark.ts:232`
  - `src/remoteAccountsPage.ts:656`
  - `src/chatPage.ts:2103`

  These pages are one template literal of script each, so the check goes into the script text, and `pageScriptHarness.ts` (the fake window of their tests) must hand out events with
  the same `origin` and `source` as `runPage.ts` does. A page that moves onto `pages/connect.ts` gets the check with the move.
