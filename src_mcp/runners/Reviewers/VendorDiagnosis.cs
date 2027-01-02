using System.Text.RegularExpressions;
using CoaiMcp.Runners.Acp;
using CoaiMcp.Runners.Kimi;
using CoaiMcp.Runners.Platform;

namespace CoaiMcp.Runners.Reviewers;

/// <summary>What KIND of door a recognised vendor sentence says is closed.</summary>
/// <remarks>
/// A column beside the cure, added when the consultation began CLASSIFYING its failures
/// (E2.1): "not on the PATH" is a missing CLI and every other
/// row is the vendor refusing the call for a reason a person can fix — and the classification needs to
/// tell those apart without re-matching the text a second way.
/// </remarks>
public enum DiagnosisKind
{
    /// <summary>The runtime itself is closed — Google retired the Gemini CLI's tier.</summary>
    Retired,

    /// <summary>The account or the directory is refused: ineligible, untrusted, not signed in.</summary>
    Refused,

    /// <summary>The CLI is installed wrong — a missing platform binary.</summary>
    BrokenInstall,

    /// <summary>The CLI is not on this machine's PATH.</summary>
    NotOnPath,

    /// <summary>The local engine is not listening where the row points.</summary>
    EngineUnreachable,

    /// <summary>The CLI does not know an option this product sends — it is older than this product.</summary>
    UnknownOption,

    /// <summary>The CLI does not know the model it was asked for. Only that model is closed: another one of the same vendor may answer.</summary>
    UnknownModel,
}

/// <summary>A recognised vendor sentence: what kind of failure it is, what to do about it, and the table's marker that matched it.</summary>
/// <remarks>
/// <see cref="Marker"/> is empty for a cure that is our own sentence (the unreachable local engine, which already quotes the address):
/// there is then no vendor line to keep after the cure.
/// </remarks>
public sealed record Diagnosis(DiagnosisKind Kind, string Cure, string Marker = "");

