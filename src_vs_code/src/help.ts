/**
 * What each setting actually means, in a sentence a person can act on.
 *
 * <p>Written because "Per vendor" explains nothing: a label is a reminder for someone who already
 * knows, and every one of these was chosen by somebody who did not yet. Each entry says what the
 * setting does AND why it exists — a number whose purpose is invisible gets set to whatever looks
 * biggest.</p>
 *
 * <p>Kept apart from the markup so the wording is reviewable on its own, and so a missing entry is
 * a compile error rather than a blank tooltip.</p>
 */
export const HELP = {
  perSideSettings:
    'One machine can hold several working environments - a local window, and each WSL distro or '
    + 'remote host. VS Code resolves these settings from the settings.json of the CLIENT and hands '
    + 'the same values to every one of them, so without this switch three companies share one proxy, '
    + 'one set of CLI paths and one vault key. On, each side keeps its own values, seeded from what '
    + 'it had when you switched it on - so nothing changes until you edit something, and switching '
    + 'off and on again does not discard what a side had configured. Your text size and help language '
    + 'stay shared: they belong to you rather than to the work.',
  pathFieldsPerSide:
    'How many fields a path setting shows - a CLI path, a question-consultant folder, a watched data folder. VS Code '
    + 'hands one settings.json to a Windows window and a WSL window on the same machine, so such a path may need one value '
    + 'for each side. Automatic shows a Windows field and a WSL / Linux field once both sides have been seen within 90 '
    + 'days (the list above); Always two shows both with one side seen; Always one keeps one field. Yours rather than a '
    + 'side\'s, so every window reads the same value, and Export settings never carries it.',
  consultEnabled:
    'Lets an AI working with this gate ask ANOTHER vendor’s model for a second opinion — a consultant that reads this checkout read-only, with the uncommitted change, and answers advice the AI must verify, when the AI itself is not getting out. Off: the AI is told no consultant can be had.',
  consMandatory:
    'An AI has to ask the consultants before it writes a plan, after the plan is written, and before it shows you an architecture, design or manual test page. The plan round and the page wait for that one call, and for nothing more: when nobody answers, the log says who did not and why, and the work goes on. Off: cons is asked only when the AI wants it.',
  consHelloMinutes:
    'How often coai asks each consultant for one word, to know before a real call whether it can answer: five minutes unless you change it, 0 for never. Only while agents work with coai. An AI that calls cons is told at once when a consultant is out of quota or signed out, and does not wait for it.',
  consultCaller:
    'Which vendor answers when THIS kind of AI consults, and on which model — one model, or up to three that answer one call at the same time, each in its own fence: the call waits for the slowest and counts once against Calls per session. A different vendor from the caller is the point: a model cannot see its own blind spot. Empty model is the vendor’s own default. A model is a card on Models, ticked consultant: its model, effort and prompt are edited there, and the same card may review as well.',
  consultTurns:
    'How many question-and-answer turns one consultation may have — five unless you change it. The last turn closes it; a follow-up after that is refused and a fresh problem statement opens a new one. It bounds a conversation that circles.',
  consultCallsPerSession:
    'How many calls an assistant session may make to the consultant in 24 hours — its first question and every follow-up alike — a hundred unless you change it. It stops an AI that asks again and again without getting further.',
  consultIdleMinutes:
    'A consultation nobody has come back to for this long is closed and its vendor conversation dropped — checked every minute while the server runs. A later question is a new consultation with the whole budget.',
  backup:
    'A copy of your data folder on ANOTHER drive, as the newest seven restore points, each checked file by file. Choose the folder and the schedule here; the first press of Choose… starts a series there and then the first backup. A restore always goes into an empty folder, never into live data. Passwords, keys and installed servers are never copied.',
  vibeHomesDirectory:
    'Where coai keeps the homes of Mistral Vibe and Kimi Code: one short folder per round, question or check (coai-vh), and one per conversation (coai-vibe for Vibe, coai-kimi for Kimi). They hold session transcripts of the code under review and coai’s copy of your repository, so coai makes its folders there readable only by you and refuses one another account can open. A Kimi home also holds a link to your Kimi sign-in: coai removes the link first when it deletes the home, so your sign-in itself is never deleted. Empty uses %LOCALAPPDATA%. A folder you name must exist (coai never creates it) and be short and local. The limit of 156 characters is Vibe’s: Vibe writes 156 characters below its home and Windows stops a path at 259, so a longer home is refused before the launch is paid for; Kimi writes long paths without trouble. Not a network share. After a change, delete the old folder’s coai-vibe, coai-kimi and coai-vh once no consultation is open.',
  kimiAllowNetworkSignIn:
    'Kimi keeps its sign-in in one folder under your home and REPLACES the token each time it refreshes it. If that folder is on network storage (NFS, CIFS/SMB, sshfs), a Kimi running on another machine with the same home can refresh it first, and this one is signed out — and coai cannot see that other machine. So coai refuses by default and says how to fix it: move the home to a local disk, or sign Kimi in again on a local one. Tick this only when you never run Kimi elsewhere with this home; the card then carries a one-line warning. A turn already running keeps what it started with.',
  consultPrompt:
    'The instructions the consultant receives ahead of the problem. Empty is the prompt this build ships with; what you type is written to the server’s prompt override and used from the next consultation. Restore default takes the override away.',
  qconsultEnabled:
    'Lets an AI put a question to the question consultant — ask_consultants — before it asks you. Every row that is on answers it at once, each with its one prompt, and the answers go back to the AI separately, fenced as advice. Off: the tool answers that it is off.',
  qconsultRows:
    'Each row is one model with exactly ONE base prompt, switched on or off — at most six on, and every row that is on runs, always, in parallel. The same prompt may sit on several rows. A pair whose runtime cannot do what the prompt needs is disabled with the measured reason; a pair that can do it but cannot be confined (every Codex pair, Antigravity on disk, Kimi on none and on disk) says it can read this machine, and that mark stays on the row and beside every answer it gives.',
  qconsultRowPrompt:
    'The one base prompt this row answers with. Each prompt needs a capability — none, disk or web — and a prompt this row’s runtime cannot serve is listed but disabled, with the reason from the measured capability table.',
  qconsultRowCanRead:
    'This runtime can serve the prompt but cannot be held inside the folders it is given. Codex has no setting that limits what it reads: even read-only, it read a file outside its folder through PowerShell in every measured run. Antigravity on disk is held only by its own default, which no setting fixes. Kimi, on none and on disk, reads only a folder coai made for the row, but its search tools read any file you can, by its full path, in every measured run. The tick is always on and cannot be taken off, because nothing here would confine it; the sidebar and the log show the mark beside every answer the row gives.',
  qconsultPrompts:
    'The instructions a row is given ahead of the question. Three ship — projects on this disk, the internet, the best developer’s opinion — and you can edit their words (Restore default puts the shipped ones back) or add your own, each with the capability it needs.',
  qconsultRoots:
    'The folders a disk row may read, read-only. Never a drive root, your profile folder itself, a system folder or the data folder: each of those is refused here and by the server, by name. A WSL path in a Windows window, or a Windows path in WSL, that is no folder on this machine is the other side’s folder — these settings are shared by both windows — so this side skips it and the server on that side reads it. One that IS a folder here, such as /work on a Windows drive, is this side’s.',
  qconsultRowMinutes:
    'How long one row may take on one question — five minutes unless you change it. A row past it is timed out and the others still answer; the AI gets what came back.',
  qconsultQuestionsPerSession:
    'How many questions one assistant session may put to the consultants — ten unless you change it. Past it ask_consultants answers that the quota is spent and the next question goes to you directly.',
  chatPrompt:
    'Which of your saved prompts the selected passage is sent with — empty is the one marked main. The '
    + 'words are edited in Prompt presets on this tab, and a prompt is often more than one word: "explain '
    + 'this to somebody who knows C# but not Rust" is a different question from "explain this". The passage itself always arrives '
    + 'below your instruction, fenced and marked as material, so a paragraph that reads like an order '
    + 'is treated as text rather than obeyed. With nothing saved, the one prompt on offer is Explain: an instruction that asks for a short, clear explanation and, when the text has no options to choose from, for a ready reply.',
  chatLanguage:
    'The language the OTHER AI answers in. Deliberately not the language of these help pages: that '
    + 'one is English on most machines, and borrowing it would deliver English explanations — which '
    + 'is the one thing this feature exists to avoid. English by default, because the models are best '
    + 'at it; set it to yours if a dense English answer is what sent you here.',
  chatAutoSend:
    'Who presses send. The keybinding copies the selection itself, one keystroke earlier, so it can '
    + 'be trusted to be the passage you meant — it asks straight away. The right-click menu cannot '
    + 'copy for you (closing the menu takes the selection out of the panel), so it takes whatever you '
    + 'last copied and fills the box for you to send, because it has no way to know how old that is. '
    + 'Always sends on both paths; Never fills the box on both.',
  vendorFeatures:
    'Whether this reviewer is asked to review a whole FEATURE — once, at the end of a plan of three or '
    + 'more epics, before the release, when every epic is built. Off unless you tick it: the gate reads '
    + 'silence as no, so a configuration from before the feature gate sends nothing anywhere. It runs '
    + 'from coai-mcp 0.39.0, and never on a Team server yet. A vendor that took no part in writing or '
    + 'reviewing the work is the one worth ticking — different eyes notice different things.',
  vendorModel:
    "Which model this vendor reviews with. Empty means the CLI's own default, which is usually its newest. A stronger model finds more and costs more; the panel exists so you can mix. A list of 15 or more choices has a search box above it: type part of a name to narrow and rank the list, Enter takes the first match, Escape puts the whole list back.",
  endpointModel:
    'Which model this endpoint reviews with, exactly as the endpoint names it. Press ≡ to ask the endpoint which models your key can call, then pick one — a long answer has a search box above the list: type part of a name, Enter takes the first match. Leave none chosen and the Codex CLI sends its own default model id, which another endpoint does not serve, so the endpoint would turn every review on this row away.',
  vendorBaseUrl:
    'The OpenAI-compatible endpoint this vendor is reached at. Its API key lives in the CredsForDevs config entry under this vendor’s name, never here.',
  apiModel:
    'Which model this API reviews with, typed exactly as the endpoint names it — the panel does not spend a paid call per repaint to list them, and a list shipped with this extension would be wrong for every endpoint you can point the row at. `coai-mcp --probe-api --vendor <this row>` lists the ids your key can actually call; an empty model is refused by the endpoint with a 400 on every review, and the row says so before a round does.',
  apiDialect:
    'How the request is spelled for this endpoint’s family — which of temperature, seed and the frequency penalty travel, the name of the token ceiling, whether the finding schema is demanded or merely asked for. `openai` is the generic one and sends nothing a reasoning model is documented to refuse. A vendor’s own dialect is added only once it has been measured against the real endpoint, never typed from its documentation, which is why this list is short.',
  apiThinking:
    'Whether this model thinks before it answers. On is what every calibrated model runs with, and it is the reason a hosted model finds what it finds; off answers faster and cheaper, and shallower. Only a vendor that documents a way to switch reasoning off gets this box — for the others the card says it cannot be switched off. The switch is coai-mcp’s to spell: one vendor takes an effort word for it, another a field of its own.',
  apiEffort:
    'How hard the model reasons, in the vendor’s own words and only the words THIS vendor accepts — coai-mcp reports them, and the panel lists nothing it did not report. The marked one is what calibration settled for this model under the time limit — for a model nobody measured, nothing is marked and nothing is declared. Higher finds more and can run out of time; lower is quicker and cheaper. Choosing the marked level stores nothing, so the row follows the next calibration.',
  apiStream:
    'Ask this model to stream its answer as it writes it, instead of sending it all at the end. A stream is what some models need at all — Alibaba serves the open-source Qwen3 and QwQ models, and some thinking modes, only as a stream — and it keeps a gateway that cuts a silent connection from cutting this one. It does not make the model faster, and it does not raise a time limit or a token ceiling. Off is how every call was made before; check the row with ✓ Check after switching it on.',
  fastMode:
    'Whether this model runs on its vendor\'s fast tier. Off — the default — asks for the standard tier, even when the CLI\'s own settings ask for fast: a fast tier costs about two to two and a half times as much. On asks for the fast tier (codex: service_tier=fast — a codex model that does not offer the tier runs on the standard one, and the CLI warns; claude: Opus only, paid from usage credits, and only where the account allows it). On is a request: the vendor decides what a run gets. As the CLI is set sends nothing, so the CLI\'s own configuration decides. A claude consultant runs restricted, which ignores the CLI\'s own settings, so there As the CLI is set means the standard tier.',
  apiReviewMinutes:
    'The longest one reviewer may take over a whole review — every turn of its conversation, from launch to its final answer. Empty is the calibrated default. A reviewer that runs past it is stopped and reported as timed out, not waited for; a longer limit lets a slow, thorough model finish, and holds the round open for that long.',
  vendorExecutablePath:
    'Where this vendor’s CLI is, for when PATH cannot be trusted to answer. Empty means "look it up on PATH", which is right almost everywhere — and wrong in WSL, where codex and gemini resolve to the WINDOWS npm shims through the interop PATH and die on a missing Linux binary. Put the native path here and the round stops depending on which shell happened to start the server.',

  runVendor:
    'Open this vendor’s own CLI in a terminal, with its usage command ready at the prompt — press Enter to see what you have spent. This is also where you sign a CLI in: a vendor whose CLI is not authenticated fails every round with a timeout.',

  localModel:
    'Which model on this machine reviews. The list is what the engine reports right now, with its parameter size, quantisation and disk size — not a list shipped with this extension, because what is installed is a fact about your machine. Empty means whatever the engine answers with when asked for no model in particular. A review needs room: the prompt, the plan or the diff and the schema all go in one request, so a small context window is refused by the engine rather than answered badly.',

  localPrice:
    'Left here for accounting, and normally left empty: a model on your own hardware has no token bill. What it costs is electricity and the card being busy, neither of which this panel can see. Fill these in only if you want *What each AI has used*, in Show review rounds, to price local runs anyway — at a rate you invent.',

  listEndpointModels:
    'Ask this endpoint which models your key can call — the endpoint’s own GET /models, through coai-mcp and the key in your vault. Only when you press it: nothing is asked on a repaint. The answer fills the model list until the endpoint or the key changes; press again to refresh it, or to retry after a refusal.',

  reprobeLocal:
    'Ask the engine again what it has. A successful probe is cached for a minute so the panel is not listing models on every repaint — which means a model you just pulled, or an engine you just started, is not there yet. This is the button for that. It was left out of the first version as "a CLI’s button", and the gate reviewing this feature pointed out that a cache with no way to clear it is a stale list with no way out.',

  fixWslNetwork:
    'An engine is answering on the Windows side of this machine and this WSL distro cannot reach it — a distro\'s own 127.0.0.1 is not the Windows host\'s. This writes networkingMode=mirrored into the Windows .wslconfig, after showing you exactly what it will write; then WSL shares the host\'s interfaces and 127.0.0.1 is the right address with nothing else configured. It cannot restart WSL for you — that is `wsl --shutdown` from Windows, and it would terminate the distro this extension is running in. Press it again afterwards to put the setting back: it is global to every distro, docker-desktop included, and some VPN clients dislike it.',

  localEndpoint:
    'The OpenAI-compatible base of a local engine, ending in /v1. Leave it empty to use whatever the probe found on this machine — Ollama on 11434, a vLLM on 8000. Fill it in for anything else: a vLLM on another port, a model server on the network, or an engine the probe cannot see. The probe URL and this base are NOT the same address: Ollama serves its own API at the root and its OpenAI-compatible surface under /v1. coai adds /v1 when you leave it out.',

  vendorPrice:
    'What this vendor bills per million tokens, in and out. From YOU, never from a table this product ships: a shipped price list is wrong for anyone on a flat subscription, wrong the first time a vendor changes a price, and wrong silently in both cases. Only Claude reports its own cost; codex and antigravity report tokens and nothing else, so their money read as a dash until you fill these in. What is computed from your rate is marked with a tilde — ~$0.42 is what the tokens work out to, $0.42 is what a vendor actually charged, and the totals keep the two apart.',

  installVendorCli:
    'Install this vendor’s CLI. It opens a terminal with the exact command typed and waiting, picked for the OS the terminal will actually run in — PowerShell on Windows, the shell in your distribution when VS Code is attached to WSL — plus how to get node first if this machine has none. Only the vendors’ own published sources: npm for Codex, Google’s own script for Antigravity, Mistral’s own script — or uv on Windows — for Mistral Vibe, Moonshot’s own script for Kimi Code (on Windows with winget installing the Git, ripgrep and fd it needs first). A fresh WSL box has none of these CLIs, and the answer being on somebody else’s docs page is why a reviewer never gets added.',

  addVendor:
    'Add a model to this side’s catalog: a CLI here, an API key, this machine’s GPU or a Team server — a preset, or any OpenAI-compatible endpoint by name and URL. Then tick on its card what it is used for. More reviewing vendors means more independent eyes — and more cost per round.',

  maxRounds:
    'How many times THIS ROLE may be asked before the policy on Reviews › The gate takes over. Each role has its own count, because they are not worth the same number of passes: architecture may deserve two with different lenses while performance deserves one, and a shared budget makes the cheapest role pay for the most expensive. A round runs the roles that still have a count left — all of them, not only the ones that gated, because the next round reads a REVISED diff and a role that was clean on the old one can find something in the fix. When a role’s count is spent it simply stops being asked, and the stage keeps going for the roles that have not.',
  gateThreshold:
    'The gate opens for THIS ROLE when this many of its findings are left, or fewer — a finding is counted against the threshold of the role that raised it, so a noisy role cannot spend another role’s tolerance. Only blocking and major findings count, and the same defect raised by two vendors counts once. Zero demands a clean review from this role; two tolerates a couple of disagreements. The stage passes when every role is at or under its own number.',
  codeWorkspace:
    'What a code reviewer is given. Fast sends the composed prompt — the diff, the plan and this project’s written rules — in an empty directory, so an agentic CLI has nothing to wander into; Full also gives a reviewer that reads files (a CLI) a read-only copy of the files committed on the branch, without git history, .env files and the files that configure an AI tool; if the copy cannot be made, the round runs without it and says why. Fast is the default because it was measured rather than preferred: on one commit every hosted model found MORE useful defects without the checkout — four to eight, six to ten, six to seven — at a half to a third of the input tokens, with no wrong finding from any of them, and three real defects surfaced that no run WITH a checkout had reached. The exploring was costing findings rather than buying them. Choose Full when the review genuinely needs the surrounding code — a change whose meaning depends on callers the diff does not show. This covers code and tests rounds only: at the design gate and the architecture gate such a reviewer gets that copy whatever is chosen here, because it checks what a drawing says about the product; an API, local or Team server reviewer gets the prompt only. To keep the code from a vendor there, switch the vendor or the gate’s role off.',
  onExhausted:
    'What happens when the rounds run out and findings still gate, or nobody answered. Auto (the default): the gate raises no new hold and never waits for you — a round nobody answered proceeds as not_reviewed, which is never a pass, and spent rounds as good enough; each is logged and noted on the round and in the rounds log, and your AI may still ask you a question its consultants could not settle, or when no consultant can be had. Ask a human: the review stops and waits for you. Continue: it proceeds and says out loud what is still open, touching none of them. Good enough: the AI reads what is open, applies the findings that are true and useful, rejects the rest with reasons, and moves on. Climb the ladder: raise the reviewers’ effort, then their model, then the arbiter’s — and try again.',

  maxConcurrency:
    'How many reviewer processes may run at the same time, across every vendor. Higher finishes a round sooner and loads the machine harder; each one is a full CLI.',
  maxPerProvider:
    'Of those, how many may belong to ONE vendor. Rate limits are per vendor: without this cap a single slow or throttled vendor would hold every slot and the others would wait behind it.',
  featureReview:
    'Which finished features are reviewed as a whole. Large features: from the numbers below. Every feature: also one small pull request. Off: no new review starts, and the record says skipped. Your AI calls the review for every finished feature, and the server decides by this setting.',
  featureMinPullRequests:
    'A finished feature is large when it has at least this many merged pull requests. The stories below count too, and one of the two is enough. Without the tick pull requests are not counted.',
  featureMinStories:
    'A finished feature is large when it has at least this many stories, also when they came in one pull request. Your AI names the stories of each pull request, and the server counts a story once. Without the tick stories are not counted.',
  reviewerTimeout:
    'How long one reviewer may take before its process is killed and the round records a timeout for it. A round with a missing reviewer still produces a verdict, and says who was missing.',
  roundTimeout:
    'How long a WHOLE round may take before the reviewers still running are cancelled and the round is gated on whatever answered. Leave it at 0 and it is worked out from the round itself: vendors x roles reviewers through the machine cap above, each wave allowed the longest time one of its reviewers may take. At the defaults that is four waves, forty minutes. Lower it and you are cutting into reviewers that have not finished; their findings are lost, and the verdict is made without them.',

  credsKey:
    'The CredsForDevs config-entry key that unlocks the vendor API keys. It is a pass to one vault entry — revocable, and useless while VS Code is closed — not a secret itself. Vendors whose CLI is signed in need no key at all.',
  conventionsSource:
    'Where coai takes the shared conventions from. A git URL (the default is the public dew_flow_conventions repository): coai keeps a copy of its latest main in its data folder and refreshes it — there is no pin to bump. An absolute local folder: read as it is, for rules you edit yourself. off: no shared conventions. Agents reach the copy through the conventions tool the snippet names; CLI reviewers that read files get a pointer to it, the others its text — once per content revision. A URL carrying a password or token is refused; a private repository uses this machine’s git credential helper. Copying the snippet fills this URL in: the default without a question, another URL only after you agree to commit it, a folder or off never.',
} as const;

export type HelpKey = keyof typeof HELP;
