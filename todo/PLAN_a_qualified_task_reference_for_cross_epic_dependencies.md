# A qualified task reference (epic/story/task) for cross-epic dependencies

> Status: TODO, not planned. Found 2026-11-30 by the code gate of PR #1037 (v2 epoch 3 E1), accepted as a follow-up and not built there.

## The finding

A qualified task reference (epic/story/task) for cross-epic dependencies, when two depended epics have the same task id (coai code gate, PR #1037, 2026-11-30).

## Where it bites

`src_mcp/core/Work/WorkDependencyRules.cs` resolves a task's `dependsOn` entry to a sibling task of its story, or else to the task of that id in a story of an epic its epic depends on (decision 0.4 of the epoch 3 E1 spec). A task id is only unique inside its story, so when two epics it depends on each hold a task of the entry's id, the entry is `ambiguous-dependency` and the only cure today is to depend on something else. A story entry already has the qualified form `<epic>/<story>`; a task entry has none.