/// <summary>
/// Failures a vendor CLI reports in its own words, translated into what to DO about them.
/// </summary>
/// <remarks>
/// <para>A stack trace is evidence; it is not a diagnosis. The Gemini CLI's retirement cost three
/// people a day between them: it was read as a daily quota, as a timeout and as an untrusted
/// working directory, by three different observers, because what it actually says is buried in a
/// node stack and phrased as an invitation rather than an error. When a vendor tells us plainly
/// that a door is closed, the gate should say so plainly too.</para>
/// <para>Pure and table-driven, so adding the next one is a row and a test.</para>
/// </remarks>
public static class VendorDiagnosis
{
    private static readonly (string Marker, string Sentence, DiagnosisKind Kind)[] Known =
    [
        // Kimi: the markers are the NAMES the `coai-mcp --ask-acp` shim writes — it files a known failure
        // as `<name>: <reason> — <cure>` and ends a session that does not offer the model as `model_not_offered` — never a phrase of Kimi's own trace, which
        // is not ours to match (the report's reads and tool titles carry any word at all). The shim's cures are measured sentences (RESULTS section 2).
        ("not_signed_in:",
            "Kimi is not signed in on this machine — run `kimi login` once in a terminal, as the user coai runs as, and try again " +
            "(coai links that sign-in into its own home; it never signs in for you).",
            DiagnosisKind.Refused),
        ("subscription_model:",
            "the Kimi Code plan does not include the model this row asks for — pick one the plan has (kimi-code/k3-256k answered on the measured plan) " +
            "or upgrade the plan.",
            DiagnosisKind.Refused),
        ("balance_spent:",
            "the Kimi allowance is spent (D14) — waiting does not clear it; top up or wait for the plan's reset.",
            DiagnosisKind.Refused),
        // The 5-hour AND the monthly plan quota (kimi 2.2.0, 2026-10-19; 2.3.0, 2026-10-21): Kimi wraps it in the sign-in's own prefix, so the shim's name is the only thing that says
        // it is not a lost sign-in. The sentence is KimiQuotaWords' — one string in the shim's cure, here and in the reviewer's reason. `Refused` as the row above
        // is: there is no Spent kind here, and the rate-limit path reads the report's field, not this table.
        (QuotaMarker, KimiQuotaWords.Fixed, DiagnosisKind.Refused),
        ("model_not_offered",
            "the Kimi session does not offer this model — pick one the plan has (the shim's message lists what the session offered).",
            DiagnosisKind.Refused),
        // Google retired Gemini Code Assist for individuals on 2026-08-31. The CLI fails inside
        // `_doSetupUser`, BEFORE any model is reached, so it looks like anything you please.
        ("migrate to the Antigravity suite",
            "Google has retired Gemini Code Assist for individuals — this CLI can no longer review. " +
            "Install the Antigravity CLI and switch this vendor's runtime to 'antigravity'.",
            DiagnosisKind.Retired),
        ("throwIneligibleOrProjectIdError",
            "the Gemini CLI reports this account as ineligible for its Code Assist tier — " +
            "switch this vendor's runtime to 'antigravity', which is Google's replacement.",
            DiagnosisKind.Refused),
        ("not running in a trusted directory",
            "the CLI refused an untrusted working directory — a review runs in a fresh worktree, " +
            "so it needs --skip-trust or GEMINI_CLI_TRUST_WORKSPACE=true.",
            DiagnosisKind.Refused),
        ("Missing optional dependency",
            "the CLI is installed without the binary for this platform — reinstall it " +
            "(npm install -g <the package>) and run it once by hand.",
            DiagnosisKind.BrokenInstall),
        // Measured in WSL 2026-09-01: a freshly installed codex answers a review with five reconnect
        // attempts and two 401s, and nothing in that wall says the one thing to do. The CLI is
        // there, the binary runs, the account simply has no session in THIS home directory — which
        // is the normal state of a second machine, a container, or a WSL distro beside a signed-in
        // Windows install.
        (NoCredentialsMarker,
            "the CLI is installed but not signed in on this machine — run its login once " +
            "(`codex login`, `claude`, `gemini`) in the same user account the server runs as.",
            DiagnosisKind.Refused),
        ("401 Unauthorized",
            "the vendor refused the credentials: the CLI is installed but not signed in here — " +
            "run its login once, or set this vendor's key in the vault entry.",
            DiagnosisKind.Refused),
        ("has not been trusted",
            "the CLI refuses a directory nobody has accepted a trust dialog for, and a review runs " +
            "in a fresh worktree every round — accept it once interactively, or set this project's " +
            "trust flag in the CLI's own config.",
            DiagnosisKind.Refused),
        // Measured 2026-10-12 (arm a2, 3 of 3): Vibe with no sign-in exits 1 with
        // this sentence on stderr and in its export. Its sign-in lives in the OS keyring (§12), not in the home coai gives it,
        // so the cure is Vibe's own setup, once, as the user coai runs as. Reached through Vibe's test switch, not a real
        // signed-out machine, whose wording is not measured.
        // WINDOWS' sentence: the sign-in is in the keyring. On Linux and WSL the cure is per host (`MistralSignedOutOffWindows`, DL2).
        (MistralMarker,
            "Vibe is installed but not signed in for this user — run `vibe --setup` once in a terminal (the sign-in is kept in " +
            "the operating system's keyring, which every coai launch of Vibe reads).",
            DiagnosisKind.Refused),
        // Measured 2026-10-12 (§3): the `vibe` command is two CLIs, and the Rust one refuses the shipped flags with a clap
        // usage error, exit 2. coai pins VIBE_CLI=python on every launch (D17), so this means the installed Vibe no longer
        // starts its Python CLI for that pin — coai never falls through to a CLI nobody measured.
        ("unexpected argument '--time-limit'",
            "the installed Vibe started its Rust CLI, which coai has not measured and which takes no --time-limit — coai pins " +
            "VIBE_CLI=python, so this Vibe may no longer ship the Python CLI: install a Vibe version coai has qualified.",
            DiagnosisKind.UnknownOption),
        // Measured 2026-10-13 (the first live round through 0.53.0): Vibe's Python
        // wrote its --output json to a pipe in the console's code page and died, exit 2, on a character outside it — after the
        // review was paid for. coai launches Vibe in Python's UTF-8 mode since (VibeLaunch.Built), so this means it did not.
        ("codec can't encode character",
            "the CLI's Python wrote its output in the console's code page and stopped on a character outside it — coai launches " +
            "Vibe with PYTHONUTF8=1, so a coai-mcp older than that, or a launch that lost the variable, ran it: update coai-mcp.",
            DiagnosisKind.BrokenInstall),
        ("command not found",
            "the CLI is not on this machine's PATH — set an explicit executable path for this vendor.",
            DiagnosisKind.NotOnPath),
        // Measured 2026-10-07: codex 0.110.0 through 0.130.0
        // take only `fast` or `flex` for `service_tier`, so the `-c service_tier=default` every Off row has carried since
        // 0.44.0 fails the whole launch at config load, before any request — naming config.toml, a file the person never
        // edited. Those releases have no way to say "standard", so the cure is a newer codex, or a row that sends no tier.
        // Before the general "unknown option" row by the table's specific-first order, though the two markers never meet.
        // The cure names updating FIRST (the code round): "As the CLI is set" sends no tier, so the run then takes whatever
        // tier your codex config asks for — a `service_tier = "priority"` there makes it fast at 2–2.5× the cost.
        ("unknown variant `default`, expected `fast` or `flex`",
            "the installed codex (0.110–0.130) cannot be told the standard tier — update codex to 0.131 or newer. " +
            "Or set this row's fast mode to 'As the CLI is set', which then runs on whatever tier your codex config asks for.",
            DiagnosisKind.UnknownOption),
        // Measured 2026-10-02: claude 2.1.197, handed the
        // confined consultant argv, answered `error: unknown option '--restricted'` and exit 1 — a CLI older
        // than the flags this product sends. It is not a model failure and not a sign-in: the cure is the
        // CLI's own update.
        // The more specific first: a claude older than `--effort` (the "one model catalog" plan E2.2) has a second cure — the
        // row's effort can be cleared — that the general sentence below cannot offer.
        ("unknown option '--effort'",
            "the installed claude CLI does not take --effort — update it, or clear this row's effort.",
            DiagnosisKind.UnknownOption),
        ("unknown option",
            "the CLI does not know an option this product sends — it is older than this product expects: " +
            "update the CLI, then run it once by hand.",
            DiagnosisKind.UnknownOption),
    ];

