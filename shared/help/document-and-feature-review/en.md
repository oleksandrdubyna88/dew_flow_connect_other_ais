<!-- words: document review, feature review, epic, specification, policy, proposal, review_document, review_feature, lessons, whole feature -->
# Reviews of a document and of a whole feature

## whatItIs

These are two reviews outside the normal plan and code stages. One checks a text that is itself the result, such as a specification or a policy. The other checks a big piece of work once all its parts are finished.

## why

A document has no code to check, but it can still miss a step, contradict itself or answer the wrong question. Other models read it the way its readers will.

Work made of several parts is reviewed part by part. Each part can be right while the parts do not fit together. The feature review looks for what falls between them, and for what the plan promised and nobody built.

## setup

Both use the models you already have. Open **Settings**, then **Models**. On the card of a model there are ticks for the work it does:

- **reviews documents**: the model reads documents. For a model on your PC or with a key this follows **reviews plans** until you change it. For a Team server it stays off until you tick it, because the document would leave your PC for that server.
- **reviews features**: the model reads whole features. It is off until you tick it. A Team server cannot do it.

The numbers are in **Settings**, **Reviews**, **Stages**, under **Document stage** and **Feature stage**. A document has two roles, **The document** and **Summary**.

![stages] The Document stage and the Feature stage on the Stages tab

## usage

**A document.** Ask your AI to have the document reviewed. It calls the server tool `review_document` with the file, or with the text and a name, and says what the document is for. The purpose is required: without it nobody can say that the document does its job.

- No plan review is needed before it, and no code review follows.
- The reviewers answer with findings and with a short summary in their own words.
- Your AI accepts or rejects each finding, as in every other stage.
- A document that is finished can be reviewed again from the start. Your AI asks for it with `newReview: true`.

**A whole feature.** This is for a plan of three parts or more, which are called epics. When the last one is committed, your AI calls `review_feature`. It sends the plan, the list of the epics, and the lessons: what went wrong, what blocked the work and what the reviews found. The reviewers get an outline of the code, not every line of it.

- With fewer than three epics the review is recorded as `skipped`, and the work goes on. The code review is enough there.
- There are at most two rounds. The second one runs only when a reviewer failed, or after a blocking finding was repaired.
- The verdicts are the same as in the other stages.

![feature-round] A feature review in the log

## whatCanGoWrong

- **The document is refused.** The file is outside the repository, is not plain text in UTF-8, or is larger than 256 KB. Send it in parts.
- **The feature review says `skipped`.** Either the plan has fewer than three epics, or no model is ticked for **reviews features**, or none of the ticked ones could be started. The round in the log says which.
- **The feature review did not see the last change.** It reads only what is committed. Commit it and ask again.
- **A file is named as left out.** Files that look like they hold passwords or keys are not sent, and secrets found in the text are blacked out.
