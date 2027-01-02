<!-- words: verdict, round, threshold, rounds, findings, proceed, revise, good enough, not reviewed, plan review, code review, reject -->
# The gate: rounds, verdicts and thresholds

## whatItIs

The gate is the point where other companies' models check the work of your AI. It looks at the plan before the work starts, and at the code before you get it.

One check is a round. In a round all chosen reviewers read the same material, several of them at the same time. Each one answers with a list of findings. Then your AI answers every finding: it accepts it, or rejects it with a reason.

Each round ends with a verdict:

- `proceed`: few enough important findings are left. The stage is passed.
- `revise`: too many important findings are left. Your AI fixes the accepted ones and runs the round again.
- `good_enough`: the rounds are used up and findings are still left. The work goes on. Your AI uses the findings that are right, rejects the others, and should tell you which ones and why.
- `not_reviewed`: no reviewer answered. The work goes on, but it was not checked. This is never a pass.

These reviews never wait for you. The verdict stands in the log. After `good_enough` and `not_reviewed` your AI is told to say it in its summary.

## why

Your AI is a weak judge of its own plan. A model of another company makes other mistakes, so it sees other problems.

A review could go on for ever, because there is always one more finding. So you set two numbers before it starts: how many rounds a role gets, and how many findings are still acceptable.

## setup

The gate works without any setting once one model is ticked for reviews. To change the numbers, open **Settings**, then **Reviews**, then **Stages**. Each stage has a box for each of its roles. A role is one question to the reviewers, such as Architecture or Security & reliability.

![stages] The code stage on the Stages tab. Each role has its own two numbers

- **Rounds**: how many rounds this role gets, from 1 to 6. If you change nothing it is 1, and 2 for the feature review.
- **Passes at or under**: how many important findings of this role may be left. If you change nothing it is 6 for the plan and 5 for every other role. With 0 the role passes only when nothing important is left.
- **What a reviewer gets** is for the rounds about code and tests: **Fast — diffs only** sends the change, the plan and the rules of the project. **Full — with the code** also gives a reviewer that runs as a command line tool a read-only copy of the committed files.

To switch a role off, open **Reviews**, then **Roles & prompts**, and remove its **Active** tick. A role that is off is not asked and does not count. Its numbers are kept. The last active role of a stage cannot be switched off, because the stage would have no reviewer.

On the tab **The gate** there is a list named **When the rounds run out**. It has no effect today. The current coai-mcp does not read it. Whatever you pick there, the gate behaves as this article says.

![when-rounds-run-out] The tab The gate. The first list has no effect, the second field is where the shared rules of your team come from

## usage

You do not press anything. Your AI calls the gate itself when your instructions tell it to. The order is always the same:

- It writes a plan and calls `review_plan`. The plan must say, in two lines, if the work changes the screen and if it changes the structure. A plan without these lines is refused.
- It answers each finding with `resolve`. A rejection without a reason is refused. Also when there was no finding, the stage ends only with this call.
- If the plan changes what people see, or how the parts of the product fit together, your AI draws two or three variants and you choose one. See the article on design and architecture gates.
- It does the work, commits it and calls `review_code`. Only committed changes are read. The call is refused while the plan stage is open.
- It answers the findings again. With `revise` it fixes the code, commits and calls `review_code` once more.

How the findings are counted:

- Only findings marked blocking or major count. Minor ones and nits never stop a stage.
- The same problem named by two reviewers counts once.
- A finding counts for the role that raised it. A stage passes when every role is at or under its own number.
- A finding that was rejected with a reason is not counted again, unless a reviewer brings a new argument.

You can read each round, its findings and the answers in **Show review rounds**.

## whatCanGoWrong

- **`review_code` is refused.** The answer says why. Most often the findings of the last round are not answered, a variant is not chosen yet, the change is not committed, or the text about the purpose is too short.
- **The verdict is `not_reviewed`.** No model answered. Look at the round in the log: it names each reviewer and why it failed. A common reason is a sign-in that ran out: sign in again. The next round uses the model again. To have the same code checked once more, ask your AI to call `review_code` with `again: true`. For a plan, ask it to open a new session on a new branch.
- **Every review ends with `good_enough`.** With one round there is no second try. Give the role one more round, or a higher number in **Passes at or under**. Also ask your AI to reject wrong findings in the first round. If it accepts everything, the plan or the code changes each time and new findings appear.
- **Code that came after the last round was not read.** After the stage is finished your AI can commit the new code and call `review_code` with `again: true`.
- **The Conventions role did not run.** It is skipped when the repository has no written rules and the shared rules of your team cannot be read either.
