# Under the hood: the protocol your AI follows

## whatItIs

Twelve tools, in a fixed order. `open` starts a session for a repo and branch. `review_plan` sends the plan to every reviewer. `resolve` records an accept or reject for EVERY finding. `review_code` does the same for the diff, with four roles per vendor. `review_document` is the other gate — a DOCUMENT rather than a diff, with no plan round before it and its own session per document. `review_feature` is the fourth gate, called once at the end of a plan of three or more epics, before the release: every earlier round saw one slice, and this one sends the whole feature to the reviewers you ticked for features — a plan of fewer epics is recorded as *skipped* and does not block. `providers` reports health, `status` re-orients a resumed conversation, `ask_human` brings the gate’s own questions to you, and sends the assistant’s own back to its chat — and `consask` comes before it: consask, every model row you configured answering the assistant’s question at once, so you are asked only what they could not settle (after the plan’s first two question batches, until the release; a production risk has them asked first, and their answers come with the question). `cons` and `cons_close` are the two that gate nothing: with `cons` a stuck assistant asks another vendor’s model about your working tree as it stands, and gets an answer back rather than a verdict; with `cons_close` it records how that consultation ended — *solved*, *not solved* or *abandoned* — once it has verified the advice.

## why

Ordering is enforced by refusal rather than by good behaviour: `review_code` refuses until a plan round has reached *proceed*, so a skipped stage is impossible rather than discouraged.

## setup

Nothing to set up — your AI drives this. The snippet you pasted into the repository is what tells it the order.

## usage

A rejection needs a reason, and the reason is kept: a finding you rejected is discounted in later rounds unless a reviewer raises it again with something new. That is what stops a loop from re-litigating a decision you already made.

## whatCanGoWrong

A round where NOBODY answered never passes. An empty result set is the absence of evidence, not evidence of absence — the gate calls for a person instead, which is the one case where "no findings" must not mean "approved".
