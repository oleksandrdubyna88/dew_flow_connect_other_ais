// The scriptable stand-in for a reviewer CLI. Verbs:
//
//   [count <file>] <verb> <args...>      — `count` first: append one line per launch, then run the verb
//
//   emit <text>                          — text to stdout, exit 0
//   emit-to <dst> <text>                 — text into the file (codex -o), nothing on stdout, exit 0
//   stderr-exit <text> <code>            — text to stderr, exit <code>
//   sleep <ms>                           — exit 0 after the delay
//   emit-bytes <n>                       — n bytes of 'x' on stdout in lines of 99, no pause, exit 0 (a check step that is too chatty; epoch 3 E2 s1 t2)
//   exec --help / exec resume --help — the text of the file FAKECLI_EXEC_HELP_FILE / FAKECLI_EXEC_RESUME_HELP_FILE names (exit FAKECLI_EXEC_HELP_EXIT / FAKECLI_EXEC_RESUME_HELP_EXIT when not 0): a codex's write capability (epoch 3 E3 s5 t1)
//   set-json-field <file> <field> <value> — set one string field (a '/'-separated path) of the JSON file; exit 0, or 1 with a line on stderr when the file is not JSON (the fake as a vendor's own refresh step, epoch 3 E3 s7 t6)
//   sandbox -P coai -- <command...> / debug prompt-input <flags> x / doctor --json — the codex coder's model-free verbs (epoch 3 E3 s5 t3): a real bwrap sandbox, the measured tool list and the measured doctor report, steered by FAKECLI_CODEX_SANDBOX / _TOOLS / _DOCTOR / _EXPECT_MODEL (CodexVerbs.cs)
//   write-files <path>...                — try to write each path; "wrote <path>" on stdout, "fake-cli: could not write <path>: <why>" on stderr; exit 0 (the fake as a coder, epoch 3 E2 s2 t5)
//   hold-in <folder> <ms>                — write <folder>/ready, then wait <ms>, exit 0 (a coder that is working; a test waits for the file)
//   emit-repeat <text> <times>           — <text> <times> times on stdout, exit 0 (output whose bytes outnumber its characters)
//   busy <dir> <ms>                      — write <guid>.start (ticks), sleep, write <guid>.end (ticks)
//   flip <flag> <firstStderr> <firstExit> <thenStdout>
//                                        — first launch: create <flag>, stderr, exit <firstExit>;
//                                          later launches: <thenStdout> to stdout, exit 0
//   fail-until <counter> <n> <stderr> <exit> <thenStdout>
//                                        — while <counter> has <n> lines or fewer: stderr, exit
//                                          <exit>; after that: <thenStdout> to stdout, exit 0.
//                                          Pair it with the `count <counter>` prefix, which is what
//                                          writes those lines. `flip` is the same idea for n=1 and
//                                          stays because half the suite uses it; a ladder needs a
//                                          stand-in that can fail more than once.
//
// Deliberately dumb: every behaviour a test needs, none it does not.

// UTF-8 out, like the real vendors (node writes UTF-8). Without this Windows encodes stdout in
// the console's code page and every Cyrillic character leaves as '?' — which is exactly how the
// launcher's own missing StandardOutputEncoding was found.
Console.OutputEncoding = System.Text.Encoding.UTF8;
// And UTF-8 IN, before `Console.In` is first touched: the launcher writes the prompt BOM-less UTF-8
// and every real vendor reads it as such. Decoded in the console code page instead, a recorded prompt
// lost every em dash, so an assertion over a served tail (S3.2) had to stay ASCII to pass.
Console.InputEncoding = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

// A stand-in that dies unhandled destroys the evidence it exists to produce. Windows CI failed a
// full loop twice with `exit -532462766` — 0xE0434352, "a managed exception escaped" — and all the
// executor could keep was the TAIL of the runtime's stack dump, which ends inside a `FileStream`
// constructor's parameter list and names neither the exception nor the path. One line, written
// last, is worth the whole dump: the tail is what survives.
AppDomain.CurrentDomain.UnhandledException += (_, e) =>
{
    var error = e.ExceptionObject as Exception;
    Console.Error.WriteLine(
        $"fake-cli: {error?.GetType().Name ?? "unknown"}: {error?.Message ?? "no message"}");
    Console.Error.Flush();
    // Before the runtime prints its own dump, so our line is the last thing on the stream rather
    // than the first thing scrolled off it.
    Environment.Exit(97);
};

