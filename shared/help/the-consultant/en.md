<!-- words: cons, stuck, advice, second opinion, same bug, consultation, health check, vibe, kimi, turns, mandatory, before a plan, statistics, who answered, answers now, hello, quota -->
# Cons: advice from another model

## whatItIs

Your AI can ask a model of another company for advice. This is called cons. It does so when it fails at the same problem twice, and always at a few fixed moments of its work.

The other model is the consultant. It reads your project, also the changes that are not committed yet, and answers.

It only gives advice. It is told to change nothing, and coai compares your files before and after. Your own AI checks the advice and does the work.

One consultation is a short conversation. Your AI tries what was advised, reports what happened, and can ask again.

## why

A model that made a mistake often cannot see it, and repeats the same repair. Another model looks at the same code without that habit. You do not have to copy the problem into a second program yourself.

The fixed moments are there because advice is cheapest early. A wrong idea costs a minute before the plan, and a day in finished code.

## setup

Cons works from the start, if one more command line tool is signed in beside the one you work with. The project must be a Git repository. By default, Claude Code, Gemini and other clients ask `codex`, and Codex asks `claude`.

To choose yourself:

- Open **Settings**, then **Models**, and tick **cons** on the card of each model that may be asked. The tick only puts the model into the lists of the next step.
- Open **Cons & consask**, then **Cons**.
- Pick a model under **Claude Code asks**, **Codex asks**, **Gemini asks** or **Another client asks**. Each line is about the AI that asks.

![settings] The two switches, and below them what Claude Code asks. Under each model stands what is known about it

On the same page:

- **Let an AI use cons** switches cons on and off.
- **cons is mandatory before a plan, after it, and before every gate page**: your AI must ask at the fixed moments. This is on by default. Off, it asks only when it is stuck or when you tell it to.
- **Check that the consultants answer, every so many minutes**: how often coai asks each consultant if it can answer. The default is 5 minutes, and 0 switches it off.
- **Also ask** adds a second and a third model. All of them are asked at the same time, and each answers for itself. Your AI waits for the slowest one. Together they count as one call. **Ask first** puts a model at the top of the list, **Remove** takes one away.
- **Turns per consultation**: how often your AI may ask in one consultation. The default is 5.
- **Calls per session**: how many calls one session of your AI may make in 24 hours. The default is 100, and every further question of a consultation counts too.
- **Close an idle consultation after, minutes**: a consultation that nobody continues is closed. The default is 15 minutes.
- **What the consultant is asked to do**: your own instructions for the other model. Leave it empty to use the built-in text. **Restore default** empties the box.
- **Vibe and Kimi homes folder**: only for Mistral Vibe and Kimi Code. coai keeps their working files there. Leave it empty, or name a short folder on this PC that exists.

![limits] The limits, and the box for your own instructions

Under each model you see the version of its tool, the line **Answers now** and, if something failed, the last failure. **Check** makes a small test project, asks the model to read a file in it, and tests if the model can read files outside it. It costs as much as one short question.

## usage

You do not press anything. Your AI calls cons itself. You can also tell it to, for example: “Ask cons about this bug.”

**When it is stuck,** it goes like this:

- Your AI describes the problem and what it already tried.
- The other model reads the files. This takes some minutes.
- Your AI tests the advice. If it did not help, it writes what happened and asks again in the same consultation.
- At the end it notes how it went with `cons_close`: solved, not solved or abandoned.

**The fixed moments.** Your AI must ask:

- before it writes a plan
- when the plan is written, before the plan review. The consultant gets the plan itself
- before it shows you drawings of the architecture or of the design
- before it shows you a new round of manual tests

A plan review, a page with drawings and a page with manual tests do not open without this question. Documents and the feature review need none. Work that was open before you updated coai needs none too.

**A consultant that does not answer never stops the work.** The question was asked, and that is enough. The log says who did not answer, why, and since when. The round of the plan review and the page with the drawings say it too. If nobody answered, the work still goes on.

**Who can answer now.** While your AI works with coai, coai sends each consultant a very short question: a hello. So it knows before a real question if the model answers. **Answers now** under each model in the settings shows the last result, for example that the quota is used up, and until when. A model that did not answer is left out of real questions until it answers a hello again. Each hello is a small real call and uses a little of your quota. When no AI has worked with coai for 30 minutes, the checks rest.

**The log.** Every consultation is a row in **Show review rounds**, on the tab **Consultations**. The tab opens on today, and the buttons above it choose a longer time. There are three tables.

![statistics] The tab Consultations with made-up numbers: by work, the list, and who answered

**Consultations by work** has a row for each piece of work, with its repository and branch. The first row adds up all of them. The columns are the steps of the work. In a cell stands:

- **✓ cons**: your AI asked, and every consultant answered.
- **cons, 1 of 2** or **cons, not all**: it asked, and some of them did not answer.
- **✗ nobody answered**: it asked, and no answer came. The work went on.
- **not yet**: this step still needs its question.
- **not needed**: the plan says that there is nothing of this kind, for example no change of the screens.
- **cons +1**: one question more than the step needs, for example because your AI was stuck.
- **consask 2**: two short questions to other models. They are never mandatory.
- **–**: nothing was asked in this step.

In the first row **mandatory** counts the questions of the fixed moments, **with nobody** counts the questions that nobody answered, and **stopped** the ones that were broken off.

Press a work or a cell, and the list below shows only its questions. **Show all** brings back the rest.

**Consultations, newest first** is the list. You see the step, who asked whom, how it ended, the cost, the problem and the advice. For a consultant that did not answer the reason stands there, such as the quota. If your AI did not note the end, press **record…** in that row and do it yourself.

**Who answered** has a row for each consultant: how often it was asked, answered, refused or failed, and why. The last column, **Checks by coai**, counts the hellos. A dash there means that no number is known, for example because the checks are off.

## whatCanGoWrong

- **No consultant can be asked.** The switch is off, or the calls of the session are used up. Your AI gets the reason and can tell you. **Check** under the model shows if its tool works.
- **The advice was held back because the files changed.** Files of the project changed while the other model was reading. Do not save files during a consultation, and ask again.
- **“does not answer” stands at Answers now.** The reason stands beside it. Sign in again in the tool of that model, or wait until its quota is back. coai may ask such a model only every 30 minutes, so the line can be a little late.
- **Nobody answers for days.** The work goes on without advice, and the log says so at each step. Choose another model in **Cons & consask**.
- **The plan review is refused because a consultation is missing.** Your AI forgot to ask. The refusal tells it what to do, and you have nothing to do.
- **The same question is refused.** Your AI has to try something first and report a new result. A question for one step does not count for another one.
- **The tab shows only a list, without the tables.** The installed coai-mcp is too old. Update it in **Settings**, **Setup**, **MCP server**.
- **A consultation is marked as interrupted.** The model was stopped before it answered. Your AI can ask the same turn again.
- **A model of a Team server cannot be ticked.** Cons never uses a Team server.
- **The other company sees your code.** The model reads your project, also changes that are not committed, and its tool keeps the conversation. Switch cons off for work that must stay on your PC, or pick only a local model.
