<!-- words: fast, full, checkout, copy, folder, files, diff, workspace, read only, secrets, .env, temporary, what a reviewer sees, privacy -->
# Under the hood: what a reviewer can see

## whatItIs

A reviewer normally gets a text and nothing else: the plan or the changes, and the rules of your project. It does not see your folder.

For code you can choose more with **What a reviewer gets** in **Reviews › Stages**.

![choice] The choice for code reviews.

## why

In our test on one change, every hosted model found more with the text alone, and read only a half to a third of the tokens. With the whole project open, a model spends its effort on looking around.

Sometimes a change can only be judged together with the code around it. Then the files help.

## setup

- **Fast — diffs only**: the default. The reviewer gets the changes, the plan and the rules of the project.
- **Full — with the code**: a reviewer that runs through a CLI, such as Claude Code or Codex, can also read a copy of the committed files of your branch. A model with an API key, a local model and a model on a Team server get the text only, always.

The choice counts from the next round.

## usage

**What is in the copy.** Only files that are committed on the branch. What you have not committed is not in it. These are left out: the git history, `.env` and `.env.local`, and the files that give orders to an AI tool, such as `AGENTS.md`, `CLAUDE.md`, `.claude` and `.codex`. So a branch cannot give orders to its own reviewer. Links to other files, and large files that Git LFS has not fetched, are left out too.

The copy is for reading. coai makes it in the folder for temporary files of your system and deletes it after the round. Your own files are never changed by a reviewer.

**What each stage gets:**

- Plan and documents: the text only.
- Code and tests: what you chose here.
- Feature: an outline of the code with the changed parts. If follow-up questions are switched on, the reviewer can ask for more of the committed code.
- Design gate and architecture gate: a CLI reviewer gets the copy whatever you chose, so that it can compare the drawings with the product.

**Choose Full** when a change depends on code that it does not show, for example on who calls a function.

## whatCanGoWrong

**A reviewer says that it cannot find a file or cannot check a line.** With **Fast** it has no files. Choose **Full** for such a review. In the plan stage there is no choice: a plan reviewer cannot check whether a file named in the plan exists.

**The round says that the reviewers got no copy.** The round ran with the text only, and the reply gives the reason. For example, a project with more than 50,000 files or 512 MB is not copied. The disk for temporary files also needs 5 GB of free space.

**A secret is committed in another file.** Then it may be in the changes or in the copy. coai does not look for secrets in your files. Do not commit secrets.