    private const string NoCredentialsMarker = "Missing bearer or basic authentication";

    /// <summary>
    /// Whether a CLI said that it sent NO credentials at all: its sign-in is gone or it cannot read it. Narrower than
    /// <see cref="DiagnosisKind.Refused"/> on purpose, which also holds refusals that a new sign-in does not cure: whoever asks this
    /// takes the account out of use until a person signs in again.
    /// </summary>
    public static bool SaysNotSignedIn(string text) => text.Contains(NoCredentialsMarker, StringComparison.OrdinalIgnoreCase);

    private const string AgyUnknownModelMarker = "is not recognized as a known model or custom model in settings";

    /// <summary>
    /// agy's refusal of a model name, the name in <c>model</c>: measured on agy 1.5.14 (2026-11-23) and 1.6.5 (2026-12-30), exit 1
    /// before any model call. The WHOLE sentence or nothing. Not anchored: a Team server's shim puts its own words before it.
    /// </summary>
    private static readonly Regex AgyUnknownModelLine = new(
        "invalid model selection \\(--model \"(?<model>[^\"\\r\\n]+)\" --effort \"[^\"\\r\\n]*\"\\): model \\k<model> " + AgyUnknownModelMarker,
        RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    /// <summary>
    /// The sentence in which agy refuses the model name, or empty. agy prints it FIRST and its whole model list after it, so a
    /// tail of stderr holds only the list: <c>ReviewerExecutor.TailOf</c> asks here before it cuts (issue #1194).
    /// </summary>
    internal static string UnknownModelLine(string stdErr) => AgyUnknownModelLine.Match(stdErr).Value;

    private static Diagnosis? UnknownAgyModel(string text) =>
        AgyUnknownModelLine.Match(text) is { Success: true } line
            ? new Diagnosis(
                DiagnosisKind.UnknownModel,
                $"this agy version does not know the model '{line.Groups["model"].Value}' — choose another model in the settings; `agy models` lists the ones it knows",
                AgyUnknownModelMarker)
            : null;

    /// <summary>
    /// A cure for what the vendor said, or nothing when this is not a failure we recognise.
    /// </summary>
    /// <param name="wsl">
    /// Whether this machine is a WSL distro, for the one cure that differs. Defaults to asking the
    /// kernel; the tests pass it, because a cure must be checkable on a machine that is not the one
    /// it is about.
    /// </param>
    public static string? For(string text, bool? wsl = null) => Classify(text, wsl)?.Cure;

    /// <summary>
    /// What kind of failure the vendor's sentence is, with its cure — or null when it is not one we recognise.
    /// </summary>
    /// <remarks>
    /// The same table and the same order as <see cref="For"/>, which is now this and nothing else: two
    /// readings of one sentence that could disagree are how a cure and a classification would drift.
    /// </remarks>
    public static Diagnosis? Classify(string text, bool? wsl = null) =>
        Classify(text, HostFor(wsl, HostKinds.Current));

    /// <summary>The host the legacy WSL-or-not flag names, given this process's own host: pure. `false` is "not WSL" — never "Windows" — so it keeps this process's own kind (a WSL process, asked as not-WSL, is plain Linux).</summary>
    internal static HostKind HostFor(bool? wsl, HostKind process) => wsl switch { true => HostKind.Wsl, false => process == HostKind.Wsl ? HostKind.Linux : process, null => process };

    /// <summary>
    /// <see cref="Classify(string, bool?)"/> for a stated HOST: a cure that differs
    /// by platform — Vibe's sign-in is in the keyring on Windows and in <c>~/.vibe/.env</c> elsewhere — needs more than WSL-or-not.
    /// The old signature routes through this one (<c>true</c> is WSL, <c>false</c> Windows, <c>null</c> this machine's own host).
    /// </summary>
    public static Diagnosis? Classify(string text, HostKind host)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (UnreachableLocalEngine(text, host == HostKind.Wsl) is { } engine)
        {
            return new Diagnosis(DiagnosisKind.EngineUnreachable, engine);
        }

        return UnknownAgyModel(text) ?? InTheTable(text, host);
    }