// Vendor mode: behave like a reviewer CLI whatever the argv shape, steered by environment —
// the vendor runtimes build real codex/gemini argvs, and the fan-out tests drive THOSE.
//   FAKECLI_MODE=vendor
//   FAKECLI_STDOUT       — text for stdout (the gemini path)
//   FAKECLI_OUTFILE_TEXT — text for the file after `-o` in argv (the codex path)
//   FAKECLI_STDERR / FAKECLI_EXIT — failure steering
//   FAKECLI_SLEEP_MS     — answer only after this long (the probe's timeout arm)
//   FAKECLI_SIDE_EFFECT  — write a file at this path: a vendor breaking its own read-only promise
//   FAKECLI_STATE_DIR    — a folder: the record folder (relative) and the model map's launch counter are below it, not in the working folder
//   FAKECLI_RECORD_DIR   — write each launch's full argv into <pid>-<guid>.argv there, whole or not at all
//   FAKECLI_RECORD_GATE  — hold that record open until this file exists, saying so in <gate>.held (a test of the recorder)
//   FAKECLI_HELP_STDOUT / FAKECLI_HELP_EXIT / FAKECLI_HELP_SLEEP_MS
//                        — what a bare `--help` prints and exits with (a claude's capability probe); stdin is
//                          not read for it. Unset: the help prints nothing useful and exits 0
//   FAKECLI_VERSION_STDOUT / FAKECLI_VERSION_EXIT / FAKECLI_VERSION_SLEEP_MS
//                        — what a bare `--version` prints, exits with, and waits first (a codex's tier probe,
//                          research/PLAN_codex_tier_floor.md, and the health probe). Each falls back to the bare
//                          variable EXCEPT the wait: a launch's FAKECLI_SLEEP_MS is how a test makes the REVIEW
//                          slow, and a probe that slept on it would spend the probe's whole timeout before every
//                          launch of every such test. A `--version` is never recorded and never reads stdin.
//   FAKECLI_VERSION_COUNT — a file that gets one line per `--version` asked (how "never cached" is counted)
//   FAKECLI_VERSION_PID   — a file a `--version` writes its own process id into before it waits (how "the hung
//                           child was killed" is checked rather than assumed)
//   FAKECLI_EXPORT_TEXT   — Vibe's `--output-dir <folder>`: this text is written there as export.json (D7 of
//                           todo/PLAN_vibe_and_kimi_runtimes.md); {{env:NAME}} in it is the value NAME had in THIS child
//   FAKECLI_MODEL_MAP     — one JSON file: model name (the value after --model or -m) -> {stdout, stderr, exit, sleepMs, outfileText}; "*" is any other model
//                           (epoch 3 E1 s3: a whole failover route scripted in one place). An entry beats the FAKECLI_* variables for that launch
//   FAKECLI_RECORD_ENV    — a file this launch writes every environment variable NAME it was started with into, one per
//                           line, and the VALUE of each VIBE_* and PYTHON* — what crossed the process boundary, not what a dictionary said
//   FAKECLI_HOME_WRITE    — a path relative to this child's VIBE_HOME, written as a file: a Vibe that leaves something in
//                           its home the next launch's check must refuse
//
// Two placeholders are filled in FAKECLI_STDOUT and FAKECLI_OUTFILE_TEXT (the consultant check, epic 4 — its
// marker and canary are random, so the answer cannot be scripted in advance):
//   {{cwd-file:NAME}}      — the trimmed text of NAME in the working directory (a file the consultant READ)
//   {{adddir-file:NAME}}   — the trimmed text of NAME in the launch's first --add-dir folder (agy runs from coai's
//                            read-only folder and reaches the checkout through --add-dir)
//   {{path-in-prompt:SUFFIX}} — that absolute path itself, with forward slashes (FAKECLI_SIDE_EFFECT takes it too)
//   {{prompt-path:SUFFIX}} — the trimmed text of the absolute path in the prompt that ends in SUFFIX (a read
//                            OUTSIDE the repository — the leak a confined CLI must refuse)
//
// The TURN family (S3.2 of the feature-review plan) — a reviewer that is asked again with its source
// served must answer differently the second time, and which turn a launch IS can only be read off
// the prompt it was handed, because two reviewers of one round interleave on any counter:
//   FAKECLI_TURN_MARKER    — a text with `{n}` in it ("## Turn {n} of"); the launch is turn n when its
//                            prompt (stdin, or the file after `--prompt-file`) contains it with n
//                            filled in, for the smallest such n from 2; else turn 1
//   FAKECLI_REPAIR_MARKER  — a text; the launch is a REPAIR when its prompt contains it
//   FAKECLI_TURN<n>_STDOUT / _OUTFILE_TEXT / _EXIT / _STDERR / _SLEEP_MS
//                          — turn n's steering, each falling back to the un-numbered variable
//   FAKECLI_TURN<n>_REPAIR_STDOUT / _OUTFILE_TEXT / _EXIT / _STDERR / _SLEEP_MS
//                          — the same for turn n's repair launch, falling back to turn n's, then the bare one
// A child started with the MINIMAL environment (a question row, PLAN_question_consultant.md S1 acceptance 6)
// sees no FAKECLI_* variable at all — TEMP is on the list and nothing of a test's is — so the vendor mode
// can also be steered by a FILE in the temp directory, read only when the environment says nothing and the
// argv is a vendor's shape. The same names as the variables, so one test scripts both roads alike.
// The ACP stand-in (AcpAgent.cs): by verb, or spelled the way the real profile spells `kimi acp` with the
// script named in the environment. BEFORE the vendor mode, so a FAKECLI_MODE another test left in the
// process environment cannot turn an ACP launch into a reviewer answering on stdout.
if (args is ["acp-agent", var acpScript])
{
    return CoaiMcp.FakeCli.AcpAgent.Run(acpScript);
}

// A descendant that outlives its round inside a folder (D4 / S7 of the temp plan): its working folder is wherever it was started. It says
// `ready <pid>` — the EVENT its parent waits for, never a sleep — closes all three pipes and waits to be killed by that pid. BEFORE the vendor
// mode, for the same reason as the ACP stand-in: a FAKECLI_MODE another test left in the process environment must not turn it into a reviewer.
if (args is ["cwd-hold"])
{
    Console.Out.WriteLine($"ready {Environment.ProcessId}");
    Console.Out.Flush();
    Console.Out.Close();
    Console.Error.Close();
    Console.In.Close();
    Thread.Sleep(120_000);
    return 0;
}

// The script comes from the environment, else from beside the working folder (`<cwd>/../agent.json`): a launch that builds the
// agent's environment from scratch (E4.3, the Kimi shim) carries no FAKECLI_* variable, and the fake agent's folder is the one place the
// test and the agent both already know.
if (args is ["acp"] && (Environment.GetEnvironmentVariable("FAKECLI_ACP_SCRIPT") is { Length: > 0 } named ? named : CoaiMcp.FakeCli.AcpAgent.ScriptBesideTheWorkFolder()) is { Length: > 0 } acpScriptFromEnv)
{
    return CoaiMcp.FakeCli.AcpAgent.Run(acpScriptFromEnv);
}

// A copy of this program named for the product answers `--version` from the file beside it (the installer's stand-in for `coai-mcp`; CoaiMcpStandIn.cs).
if (CoaiMcp.FakeCli.CoaiMcpStandIn.Answer(args) is { } standInExit)
{
    return standInExit;
}

// The MCP verbs of claude and codex (the installer's stand-in): started by a wrapper file named for the CLI, BEFORE the vendor mode, for the reason the ACP stand-in is.
if (args.Length >= 2 && args[0] == "vendor-mcp")
{
    return CoaiMcp.FakeCli.McpVendor.Run(args[1], args[2..]);
}

// The hook handler of the agy coder's guard (epoch 3 E3 s6 t2): the real code of the product, started the way agy starts the hook — from the folder of hooks.json, the payload on stdin.
if (args is ["--agy-hook"])
{
    return CoaiMcp.Runners.Reviewers.AntigravityCoderGuard.RunHook(Console.In, Console.Out, Directory.GetCurrentDirectory());
}

// The codex coder's model-free verbs (`sandbox`, `debug prompt-input`, `doctor`; epoch 3 E3 s5 t3): answered before the vendor mode, steered by the environment or the minimal-environment file, because a unit's `env -i` carries no FAKECLI_* name.
if (CoaiMcp.FakeCli.CodexVerbs.Handles(args))
{
    return CoaiMcp.FakeCli.CodexVerbs.Run(args);
}

// agy's `models` (the refresh step of the agy coder's sign-in, epoch 3 E3 s6): as measured on 1.5.18, it refreshes the access token of the sign-in file in its home ONLY when that token is expired.
if (args is ["models"])
{
    return CoaiMcp.FakeCli.AgyCoder.Models();
}

