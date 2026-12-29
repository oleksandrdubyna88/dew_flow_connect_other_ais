# The work method - the rules `validate_work` checks

This file is the readable half of the work-plan contract. The machine-readable halves are `shared/work-plan.schema.json` (keys,
types, ids, enums) and `shared/work-plan-vectors.json` (one failing and one passing example per error code). The checker is
`coai-mcp --validate-work <feature-dir>` and the MCP tool `validate_work(repoPath, featureFolder)`. It reads the working tree and
changes nothing.

## The folder tree

```
<feature>/feature.yaml
<feature>/epoch-N/epoch.yaml
<feature>/epoch-N/eN-<name>/epic.yaml
<feature>/epoch-N/eN-<name>/stories/sN-<name>/story.yaml
```

**A story is the last level of the plan and its unit of work** (owner decision 2026-12-29): one coder job, one code gate,
one status and one merge each. A story is not split into smaller parts. Its `story.yaml` carries the work keys:
`kind`, `complexity`, `parallel`, `files`, `dod` (required), `security` and `status` (optional).

A folder that matches none of these names (`architecture`, `spikes`, `_gen`) is not part of the plan and is not read. A symbolic link is not followed.

## Limits come from the device

The numbers are never typed into the checker. They are the `workMethod` of the `roles` answer: the shipped defaults of
`shared/role-defaults.json`, with a person's `COAI_ROLES_WORK_METHOD` over them (environment, then the settings file). The answer
of `validate_work` names them and says `source: device` (a person set one) or `source: default`, with the `settingsRevision`.
A plan that is valid on one device can be invalid on another. A `workMethod` in `feature.yaml` is a note only, never a limit.

| Limit | Default | Meaning |
|---|---|---|
| `maxEpicsPerEpoch` | 5 | epics in one `epoch.yaml` |
| `mvpEpics.min` / `.max` | 1 / 2 | the first epics (in the order of their folder numbers, `e1`, `e2`, ...) are `mvp: true`; their count is within min..max; no `mvp: true` after the first epic without it |
| `maxStoriesPerEpic` | 8 | story folders of one epic |

An epic may have no stories yet (they are planned later). `maxTasksPerStory` is retired: a person who still sets it in
`COAI_ROLES_WORK_METHOD` gets a problem that says so, and the other keys stand.

## Old task folders (plans written before a story was the last level)

A plan written before 2026-12-29 holds `stories/sN-<name>/tasks/tN-<name>/task.yaml`. It keeps reading: a story whose
`story.yaml` has none of the work keys and whose folder holds task folders is read from those task files, FOLDED into
the story. Nothing writes or asks for a task folder any more, and a request that names a `task.yaml` (the coder's
`taskFile`, the scope of `start_work`) is refused with the name of its `story.yaml`.

| Story key | Folded from the task files |
|---|---|
| `kind` | `security` when any task is kind security; else the one kind every task shares; else `code` |
| `complexity` | the highest |
| `parallel` | `false` (the order of the tasks inside the story is gone, so the story runs alone) |
| `files` | every task's files, in task order, without repeats |
| `dod` | every task's items in task order, numbered again `d1..dN`, each item led by its task folder (`t2-x: …`) |
| `security` | `true` when any task says `true` or is kind security; `false` when every task says `false`; else absent |
| `status` | `done` when every task declares done; empty when none declares one; `open` when none declares more than open; else `in-progress` |
| `dependsOn` | the story's own (a task's `dependsOn` is not read) |

Such a story adds one note. A task file keeps the shape it always had, so a fault in it is the error it always was. A
story that has work keys of its own and also task folders is read from its own keys (all required ones), and a note says
its task folders are not read.

## Rules and error codes

