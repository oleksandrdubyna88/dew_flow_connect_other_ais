# Under the hood: where a reviewer actually runs

## whatItIs

By default a plan or code reviewer runs in an empty directory, the plan stage and the code stage alike. The code stage's switch — what a reviewer gets — has two positions: Fast hands it the composed prompt and nothing to explore; Full also gives a reviewer that reads files (a CLI) a read-only copy of the files committed on the branch. The copy has no git history, no .env files and none of the files that configure an AI tool (AGENTS.md, CLAUDE.md, .claude, .codex and the like), so the branch under review cannot configure its reviewer; the project's rules are in the prompt. At the design gate and the architecture gate the switch does not apply: such a reviewer gets the copy in either position, to check the drawings against the product. If the copy cannot be made, the round runs without it and says why.

## why

Fast is the default because it was measured rather than preferred. On one commit, taking the checkout away made every hosted model find MORE useful defects — four to eight, six to ten, six to seven — at a half to a third of the input tokens, with no wrong finding from any of them, and three real defects surfaced that no run WITH a checkout had reached. A reviewer given a repository spends its attention deciding where to look; a reviewer given a diff reads the diff. On the plan stage the effect was cruder still: eight minutes and still running, for a fifteen-kilobyte document.

## setup

Nothing to set up. Worktrees live under the server's data directory and are pruned when a session opens, so a killed round leaves nothing behind. Full costs a copy of the files per round; Fast costs none.

## usage

What the prompt contains does not change between the two: the diff and this project's written rules are assembled by the server either way, so the only difference is whether there is a repository to wander into. Choose Full when the meaning of a change depends on callers the diff does not show — and know that on the commit measured, it found less. The plan stage has no switch, and its cost stated plainly: a plan reviewer cannot check that a `file.cs:line` reference in the plan is real.

## whatCanGoWrong

The one retry a reviewer gets also runs in an empty directory, for the same reason: a repair asks for the answer in the schema, not for more exploration. Handing it the checkout again was what made one code round in three lose a reviewer.