    private static Diagnosis? InTheTable(string text, HostKind host)
    {
        var known = Known.FirstOrDefault(k => text.Contains(k.Marker, StringComparison.OrdinalIgnoreCase));

        return known.Sentence is not null ? new Diagnosis(known.Kind, CureOn(known.Marker, known.Sentence, host, text), known.Marker) : null;
    }

    /// <summary>Vibe's signed-out marker (§11 of the "vibe confinement" measurement; L-V1 on WSL): the same words on every host.</summary>
    private const string MistralMarker = "Missing MISTRAL_API_KEY environment variable";

    /// <summary>
    /// The cure for a recognised sentence on this host, given the text it was found in. Vibe's differs by host, and a spent Kimi quota quotes the vendor's reset clause out of <paramref name="text"/> (
    /// <see cref="KimiQuotaWords.Said"/>) — so every reader of the diagnosis, the round summary included, leads with the clause and not only the 160-character cut of the vendor's line. Vibe's: off Windows its sign-in is the file <c>~/.vibe/.env</c>, which
    /// coai LINKS into its own homes and never copies — and a sign-in kept in a desktop keyring is invisible to coai's launches, whose built
    /// environment carries no D-Bus session (<c>ProcessEnvironment.MinimalUnix</c>).
    /// </summary>
    private static string CureOn(string marker, string sentence, HostKind host, string text) => marker switch
    {
        MistralMarker when host != HostKind.Windows => MistralSignedOutOffWindows,
        QuotaMarker => KimiQuotaWords.Said(text),
        _ => sentence,
    };

    /// <summary>The shim's name for a spent Kimi plan quota, with its colon — the one marker whose cure also QUOTES a clause of the vendor's own text (K1 of the code gate).</summary>
    private const string QuotaMarker = KimiAcpProfile.QuotaSpent + ":";

    internal const string MistralSignedOutOffWindows =
        "Vibe is installed but not signed in for this user — run `vibe --setup` in a terminal on this side; the sign-in is ~/.vibe/.env, "
        + "which coai links into its own homes and never copies. A sign-in kept in a desktop keyring is invisible to coai's launches — "
        + "their built environment carries no D-Bus session (ProcessEnvironment.MinimalUnix) — so coai needs ~/.vibe/.env.";