| Code | The rule |
|---|---|
| `yaml-too-large` | a file above 64 KiB |
| `yaml-syntax` | the file is not YAML of the subset below |
| `yaml-forbidden` | an anchor, alias, tag, flow collection other than `[]`, block scalar (`\|`, `>`), directive or a second document |
| `yaml-duplicate-key` | a key twice in one map |
| `missing-file` | an epoch, epic, story (or old task) folder without its YAML file; no `feature.yaml` is not a plan at all (exit 65) |
| `wrong-type` | a value of the wrong type: `complexity: "5"` (a string), `parallel: yes` (a plain `yes` is a string), a list where a map belongs |
| `missing-key` | a required key is absent |
| `unknown-key` | a key below the feature level that the schema does not name (`secuirty`) |
| `bad-id` | an id does not match its pattern in full: epoch `^epoch-\d+$`, epic `^e\d+-[a-z0-9-]+$`, story `^s\d+-[a-z0-9-]+$`, an old task `^t\d+-[a-z0-9-]+$`, dod `^d\d+$` |
| `bad-value` | an enum or range fails: `kind`, `status`, `complexity` outside 0..10, a `files` entry that is not a path inside the repository |
| `folder-id-mismatch` | the folder name is not the id of the file in it (epoch, epic, story, old task). The feature id is free |
| `list-folder-mismatch` | the `epochs` list of `feature.yaml` or the `epics` list of an `epoch.yaml` is not the set of folders |
| `too-many-epics` | more epics than `maxEpicsPerEpoch` |
| `too-many-stories` | more stories than `maxStoriesPerEpic` |
| `mvp-count` | the number of leading `mvp: true` epics is outside `mvpEpics.min..max` (an epoch with fewer epics than `min` needs all of them) |
| `mvp-order` | an epic is `mvp: true` after an epic that is not |
| `unknown-dependency` | a `dependsOn` entry names nothing (see below) |
| `ambiguous-dependency` | a `dependsOn` entry names two things |
| `dependency-cycle` | the dependencies go round; the message holds the path |
| `parallel-dependent` | two `parallel: true` sibling stories (of one epic) where one depends on the other, directly or through other stories |
| `parallel-files` | a `parallel: true` story with no `files`, or with a glob (`*`, `?`, `[`, `{`) in a `files` entry |
| `parallel-overlap` | two `parallel: true` sibling stories whose `files` overlap: equal, or one is a path prefix of the other (case-insensitive) |
| `empty-dod` | a story with no `dod` item |
| `duplicate-dod-id` | two `dod` items of one story with the same id |
| `security-contradiction` | `kind: security` with `security: false` |

## Dependencies (`dependsOn`)

An entry resolves to a node of the same level, never to another level:

1. **A sibling**: an epoch of the feature, an epic of the same epoch, a story of the same epic. A node that depends on itself is a cycle.
2. **The same level in an epic (or epoch) this one depends on** (decision 0.4 of the epoch 3 E1 spec): a story id is looked up in the epics that the node's own epic lists in its `dependsOn`; an epic id is looked up in the epochs that the node's epoch lists. One match resolves it, two are `ambiguous-dependency`.
3. **`<epic>/<story>`** for a story: the story named in the epic named (any epic of the feature).

Anything else is `unknown-dependency`. Cycles are searched over all resolved edges of one level.

## Notes (never errors)

- `feature.yaml` holds a `workMethod` number that differs from this device's limit.
- A story text (title, a dod item) holds a word of `shared/credential-words.json` while the story has no `security: true`.
- A story was read from old task folders, or has work keys of its own beside old task folders that are not read.

## `important`

The answer lists every story that must run on the `important` model list, with the reason: `security: true`, `kind: security`, or
`complexity: 10`. The router uses the same rule (`ImportantRule`).

## Status of an item (computed, never written)

`status` in a story file is ONE input of the status of a story, not the status itself. **coai computes the status when the tree is read (`--plan-tree`) and writes no file**; the person or the main AI edits the YAML, and nothing else does.

| A story is | When |
|---|---|
| `done` | it is green (its latest coder job ended `succeeded`, or, with no coder job, the file says `status: done`) and the latest code gate that covers it (its own `workItem`, else its epic's) ended with `proceed`, `good_enough` or `not_reviewed` and was resolved. A gate covers the story only when it was resolved AFTER the story's last coder job ended and after every other event of the story ended (a job of another role, a consultation, a question, a round of another stage) |
| `in-progress`, "not gated" | it is green and no such gate exists: there is no code gate, the latest one was resolved before the last work on the story ended, or work on the story (a job, a consultation, a question) has started and not ended |
| `in-progress` | it has any round, consultation or role job, or the file says `in-progress` |
| `open` | every other case |

Only the events recorded in this repository count (a checkout of it, or a removed one whose commit is an object of it); the answer says how many others it left out. The latest event decides (by end time, then record id), so a later failed job or a later round that does not advance takes `done` away. An epic or epoch is `done` when all its stories are done, `open` when none has started, `in-progress` otherwise. When the declared and the computed status differ, both are shown.

## The YAML subset

Block maps, block lists (a list may sit at the same indent as its parent key), `[]`, plain scalars, double-quoted scalars (JSON
escapes), single-quoted scalars (`''`), `#` comments, one optional leading `---`. A plain `true` or `false` is a boolean, a plain
integer is an integer, a quoted scalar is always a string; any other plain scalar is a string (`yes`, `5.0`). A file of the
subset is also YAML, so any YAML tool reads it. The files of `v2/` are written by `v2/_gen/gen-v2.mjs`, which writes nothing else.
