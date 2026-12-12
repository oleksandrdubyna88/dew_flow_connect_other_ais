
## Follow-ups (coai code gate, 2026-12-05)

- The phrase file is written when `coai.phrases` or the data directory changes, and once after the sidebar said `menuReady` (SPEC B); never during activation. So a person who never opens the sidebar and changes nothing gets no first write in that window: the band shows the phrases of an earlier write, if there was one, or none. A timed first write after activation, outside the 2 s budget, is a follow-up (plan-gate finding 2, rejected as a plan change).
- `FileEdit.PutBackIfUnchanged` compares and then renames; another writer of `settings.json` between the two is overwritten. Claude Code takes no lock, so no shared lock exists. Residual race, recorded.
- A `settings.json` that holds only a byte order mark and white space: the mod target takes it as blank (review fix, 2026-12-06), but the two hook targets (`ClaudeHook`, `ClaudeAskHook`) refuse it as "no JSON tokens" and write nothing. Safe, but the run ends 78. Found while fixing the mod reader; not changed in E3.
