<!-- words: prompt, prompts, commands, text, instructions, system prompt, override, own text, restore, tokens, size, what is sent, question to a model, lens -->
# Prompts & Commands: every text that coai sends

## whatItIs

The texts that coai sends to other models, and the texts that it gives to your own AI, in two lists. You can read all of them, and replace many of the prompts with your own words.

![page] The tab Prompts & Commands of the Settings page. One prompt is open below the list, and it has a text of your own.

Under this article, the help prints the prompts of the built-in reviewers in full, as they came with coai.

## why

An answer is as good as its question. When you can read the question, you can judge the answer. When reviewers keep missing what matters to you, change the words.

## setup

Nothing. Open the Settings page at **Prompts & Commands**, or run **ConnectOtherAIs: CoAI: Prompts and Commands** from the command palette. The list comes from the installed MCP server.

## usage

There are two lists:

- **Prompts**: what coai sends to other models. Your chat prompts are listed here too.
- **Commands**: what coai gives to your own AI, such as the description of each tool. They are only for reading.

**Find a text.** Type into the search field, or press one of the buttons above the list, for example **gates** or **documents**. **overridden** shows only the prompts that you changed. The longest text comes first. **Tokens (estimate)** is a rough number: four bytes count as one token.

**Change a prompt.**

- Press its row. The text opens below the list.
- Edit it and press **Save**. The server uses it from the next question.
- **Cancel** puts back the text that the server uses now.
- **Restore** removes your text, and the text that came with coai is used again. Saving an empty text does the same.

While your own text is in use, the original stands below it under **Shipped text**. Words in double braces, such as `{{task}}`, are filled in by coai. Leave them as they are.

Your text is a file in the folder `prompts` of the data folder. It moves with the data folder, and **Export config** takes it along. Only the text for the Codex coder is not exported.

**Some prompts are only for reading.** The page says why. Most of them are narrow questions that no review uses at the moment. To edit a chat prompt, press **Open the setting**.

**Two kinds are not in this list:** the prompts of roles that you made are under **Reviews**, **Roles & prompts**, and the consask prompts that you made are under **Cons & consask**, **Consask**.

**The rules of your project** go to every reviewer together with the prompt. They are the rule files of the repository, such as `CLAUDE.md`, `AGENTS.md`, `GEMINI.md` and the files in `.claude/rules`. The shared conventions come from the place in `coai.conventionsSource`.

## whatCanGoWrong

**A reviewer answers, but coai cannot read the answer.** A reviewer must answer in a fixed form. coai adds that demand behind your text by itself. If your text asks for another form, such as a letter or a table, the answer is lost. Take that wish out, or press **Restore**.

**The text was not saved.** It may be 64 KiB long at most. The page says how long yours is.

**The page asks for an update.** The installed MCP server is too old for this page. Update it under **Setup**, **MCP server**.

**You edited a prompt and opened another row.** Text that was not saved is gone then. Save first.
