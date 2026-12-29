---
id: "common.coai-document-gate"
load: "conditional"
tasks: ["plan","docs"]
---
<!-- coai-document v4 -->
## Reviewing a DOCUMENT rather than a change

<!-- owns: coai — the MCP server this stage belongs to, named in its tool prefix -->
<!-- owns: ConnectOtherAIs — the product that serves the document stage, as its panel names it -->
<!-- owns: mcp__coai__review_document — a tool name a session types; there is no generic spelling of it -->
<!-- owns: mcp__coai__review_plan — the gate this one is confused WITH; naming it is the whole correction -->
<!-- owns: mcp__coai__review_code — what that other gate unlocks, and the cost of arriving here instead -->

> **This extends [coai-review-gate.md](coai-review-gate.md), and it is a separate file because that
> one is frozen.** `tools/rules.test.mjs` hashes all 24 migrated rule bodies against baseline
> `5d6984eb` as evidence that nothing was lost when the rules moved, so adding a section to that
> rule turns the suite red. The house precedent — `common/task-lifecycle.md`,
> `common/subagent-models.md` — is a new file that says where it belongs once the inventory retires.
> **Where this belongs then: as a final section of `coai-review-gate.md`, after step 6.**

`mcp__coai__review_document` is ConnectOtherAIs' other gate, and it is a different shape from the
one next door: no plan round before it and no code round after it, because the document IS the work.
Reach for it when what you are producing or checking is a document — a specification, a policy, a
proposal, a brief, a requirements list — rather than a diff.

**A PLAN is not one of these, and that is the mistake this paragraph exists to stop.** A plan is a
proposal and a requirements list, so it matches the words above twice — which is exactly why the
words above are not the test. The test is what exists when the task is FINISHED. If the answer is a
DIFF — source, configuration, a schema, a migration, a generated asset, anything this repository
carries afterwards — then the document in your hand is a plan for that diff, and it goes to
`mcp__coai__review_plan`, which is the only gate that unlocks `mcp__coai__review_code`. If the
deliverable is the text itself and nothing will be built from it, it belongs here, at
`mcp__coai__review_document`. Sending a plan here is not a near miss: it costs a full round of every
enabled provider's reviewers and leaves the code gate exactly as shut as it was, because a document
round is keyed by the document while the code gate asks about the branch — and the refusal you
eventually meet says nothing about which gate you used by mistake.

Everything the review-gate rule says about this being ADDITIONAL to your own review, about the
`commands` a round may carry, and about `call_human` and `not_reviewed` applies here unchanged.

1. `open` for the repository you are working in — `repoPath` is that checkout's own path, `branch`
   is its current branch. A document review still happens IN a repository.
2. `review_document` with the document ONE of two ways, never both:
   - `documentPath` — a file inside that repository, read as UTF-8 text. It is refused if it is
     outside the repository, if it is not text, or if it is larger than the bound; each refusal says
     what to do instead.
   - `documentText` — the document itself, and then `documentName` is REQUIRED. That name is what
     makes a second round be about the same document after you have edited it.

   Plus `purposeText`: what the document is FOR — who has to act on it, what they must be able to do
   after reading it, and what it deliberately does not cover. Required, for the same reason a code
   round requires a scope: a reviewer given only the document can say whether it is well written,
   never whether it does its job, and a specification can be clear, complete, internally consistent
   and about the wrong project.
3. `resolve` with a decision for EVERY finding — **and pass the same `document`**. A document review
   is its own session, keyed by the document rather than by the branch, so one branch holds as many
   of them as you like and `resolve` has to be told which. `status` takes it the same way.
4. Act on the VERDICT before you consider another round, exactly as you would at the other gates:
   `revise` → fix what you accepted and call `review_document` again; `proceed`, `good_enough` or
   `continue_anyway` → the document gate is done, and your summary says what you took and what you
   declined; `not_reviewed` → no reviewer answered: `resolve` with the same `document`, and your
   summary says the document was NOT reviewed and why — never that it passed; `call_human` (never
   under policy `auto`) → surface the open findings and stop, with `ask_human` to fetch the person;
   `escalated` → apply the named step and run a fresh round. Running the review again is never a way
   past a verdict that asked for something else.
5. Editing the document between rounds keeps the session: identity is the path, or the name you gave
   raw text, never the content. A review that has FINISHED is re-opened only with
   `newReview: true`, which starts a fresh review and leaves the finished one on the record.

**The reply carries one thing the other gates do not: `notes`** — each reviewer's prose about the
whole document, one entry per reviewer. It gates nothing, and it is never merged: findings are
deduplicated because two vendors agreeing is stronger evidence of one defect, while three vendors'
separate accounts of one document is the whole reason to read them. That is where a summary comes
back, and it is what to pass on when somebody asked what a document says.

Which reviewers run is the operator's choice, in the Document stage of its UI: the product ships two —
one that reads for whether the document does its job, one that writes the account — and a person can
add their own, in their own language, with their own prompt.

## Definition of Done

- [ ] `open` was called for the repository the document lives in, before anything else.
- [ ] The document was passed ONE way — `documentPath`, or `documentText` with a `documentName` —
      and `purposeText` said what the document is for.
- [ ] Every finding of every round got an `accept` or a reasoned `reject` through `resolve`, with
      the same `document` passed back.
- [ ] The verdict was acted on rather than re-run: fixes for `revise`, a person for `call_human`,
      the named step for `escalated`, and a summary that says the document was not reviewed for
      `not_reviewed`.
- [ ] The reviewers' `notes` were read and passed on — that is the account somebody asked for, and
      it is the one thing a findings list does not contain.
- [ ] The summary names the verdict, the reviewer count, and what was accepted and declined.
