<!-- words: mcp, tools, prompts, protocol, open, resolve, verdict, proceed, revise, not_reviewed, good_enough, status, providers, help, order, gate, finding, accept, reject, manual tests, mandatory -->
# Under the hood: how your AI talks to coai

## whatItIs

`coai-mcp` gives your AI a set of tools. The AI calls them in a fixed order, and coai answers with findings and verdicts. You call none of them yourself. This article helps you to read what your AI says it is doing.

![talk] Drawing: an AI works through the plan gate.

## why

coai does not trust that an AI keeps the order. It refuses a wrong step. `review_code` refuses until the plan stage is passed. `review_tests` refuses until the code stage is passed. After every round the AI must call `resolve`, also when there are no findings. Before that nothing goes on.

## setup

Nothing to do. The coai snippet in your repository tells the AI the order.

## usage

**The way of a change:**

- `open` starts the session of one repository and one branch. A second `open` continues the same session.
- `review_plan` sends the plan to the reviewers and brings back their findings.
- `resolve` records an answer for every finding: accepted or rejected. A rejection needs a reason.
- If the verdict asks for it, the AI corrects the plan and sends it again.
- `review_code` does the same for the code, and `review_tests` for the tests. Both read only what is committed on the branch.
- If something can be checked only by you, `show_manual_tests` brings it to you, and `manual_test_result` reads your answers.

**Questions on the way.** At fixed moments the AI must first ask another model with `cons`: before a plan, when the plan is written, before drawings are shown, and before a round of manual tests. The answers of `open`, `status` and `resolve` name the question that is due now. Without it the next step is refused. It is enough to ask: a model that does not answer stops nothing. You can switch this off under **Settings › Cons & consask › Cons**.

**The verdicts:**

- `proceed`: the findings are few or light enough. Go on.
- `revise`: correct the work and ask again.
- `good_enough`: the stage has no rounds left, and some findings are open. The work goes on, and the AI must tell you about them.
- `not_reviewed`: the ordinary reviewers gave no answer. The work goes on, but it was not checked. This is not a pass.
- `skipped`: this review did not run, and coai gives the reason.

No verdict waits for a person. The design gate and the architecture gate may wait until you choose a variant. The manual tests before a release wait for your answers. Read what your AI reports at the end.

**A rejected finding** does not count again in later rounds, unless a reviewer brings a new argument.

**Other reviews:** `review_document` is for a document that is the result of the task, for example a specification. `review_feature` is for a finished feature as a whole, before the release. `review_variants`, `show_variants` and `variant_choice` belong to the design gate and the architecture gate, in this order.

**Manual tests:** `record_manual_skip` notes that your reason for a skipped test stands in the issue. `close_manual_tests` ends the tests of work that is given up.

**Tools that change nothing:**

- `providers` says which reviewers are ready, and why one is not.
- `status` shows where a session stands. It also lists findings that wait for an answer. An AI that lost a reply finds them there.
- `conventions` says where the copy of your shared rules is.
- `roles` lists the models for the jobs that coai starts itself, and the limits for a work plan.
- `help` is this help, in English. Ask your AI "how do I … in coai?" or show it an error message, and it can look here. `help` works without a network, and also when your settings are broken.

**Advice:** `cons` asks another model, at the fixed moments and when the AI is stuck, and `cons_close` records how that ended. `consask` asks several models before the AI asks you.

**Work that coai starts itself:** `validate_work`, `start_work`, `work_status` and `work_cancel` check and run a whole work plan. `start_role`, `role_status` and `role_cancel` are for one helper, for example a coder.

`ask_human` does nothing any more. It only tells the AI to ask you in your own conversation.

**Prompts.** `cons` is also a command that you can type yourself. In Claude Code type `/mcp__coai__cons` and, if you like, your problem after it. `gate-draw` tells the AI how to draw the variants for a gate.

## whatCanGoWrong

**The AI says that `review_code` was refused.** There are four common reasons: the plan stage is not passed, the last round has no `resolve`, a design or architecture gate waits for a choice, or the changes are not committed. Tell it to call `status` and to finish that first.

**The AI says that a consultation is missing.** It forgot to ask another model at a fixed moment. Tell it to call `status`, which names the question, and to ask it with `cons`.

**The AI accepts everything, and the rounds do not end.** Every change brings new text and new findings. Tell it to reject what is wrong, with a reason, in the first round.

**The AI cannot see the tools.** The article about installing the server tells what to do.
