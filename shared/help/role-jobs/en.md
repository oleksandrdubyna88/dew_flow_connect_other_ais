<!-- words: role, job, start_role, role_status, role_cancel, roles, coder, scout, judge, ba, orchestrator, important, model, failover, subagent, helper, COAI_ROLES_MODELS, background -->
# Role jobs: other models that do a part of the work

## whatItIs

A role job is one piece of work that your AI gives to another model: find something in the code, judge a plan, or write one story. The job runs in the background, and your AI gets the result.

A job goes on when your AI or VS Code is closed. These are the roles:

- **scout** finds things out. It reads the code and answers with the file and the line, and coai checks that this line is really there.
- **judge** decides or reviews a question: approve, revise or reject, with the reasons.
- **coder** writes one story of a work plan, on a branch of its own. coai runs your tests and commits. The coder never does.
- **ba** plans: it writes the stories of an epic that has none yet.

The scout and the judge only read.

## why

The model that you talk to is often the most expensive one, and it does not need to do everything itself. A small model can search, a strong one can judge, and your main conversation stays short.

## setup

Every role has a list of models. The first one is asked, and if it stops, coai tries the next. The lists are filled when Claude Code is your main AI. With Codex or Antigravity they are empty, and you fill them yourself. To see the lists, open Settings, tab **Setup**, and choose **Role models**.

![table] The table of Settings › Setup › Role models, with a Codex model ticked too. Each line is a role and its models, in the order in which coai tries them.

- **orchestrator** answers the findings of reviewers in a work run when nobody else does.
- **important** is the list for the judge, and for stories that are about security or are the hardest ones.
- For other stories the line **Coder by task complexity** under the table says which model is asked first.

Below the table the page lists the helpers that Claude Code, Codex and Antigravity have themselves. You change those in each app, not in coai.

**To change a list**, set the environment variable `COAI_ROLES_MODELS` for your user account, then start VS Code and your AI again. You name only the roles that you want to change. For example, a scout that is always Haiku:

`COAI_ROLES_MODELS={"scout":[{"vendor":"claude","model":"haiku"}]}`

**Jobs on Claude need a key of their own.** They do not use your sign-in, unless you allow it. See “Toolchains”. The coder works on Linux and in WSL only, and needs `systemd` there.

## usage

Ask your AI, in your own words. It uses these tools of coai:

- `start_role` starts a job: “Ask a coai scout where the total of the cart is computed.”
- `role_status` tells how far a job is, which model works on it, and the result.
- `role_cancel` stops a job.
- `roles` tells your AI which models it has for each role.

You can name a model: “Use Haiku for it.” A judge takes only a model of the list **important**.

A job may take 30 minutes, and a coder 60, unless you ask for another time, up to 24 hours. Three jobs can run at once, in WSL two. Coders have a limit of their own, which depends on the computer.

A coder needs a story of a work plan, the file `story.yaml`. A question alone is enough for a scout or a judge. Do not change files in the project while a scout, a judge or a ba works: the job would end.

The result of a coder is the branch `coder/<ID of the job>`. Nothing is merged or pushed. Ask your AI to let coai review the branch, and merge it when you are happy with it. For this review the plan must have been approved before the coder started.

## whatCanGoWrong

**“the claude key pool of this device is empty”.** Add a key, see “Toolchains”.

**The job is refused because too many jobs run.** The message names them. Wait for one, or ask your AI to stop one.

**Another model answered.** The first one had reached its limit, refused, or stopped. coai tells you about the change. `role_status` names every model that was asked.

**A coder ends with `not-green`.** The tests still fail after the coder tried to repair its work, three times at most unless you changed that. Its work is on its branch. Look at it, or make the story smaller.

**A coder ends with `not-configured`.** coai does not know how to test your project. See “Toolchains”.

**The state is `lost`.** The job stopped with no result, for example because the computer was switched off. Start it again.

**“Not used (the default stands)” above the table.** One of your settings for the roles has a mistake, for example `COAI_ROLES_MODELS`. The sentence says where, and coai uses its own list instead.
