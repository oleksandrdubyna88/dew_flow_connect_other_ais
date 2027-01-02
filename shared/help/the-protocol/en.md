<!-- words: mcp, tools, prompts, protocol, open, resolve, verdict, proceed, revise, not_reviewed, good_enough, status, providers, help, order, gate, finding, accept, reject -->
# Under the hood: how your AI talks to coai

## whatItIs

`coai-mcp` gives your AI a set of tools. The AI calls them in a fixed order, and coai answers with findings and verdicts. You call none of them yourself. This article helps you to read what your AI says it is doing.

![talk] Drawing: an AI works through the plan gate.

## why

The order is kept by refusals, not by good will. `review_code` refuses until the plan stage is passed. `review_tests` refuses until the code stage is passed. A new round waits until every finding of the last one has an answer.

## setup

Nothing to do. The coai snippet in your repository tells the AI the order.

## usage

**The way of a change:**

- `open` starts the session of one repository and one branch. A second `open` continues the same session.
- `review_plan` sends the plan to the reviewers and brings back their findings.
- `resolve` records an answer for every finding: accepted or rejected. A rejection needs a reason.
- If the verdict asks for it, the AI corrects the plan and sends it again.
- `review_code` does the same for the code, and `review_tests` for the tests.

**The verdicts:**

- `proceed`: the findings are few or light enough. Go on.
- `revise`: correct the work and ask again.
- `good_enough`: the last round is used, and findings are left. The work goes on, and the AI must tell you about them.
- `not_reviewed`: no reviewer answered. The work goes on, but nobody checked it. This is not a pass.
- `skipped`: this stage did not run, and the reason stands beside it.

No verdict waits for a person. Read what your AI reports at the end.

**A rejected finding** does not count again in later rounds, unless a reviewer brings a new argument.

**Other reviews:** `review_document` is for a text that is the result itself. `review_feature` is for a large plan as a whole, at the end. `show_variants`, `review_variants` and `variant_choice` belong to the design gate and the architecture gate.

**Tools that change nothing:**

- `providers` says which reviewers are ready, and why one is not.
- `status` shows where a session stands. It also lists findings that wait for an answer. An AI that lost a reply finds them there.
- `conventions` says where the copy of your shared rules is.
- `roles` lists the models for the jobs that coai starts itself, and the rules of the work method.
- `help` is this help, in English. Ask your AI "how do I … in coai?" or show it an error message, and it can look here. `help` works without a network, and also when your settings are broken.

**Advice:** `cons` asks another model when the AI is stuck, and `cons_close` records how that ended. `consask` asks several models before the AI asks you.

**Work that coai starts itself:** `validate_work`, `start_work`, `work_status` and `work_cancel` are for a whole plan. `start_role`, `role_status` and `role_cancel` are for one job.

`ask_human` does nothing any more. It only tells the AI to ask you in your own conversation.

**Prompts.** `cons` is also a command for you. In Claude Code type `/mcp__coai__cons` and, if you like, your problem after it. `gate-draw` tells the AI how to draw the variants for a gate.

## whatCanGoWrong

**The AI says that `review_code` was refused.** The plan stage is not passed yet, or the findings of the last round have no answers. Tell it to call `status` and to finish that first.

**The AI accepts everything, and the rounds do not end.** Every change brings new text and new findings. Tell it to reject what is wrong, with a reason, in the first round.

**The AI cannot see the tools.** The article about installing the server tells what to do.
