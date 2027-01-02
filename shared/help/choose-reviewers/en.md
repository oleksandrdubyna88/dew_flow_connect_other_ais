<!-- words: model, vendor, reviewer, catalog, card, add, codex, claude, antigravity, gemini, mistral, vibe, kimi, grok, qwen, deepseek, openrouter, api, endpoint, price, effort, thinking, fast mode, streaming, timeout, prompt size, cli, sign in, install, update, migrate, restore -->
# Then: choose the models that review

## whatItIs

**Models**, the first tab of Settings, lists every model that coai may use. Each model is a card, and the card says what the model is used for.

![card] One card: what the model is used for, and how it answers.

The same list serves everything: reviews, `cons`, `consask`, chat and Bugz. You may add one model several times with different settings.

## why

A model does not see its own mistakes. A model of another vendor often does. If two vendors report the same problem, it is most likely real. So use at least two vendors.

## setup

A new install has two models: Codex and Antigravity. To add one, press **＋ Add a model** and choose where it runs:

- **A CLI on this machine**: Codex, Antigravity, Claude Code, Mistral Vibe, Kimi Code. It uses your own subscription and your own sign-in.
- **An API key**: xAI, Alibaba Model Studio, DeepSeek, OpenRouter, or any other endpoint that speaks the OpenAI format. The key stays in CredsForDevs. The article about vendor keys tells how.
- **This machine's GPU**: a model that runs in Ollama or vLLM.
- **A Team server**: the subscription of your company.

Then tick under **Use for** what the model does: **reviews plans**, **reviews code**, **reviews documents**, **reviews features**, **cons**, **consask**, **chat**, **Bugz ranking**. A box that this kind of model cannot take is off, and the card says why. A model that reviews code also reviews tests. A model that reviews plans also reviews the drawings of the design and architecture gates.

**Prepare a CLI** with the three buttons on its card. Each opens a terminal with the command typed in; press Enter to run it.

- `▶` opens the CLI. Sign in there.
- `⤓` installs the CLI.
- `⟳` updates it. A badge on the card says when a newer version is published.

## usage

**Try a model.** **✓ Check** sends one real question to the model. It is a paid turn, so coai asks you first. The answer stays on the card as a badge.

**Copy a card** with **⧉ Duplicate**, for example to have the same model with another effort. The switch at the left of the name turns a model off and keeps its settings. `✕` removes it.

**Find a card** with the search box, **Runs on** and the filter buttons. Models that are switched off are hidden until you tick **Show switched-off models**.

![filters] The search box and the filters above the cards.

**Set how it answers.** What a card offers depends on the model.

- **Model**: the model of this vendor. Choose **another model…** to type an id yourself. An endpoint has the button `≡`, which asks it for its list.
- **Effort**: how long the model thinks. Antigravity has the effort in the name of the model.
- **Give up on one answer after, minutes**: a time limit for this model only. Empty means the limit in **Reviews › Limits**. A model with an API key has **max review time (minutes)** instead.
- **Largest prompt it reads, KiB**: a reviewer whose prompt is larger is left out of the round, and the reply says so. Empty means no limit.
- **Fast mode**: for Codex, and for Claude with an Opus model. **Off** asks for the standard tier. **On** asks for the fast tier, which costs two to two and a half times as much. **As the CLI is set** leaves it to the CLI.
- **stream the answer**: only for a model with an API key. Some models answer only this way. It also helps when a gateway cuts a connection that is silent for long.
- **System prompt**: your own instructions for this model, at most 8192 bytes. Empty is normal.

**Connection** holds the address of an endpoint and the path of a CLI. Leave the path empty, and coai finds the CLI on the `PATH`. Under WSL it can find the Windows program by mistake; then type the path of the Linux program.

**Price** holds dollars per million tokens. Empty means the published list price. coai uses it only to work out costs, and marks such a sum with `~`.

**Your settings from before the catalog.** An older version kept reviewers, consultants and chat models in separate lists. They were moved into **Models** by themselves. To undo that, run **ConnectOtherAIs: Restore settings from before the catalog**. It names the settings it will change and asks once.

## whatCanGoWrong

![refused] coai-mcp says that it cannot run this model. The reason is in the tooltip of the badge.

**The card says "cannot review".** Point at the badge to read why. Most often the CLI is not installed or not signed in, or a key is missing.

**A model cannot be switched off or removed.** It is the only one that reviews plans or code. Switch on another one for that first.

**✓ Check is grey.** A model on a Team server cannot be checked this way. If your `coai-mcp` is too old for this kind of model, the tooltip names the version you need.

**Vibe or Kimi does not run.** coai runs them on Windows and under WSL2, not on a plain Linux machine. All reviews of one Kimi card run one after another. While you use Kimi yourself, coai waits for it.

**Vibe says on Windows that the folder for its homes is too long.** Vibe and Kimi keep their session files in a folder of their own. Make a short folder on a local disk and write it into **Vibe and Kimi homes folder**, in **Cons & consask › Cons**.

**Kimi refuses to start because its sign-in folder is on network storage.** Another machine could sign you out. Move the folder to a local disk. If you never use Kimi on another machine, tick **Allow a Kimi sign-in on network storage** on the card.

**No more models can be added.** The list holds at most 64.