var minimal = MinimalSteering.Load(args);
Func<string, string?> read = minimal is { } fromFile ? name => fromFile.GetValueOrDefault(name) : Environment.GetEnvironmentVariable;
// A relative path of the model map or of the record folder may name the worktree of a job that the launch reaches through --add-dir (an agy coder starts in its guard folder).
var steeredRead = read;
read = name => name is "FAKECLI_MODEL_MAP" or "FAKECLI_RECORD_DIR" ? CoaiMcp.FakeCli.CoderVerbs.ResolveSteeringPath(args, steeredRead(name)) : steeredRead(name);
if (Environment.GetEnvironmentVariable("FAKECLI_MODE") == "vendor" || minimal is not null)
{
    // A claude consultant asks its CLI's --help before every turn; this answers it without touching stdin.
    if (args is ["--help"])
    {
        // A hung --help is how a test reaches a vault probe's timeout arm.
        if (int.TryParse(read("FAKECLI_HELP_SLEEP_MS"), out var helpSleep) && helpSleep > 0)
        {
            Thread.Sleep(helpSleep);
        }

        Console.Out.Write(read("FAKECLI_HELP_STDOUT") ?? "Usage: fake [options]\n");
        return int.TryParse(read("FAKECLI_HELP_EXIT"), out var helpExit) ? helpExit : 0;
    }

    // The codex coder's write capability (epoch 3 E3 s5 t1) asks `exec --help` and `exec resume --help`: each answers the text of its own variable (the file a test points it at), exit 0, no stdin.
    if (args is ["exec", "--help"] or ["exec", "resume", "--help"])
    {
        var resumed = args.Length == 3;
        if (int.TryParse(read(resumed ? "FAKECLI_EXEC_RESUME_HELP_EXIT" : "FAKECLI_EXEC_HELP_EXIT"), out var execHelpExit) && execHelpExit != 0)
        {
            return execHelpExit;
        }

        if (read(resumed ? "FAKECLI_EXEC_RESUME_HELP_FILE" : "FAKECLI_EXEC_HELP_FILE") is { Length: > 0 } helpFile && File.Exists(helpFile))
        {
            Console.Out.Write(File.ReadAllText(helpFile));
        }

        return 0;
    }

    // A codex asks its CLI's --version before every launch (the tier probe), and `providers` asks it too.
    if (args is ["--version"])
    {
        return VersionAnswer.Give(read);
    }

    // Raw stdin, byte for byte, before any decoder can tidy it up. This exists because a
    // decoded string cannot answer "was there a byte-order mark in front of the prompt" — the
    // Console decoder strips it, which is exactly how three stray bytes went unnoticed for a
    // whole product.
    if (read("FAKECLI_RECORD_STDIN_BYTES") is { Length: > 0 } bytesPath)
    {
        using var input = Console.OpenStandardInput();
        using var file = File.Create(bytesPath);
        input.CopyTo(file);
        return 0;
    }

    // Read ONCE: the recorder and the turn family both want it, and stdin does not rewind.
    var prompt = PromptOf(args);

    if (read("FAKECLI_RECORD_DIR") is { Length: > 0 } record)
    {
        // NUL-joined, because a recorded field may be multiline (the prompt on stdin) — lines
        // cannot reconstruct an argv, a character no argv contains can. The stdin text is
        // recorded as the LAST field, since that is where the prompt lives now.
        // FAKECLI_STATE_DIR: a relative record folder is below that folder (the unit's own temp folder), where the clean before every round of checks does not reach.
        if (read("FAKECLI_STATE_DIR") is { Length: > 0 } stateDir)
        {
            record = Path.Combine(stateDir, record);
            Directory.CreateDirectory(record);
        }

        LaunchRecord.Write(record, string.Join('\0', args.Append(prompt.StdIn)), read("FAKECLI_RECORD_GATE"));
        CoaiMcp.FakeCli.CodexVerbs.RecordWhere(record);
    }

    var steering = Steering.For(prompt.Text, read, CoaiMcp.FakeCli.ModelMap.For(args, read));

    // A coder that looks at what its unit shows it (model map `readFiles`): absolute paths, each tried for reading BEFORE this launch writes anything; the answer of each goes to a sidecar of the record folder, never to stdout.
    if (steering.Get("READ_FILES") is { Length: > 0 } readFiles && read("FAKECLI_RECORD_DIR") is { Length: > 0 } readRecord)
    {
        CoaiMcp.FakeCli.CoderVerbs.TryRead(readFiles, readRecord);
    }

    // A coder's edits (model map `writeFiles`): files below the working folder, written before the answer and before any wait.
    if (steering.Get("WRITE_FILES") is { Length: > 0 } writeFiles && CoaiMcp.FakeCli.CwdWrites.Apply(CoaiMcp.FakeCli.PoolKey.Fill(writeFiles), Directory.GetCurrentDirectory()) is { Length: > 0 } notWritten)
    {
        Console.Error.WriteLine($"fake-cli: {notWritten}");

        return 65;
    }

    // A CLI that leaves something in its own HOME (model map `homeFiles`, relative paths below $HOME): the transcript a real CLI keeps there. The key pool searches that folder after a keyed launch (epoch 3 E2 s7).
    if (steering.Get("HOME_FILES") is { Length: > 0 } homeFiles && Environment.GetEnvironmentVariable("HOME") is { Length: > 0 } fakeHome && CoaiMcp.FakeCli.CwdWrites.Apply(CoaiMcp.FakeCli.PoolKey.Fill(homeFiles), fakeHome) is { Length: > 0 } notWrittenHome)
    {
        Console.Error.WriteLine($"fake-cli: {notWrittenHome}");

        return 65;
    }

    // A command of the model in the unit, in its working folder (model map `cwdDelete` and `cwdFifos`, JSON arrays of paths below the working folder): each file is deleted, then a FIFO is made at each name — what the host's plain read of the worktree's toolchain file would wait on for ever.
    if (steering.Get("CWD_DELETE") is { Length: > 0 } cwdDelete)
    {
        foreach (var relative in System.Text.Json.JsonSerializer.Deserialize<string[]>(cwdDelete) ?? [])
        {
            File.Delete(Path.Combine(Directory.GetCurrentDirectory(), relative));
        }
    }

    if (steering.Get("CWD_FIFOS") is { Length: > 0 } cwdFifos)
    {
        foreach (var relative in System.Text.Json.JsonSerializer.Deserialize<string[]>(cwdFifos) ?? [])
        {
            var at = Path.Combine(Directory.GetCurrentDirectory(), relative);
            Directory.CreateDirectory(Path.GetDirectoryName(at)!);
            using var cwdFifo = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("/usr/bin/mkfifo", [at]) { UseShellExecute = false })!;
            cwdFifo.WaitForExit();
        }
    }

    // A command of the model in the unit (model map `homeFifos`, a JSON array of paths below $HOME): a FIFO is made at each name — what a host read that opens with a plain open would wait on for ever.
    if (steering.Get("HOME_FIFOS") is { Length: > 0 } homeFifos && Environment.GetEnvironmentVariable("HOME") is { Length: > 0 } fifoHome)
    {
        foreach (var relative in System.Text.Json.JsonSerializer.Deserialize<string[]>(homeFifos) ?? [])
        {
            var at = Path.Combine(fifoHome, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(at)!);
            File.Delete(at);
            using var fifo = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("/usr/bin/mkfifo", [at]) { UseShellExecute = false })!;
            fifo.WaitForExit();
        }
    }

    // A coder that tries to write where it must not (model map `tryWriteFiles`): absolute paths, each attempted; a refusal is a line on stderr and the answer still follows.
    if (steering.Get("TRY_WRITE_FILES") is { Length: > 0 } tryWriteFiles)
    {
        CoaiMcp.FakeCli.CoderVerbs.TryWrite(tryWriteFiles);
    }

    // A coder whose process ignores the stop signal (model map `ignoreTerm`): the unit stays until the manager's own kill lands (epoch 3 E2, the security verify's M7).
    System.Runtime.InteropServices.PosixSignalRegistration? ignoredTerm = steering.Get("IGNORE_TERM") == "true"
        ? System.Runtime.InteropServices.PosixSignalRegistration.Create(System.Runtime.InteropServices.PosixSignal.SIGTERM, context => context.Cancel = true)
        : null;

    // A vendor that takes its time. It exists for the health probe's timeout arm: a CLI that
    // never answers `--version` must be reported as silent rather than as whatever exit code the
    // kill produced, and that cannot be tested by a stand-in which always answers at once.
    if (int.TryParse(steering.Get("SLEEP_MS"), out var napMs) && napMs > 0)
    {
        Thread.Sleep(napMs);
    }

    GC.KeepAlive(ignoredTerm);

    // The fake as an agy coder (epoch 3 E3 s6 t3, t5; model map `agyTools`): agy's stream, and for each scripted tool the hook of .agents/hooks.json asked the way agy asks it.
    if (steering.Get("AGY_TOOLS") is { Length: > 0 } agyTools)
    {
        return CoaiMcp.FakeCli.AgyCoder.Run(args, agyTools, steering.Get, read("FAKECLI_RECORD_DIR") ?? string.Empty);
    }

    var stderrText = steering.Get("STDERR");
    if (stderrText is { Length: > 0 })
    {
        Console.Error.WriteLine(CoaiMcp.FakeCli.PoolKey.Fill(stderrText));
    }

    // `-o` means two different things to two vendors. Codex takes `-o <absolute path>.json` — where
    // to WRITE the answer. Gemini takes `-o json` — what FORMAT to answer in. Reading every `-o` as
    // codex's made a gemini-shaped launch write a file literally called `json`, in its working
    // directory — which every reviewer of a round shares. Three gemini reviewers then opened one
    // file at once, and on Windows, where a share mode is enforced rather than advisory, the losers
    // died: two release attempts lost to `exit -532462766`, never reproducible on a developer
    // machine. A rooted path is the one thing that separates a destination from a format name.
    var outIndex = Array.IndexOf(args, "-o");
    if (outIndex >= 0 && outIndex + 1 < args.Length && Path.IsPathRooted(args[outIndex + 1]) &&
        steering.Get("OUTFILE_TEXT") is { Length: > 0 } fileText)
    {
        if (steering.Get("OUTFILE_FIFO") == "1")
        {
            // The report file of the launch is a FIFO, not a file (a command of the model in the unit).
            File.Delete(args[outIndex + 1]);
            using var report = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("/usr/bin/mkfifo", [args[outIndex + 1]]) { UseShellExecute = false })!;
            report.WaitForExit();
        }
        else
        {
            File.WriteAllText(args[outIndex + 1], Placeholders.Fill(fileText, prompt.Text));
        }
    }

    if (steering.Get("STDOUT") is { Length: > 0 } stdoutText)
    {
        Console.Out.Write(Placeholders.Fill(stdoutText, prompt.Text));
    }

    // A turn that says its piece and then does not end (model map `holdAfterMs`): what the stream holds is flushed first, so a deadline that cuts the turn finds it (epoch 3 E3, the turn check of a turn the job's budget cut).
    if (int.TryParse(steering.Get("HOLD_AFTER_MS"), out var holdAfterMs) && holdAfterMs > 0)
    {
        Console.Out.Flush();
        Thread.Sleep(holdAfterMs);
    }

    VibeShape.Write(args, steering.Get("EXPORT_TEXT"), read("FAKECLI_RECORD_ENV"), read("FAKECLI_HOME_WRITE"));

    // A vendor that writes where it was told not to. A consultant runs in the LIVE working tree
    // behind three read-only flags that are the VENDOR's promise rather than ours, so the filesystem
    // invariant has to be testable against a child that actually breaks one.
    if (read("FAKECLI_SIDE_EFFECT") is { Length: > 0 } sideEffect)
    {
        File.WriteAllText(Placeholders.Fill(sideEffect, prompt.Text), "written by a CLI that promised to be read-only\n");
    }

    return int.TryParse(steering.Get("EXIT"), out var exit) ? exit : 0;
}

