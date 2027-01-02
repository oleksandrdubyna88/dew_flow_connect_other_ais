<!-- words: role, own role, prompt, question, custom, cv, requirements, document, stage, edit roles, tests, gate, restore, rewrite, reviewer question -->
# Review roles: your own questions, and your own words in ours

## whatItIs

A review role is one question that a reviewer gets, for example "Is this change safe?". coai brings eleven roles. You can rewrite their questions, switch them off, and add roles of your own.

The roles stand in **Reviews › Roles & prompts**. **Edit roles…** in **Reviews › Stages** opens the same place, and so does the command **ConnectOtherAIs: Edit review roles**.

![role] A role that a person added, with its own question.

## why

The roles that coai brings ask what programmers usually want to know. You may need something else: check a text against a list of requirements, compare applications for a job, read a product description before it is published. Then you write the question yourself.

Rounds, limits and verdicts work the same for your roles. Only the question is different.

## setup

**Add a role:**

- Press **Add a role** under **Code stage**. The new role is switched off.
- Write its **Name**.
- Choose its **Stage**.
- Leave **A programming task** ticked if the role reads code. Untick it if the role reads documents.
- Write the question into the large box of its first prompt. If there is no box, press **Add a prompt**.
- Tick **Active**.

**Each stage has its roles:**

- **Plan stage**: Plan review.
- **Code stage**: Conventions, Architecture, Security & reliability, Performance & UX-DX.
- **Document stage**: The document, Summary. Your roles for documents stand here: choose the stage **Code review** and untick **A programming task**.
- **Feature stage**: The feature. It reads a large change as a whole, at the end.
- **Tests stage**: The tests. It reads the tests of a change, after the code stage.
- **Architecture gate** and **Design gate**: they read the variants that your AI drew, before you choose one.

At most five roles may be active in one stage.

## usage

Everything is saved while you type. There is no button to save, and your next round already uses it.

**Rewrite a question of ours.** Open the role and type into the empty box of a prompt. Your text replaces ours. **Restore** brings ours back. The name, the stage and the kind of these roles cannot be changed.

**More prompts for one role.** **Add a prompt** adds another question with its own name and tooltip. A role always asks its first prompt. The others are only kept there.

**Switch a role off** with **Active**. Its texts stay.

**Remove a role of yours** with **Remove this role**. coai asks first, because the prompts are deleted with it. Findings of old rounds stay.

## whatCanGoWrong

**A role cannot be switched on.** Either five are already active in its stage, or its first prompt is empty. The page says which.

**A role cannot be switched off.** It is the only active one in its stage. A stage without roles would have no reviewer.

**A role is active and never runs.** A role that is not a programming task runs only in documents. In the plan stage and the feature stage it takes part in no round, and the page says so on the role.

**A Team server does not run your role.** Its operator must allow it. **Reviews › Stages** shows beside the role which servers leave it out.

**A line at the top says that your `coai-mcp` does not read roles.** It is too old. Update it in **Setup › MCP server**.

**A removed role stays in a list at the top.** The server does not know yet that it is gone. Press **Reload Window** if the button is there. **Finish the deletion anyway** deletes its prompts at once; the server may then run the role without its text for a while, and complain about it.
