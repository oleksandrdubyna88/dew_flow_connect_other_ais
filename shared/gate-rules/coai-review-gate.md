---
id: "common.coai-review-gate"
load: "conditional"
tasks: ["plan","implement","pr"]
---
<!-- coai-snippet v25 -->
## Multi-model review gate (ConnectOtherAIs)

Work in this repository passes the gates of the `coai` MCP server; its instructions and tool
descriptions say how.

- **Shared conventions.** Once per task, call coai's `conventions` tool and read the file it names
  (coai's local copy of {{source}}; works offline). Without coai, read {{source}}. Apply the rules
  that fit this project; this repository's own instruction files win.
- **Gates.** Plan, then code, then tests, then the pull request. A coai gate is IN ADDITION to your
  own review, never instead of it: run your own review and start the coai round AT ONCE. Never hand
  a reviewer a bare diff: every code round carries the scope too (the goal, what must be true when
  it is done, the constraints), the plan round's scope when there was one. A document
  that is itself the deliverable goes to `review_document`.
- **The whole feature.** When the last pull request of an issue is merged, and before the release, call `review_feature` with
  `issue`, `planText` and all its pull requests; coai decides whether it is large enough. When the reply has an
  `issueComment`, put it on the issue: at once after a skip, else after `resolve`. For a plan that is a file, send `planPath` and
  `baseRef` after its last epic instead.
- **Design and architecture gates.** Every plan sent to `review_plan` carries two lines, `UI change: yes|no — <reason>`
  and `Architecture change: yes|no — <reason>`. A `yes` opens that gate after the plan stage: draw the variants,
  `review_variants`, `resolve`, `show_variants`, then wait with `variant_choice`; the code round follows the choice.
- **Consultations the work owes.** Call `cons` with `step: "before_plan"` before you write a plan, with `step: "after_plan"` over
  the written plan before the first `review_plan`, and with `step: "gate_architecture"` or `step: "gate_design"` after the gate's
  review round and before `show_variants`, and with `step: "gate_manual"` before each `show_manual_tests`. Those calls refuse without it. One that nobody answers counts as made: go on.
- **Manual tests.** What only a person can check goes into `acceptance` of `review_tests` as a whole test with `by: "person"`: critical
  ones only, as few as possible, and only after the release what is impossible before. Show them with `show_manual_tests`, wait with
  `manual_test_result`, never ask for them in the terminal. No merge and no release while a "before" check is due. Write a skip into
  the issue, then `record_manual_skip`.
- **Commands.** When a round's reply carries `commands`, they outrank your own defaults: follow them
  and say which ones you applied.
- **Questions.** Before you ask the person anything, ask `cons` or `consask`, whichever fits the
  situation. Ask the person only when they give no answer.
- **Shell.** tmux only with a private socket (`tmux -S <socket>`) and `env -u TMUX`; never a tmux
  kill without that socket. `set -o pipefail` before piping a check into `tail` or `head`.
- **Report** each verdict with its reviewer count, what was not reviewed, the findings you declined
  and why, and — with a gate round — the conventions you applied or skipped.
<!-- /coai-snippet -->