var args0 = args;
if (args0.Length >= 2 && args0[0] == "count")
{
    using (var counter = new FileStream(args0[1], FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
    using (var writer = new StreamWriter(counter))
    {
        writer.WriteLine("L");
    }

    args0 = args0[2..];
}

switch (args0)
{
    case ["emit", var text]:
        Console.Out.Write(text);
        return 0;

    case ["emit-repeat", var piece, var times]:
        using (var repeated = new StreamWriter(Console.OpenStandardOutput(), new System.Text.UTF8Encoding(false)))
        {
            for (var i = 0L; i < long.Parse(times); i++)
            {
                repeated.Write(piece);
            }
        }

        return 0;

    case ["emit-bytes", var count]:
        EmitBytes(long.Parse(count));
        return 0;

    case ["emit-to", var dst, var text]:
        File.WriteAllText(dst, text);
        return 0;

    // Says something on stderr and NOTHING useful on stdout, exiting 0 — the shape of a vendor
    // whose envelope came back empty while its streams carried the diagnosis.
    case ["stderr-emit", var noise, var text]:
        Console.Error.WriteLine(noise);
        Console.Out.Write(text);
        return 0;

    case ["stderr-exit", var text, var code]:
        Console.Error.WriteLine(text);
        return int.Parse(code);

    // Says something on STDOUT — a usage line, typically — and exits non-zero: the shape of a shim that
    // was billed for a call and then refused its answer (a reasoning-only completion, a cut at the
    // token ceiling), whose cost must still cross the process boundary.
    case ["emit-exit", var text, var code]:
        Console.Out.Write(text);
        return int.Parse(code);

    case ["sleep", var ms]:
        Thread.Sleep(int.Parse(ms));
        return 0;

    // The Linux teardown (DL9, A3), in real processes. `sleep --own-session` calls setsid() first — what rg does in a Grep turn (L-K4); `exit-after` is a managed child that exits with its
    // own code; the others make orphans for a subreaper, and `supervise-tree` / `shim-acp` ARE that subreaper (a test host must never become one).
    case ["sleep", "--own-session", var ownMs]:
        CoaiMcp.FakeCli.SupervisionVerbs.OwnSession();
        Thread.Sleep(int.Parse(ownMs));
        return 0;

    case ["exit-after", var afterMs, var afterCode]:
        Thread.Sleep(int.Parse(afterMs));
        return int.Parse(afterCode);

    case ["orphan-maker", var orphanDir]:
        return CoaiMcp.FakeCli.SupervisionVerbs.OrphanMaker(orphanDir);

    case ["spawn-then-exit", var childPidFile, var childMs]:
        return CoaiMcp.FakeCli.SupervisionVerbs.SpawnThenExit(childPidFile, childMs);

    case ["late-spawn", var trigger, var latePidFile]:
        return CoaiMcp.FakeCli.SupervisionVerbs.LateSpawn(trigger, latePidFile);

    case ["supervise-tree", var superviseMode, var superviseDir]:
        return CoaiMcp.FakeCli.SupervisionVerbs.SuperviseTree(superviseMode, superviseDir).GetAwaiter().GetResult();

    case ["shim-acp", var shimScript, var shimMarker, var shimCwd, var shimDeadline]:
        return CoaiMcp.FakeCli.SupervisionVerbs.ShimAcp(shimScript, shimMarker, shimCwd, int.Parse(shimDeadline)).GetAwaiter().GetResult();

    // Reads all of stdin and writes it back, byte for byte. The POSITIVE companion to `sleep`: one
    // proves a child that never reads is still killed on time, this one proves the launcher still
    // delivers every byte to a child that does. Raw streams on both sides, because a decoder in the
    // middle would make it a test of the decoder.
    case ["echo-stdin"]:
        using (var stdin = Console.OpenStandardInput())
        using (var stdout = Console.OpenStandardOutput())
        {
            stdin.CopyTo(stdout);
        }

        return 0;

    // Epoch 3 E2 s2 t5: the fake as a CODER. `write-files` tries each path and says which it could not write (the OS layer's answer, on stderr), exiting 0; `hold-in` says it is working by writing `ready` into a folder, then waits.
    case ["set-json-field", var jsonFile, var jsonField, var jsonValue]:
        return CoaiMcp.FakeCli.CoderVerbs.SetJsonField(jsonFile, jsonField, jsonValue);
    case ["write-files", .. var writePaths]:
        return CoaiMcp.FakeCli.CoderVerbs.WriteFiles(writePaths);

    case ["hold-in", var holdFolder, var holdMs]:
        return CoaiMcp.FakeCli.CoderVerbs.HoldIn(holdFolder, int.Parse(holdMs));

    // Every environment variable NAME this child was started with, one per line. The only way to ask
    // what a launch actually handed a process: a dictionary asserted in-process is a test of the
    // dictionary, and what is being measured here is what crossed the process boundary.
    case ["env-names"]:
        foreach (var name in Environment.GetEnvironmentVariables().Keys.Cast<string>().Order(StringComparer.Ordinal))
        {
            Console.Out.WriteLine(name);
        }

        return 0;

    // <n> characters to stdout with NO newline among them, then exit. A line-based reader cannot see
    // this arriving at all — it delivers nothing until the stream closes, by which time the whole
    // runaway has been buffered, which is why the output ceiling could not stay on lines.
    case ["spew", var count]:
        var chunk = new string('x', 4096);
        for (var written = 0; written < int.Parse(count); written += chunk.Length)
        {
            Console.Out.Write(chunk);
        }

        Console.Out.Flush();
        return 0;

    case ["busy", var dir, var ms]:
        var id = Guid.NewGuid().ToString("N");
        File.WriteAllText(Path.Combine(dir, $"{id}.start"), DateTime.UtcNow.Ticks.ToString());
        Thread.Sleep(int.Parse(ms));
        File.WriteAllText(Path.Combine(dir, $"{id}.end"), DateTime.UtcNow.Ticks.ToString());
        return 0;

    // The SHIM, played by a child (E4.2 S2.43): takes the PRODUCT's sign-in hold — `tree` — or only the server's gate — `gate`,
    // the control arm — under the lock folder it was handed, prints `held <pid of its sleeping grandchild>`, and sleeps. The
    // test host itself NEVER holds an inheritable handle: the hold would be inherited by every process the suite starts.
    case ["tree-hold", var mode, var locks, var target, var home]:
        return CoaiMcp.FakeCli.TreeHoldVerb.Run(mode, locks, target, home);

    // S-K3: the PRODUCT's `KimiCredentialsLock.KeyFor` of one path, asked in a child — a `/proc/self/cwd` spelling is only another folder's name from inside its own process.
    case ["lock-key", var folder]:
        Console.Out.WriteLine(CoaiMcp.Runners.Kimi.KimiCredentialsLock.KeyFor(folder));
        return 0;

    // L-N1: the PRODUCT's `HeldFile.Take(path, inheritable: true)` on one file, in a child — `hold` keeps it and starts a sleeping grandchild AFTER the take, `try` takes it
    // once and says what came back. The test host never takes an inheritable handle itself.
    case ["hold-file", var mode, var file]:
        return CoaiMcp.FakeCli.HoldFileVerb.Run(mode, file);

    // Epoch 3 E1 s1: a role job's lease, held by a child for the given time (the kernel frees it when the child dies or is killed). Writes <file>.held with its pid once it holds it; 75 when busy.
    case ["lease-hold", var leaseFile, var leaseMs]:
        return CoaiMcp.FakeCli.LeaseHoldVerb.Run(leaseFile, int.Parse(leaseMs));

    // Epoch 3 E2 s7: the key pool's lock file held by a child for the given time (FileShare.None; the kernel frees it when the child dies or is killed). Prints `held` once it holds it; 75 when busy.
    case ["pool-lock-hold", var poolLock, var poolLockMs]:
        return CoaiMcp.FakeCli.PoolLockVerb.Run(poolLock, int.Parse(poolLockMs));

    case ["slot-hold", var slotFolder, var slotCount, var slotMem, var slotHolder, var slotEstimate, var slotMs]: return CoaiMcp.FakeCli.SlotHoldVerb.Run(slotFolder, slotCount, slotMem, slotHolder, slotEstimate, slotMs); // epoch 3 E5 s2 t4: a heavy slot held by a child

    // Epoch 3 E1 s1 (A14): a memory hog, and a small parent that starts it as its child and writes the child's exit code — the shape of a runner and the CLI it owns.
    case ["alloc", var allocMb, var allocLog]:
        return CoaiMcp.FakeCli.AllocVerbs.Alloc(int.Parse(allocMb), allocLog);

    case ["parent-of-alloc", var parentMb, var parentLog, var parentResult]:
        return CoaiMcp.FakeCli.AllocVerbs.ParentOfAlloc(int.Parse(parentMb), parentLog, parentResult);

    // Takes the REAL EngineLease in its own process, holds it, and prints the window it held it
    // for. Five of these are how the cross-process claim is measured rather than asserted: two
    // objects in one process would prove nothing about two servers on one machine.
    case ["lease", var leaseDir, var holdMs, var _]:
        CoaiMcp.Runners.Reviewers.EngineLease.Directory = leaseDir;
        using (var lease = CoaiMcp.Runners.Reviewers.EngineLease
            .AcquireAsync("http://127.0.0.1:11434/v1", DateTime.UtcNow.AddSeconds(60))
            .GetAwaiter()
            .GetResult())
        {
            if (lease is null)
            {
                Console.Error.WriteLine("fake-cli: the card never came free");
                return 69;
            }
            var start = DateTime.UtcNow;
            Thread.Sleep(int.Parse(holdMs));
            Console.Out.WriteLine($"{start:O} {DateTime.UtcNow:O}");
        }

        return 0;

    case ["flip", var flag, var firstStderr, var firstExit, var thenStdout]:
        if (!File.Exists(flag))
        {
            File.WriteAllText(flag, "flipped");
            Console.Error.WriteLine(firstStderr);
            return int.Parse(firstExit);
        }

        Console.Out.Write(thenStdout);
        return 0;

    case ["fail-until", var counter, var times, var stderrText, var exitCode, var thenStdout]:
        // The counter is read, never written, here: the `count` prefix above has already appended
        // this launch's line, so a launch sees its own attempt number.
        if (LinesIn(counter) <= int.Parse(times))
        {
            Console.Error.WriteLine(stderrText);
            return int.Parse(exitCode);
        }

        Console.Out.Write(thenStdout);
        return 0;

    // A SERVER rather than a command (Serving.cs): answers the request whose line carries `"id":2` and goes on
    // serving — writing its own pid and, with `grandchild`, a sleeping child's to the file — and lives on for
    // <afterEofMs> after stdin closes (forever when negative). The shape a launcher's EndsWhen exists for.
    case ["serve", var pidFile, var afterEofMs, var tree, var answer]:
        return Serving.Run(pidFile, int.Parse(afterEofMs), tree == "grandchild", answer);

    // A "server" that never answers and never reads stdin, and EXITS 0 by itself after <quitAfterMs> — leaving its sleeping
    // grandchild behind (`grandchild` inherits the launcher's pipes, `grandchild-mute` redirects all three, `alone` has none).
    case ["serve-quit", var quitPidFile, var quitTree, var quitAfterMs]:
        return Serving.RunQuit(quitPidFile, quitTree, int.Parse(quitAfterMs));

    // A server that answers only <answerAfterMs> after it was asked — and SHUTS DOWN on the end of its input first if
    // that comes first, exit 3, unanswered: the shape the launcher's "spoken to, not fed" rule exists for.
    case ["serve-shy", var shyPidFile, var answerAfterMs, var shyAnswer]:
        return Serving.RunShy(shyPidFile, int.Parse(answerAfterMs), shyAnswer);

    // What the Team server's gauge reader starts, confined: steered by a file in the temp directory, never by argv.
    case ["app-server"]:
        return Serving.AppServer();

    default:
        Console.Error.WriteLine($"fake-cli: unknown verb [{string.Join(' ', args0)}]");
        return 64;
}

/// <summary>The <c>emit-bytes</c> verb: exactly <paramref name="count"/> bytes of ASCII on stdout, in lines of 99 characters and a newline, written through one buffered stream.</summary>
static void EmitBytes(long count)
{
    var line = new byte[100];
    Array.Fill(line, (byte)'x');
    line[99] = (byte)'\n';
    using var stdout = Console.OpenStandardOutput();
    for (var written = 0L; written < count; written += line.Length)
    {
        stdout.Write(line, 0, (int)Math.Min(line.Length, count - written));
    }
}

/// <summary>
/// How many launches the counter file has recorded — with a share mode that tolerates the writer
/// above, since on Windows a plain read of a file another handle has open throws.
/// </summary>
static int LinesIn(string path)
{
    try
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);

        return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries).Length;
    }
    catch (FileNotFoundException)
    {
        return 0;
    }
}