    /// <summary>Whether this server runs inside a WSL distro — the side a consultation's health file names.</summary>
    public static bool OnWsl => UnderWsl.Value;

    /// <summary>
    /// The local engine refused the connection — what to do about it, on this kind of machine.
    /// </summary>
    /// <remarks>
    /// <para>Keyed on this product's OWN sentence rather than on the word "refused", which appears
    /// in every vendor's stack traces: a marker that fires on anything is a cure nobody can trust.
    /// The address is carried through into the cure, because it was the useful half of the original
    /// message and <c>Because</c> replaces the message with whatever comes back from here.</para>
    /// <para>Measured 2026-09-03 on one machine with coai 12.1 on both sides: from Windows the local
    /// reviewer answered, from WSL ten rounds in a row died in zero seconds against a Windows Ollama
    /// with fifteen models on it. Two barriers, and a person needs to be told about both — the
    /// engine binds <c>127.0.0.1</c>, and a distro's <c>127.0.0.1</c> is not the Windows host's.
    /// Mirrored networking removes both at once, which is why it is named first.</para>
    /// </remarks>
    private static string? UnreachableLocalEngine(string text, bool wsl)
    {
        // The shim's own constants, not a second copy of its wording: the message is written there
        // and matched here, and two literals that must agree are one rewording away from silently
        // losing the cure. Raised in the code round, 2026-09-03.
        const string opening = LocalAsk.UnreachableOpening;
        const string closing = LocalAsk.UnreachableClosing;
        var start = text.IndexOf(opening, StringComparison.OrdinalIgnoreCase);
        var end = text.IndexOf(closing, StringComparison.OrdinalIgnoreCase);
        if (start < 0 || end <= start)
        {
            return null;
        }

        var endpoint = text[(start + opening.Length)..end].Trim();

        return wsl
            ? $"nothing is listening at {endpoint} on THIS side: a WSL distro's own 127.0.0.1 is not the "
              + "Windows host's, and a Windows engine binds loopback only. Switch WSL to mirrored "
              + "networking ([wsl2] networkingMode=mirrored in %USERPROFILE%\\.wslconfig, then "
              + "`wsl --shutdown`), or start the engine with OLLAMA_HOST=0.0.0.0 and set this vendor's "
              + "endpoint to the Windows host."
            : $"nothing is listening at {endpoint} — start the local engine, or set this vendor's "
              + "endpoint to where it actually runs.";
    }

    /// <summary>Whether this kernel is WSL, asked once.</summary>
    private static readonly Lazy<bool> UnderWsl = new(() => NamesWsl(ProcVersion.Text));

