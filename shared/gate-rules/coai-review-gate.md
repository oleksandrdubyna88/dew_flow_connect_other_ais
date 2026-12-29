---
id: "common.coai-review-gate"
load: "conditional"
tasks: ["plan","implement","pr"]
---
<!-- coai-snippet v21 -->
## Multi-model review gate (ConnectOtherAIs)

Work in this repository passes the gates of the `coai` MCP server; its instructions and tool
descriptions say how.

- **Shared conventions.** Once per task, call coai's `conventions` tool and read the file it names
  (coai's local copy of {{source}}; works offline). Without coai, read {{source}}. Apply the rules
  that fit this project; this repository's own instruction files win.
- **Gates.** Plan, then code, then tests, then the pull request. A document that is itself the
  deliverable goes to `review_document`; a plan of three or more epics gets `review_feature` once,
  before release.
- **The person** is asked only what `consask` did not settle, and always about: an action outside
  this working copy (release, publish, another owner's repository), a change to their machine or
  accounts, a pure preference.
- **Report** each verdict with its reviewer count, what was not reviewed, the findings you declined
  and why, and — with a gate round — the conventions you applied or skipped.
<!-- /coai-snippet -->
