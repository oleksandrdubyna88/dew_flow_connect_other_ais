# The prompts, in full

## whatItIs

The complete text of every prompt this product sends to a reviewer — the four universal ones, the twenty narrow lenses, the conventions pass, the three document prompts, the document summary and the feature review. Nothing is paraphrased here; this is what the model reads.

## why

A review you cannot audit is a review you have to take on faith. Knowing exactly what was asked is what lets you judge whether an answer was fair — and whether a finding you disagree with came from a bad model or a bad question.

## setup

Nothing to set up. What is printed below is compared against the server's own prompt files by a test, so it cannot drift from what actually runs.

The **conventions** prompt is grouped on its own because it is the one prompt of a code role of its own, Conventions: not a lens on another role's question, but a different question, asked in every round that role has. Its rules arrive with it — the project's own `CLAUDE.md`, `AGENTS.md`, `GEMINI.md` and `.claude/rules`, read from the worktree of the commit under review and quoted verbatim, up to 40 KB, with anything left out named rather than silently dropped. The shared conventions come too, labelled apart from the project's own rules and applied only where they fit: a CLI reviewer that reads files gets a one-line pointer to a frozen copy, the others the text.

## usage

Every prompt ends with the same discipline: a finding must name a concrete situation and the wrong outcome it produces, four kinds of non-finding are named and forbidden, and an empty findings list is stated to be a valid answer — a reviewer told to always find something will always find something.

You can override any of them: drop a file named after the prompt into `prompts/` inside the server's data directory, and it wins while it exists. Delete it to go back to the shipped text.

## whatCanGoWrong

An override is not validated. A prompt that does not ask for the finding schema will produce answers that cannot be parsed, and the round will report that reviewer as unparseable — with its raw answer kept on disk so you can see what you asked for.
