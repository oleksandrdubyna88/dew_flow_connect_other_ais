using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A mode this binary KNOWS never answers 64, whatever is wrong with the request.
/// </summary>
/// <remarks>
/// <para><b>64 is how the extension detects an OLD server.</b> `.agents/PROJECT.md` fixes both halves
/// of that rule: a mode the binary does not have must exit 64 so the caller can fall back, and a mode
/// it DOES have must never exit 64 — because a request fault wearing that code sends the caller down
/// the fallback and hides the fault behind a successful-looking answer. `--findings-many` answers an
/// unreadable keys file with <b>65 (EX_DATAERR)</b> for exactly this reason.</para>
/// <para><b>`--collect-bugs` shipped answering 64 for a refused model.</b> A model that may not be
/// shown un-anonymised findings is a request fault — the binary understood the mode perfectly and
/// declined the argument — so it is 65. Nothing reads that difference today, because the panel shows
/// the message on any non-zero exit; it would begin to matter the moment anything learns to fall back
/// on 64, and by then the wrong code would be the older half of a shipped pair.</para>
/// <para>A plan round on 2026-09-15 raised this rule against `--bugs-json`, where it did not apply —
/// that mode parses no request document. The rule was right and its target was wrong, and the place
/// it DID apply went unnoticed until the story-5 plan round quoted the paragraph again.</para>
/// <para><b>And `--close-consult` shipped its first draft answering 64 for missing arguments</b>,
/// which is the same defect with the fallback actually wired: the panel reads that code to decide
/// whether to tell a person their server is too old for the feature. A malformed request would have
/// sent somebody to update a server that was fine. Its own cases live with that mode's scenario
/// test, where the process is really run; this is where the RULE is written down.
/// (codex SecurityReliability, issue #309's code round.)</para>
/// <para><b>In the serial <c>fakecli-env</c> collection</b> because it sets <c>COAI_DATA_DIR</c>, a variable of the PROCESS: outside a collection it ran beside every other
/// class, changed what they read, and its restore (captured in a field initializer) could put back a value another class had set in the meantime
/// (C11 of <c>todo/PLAN_the_suite_is_deterministic_and_leaves_no_temp.md</c>).</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class ARequestFaultIsNotAnOldBinaryTests : IDisposable
{
    private readonly string _dir =
        Path.Combine(TempDir.Root, "coai-exit-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly string? _was = Environment.GetEnvironmentVariable("COAI_DATA_DIR");

    public ARequestFaultIsNotAnOldBinaryTests()
    {
        Directory.CreateDirectory(_dir);
        Environment.SetEnvironmentVariable("COAI_DATA_DIR", _dir);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("COAI_DATA_DIR", _was);
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
