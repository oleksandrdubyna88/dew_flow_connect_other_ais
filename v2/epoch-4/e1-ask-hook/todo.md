# Epoch 4 E1 (ask hook): open points

## Owner question: should a not-measured record REMOVE an old ask-hook group? (security verify E1S-14)

When the capability record is not `measured` and our group is already in `settings.json` (from an earlier install), an install run now says so in the skip reason
("OUR GROUP IS STILL IN settings.json ... `--remove` takes it out") and changes nothing. The hook binary itself prints nothing when its own record is not measured. That is safe only
while an empty output still shows the native widget; a record can be `failed` exactly because that case does not hold. Also the command path of the old
group is not moved to the new binary. So the old group is not proven harmless.

The alternative is that the install run takes the group out by itself. That adds a `remove` action to the words of s4 t1 d2 ("skipped, nothing written"), so it is a plan change
and was not built. Question for the owner: keep the report-only behaviour, or make the install remove the group?

## Measure in the next real session (security verify E1S-16)

The record `claude.askHook.notMeasured` lists what was never measured: the permission modes `bypassPermissions` and `dontAsk`, exit code 2, and the real 120 s hook timeout.
If a real session runs again, measure these and move them into the `modes` table.

## Follow-ups

- QuestionConsultService stamps with DateTime.UtcNow; move it to an injected TimeProvider (coai code gate 2026-12-05, finding 0, rejected as out of scope).
