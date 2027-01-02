<!-- words: key, api key, secret, token, password, vault, creds, CredsForDevs, config entry, deepseek, openrouter, xai, grok, qwen, endpoint, rotate, unavailable -->
# Vendor keys: for models without a sign-in of their own

## whatItIs

Some models are reached with an API key. coai reads these keys from one entry in CredsForDevs, the password store for developers. They never stand in your settings.

**Setup › Vendor keys** in Settings says which of your models need a key. It also lists the CLIs that your models use.

![keys] One model needs a key. The others sign in with their own CLI.

## why

Most models need no key: Codex, Claude Code, Antigravity, Mistral Vibe and Kimi Code sign in by themselves, and a local model has nothing to sign in to. A key is needed for DeepSeek, OpenRouter, xAI, Alibaba Model Studio, and for every endpoint that you add with an address.

Settings are copied between machines and shown on screens. A key in them would soon be seen by others.

## setup

- In CredsForDevs, make an entry of the kind `config`. Its text is a JSON object with one line for each key, for example `{"deepseek": "…", "grok": "…"}`.
- The name of a key is the id of the model. The id stands under the name on the card of the model.
- Turn on **Enable Code Access…** for the entry. CredsForDevs gives you a key for this entry.
- Paste it into **CredsForDevs config key** in **Setup › Vendor keys**.
- Restart your AI client, so that `coai-mcp` starts again and reads the entry.

The CredsForDevs config key opens only this one entry, and only while the store is open in a VS Code window. You can take it back in CredsForDevs at any time.

coai uses the program `creds` to read the entry. CredsForDevs installs it.

## usage

After that there is nothing to do. `coai-mcp` reads the entry once, when it starts, and gives each vendor only its own key. The keys are never part of a command line.

**Add a model from a key.** **＋ Add a model** on **Models** shows each key of the entry with `!` before its name, for example `!grok`. Choose it, and coai asks the endpoint which models the key may use.

**Change a key.** Change it in the entry, then restart your AI client.

**CLIs your models run on** shows each CLI once, with its version. `▶` opens it, `⤓` installs it, `⟳` updates it.

## whatCanGoWrong

**A model is left out of the rounds.** The server tool `providers` and the card of the model say why. If the key is missing, look at its name: it must be the same as the id of the model.

**The vault could not be read.** Open the VS Code window with CredsForDevs and unlock the store. Then restart the AI client. If you took the key back, make a new one and paste it.

**The message says that the creds CLI is not installed or too old.** Run **CredsForDevs: Install `creds` (terminal CLI)…** and restart the AI client.

**The message says that the entry is not valid JSON.** Then no key of it is used. Look for a missing quotation mark or comma.
