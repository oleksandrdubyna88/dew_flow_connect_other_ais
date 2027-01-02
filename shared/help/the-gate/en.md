# The gate: rounds, the threshold, and what happens when they run out

## whatItIs

Three settings that decide when a review is over. **Rounds**, in each role's box, is how many attempts that ROLE gets. **Passes at or under**, beside it, is how many of that role's gating findings are acceptable. **When the rounds run out**, in **Reviews › The gate**, is what happens if it never gets there.

## why

Without a limit a review loop never ends: there is always one more finding. The threshold says what "good enough" is, in a number, before the argument starts.

## setup

Each ROLE has its own rounds and its own threshold, set in that role’s box in **Reviews › Stages** — architecture may be worth two passes with different lenses while performance is worth one, and a shared budget forces the cheapest role to pay for the most expensive. Each code role also has **one switch**, its **Active** tick in **Reviews › Roles & prompts**: unticked, that role takes no part in the round — no reviewer is launched for it, nothing it would have found is counted, and it lends the stage neither its rounds nor its threshold, and its box in Stages says where its switch is. Its numbers and prompt picks are kept and come back unchanged when you tick it again. The last one cannot be switched off, because a round with no reviewer in it never resolves. The defaults are one round for every role — two for the feature review, whose second round runs only after a reviewer failure, a blocking finding or your asking for it — a threshold of six for the plan and five for every code, document and feature role, and *Auto*. Only **blocking** and **major** findings count towards the threshold — minor and nit never gate.

A finding raised by two vendors counts ONCE. A finding you rejected with a reason is discounted unless a reviewer raises it again with something new.

## usage

*Auto* (the default) is the choice that never holds the work up: the gate raises no new hold and never waits for you, and it never writes a card for you to answer. A round in which nobody answered proceeds as `not_reviewed` — never a pass, and the AI is told to say in its summary that the stage was NOT reviewed and why — and rounds spent with findings still open proceed as good enough. A feature review is the exception: with its default two rounds, an unanswered FIRST round is retried, and only an unanswered round at its cap proceeds as `not_reviewed`. Each is logged, noted on the round and shown in the rounds log. A hold this version raised while *Ask a human* was in force stays yours to answer. A hold an older build raised that nobody has answered is released — when the gate next loads that session (a review, `resolve`, `status` or a question), not at the moment you change the setting, and a release that fails is tried again by the next call; a hold whose notice you already answered, for example with *discuss*, stays held and yours to answer. Your AI may still ask you a question its consultants could not settle, or when no consultant can be had; and a question it declares a production risk, with a reason, reaches you at once in the Planning or Released phase, where no consultant is asked first. Those are the only roads to you under Auto, and the AI chooses to ask them. *Ask a human* is the way to keep a person in the loop: the gate stops and puts the decision in front of you. *Continue, and say so* proceeds and says out loud that findings remain — it touches none of them, which is how a gate becomes decoration. *Good enough — take what’s true and move on* is the one between: the AI reads the open findings, applies the ones that are true and useful, rejects the rest with reasons, and proceeds. *Climb the ladder* escalates — more reviewer effort, then a stronger reviewer model, then a stronger arbiter — and gives the stage a fresh set of rounds each time.

## whatCanGoWrong

For a role with a threshold of zero, even one **blocking** or **major** finding exceeds it (minor and nit never count); a stage passes when every role is at or under its own threshold.

Rounds are per ROLE: every role gets its own full count, and a finding is counted against the threshold of the role that raised it, so a noisy role cannot spend another role's tolerance. A stage passes when every role is at or under its own number.

**A value in a workspace wins over your own choice.** A `coai.onExhausted` in a workspace’s `.vscode/settings.json` (or in the `.code-workspace` file of a multi-root workspace) wins over the choice you made in your user settings — unless this side has its own value, which wins over both. The extension never changes a workspace’s value, and **Reviews › The gate** names it whenever it is the value in force, Auto included.

**A coai-mcp older than 0.66.0 does not know Auto.** The panel then sends *Good enough*, which still asks a person when nobody answered, and **Reviews › The gate** says the server “predates Auto”.

**A `COAI_ON_EXHAUSTED` in your MCP client’s `env` block wins over the panel.** The server’s startup notes name it when it is not `auto`.

A value chosen before this version is reset to Auto once, with a notification; choose again afterwards and it is kept, outside rare cases the extension’s module docs name — on this machine, and on the other machines Settings Sync carries your settings to. Where another value stays in force, the notification names it and where it is set. The setting `coai.onExhaustedResetToAuto` records that the reset ran: the extension writes it, not you.