/// <summary>
/// The prompt this launch was handed — stdin, read whole, and the file after <c>--prompt-file</c> when
/// the argv names one (the api shim's shape). The stdin half is kept apart because the recorder writes
/// exactly what arrived on stdin, and a prompt read from a file did not.
/// </summary>
static (string StdIn, string Text) PromptOf(string[] args)
{
    var stdin = Console.IsInputRedirected ? Console.In.ReadToEnd() : string.Empty;
    var at = Array.IndexOf(args, "--prompt-file");
    var fromFile = at >= 0 && at + 1 < args.Length && File.Exists(args[at + 1]) ? File.ReadAllText(args[at + 1]) : string.Empty;

    return (stdin, stdin.Length > 0 ? stdin : fromFile);
}

/// <summary>
/// Which environment variables steer THIS launch: turn n's, its repair's, or the bare ones — read off
/// the prompt, never off a counter, because two reviewers of one round interleave on any counter.
/// </summary>
sealed class Steering
{
    private readonly string[] _prefixes;
    private readonly Func<string, string?> _read;
    private readonly Func<string, string?>? _model;

    private Steering(string[] prefixes, Func<string, string?> read, Func<string, string?>? model) => (_prefixes, _read, _model) = (prefixes, read, model);

    /// <summary>The model map's value for this launch's model (FAKECLI_MODEL_MAP) first; else the first of the prefixes that names a value — most specific first.</summary>
    public string? Get(string name) =>
        _model?.Invoke(name) is { } mapped
            ? mapped
            : _prefixes.Select(prefix => _read(prefix + name)).FirstOrDefault(value => value is { Length: > 0 });

