using CoaiMcp.Tests;
using FluentAssertions;
using Xunit;

namespace CoaiBugs.Tests;

/// <summary>
/// Step 1 of the corpus schema is what <c>bugs-v0.1.0</c> shipped, byte for byte, and stays so.
/// </summary>
/// <remarks>
/// <para><b>Why a fixture from the released tree and not the constant itself.</b> A test whose
/// expectation is built from the current step 1 passes whatever was done to step 1 — that is the
/// hole. The fixture is the SQL <c>git show f7e5170b:src_bugs/src/Corpus.cs</c> evaluates its
/// <c>Schema</c> to, copied once into <c>fixtures/</c>, and it is what the file on the first host
/// already contains at <c>user_version = 0</c>. Editing the constant goes red here; editing the
/// fixture to match is a diff a reviewer sees under a name that says what it is.</para>
/// <para><b>Its teeth are proved by editing step 1</b> — a column appended, the first test red,
/// restored, green — which is the check the testing rule asks of every guard that was written after
/// the code it guards.</para>
/// <para>Line endings are normalised on both sides, because a raw string literal carries the
/// checkout's own — CRLF under <c>autocrlf</c>, LF on the CI runner — and that is not a schema
/// change. Nothing else is normalised: a changed column, comment or space is red.</para>
/// </remarks>
public sealed class TheSchemaIsFrozenTests : IDisposable
{
    private readonly string _dir =
        TempDir.For("coai-frozen-").Path;

    public TheSchemaIsFrozenTests() => Directory.CreateDirectory(_dir);

    /// <summary>Copied beside the runner by the test project; a walk up to the repository would not survive a relocated build.</summary>
    internal static readonly string FixturePath =
        Path.Combine(AppContext.BaseDirectory, "fixtures", "corpus-schema-step1-bugs-v0.1.0.sql");

    public void Dispose() => Scratch.Delete(_dir);
}
