<!-- words: local, ollama, vllm, lm studio, gpu, offline, private, own machine, free, endpoint, 11434, wsl, mirrored, context window -->
# A model on your own machine

## whatItIs

A reviewer that runs on your own computer, in Ollama, vLLM, or another engine that speaks the OpenAI format. It needs no subscription and no key.

![card] A local model on **Models**. coai found Ollama and lists what is installed there.

## why

It costs nothing per review, and your code stays on your machine. So you can use it for code that you may not send anywhere. It is usually weaker than the large hosted models, so it is good beside them, not instead of them.

It can review plans, code, documents and features, answer `cons` and `consask`, and rank the findings of Bugz. It cannot answer a chat.

## setup

- Start your engine and download a model in it.
- Open **Settings › Models** and press **＋ Add a model**.
- Choose **Local model (Ollama / vLLM)** under **This machine's GPU**.
- Choose the model on the card. The list is what your engine reports.
- Tick under **Use for** what the model does.

coai looks for Ollama on port 11434 and for vLLM on port 8000 of this machine. If your engine is somewhere else, open **Connection** on the card and type its address. The address must end in `/v1`.

## usage

Nothing more to do: the model takes part in the next round like any other.

- `⟳` asks the engine again what it has. Press it after you downloaded a model or started the engine. Without it, coai keeps the last list for a minute.
- **Effort** appears when the engine reports its levels.

Choose a model with a large context window. The plan or the changes, the rules and the format of the answer are all sent in one request. If that does not fit, the engine refuses. **Largest prompt it reads, KiB** on the card leaves the model out of rounds that are too large for it.

**What each AI has used** in the log counts its tokens. The price is empty, because nobody sends you a bill.

## whatCanGoWrong

**The card says that no local engine answered.** It names the ports and the reason. Start the engine and press `⟳`, or type its address under **Connection**.

**Every review ends with the error 404.** The address does not end in `/v1`. Add it.

**The card warns that the endpoint is not on this machine.** Then every review sends your plan, your changes and parts of your files to that host. Use it only if you control that host.

![away] The warning about an endpoint on another machine.

**The engine runs in Windows, and VS Code is attached to WSL.** WSL cannot reach it at `127.0.0.1`. The card says so and shows the button `⇄`. It writes `networkingMode=mirrored` into the file `.wslconfig` of Windows, after showing you the lines. Then run `wsl --shutdown` in Windows yourself; this ends all WSL sessions. The setting is for every WSL distribution, and some VPN programs do not work with it. Press `⇄` again to undo it.

**A model is marked "NOT on this engine any more".** It was removed from the engine. Choose another one, or download it again and press `⟳`.