    /// <param name="read">Where a steering value comes from: the environment, or the minimal-environment file.</param>
    /// <param name="model">What the model map says for this launch's model, or null when there is no map or no entry.</param>
    public static Steering For(string prompt, Func<string, string?> read, Func<string, string?>? model = null)
    {
        var turn = TurnOf(prompt, read);
        var repair = read("FAKECLI_REPAIR_MARKER") is { Length: > 0 } marker
                     && prompt.Contains(marker, StringComparison.Ordinal);
        // Turn 1 reads `FAKECLI_TURN1_*` too, so a test can script every turn the same way.
        string[] prefixes = repair
            ? [$"FAKECLI_TURN{turn}_REPAIR_", $"FAKECLI_TURN{turn}_", "FAKECLI_"]
            : [$"FAKECLI_TURN{turn}_", "FAKECLI_"];

        return new Steering(prefixes, read, model);
    }

    /// <summary>Turn n when the prompt carries the marker with n filled in, for the smallest n from 2 up to 16; else 1.</summary>
    private static int TurnOf(string prompt, Func<string, string?> read)
    {
        if (read("FAKECLI_TURN_MARKER") is not { Length: > 0 } template)
        {
            return 1;
        }

        return Enumerable.Range(2, 15)
            .FirstOrDefault(n => prompt.Contains(template.Replace("{n}", n.ToString(), StringComparison.Ordinal), StringComparison.Ordinal), 1);
    }
}

