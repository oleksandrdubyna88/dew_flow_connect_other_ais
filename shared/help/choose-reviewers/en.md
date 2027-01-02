<!-- words: model, vendor, reviewer, catalog, card, add, codex, claude, antigravity, gemini, mistral, vibe, kimi, grok, qwen, deepseek, openrouter, api, endpoint, price, effort, thinking, fast mode, streaming, timeout, prompt size, cli, sign in, install, update, migrate, restore -->
# Then: choose the models that review

## whatItIs

**Models**, the first tab of Settings, lists every model that coai may use. Each model is a card, and the card says what the model is used for.

![card] One card: what the model is used for, and how it answers.

The same list serves everything: reviews, advice for a stuck AI (`cons`), questions before they reach you (`consask`), chat, and Bugz. You may add one model several times with different settings.

## why

A model does not see its own mistakes. A model of another vendor often does. If two vendors report the same problem, it is most likely real. So use at least two vendors.

## setup

A new install has two models: Codex and Antigravity. To add one, press **＋ Add a model** and choose where it runs:

- **A CLI on this machine**: Codex, Antigravity, Claude Code, Mistral Vibe, Kimi Code. It uses your own subscription and your own sign-in. DeepSeek and OpenRouter are in this group too: they run through the Codex CLI, but with a key.
- **An API key**: xAI, Alibaba Model Studio, or any other service that works like the API of OpenAI. The key stays in CredsForDevs. The article about vendor keys tells how.
- **This machine's GPU**: a model that runs in Ollama or vLLM.
- **A Team server**: the subscription of your company.

Then tick under **Use for** what the model does: **reviews plans**, **reviews code**, **reviews documents**, **reviews features**, **cons**, **consask**, **chat**, **Bugz ranking**. If a model cannot do a job, the box is grey and the card says why. A model that reviews code also reviews tests. A model that reviews plans also reviews the drawings of the design and architecture gates. Models on a Team server do neither of these two.

**Prepare a CLI** with the three buttons on its card. Each opens a terminal. To install or update, press Enter there: the command is already typed.

- `▶` opens the CLI. Sign in there.
- `⤓` installs the CLI. On Windows, restart VS Code afterwards, so that it finds the new program.
- `⟳` updates it. A badge on the card says when a newer version is published.

## usage

**Try a model.** **✓ Check** sends one real question to the model. It is a paid turn, so coai asks you first. A badge on the card then says whether it answered, and if not, why.

**Copy a card** with **⧉ Duplicate**, for example to have the same model with another effort. Click the name at the top of a card to change it. The switch at the left of the name turns a model off and keeps its settings. `✕` removes it.

**Find a card** with the search box, **Runs on** and the filter buttons. Models that are switched off are hidden until you tick **Show switched-off models**.

![filters] The search box and the filters above the cards.

**Set how it answers.** What a card offers depends on the model.

- **Model**: the model of this vendor. Choose **another model…** to type an id yourself. A model with an API key has the button `≡`, which fetches the list of models that your key may use.
- **Effort**: how long the model thinks. Antigravity has the effort in the name of the model. Some models with an API key also have a switch **thinking**, and a link to go back to the default.
- **Give up on one answer after, minutes**: a time limit for this model only. Empty means the limit in **Reviews › Limits**. A model with an API key has **max review time (minutes)** instead. Such a card shows these fields only when `coai-mcp` has reported on the model.
- **Largest prompt it reads, KiB**: if the text for a round is larger, this model is left out of it, and the reply says so. Empty means no limit.
- **Fast mode**: for Codex on its own service, and for some Opus models of Claude. **Off** asks for the standard tier. **On** asks for the fast tier, which costs two to two and a half times as much. **As the CLI is set** leaves it to the CLI.
- **stream the answer**: only for a model with an API key. Some models answer only this way. It also helps when a server on the way cuts a connection that is silent for long.
- **System prompt**: your own instructions for this model, at most 8192 bytes. Empty is normal.

**Connection** holds the address of a service, its **dialect**, and the path of a CLI. Leave the path empty, and coai finds the program by itself. Under WSL it can find the Windows program by mistake; then type the path of the Linux program.

**Price** holds dollars per million tokens. Empty means the published list price, if there is one. coai uses it only to work out costs, and marks such a sum with `~`. If the vendor reports the cost itself, that number is shown instead. A Team server has no price here.

**Your settings from before the catalog.** Older versions kept reviewers, consultants and chat models in separate lists. coai moved them into **Models** by itself. To undo that, run **ConnectOtherAIs: Restore settings from before the catalog**. It names the settings it will change and asks once.

## whatCanGoWrong

![refused] `coai-mcp` cannot run this model. Point at the badge **cannot review** to read why.

**The card says "cannot review".** Most often the CLI is not installed or not signed in, or a key is missing.

**A model cannot be switched off or removed.** It is the only one that reviews plans or code. Switch on another one for that first. If you remove a model that `cons` or `consask` uses, choose another one there.

**✓ Check is grey.** A check is still running, or the model cannot be checked this way: a model on a Team server, or the retired Gemini CLI. If your `coai-mcp` is too old for this kind of model, the tooltip names the version you need.

**Vibe or Kimi does not run.** coai runs them on Windows and under WSL2 only.

**Kimi answers that it is busy.** Close the Kimi that you have open yourself. All reviews of one Kimi card run one after another. If the card shows **Clear the stuck Kimi marker** and no Kimi is running, press it.

**Vibe says on Windows that its folder path is too long.** Vibe and Kimi keep their session files in a folder of their own. Make a folder with a short path on a local disk, for example `C:\vh`, and write it into **Vibe and Kimi homes folder**, in **Cons & consask › Cons**.

**Kimi refuses to start because its sign-in folder is on network storage.** Another machine could sign you out. Move the folder to a local disk. If you never use Kimi on another machine, tick **Allow a Kimi sign-in on network storage** under **Connection** on the card.

**No more models can be added.** The list holds at most 64.
