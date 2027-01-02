# Vendor keys: only when a CLI cannot sign in for itself

## whatItIs

A single CredsForDevs `config` entry holding one key per vendor that needs one. **Setup › Vendor keys** shows which of your models actually need it — every model on Models, not only the reviewers — and under it **CLIs your models run on** lists each CLI once, with its version and its ▶ ⤓ ⟳.

## why

Most reviewer CLIs are already signed in on your machine and need no key at all. The ones that do — a custom endpoint, DeepSeek, OpenRouter — should not have their keys typed into a settings file.

## setup

Only needed if **Setup › Vendor keys** says one of your models needs a key. Create a `config` entry in CredsForDevs, put the keys in it as `{"deepseek": "sk-…"}`, and paste its key id into **CredsForDevs config key**.

## usage

The server reads the entry at startup and passes each key to its vendor in the environment, never on a command line. Rotating a key takes effect when the server next starts.

## whatCanGoWrong

A vendor that needs a key and has none is reported as `unavailable` by **providers**, with the reason, and is left out of the fan-out — it is not silently skipped.