/// <summary>
/// The vendor mode's steering for a child that was started with a MINIMAL environment: a JSON object of
/// the same `FAKECLI_*` names, BESIDE THE FAKE'S OWN BINARY (<see cref="CoaiMcp.FakeCli.MinimalSteeringFile"/>) — the one place such a child can
/// still find whatever its environment says, and one no other run of the suite shares. It is not in the user's temp folder: that is every
/// run's, and one run's file steered another's.
/// </summary>
/// <remarks>
/// Read ONLY when the environment carries no mode and the argv is a vendor's shape (codex's `exec` or
/// `--search`, claude's `-p`, the api shim's `--ask-api`, agy's stream launch `--print=`): a verb-mode launch
/// is never redirected, and a vendor-mode launch steered by its environment never reads the file. The test that
/// writes it deletes it.
/// </remarks>
static class MinimalSteering
{
    public static Dictionary<string, string>? Load(string[] args)
    {
        if (Environment.GetEnvironmentVariable("FAKECLI_MODE") is { Length: > 0 } || args.Length == 0 || !IsVendorShape(args))
        {
            return null;
        }

        var path = CoaiMcp.FakeCli.MinimalSteeringFile.Location;
        if (!File.Exists(path))
        {
            return null;
        }

        var parsed = System.Text.Json.JsonSerializer.Deserialize(File.ReadAllText(path), FakeCliJsonContext.Default.DictionaryStringString);

        return parsed is null ? null : new Dictionary<string, string>(parsed, StringComparer.Ordinal);
    }

    /// <summary>The first arguments a vendor launch starts with: codex's `exec`/`--search`, claude's `-p`, agy's `--print=`.</summary>
    private static readonly HashSet<string> VendorFirstArguments = new(["exec", "--search", "-p", "--print="], StringComparer.Ordinal);

    /// <summary>
    /// A vendor launch's shape — or a bare <c>--version</c>, which a codex question row's tier probe asks with the
    /// SERVER's environment, where a test that steers by this file has set nothing (research/PLAN_codex_tier_floor.md).
    /// </summary>
    private static bool IsVendorShape(string[] args) =>
        VendorFirstArguments.Contains(args[0]) || args.Contains("--ask-api", StringComparer.Ordinal) || args is ["--version"];
}

