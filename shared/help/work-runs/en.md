<!-- words: start_work, work_status, work_cancel, run, parallel, stories, overnight, by itself, scheduler, branch, integration, merge, resume, stop, good_enough, partial -->
# Work runs: a whole plan, built by itself

## whatItIs

You give coai a finished work plan, and it builds the stories one after another, or two or three at once. It tests each one, lets other models review it, and puts the good ones together on a branch of their own.

![flow] Drawing: the way of each story in a run.

A run goes on when you close VS Code or your AI. Your AI starts it and asks about it with three tools: `start_work`, `work_status` and `work_cancel`.

## why

A plan with twenty stories takes hours, and somebody would have to start each of them. A run needs nobody. In the morning you have one branch to look at, and a list of what did not work.

## setup

- **Linux or WSL**, with `systemd` 254 or newer. The jobs that write code do not start on Windows itself or on macOS.
- **A work plan** in the project, saved in git, that `validate_work` finds valid. See “Work plans”.
- **An approved plan.** Your AI sends the plan folder to `review_plan` first. A story that was not reviewed does not start.
- **Models for the jobs**, and a key if they run on Claude. See “Role jobs” and “Toolchains”.
- **Tests that pass.** coai runs the checks of your project first. If they fail before anything was changed, the run stops there.

## usage

Ask your AI, in your own words.

![talk] Drawing: starting a run in Claude Code and asking about it.

- **Start**: “Build epoch 1 of this plan with coai `start_work`.” It can also be one epic or one story. The answer holds the ID of the run. Your AI needs it to ask about the run later, so keep it.
- **How many at once**: say “at most two at the same time”. You can say one, two or three; in WSL never more than two run. If you say nothing, coai decides by the size of the computer. Two stories run together only when the plan marks both as parallel, neither needs the other, they change different files, and the computer has room.
- **How long**: a run may take 8 hours unless you say another time, up to 24 hours.
- **Ask**: “How far is the run?” The AI calls `work_status`. It tells the state of each story, and why one did not work.
- **Stop**: “Stop the run.” The AI calls `work_cancel`. What was merged stays.

**The branch.** The result is on the branch `work/<feature>/<epoch>`. coai does not push it, makes no pull request, and does not touch your own branch. Look at it and merge it yourself.

**What the reviewers find.** Your AI can answer the findings while the run goes on. If nobody answers for a minute, a model of the role **orchestrator** decides instead. After three failed tries or ten minutes the story goes on with its findings open, and coai tells you.

**Going on after a stop.** Ask your AI to start the same part of the plan again. Stories that are on the branch already are not built a second time. The new run reads the plan and the code from its own branch. So commit a repair to that branch, and then switch your folder to another one.

## whatCanGoWrong

**The run ends `partial`.** Some stories are not merged. The stories that wait for them are left out too, and all others still run. Ask for the reason of each, repair it, and start the same part again:

- `failed`: the code did not pass its tests, or the job stopped.
- `merge-conflict`: two stories changed the same lines.
- `candidate-red`: the tests fail when the story is put together with the others.
- `findings-accepted`: a reviewer found a real problem, which has to be repaired first.
- `gate-refused`: the code review could not be held.
- `blocked`: it waits for a story that is not merged.

**The run stops at once with `base-red`.** The checks of your project fail without any change. Repair them first.

**“the integration branch … is checked out”.** One of your folders has the branch of the run checked out. Switch that folder to another branch, and start again.

**“is not bound to an approved plan”.** The plan was not reviewed, or it was changed after the review. Ask your AI to review the plan folder again.

**The time is over.** The run ends with `timeout`. What was merged stays, and you can start the same part again.

**The computer was switched off.** Ask for the state of the run. coai cleans up and shows the open stories as `interrupted`. Then start the same part again.
