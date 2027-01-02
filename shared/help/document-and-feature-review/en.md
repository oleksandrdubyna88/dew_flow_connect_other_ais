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

**A whole feature.** A feature is one plan, and a plan is one issue. When its last pull request is merged, and before the release, your AI calls `review_feature`. It sends the number of the issue, the text of the plan, the merged pull requests with their stories, and the lessons: what went wrong, what blocked the work and what the reviews found. The reviewers get an outline of the code that these pull requests changed, in the text of today. Files that only other work changed are left out. Where other work changed the same file later, the outline says so, because a line there may come from that work. They can ask for the full text of the parts they need.

- You choose which features are reviewed under **Feature stage**. At first these are the large ones: three pull requests, or three stories. One of the two is enough. You change either number there, and a number without its tick is not counted. The examples below the numbers show the result. **Every feature** also reviews one small pull request. **Off** starts no new review. A feature that is left out is recorded as `skipped`, and the work goes on. The code review is enough there. A plan that stands in a file is measured by its epics: three or more.
- When the answer of coai has a line for the issue, your AI puts it there. The line names the verdict and the pull requests that were sent, and nothing of the plan. There is no line while a blocking finding waits for its second look.
- If one more pull request of the feature is merged later, your AI asks for a new review of all of them.
- A plan can also be a file in the repository. Then its parts are called epics, and everything since the first one is read.
- A review without a blocking finding ends after one round. Its verdict is `proceed`, or `good_enough` when more findings are left than you allow.
- A second round runs only after a blocking finding. There is never a third one, even if you enter a higher number.
- A reviewer that does not answer is named in the log, and nobody waits for it. If none answered, the verdict is `not_reviewed`, and the release can go on. Your AI can ask again later.

![feature-round] A feature review in the log

## whatCanGoWrong

- **The document is refused.** The file is outside the repository, is not plain text, or is larger than 256 KB. Ask your AI to send the text itself, and a long document in parts. The purpose may also be too short.
- **The feature review says `skipped`.** The feature has too few pull requests and stories, or no model is ticked for **reviews features**, or no ticked model can run. The round in the log says which.
- **The feature review did not see the last change.** It reads only what is committed. Commit it and ask again.
- **A feature review names a file as left out.** Files that look like they hold passwords or keys are not sent there, and secrets in the code are blacked out.
- **A document holds a password.** The text of a document is sent as it is. Take passwords and keys out before you ask for the review.
