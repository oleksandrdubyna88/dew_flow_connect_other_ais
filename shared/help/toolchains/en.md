<!-- words: toolchain.yaml, build, test, checks, dotnet, node, npm, validate_work, plan, error, key, token, setup-token, pool, limit, sign-in, COAI_ROLE_CLAUDE_PERSON_SIGN_IN -->
# Toolchains: what coai needs before it can work alone

## whatItIs

When coai writes code by itself, it needs three things: how to build and test your project, a plan without mistakes, and a Claude key if a job runs on Claude.

- A **toolchain** is the list of commands that build and test your project.
- `validate_work` is a tool that checks a work plan for mistakes.
- The **key pool** is a list of Claude keys that only the jobs of coai use.

![file] Drawing: an example of a toolchain file.

You need this page only for work runs and role jobs. Reviews, consultations and the chat do not use any of it.

## why

A model can say that its code works. coai does not believe it: it runs your own build and your own tests. And with keys of their own, long jobs do not run on the sign-in that you work with.

## setup

**The toolchain.** For a .NET or a Node project with npm there is usually nothing to do: coai finds the project files and knows the commands. Node needs a `package.json` and an npm lock file.

For every other project, write the file `.coai/toolchain.yaml` in the top folder of the project and commit it:

- `version` is always `1`.
- `projects` is a list. Each project has its folder in `path`, and its kind in `adapter`: `dotnet`, `node`, `php`, `rust`, `python` or `java`.
- `build` and `test` are the two commands, written as a list with one word on each line. They run from the top folder, not from `path`, and signs such as `&&` or `|` do not work.

Your AI can write the file for you. When the file is committed, this shows what coai would run, without running it: `coai-mcp --validate-toolchain <top folder>`.

**The Claude keys.** They are needed when a job runs on Claude.

`coai-mcp` is the coai server. It is not in the `PATH` of your terminal. Write its full path: it is the `command` of the entry `coai` in the settings of your AI.

- Run `claude setup-token` in a terminal and sign in. It prints a key.
- Run `coai-mcp --keys add --label work`, paste the key and press Enter. You do not see it while you paste. `work` is a name of your choice.
- Do the same with another account if you have one. The jobs take the keys in turn.

Without any key you can let the jobs use your own sign-in: set the environment variable `COAI_ROLE_CLAUDE_PERSON_SIGN_IN` to `1`. This works only while there is no key at all, not even a disabled one.

## usage

**Check a plan.** Ask your AI: “Check the work plan of the new payment page with coai `validate_work`.” It changes nothing. You get every mistake with the file it is in, and the list of the stories that need your strongest model.

**Look after the keys.** These commands run in a terminal:

- `coai-mcp --keys list` shows the ID and the name of each key, and whether it can be used. It never shows a key.
- `coai-mcp --keys disable --id <id>` stops the use of a key, and `enable` allows it again.
- `coai-mcp --keys remove --id <id>` deletes it from this computer. To stop it everywhere, revoke it in your Claude account too.

When a key reaches its limit, the job goes on with the next one, up to three times.

## whatCanGoWrong

**A job ends with `not-configured`.** coai found no project that it can test. Write `.coai/toolchain.yaml`.

**A job ends with `toolchain-refused`.** The file has a mistake, or coai found a project that it cannot test without the file: for example PHP, Python, Rust or Java, or Node with pnpm, yarn or bun, or without a lock file. The message names the folder. Write the commands into `.coai/toolchain.yaml`.

**A test fails only in a job.** Tests run without the internet there. A test that needs it fails.

**The plan is right on one computer and wrong on another.** The limits, such as the number of stories in an epic, can be changed for each computer. The answer names the limits that were used.

**A key is `dead`.** Its text was seen in the answer of a model or in a changed file. It cannot be used again. Revoke it in your Claude account, remove it, and add a new one.
