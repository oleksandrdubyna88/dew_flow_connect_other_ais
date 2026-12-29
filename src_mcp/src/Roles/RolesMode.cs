using CoaiMcp.Server;

namespace CoaiMcp.Roles;

/// <summary>
/// <c>coai-mcp --roles [--format json]</c> — the roles answer as ONE object on stdout, then exit 0 (v2 E3.S7 t1): the <c>roles</c> tool's answer, coai's own settings for its jobs.
/// </summary>
/// <remarks>
/// <para><b><c>--format claude-hook</c> is retired (owner, 2026-12-29, issue #1163).</b> It was the SessionStart hook that told Claude which models to hand work to. It is still ACCEPTED, with exit 0 and NOTHING on stdout,
/// because a settings.json that still holds the old hook calls it at every session start: an error there would show a hook failure, and any stdout would be added to Claude's context. The installer removes that hook
/// (<see cref="Install.ClaudeHook"/> is a retired target).</para>
/// <para><b>A reader, and it never makes the data directory.</b> It reads the settings file of the data directory when there is one (under the environment, which wins) and writes nothing —
/// not even the adoption of a root settings file that <see cref="SettingsFile.Layer(string, Func{string, string?}, Action{string})"/> does. <c>Program.WriterModes</c> does not hold it.</para>
/// <para><b>Exit codes.</b> 0 with the object (or, for the retired hook format, with nothing); <b>65</b> for an unknown format or argument — never 64, which is "never heard of this mode" and how a caller takes an old binary.
/// The sentence of an error goes to stderr, nothing to stdout.</para>
/// </remarks>
internal static class RolesMode
{
    internal const string Usage = "--roles takes only [--format json]";

    internal static int Run(string[] args, Func<string, string?> env, TextWriter output, Action<string> note)
    {
        var format = "json";
        for (var index = 0; index < args.Length; index++)
        {
            if (args[index] == "--format" && index + 1 < args.Length && args[index + 1] is "json" or "claude-hook")
            {
                format = args[++index];
            }
            else
            {
                note(Usage);

                return 65; // EX_DATAERR — this binary HAS the mode and is refusing the request
            }
        }

        if (format == "claude-hook")
        {
            return 0; // the retired hook: says nothing, fails nothing
        }

        var result = RolesAnswer.Compute(Layered(env), string.Empty, string.Empty, claudeHook: false);
        foreach (var problem in result.Unrecognised)
        {
            note(problem.Sentence);
        }

        output.WriteLine(RolesAnswer.Json(result));

        return 0;
    }

    /// <summary>The environment over the data directory's settings file, read and never written; a missing or unreadable file is no settings.</summary>
    internal static Func<string, string?> Layered(Func<string, string?> env)
    {
        var file = SettingsFile.Read(Path.Combine(SettingsFile.DataDirFrom(env).Path, SettingsFile.Name));

        return name => env(name) is { Length: > 0 } fromEnv ? fromEnv : file.GetValueOrDefault(name);
    }
}