    /// <summary>
    /// Whether a <c>/proc/version</c> banner is WSL's.
    /// </summary>
    /// <remarks>
    /// The distinction is not "am I on Linux", and getting that wrong was a finding on the plan: a
    /// native Linux box told to edit <c>%USERPROFILE%\.wslconfig</c> and run <c>wsl --shutdown</c>
    /// has been handed instructions for a machine it is not.
    /// </remarks>
    internal static bool NamesWsl(string procVersion) =>
        procVersion.Contains("microsoft", StringComparison.OrdinalIgnoreCase)
        || procVersion.Contains("WSL", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// A runtime this product knows is CLOSED, whatever its binary says when asked its version.
    /// </summary>
    /// <remarks>
    /// <c>gemini --version</c> exits 0: it prints a version without ever reaching Google, and the
    /// retirement only surfaces at sign-in. So the health probe — built on <c>--version</c> — was
    /// structurally incapable of seeing it, and reported "own auth, the CLI's own sign-in is used"
    /// for a vendor that could not sign in at all. Green health on a dead vendor is worse than no
    /// health at all: it is the reason a round was still being spent on it a day later.
    /// </remarks>
    /// <param name="linux">
    /// Kept for the callers that state their platform. NOTHING depends on it any more, and that is
    /// the fix: Antigravity had a blanket Linux door here, and a door in this method fires BEFORE
    /// the probe — so a machine with a working `agy` was told it had no CLI. This method answers one
    /// question only: is the runtime itself closed, whatever its binary says. Gemini is. A runtime
    /// whose CLI is merely absent is the probe's business, and <see cref="InstallCure"/> is what it
    /// says about it.
    /// </param>
    public static string? ForRuntime(string runtime, bool? linux = null) =>
        runtime?.Trim().ToLowerInvariant() switch
        {
            "gemini" => "RETIRED by Google for individual accounts: this CLI refuses before it reaches " +
                        "a model. Switch this vendor's runtime to 'antigravity'.",
            _ => null,
        };

    /// <summary>
    /// How to install a runtime whose CLI is not on this machine — the vendor's own published
    /// command, for this platform.
    /// </summary>
    /// <remarks>
    /// <para>"'agy' was not found on this machine" is a true sentence that leaves somebody searching
    /// a vendor's docs, which is the reason a reviewer never gets added. The command is one line and
    /// it is knowable here.</para>
    /// <para>Only official sources. Antigravity on Linux and macOS is Google's own script — verified
    /// 2026-09-01 to handle both, after this product had spent a day claiming no such thing existed.
    /// The snap package is a third-party repackaging and is deliberately not offered.</para>
    /// <para>What is NOT offered either: pointing a Linux server at a Windows <c>agy.exe</c> through
    /// WSL interop. It was measured — the process exits 1 after 60 seconds with "authentication
    /// timed out", because the Windows binary cannot reach a credential store from the Linux side.
    /// Advice that has been refuted is worse than none.</para>
    /// </remarks>
    public static string? InstallCure(string runtime, bool? linux = null) =>
        InstallCure(runtime, linux is { } given ? (given ? HostKind.Linux : HostKind.Windows) : HostKinds.Current);

    /// <summary>
    /// The same cure for a HOST named outright — the seam a test uses to ask for macOS's without being on one. Only Windows gets the
    /// PowerShell and uv forms; Linux, WSL and macOS get the vendor's shell script (Google's script handles Linux and macOS, verified
    /// 2026-09-01; Mistral's is its README's for both). The default used to be <c>OperatingSystem.IsLinux()</c>, which gave macOS the
    /// Windows commands.
    /// </summary>
    public static string? InstallCure(string runtime, HostKind host) =>
        (runtime?.Trim().ToLowerInvariant(), host != HostKind.Windows) switch
        {
            ("antigravity", true) =>
                "install Google's own CLI: curl -fsSL https://antigravity.google/cli/install.sh | bash",
            ("antigravity", false) =>
                "install Google's own CLI: irm https://antigravity.google/cli/install.ps1 | iex",
            ("codex", _) => "install it with: npm install -g @openai/codex",
            // Mistral's own instructions in the package README (mistral-vibe 2.26.1, D16): its script on Linux and macOS,
            // uv on Windows — and uv first where it is missing.
            ("vibe", true) => "install Mistral's own CLI: curl -LsSf https://mistral.ai/vibe/install.sh | bash",
            ("vibe", false) =>
                "install it with uv: uv tool install mistral-vibe (no uv yet: powershell -ExecutionPolicy ByPass -c \"irm https://astral.sh/uv/install.ps1 | iex\")",
            // Moonshot's own getting-started page (read 2026-10-14, E4.5): its script per OS — Linux, WSL and macOS all get the shell script
            // (the true arm is "any host but Windows", PR #823), Windows the PowerShell one — and on Windows Git first (Kimi runs its shell
            // through Git Bash) plus the ripgrep and fd a Kimi launch is refused without (KimiTools; neither Moonshot script installs them).
            // The panel's ⤓ runs the same winget ids (kimiWindowsInstall.test.ts).
            ("kimi", true) => "install Kimi Code's own CLI: curl -fsSL https://code.kimi.com/kimi-code/install.sh | bash",
            ("kimi", false) =>
                "install Kimi Code's own CLI (it needs Git for Windows, ripgrep and fd first: winget install --id Git.Git -e; "
                + $"{KimiTools.RipgrepInstall}; {KimiTools.FdInstall}): irm https://code.kimi.com/kimi-code/install.ps1 | iex",
            ("claude", _) => "install it with: npm install -g @anthropic-ai/claude-code",
            _ => null,
        };
}
