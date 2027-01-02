<!-- words: consask, questions, ask first, AskUserQuestion, hook, rows, prompt, folders, opinion, decision -->
# Consask: other models answer before you are asked

## whatItIs

Before your AI asks you a question, it can ask other models first. This is called consask. Your AI then decides itself, or it asks you and already knows what the others think.

Each model answers the question for itself. The answers are advice. Your AI has to check them.

## why

An AI that works alone stops for many small questions. Other models can answer most of them in a few minutes. You are asked only when it is really up to you.

## setup

Consask needs at least one row that is switched on. A row is one model with one prompt.

- Open **Settings**, then **Models**, and tick **consask** on the card of each model that may answer.
- Open **Cons & consask**, then **Consask**.
- Press **Add a row** and pick the **Model** and the **Prompt**.
- Tick the box of the row. A new row is always off. At most six rows can be on.

![rows] Three rows that are on, each with its model and its prompt

There are three prompts to choose from:

- **Projects on this disk**: the model looks into your other projects for the same problem. Name the folders it may read under **Folders a disk row may read**. Without a folder it reads nothing.
- **The internet**: the model searches the web.
- **The best developer's opinion**: the model answers from what it knows.

You can change each text under **Base prompts**. **Restore default** brings the built-in text back, and **Add a prompt…** adds one of your own. A prompt that a model cannot serve is grey in the list. For example, a model that is used with a key cannot read your folders.

The other settings:

- **Let an AI ask consask first** switches consask on and off.
- **Minutes one row may run**: a model that is slower is left out. It is 5.
- **Questions per session**: how many questions one session may ask. It is 10.

![prompts] The prompts, the folders and the limits

## usage

Your AI calls the server tool `consask` itself. You do not press anything. It sends the question and what it tried already. All rows answer at the same time.

**The first question in Claude Code.** Claude Code can show you a question with answers to choose from. When coai is set up for Claude Code, your rows answer the first such question of a session. The answer counts only when more than half of the rows choose the same one. Your AI then goes on without you, and the notifications page tells what was answered.

After that, every question of this session comes to you for 30 minutes. You also get the question yourself when the rows do not agree, when they need too long, or when the folder is not a Git repository.

To switch this off, set `COAI_ASK_HOOK` to `0` for the server. Consask itself stays on.

All questions are in **Show review rounds**, on the tab **Questions**: the question, how many models answered, the cost, the time and what happened next.

## whatCanGoWrong

- **Your AI says that nobody could be asked.** No row is on, the switch is off, or the questions of the session are used up. Your AI then asks you.
- **A row is not asked.** Its model is no longer ticked for **consask**, or its prompt needs a folder and none is named. The row says what is missing.
- **A folder is marked as missing.** It is not there now. A drive that is not connected looks the same. Connect it, or take the folder out.
- **A folder is refused.** You cannot name a whole drive, your home folder itself, a system folder or the data folder of coai. Name the folder of a project.
- **A row says “Can read this machine”.** The tool of this model can read every file that you can read. This cannot be limited. Do not switch such a row on if this is a problem for you.
- **The section Active questions stays empty.** Nothing fills this section of the sidebar today. Use the tab **Questions** instead.
- **The models answered a question that was meant for you.** Tell your AI your own answer in the chat.