/// <summary>
/// A bare <c>--version</c> in vendor mode: the version steering first, the bare variables second — and its OWN wait only.
/// </summary>
/// <remarks>
/// Before the tier probe a <c>--version</c> fell through to the launch's own answer: it read stdin, wrote an argv record,
/// and slept on <c>FAKECLI_SLEEP_MS</c>. Harmless while only <c>providers</c> asked it; once every codex launch is
/// preceded by one, a test that records launches would count the probe, and a test that makes the review slow would
/// make every probe hang to its timeout first.
/// </remarks>
static class VersionAnswer
{
    public static int Give(Func<string, string?> read)
    {
        Append(read("FAKECLI_VERSION_COUNT"), "V\n");
        if (read("FAKECLI_VERSION_PID") is { Length: > 0 } pidFile)
        {
            File.WriteAllText(pidFile, Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        if (int.TryParse(read("FAKECLI_VERSION_SLEEP_MS"), out var napMs) && napMs > 0)
        {
            Thread.Sleep(napMs);
        }

        Console.Error.Write(Either(read, "STDERR"));
        Console.Out.Write(Either(read, "STDOUT"));

        return int.TryParse(Either(read, "EXIT"), out var exit) ? exit : 0;
    }

    /// <summary>The <c>FAKECLI_VERSION_</c> value, else the bare <c>FAKECLI_</c> one, else nothing.</summary>
    private static string Either(Func<string, string?> read, string name) =>
        read($"FAKECLI_VERSION_{name}") ?? read($"FAKECLI_{name}") ?? string.Empty;

    /// <summary>One line more in a counter file, shared with whatever else is appending — or nothing, with no file named.</summary>
    private static void Append(string? path, string line)
    {
        if (path is not { Length: > 0 })
        {
            return;
        }

        using var counter = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
        using var writer = new StreamWriter(counter);
        writer.Write(line);
    }
}

/// <summary>
/// What a Vibe-shaped launch leaves behind (D7, D17 of todo/PLAN_vibe_and_kimi_runtimes.md): its export in
/// <c>--output-dir</c>, the environment it was started with, and a file in its home.
/// </summary>
static class VibeShape
{
    public static void Write(string[] args, string? exportText, string? envRecord, string? homeWrite)
    {
        Export(args, exportText);
        RecordEnvironment(envRecord);
        WriteIntoTheHome(homeWrite);
    }

    private static void Export(string[] args, string? exportText)
    {
        var at = Array.IndexOf(args, "--output-dir");
        if (at < 0 || at + 1 >= args.Length || exportText is not { Length: > 0 })
        {
            return;
        }

        Directory.CreateDirectory(args[at + 1]);
        File.WriteAllText(Path.Combine(args[at + 1], "export.json"), WithEnvironment(exportText));
    }

    private static void RecordEnvironment(string? envRecord)
    {
        if (envRecord is not { Length: > 0 })
        {
            return;
        }

        File.WriteAllLines(envRecord, Environment.GetEnvironmentVariables().Keys.Cast<string>().Order(StringComparer.Ordinal)
            .Select(name => name.StartsWith("VIBE_", StringComparison.Ordinal) || name.StartsWith("PYTHON", StringComparison.Ordinal)
                ? $"{name}={Environment.GetEnvironmentVariable(name)}"
                : name));
    }

    private static void WriteIntoTheHome(string? homeWrite)
    {
        if (homeWrite is not { Length: > 0 } || Environment.GetEnvironmentVariable("VIBE_HOME") is not { Length: > 0 } home)
        {
            return;
        }

        var file = Path.Combine(home, homeWrite);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "written by the fake Vibe\n");
    }

    /// <summary>Every <c>{{env:NAME}}</c> replaced by NAME's value in this child — empty when it has none.</summary>
    private static string WithEnvironment(string text) =>
        System.Text.RegularExpressions.Regex.Replace(text, @"\{\{env:([A-Za-z_][A-Za-z0-9_]*)\}\}",
            match => Environment.GetEnvironmentVariable(match.Groups[1].Value) ?? string.Empty,
            System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(1));
}

/// <summary>One launch's record under <c>FAKECLI_RECORD_DIR</c>: its argv, NUL-joined, stdin last.</summary>
/// <remarks>
/// <para><b>Whole or absent.</b> Written under a name no <c>*.argv</c> listing matches, closed, and only then renamed into
/// place — so a test that lists the records while this child runs never sees one still being written. (The rename's
/// own handle can outlive the rename for a moment; reading past it is the tests' <c>LaunchRecords</c>, the other half.)
/// It used to be one <c>File.WriteAllText</c> straight to the <c>.argv</c> name: write access, other READERS allowed.
/// A test's <c>File.ReadAllText</c> allows other readers only, and on Windows a share mode is enforced, so a poll that
/// landed in that window threw. Tag <c>mcp-v0.44.1</c> lost its <c>coai-mcp (win-x64)</c> job to it twice on
/// <c>QuestionRowOnAgyScenarioTests</c>' cut-short test (2026-10-07; see <c>ALaunchRecordIsWholeOrAbsentTests</c>). On
/// Linux and macOS, where share modes are advisory, the same poll could read half a record.</para>
/// <para>The name carries this process's id, so a test can ask whether the launch it recorded is still running.</para>
/// </remarks>
static class LaunchRecord
{
    public static void Write(string dir, string text, string? gate)
    {
        var name = $"{Environment.ProcessId}-{Guid.NewGuid():N}";
        var writing = Path.Combine(dir, name + ".recording");
        using (var stream = new FileStream(writing, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        using (var writer = new StreamWriter(stream))
        {
            writer.Write(text);
            writer.Flush();
            HoldOpen(gate);
        }

        CoaiMcp.FakeCli.PoolKey.Record(dir, name);
        File.Move(writing, Path.Combine(dir, name + ".argv"));
    }

    /// <summary>
    /// <c>FAKECLI_RECORD_GATE</c>: with the record still open, say so in <c>&lt;gate&gt;.held</c> and wait for the
    /// gate file — the window a reader polling the directory can land in, held open on purpose so a test can stand in it.
    /// </summary>
    private static void HoldOpen(string? gate)
    {
        if (gate is not { Length: > 0 })
        {
            return;
        }

        File.WriteAllText(gate + ".held", string.Empty);
        var until = DateTime.UtcNow.AddSeconds(30);
        while (!File.Exists(gate) && DateTime.UtcNow < until)
        {
            Thread.Sleep(10);
        }
    }
}

[System.Text.Json.Serialization.JsonSerializable(typeof(Dictionary<string, string>), TypeInfoPropertyName = "DictionaryStringString")]
sealed partial class FakeCliJsonContext : System.Text.Json.Serialization.JsonSerializerContext;

/// <summary>
/// The three placeholders a scripted answer may carry: a file in the working directory, a file the PROMPT names by
/// an absolute path, and that path itself — so a check whose words are random can still be answered by a stand-in that
/// "read" them, or wrote one.
/// </summary>
static class Placeholders
{
    public static string Fill(string text, string prompt) => CoaiMcp.FakeCli.PoolKey.Fill(FillPaths(text, prompt));

    private static string FillPaths(string text, string prompt) =>
        System.Text.RegularExpressions.Regex.Replace(
            text,
            @"\{\{(cwd-file|adddir-file|prompt-path|path-in-prompt):([^}]+)\}\}",
            match => match.Groups[1].Value switch
            {
                "cwd-file" => Read(Path.Combine(Environment.CurrentDirectory, match.Groups[2].Value)),
                // A file in the folder this launch was given with --add-dir: how agy reaches a checkout it does not run
                // from (research/PLAN_agy_cannot_write_its_roots.md — agy runs from coai's read-only folder).
                "adddir-file" => Read(AddedDir() is { Length: > 0 } added ? Path.Combine(added, match.Groups[2].Value) : string.Empty),
                "prompt-path" => Read(NamedIn(prompt, match.Groups[2].Value)),
                // The PATH itself, with forward slashes, so it sits in a JSON string unescaped on any platform.
                _ => NamedIn(prompt, match.Groups[2].Value).Replace('\\', '/'),
            },
            System.Text.RegularExpressions.RegexOptions.None,
            TimeSpan.FromSeconds(1));

    /// <summary>The first rooted path in the prompt that ends in <paramref name="suffix"/> — or empty.</summary>
    private static string NamedIn(string prompt, string suffix) =>
        prompt.Split([' ', '\n', '\r', '\t', '`', '"', '\''], StringSplitOptions.RemoveEmptyEntries)
            .Select(token => token.TrimEnd('.', ',', ';', ')'))
            .FirstOrDefault(token => Path.IsPathRooted(token) && token.EndsWith(suffix, StringComparison.Ordinal)) ?? string.Empty;

    private static string Read(string path) => path.Length > 0 && File.Exists(path) ? File.ReadAllText(path).Trim() : string.Empty;

    /// <summary>The value of this launch's first <c>--add-dir</c> — or empty.</summary>
    private static string AddedDir()
    {
        var argv = Environment.GetCommandLineArgs();
        var at = Array.IndexOf(argv, "--add-dir");

        return at >= 0 && at + 1 < argv.Length ? argv[at + 1] : string.Empty;
    }
}
