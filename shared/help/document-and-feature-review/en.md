<!-- words: document review, feature review, epic, specification, policy, proposal, review_document, review_feature, lessons, whole feature -->
# Reviews of a document and of a whole feature

## whatItIs

These are two reviews outside the normal plan and code stages. One checks a text that is itself the result, such as a specification or a policy. The other checks a big piece of work once all its parts are finished.

## why

A document has no code to check, but it can still miss a step, contradict itself or answer the wrong question. Other models read it the way its readers will.

Work made of several parts is reviewed part by part. Each part can be right while the parts do not fit together. The feature review looks for what falls between them, and for what the plan promised and nobody built.

## setup

Both use the models you already have. Open **Settings**, then **Models**. The card of each model has boxes for the reviews it may do:

- **reviews documents**: the model reads documents. At first this box has the same tick as **reviews plans**. For a Team server it is off until you tick it, because the document would go to that server.
- **reviews features**: the model reads whole features. It is off until you tick it. A Team server cannot do it.

How many rounds there are, and how many findings may be left, is set in **Settings**, **Reviews**, **Stages**, under **Document stage** and **Feature stage**. A document has two roles, **The document** and **Summary**.

![stages] The Document stage and the Feature stage on the Stages tab

## usage

**A document.** Ask your AI to have the document reviewed. It calls the server tool `review_document` with the file, or with the text and a name, and says what the document is for. The purpose is required, in at least 200 characters. Without it nobody can say that the document does its job.

- No plan review is needed before it, and no code review follows. A plan for code does not belong here. It goes to the normal plan stage.
- The reviewers answer with findings and with a short summary in their own words.
- Your AI accepts or rejects each finding, as in every other stage.
- A document that is finished can be reviewed again from the start. Your AI asks for it with `newReview: true`.

**A whole feature.** This is for a plan of three parts or more, which are called epics. When the last one is committed, your AI calls `review_feature`. It sends the plan, the list of the epics, and the lessons: what went wrong, what blocked the work and what the reviews found. The reviewers get an outline of the code. They can ask for the full text of the parts they need.

- With fewer than three epics the review is recorded as `skipped`, and the work goes on. The code review is enough there.
- A review without a blocking finding ends after one round. Its verdict is `proceed`, or `good_enough` when more findings are left than you allow.
- A second round runs only when a reviewer failed, or when there was a blocking finding. There is never a third one, even if you enter a higher number.

![feature-round] A feature review in the log

## whatCanGoWrong

- **The document is refused.** The file is outside the repository, is not plain text, or is larger than 256 KB. Ask your AI to send the text itself, and a long document in parts. The purpose may also be too short.
- **The feature review says `skipped`.** The plan has fewer than three epics, or no model is ticked for **reviews features**, or no ticked model can run. The round in the log says which.
- **The feature review did not see the last change.** It reads only what is committed. Commit it and ask again.
- **A feature review names a file as left out.** Files that look like they hold passwords or keys are not sent there, and secrets in the code are blacked out.
- **A document holds a password.** The text of a document is sent as it is. Take passwords and keys out before you ask for the review.
