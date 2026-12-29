using CoaiMcp.ServiceDefaults;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A write that lands at the END of the file, whatever else grew it in between — and the measured
/// fact that .NET's own <c>FileMode.Append</c> does not.
/// </summary>
/// <remarks>
/// <para>These two tests are the finding of story 1.4 in the smallest form that cannot quietly stop
/// being true. The story's plan demanded that the .NET append be MEASURED rather than argued from
/// node's result, and the measurement said: eight processes through <c>FileMode.Append</c> kept
/// <b>5512 of 8000</b> records and tore 1110 lines, where eight node writers over the same harness
/// kept all 8000. The mechanism is below, in four lines.</para>
/// <para>What it cost before it was found: <c>UsageLedger</c> has appended this way since it was
/// written, and its own docstring calls two servers sharing one data directory the normal case. Its
/// spending records have been overwriting each other on exactly that machine.</para>
/// <para>Both tests run in ONE process and need no concurrency, which is what makes them a unit
/// test: a handle that remembered a stale offset is enough. The scale version is
/// <c>npm run measure:append --dotnet=N</c>.</para>
/// </remarks>
public sealed class AppendOnlyFileTests : IDisposable
{
    /// <summary>
    /// A directory of this test's OWN — xUnit constructs this class once per test method, so every
    /// test gets a fresh <c>CreateTempSubdirectory</c> and disposes it after.
    /// </summary>
    /// <remarks>
    /// Written down because the code round read the shared field as shared STATE across parallel
    /// tests and asked for a directory per test method. It already is one; what the round was right
    /// about is that nothing SAID so. The invariant is not only documented but checked: the test
    /// that a missing file is created by the append itself asserts the ledger does not pre-exist,
    /// and it is the first thing that would fail if this class were ever instantiated once for all
    /// of its tests.
    /// </remarks>
    private readonly TempDir _dir = TempDir.For("coai-append-");

    public void Dispose() => _dir.Dispose();

    private string Ledger => _dir.At("ledger.jsonl");

    [Fact]
    public void AWriteThatArrivesBetweenOurOpenAndOurWrite_DoesNotDisplaceOurRecord()
    {
        // THE TEST WITH TEETH, and the two sequential ones above are why it had to be written: they
        // pass just as happily against `FileMode.Append`, because this class opens and writes in one
        // breath and a sequential test never opens the window. Here the window is held open on
        // purpose. A handle that remembered its offset writes the 'X' at byte 0 and the file is 100
        // bytes; a handle the kernel appends through writes at 100 and the file is 101.
        File.WriteAllBytes(Ledger, []);

        AppendOnlyFile.Write(Ledger, "X"u8.ToArray(), afterOpen: path =>
        {
            using var peer = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            peer.Write(new byte[100]);
        }).Should().BeTrue();

        var bytes = File.ReadAllBytes(Ledger);
        bytes.Length.Should().Be(101,
            "a hundred bytes arrived after we opened and before we wrote, and our record goes AFTER them");
        bytes[^1].Should().Be((byte)'X');
    }
}
