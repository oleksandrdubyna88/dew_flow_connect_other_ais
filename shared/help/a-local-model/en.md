<!-- words: local, ollama, vllm, lm studio, gpu, offline, private, own machine, free, endpoint, 11434, wsl, mirrored, context window -->
# A model on your own machine

## whatItIs

A reviewer that runs on your own computer, in Ollama, vLLM, or another engine that speaks the OpenAI format. It needs no subscription and no key.

![card] A local model on **Models**. coai found Ollama and lists what is installed there.

## why

It costs nothing per review, and what it reads stays on your machine. The other models in **Models** still send what they read to their vendors. For code that must not leave your machine, switch all of those off. A local model is usually weaker than the large hosted models, so it is good beside them, not instead of them.

It can review plans, code, documents and features, answer `cons`, answer those `consask` questions that need neither your files nor the web, and serve as the **Bugz ranking** model, which Bugz needs before it starts. It cannot answer a chat.

## setup

- Start your engine and download a model in it.
- Open **Settings › Models** and press **＋ Add a model**.
- Choose **Local model (Ollama / vLLM)** under **This machine's GPU**.
- Choose the model on the card. The list is what your engine reports.
- Tick under **Use for** what the model does.

The card looks for Ollama on port 11434 and for vLLM on port 8000 of this machine. A review without an address goes to port 11434. If nothing runs there, it goes to port 8000, but only when the engine there lists the model of the card. If both engines run, or for an engine on another port, open **Connection** on the card and type the address, for example `http://127.0.0.1:8000/v1`.

Press **✓ Check** to ask the model one real question.

## usage

Nothing more to do: the model takes part in the next round like any other.

- `⟳` asks the engine again what it has. Press it after you downloaded a model or started the engine. Without it, coai keeps the last list for a minute.
- **Give up on one answer after, minutes** gives a slow model more time than the others.

Choose a model that can read a long text at once. The plan or the changes, the rules and the format of the answer are all sent in one request. If that does not fit, the engine refuses. **Largest prompt it reads, KiB** on the card leaves the model out of rounds that are too large for it.

**What each AI has used** in the log counts its tokens. The cost stays empty, unless you type a price of your own under **Price**.

## whatCanGoWrong

**The card says that no local engine answered.** It names the ports and the reason. Start the engine and press `⟳`, or type its address under **Connection**.

**Every review ends with the error 404.** The address has a wrong ending, or the engine does not have this model. The address ends in `/v1`, with nothing after it.

**Reviews run out of time.** An engine gets one review at a time, and the others wait. Give the model more minutes, take a smaller model, or use it for fewer jobs.

**The card warns that the endpoint is not on this machine.** Then every review sends your plan, your changes and parts of your files to that host. Use it only if you control that host.

![away] The warning about an endpoint on another machine.

**The engine runs in Windows, and VS Code is attached to WSL.** WSL cannot reach it at `127.0.0.1`. The card says so and shows the button `⇄`. It writes `networkingMode=mirrored` into the file `.wslconfig` in your Windows user folder, after showing you the result. Then run `wsl --shutdown` in Windows yourself; this ends all WSL sessions. The setting is for every WSL distribution, and some VPN programs do not work with it. To undo it later, delete that line from `.wslconfig` and run `wsl --shutdown` again.

**A model is marked "NOT on this engine any more".** The engine does not list it: it was removed, or the card now talks to another engine. Choose another one, or download it again and press `⟳`.
