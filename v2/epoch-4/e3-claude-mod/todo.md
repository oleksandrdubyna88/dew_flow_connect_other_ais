
## Follow-ups (coai code gate, 2026-12-05)

- The phrase file is written only after the sidebar said `menuReady` (SPEC B). A person who never opens the sidebar gets no phrases in the band. A timed first write after activation, outside the 2 s budget, is a follow-up (plan-gate finding 2, rejected as a plan change).
- `FileEdit.PutBackIfUnchanged` compares and then renames; another writer of `settings.json` between the two is overwritten. Claude Code takes no lock, so no shared lock exists. Residual race, recorded.
