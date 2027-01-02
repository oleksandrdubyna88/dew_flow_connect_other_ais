<!-- words: cons, stuck, advice, second opinion, same bug, consultation, health check, vibe, kimi, turns -->
# Cons: advice for an AI that is stuck

## whatItIs

When your AI fails at the same problem twice, it can ask a model of another company for advice. This is called cons. The other model reads your project, also the changes that are not committed yet, and answers.

It only gives advice. It cannot change your files. Your own AI checks the advice and does the work.

One consultation is a short conversation. Your AI tries what was advised, reports what happened, and can ask again.

## why

A model that made a mistake often cannot see it, and repeats the same repair. Another model looks at the same code without that habit. You do not have to copy the problem into a second program yourself.

## setup

Cons works from the start, if one more command line tool is signed in beside the one you work with. Without any choice of yours, Claude Code, Gemini and other clients ask `codex`, and Codex asks `claude`.

To choose yourself:

- Open **Settings**, then **Models**, and tick **cons** on the card of each model that may be asked.
- Open **Cons & consask**, then **Cons**.
- Pick a model under **Claude Code asks**, **Codex asks**, **Gemini asks** or **Another client asks**. Each line is about the AI that is stuck.

![settings] Claude Code asks two models at once. Under each model stands what is known about it

On the same page:

- **Let an AI use cons** switches cons on and off.
- **Also ask** adds a second and a third model. All of them are asked at the same time, and each answers for itself. **Ask first** changes the order, **Remove** takes one away.
- **Turns per consultation**: how often your AI may ask in one consultation. It is 5.
- **Calls per session**: how many calls one session of your AI may make in 24 hours. It is 100, and every further question of a consultation counts too.
- **Close an idle consultation after, minutes**: a consultation that nobody continues is closed. It is 15 minutes.
- **What the consultant is asked to do**: your own instructions for the other model. Leave it empty to use the built-in text. **Restore default** brings that text back.
- **Vibe and Kimi homes folder**: only for Mistral Vibe and Kimi Code. coai keeps their working files there. Leave it empty, or name a short folder on this PC that exists.

Under each model you see its version, what it can reach, and its last failure. **Check** asks the model one real question in an empty folder. It costs as much as one short question.

## usage

You do not press anything. Your AI calls cons itself when it is stuck. You can also tell it to, for example: “Ask cons about this bug.”

![limits] The limits, and the box for your own instructions

- Your AI describes the problem and what it already tried.
- The other model reads the files. This takes some minutes.
- Your AI tests the advice. If it did not help, it writes what happened and asks again in the same consultation.
- At the end it notes how it went with `cons_close`: solved, not solved or given up.

Every consultation is a row in **Show review rounds**, on the tab **Consultations**. You see who asked whom, the problem, the advice and the cost. If your AI did not note the end, press **record…** in that row and do it yourself.

## whatCanGoWrong

- **No consultant can be asked.** The switch is off, the other tool is not signed in, or the calls of the session are used up. Press **Check** under the model to see what is wrong. Your AI goes on without advice.
- **The advice was held back because the files changed.** Files of the project changed while the other model was reading. Do not save files during a consultation, and ask again.
- **The same question is refused.** Your AI has to try something first and report a new result.
- **A consultation is marked as interrupted.** The model was stopped before it answered. Your AI can ask the same turn again.
- **A model of a Team server cannot be ticked.** Cons never uses a Team server.
- **The other company sees your code.** The model reads your project, also changes that are not committed, and its tool keeps the conversation. Switch cons off for work that must stay on your PC, or pick only a local model.
