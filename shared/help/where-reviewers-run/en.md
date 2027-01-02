<!-- words: fast, full, checkout, copy, folder, files, diff, workspace, read only, secrets, .env, temporary, what a reviewer sees, privacy -->
# Under the hood: what a reviewer can see

## whatItIs

A reviewer normally gets a text and nothing else: the plan or the changes, and the rules of your project. It does not see your folder.

For code you can choose more with **What a reviewer gets** in **Reviews › Stages**.

![choice] The choice for code reviews.

## why

In our test on one change, every hosted model found more with the text alone, and used a half to a third of the tokens. With the whole project open, a model spends its effort on looking around.

Sometimes a change can only be judged together with the code around it. Then the files help.

## setup

- **Fast — diffs only**: the first value. The reviewer gets the changes, the plan and the rules of the project.
- **Full — with the code**: a reviewer that is a CLI also gets a copy of the files of your branch and may read in it. A model with an API key, a local model and a model on a Team server get the text only, always.

The choice counts from the next round.

## usage

**What is in the copy.** Only files that are committed on the branch. What you have not committed is not in it. These are left out: the git history, `.env` and `.env.local`, and the files that give orders to an AI tool, such as `AGENTS.md`, `CLAUDE.md`, `.claude` and `.codex`. So a branch cannot give orders to its own reviewer.

The copy is for reading. It lies in the folder for temporary files of your system, and it is deleted after the round. Your own files are never changed by a reviewer.

**What each stage gets:**

- Plan and documents: the text only.
- Code and tests: what you chose here.
- Design gate and architecture gate: a CLI reviewer always gets the copy, so that it can compare the drawings with the product.

**Choose Full** when a change depends on code that it does not show, for example on who calls a function.

## whatCanGoWrong

**A reviewer says that it cannot find a file or cannot check a line.** With **Fast** it has no files. Choose **Full** for such a review. In the plan stage there is no choice: a plan reviewer cannot check whether a file named in the plan exists.

**The round says that the reviewers got no copy.** The round ran with the text only, and the reason stands in the reply. For example, a project with more than 50,000 files or 512 MB is not copied.

**A secret is committed in another file.** Then it may be in the changes or in the copy. Only the files named above are left out. Do not commit secrets.
