using System.Security.Cryptography;
using System.Text;
using CoaiMcp.Core.Collecting;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The proof that decides whether a capture may be reviewed as a committed plan: git's blob id, recomputed from the text
/// the launcher handed back. The ids are git's own, measured on real blobs.
/// </summary>
public sealed class ACaptureIsProvedToBeTheBlobTests
{
    private const string PlanOid = "707279fd268816a6390d22d1db277a907635e45f";
    private const string BomOid = "da68b30f1b6e09152fb89ef7f458b8c88fa8ddd5";

    private const string Pointer =
        "version https://git-lfs.github.com/spec/v1\noid sha256:4d7a214614ab2935c943f9e0ff69d22eadbb8f32b1258daaa5e2ca24d17e2393\nsize 12345\n";

    [Fact]
    public void ACaptureMissingTheBlobsBom_IsProvedOverTheBom_AndSaysSo()
    {
        // The launcher's decoder drops a leading BOM (measured): 9 characters come back for a 12-byte blob.
        var verdict = BlobProof.Prove("bom text\n", BomOid, 12);

        var proved = verdict.Should().BeOfType<ProofVerdict.Proved>().Subject;
        proved.Text.Should().Be("bom text\n");
        proved.BomDropped.Should().BeTrue();
    }

    [Fact]
    public void AWholeMismatchWithoutReplacement_DiffersFromTheBlob()
    {
        var verdict = BlobProof.Prove("hello plan", PlanOid, 11);

        verdict.Should().BeOfType<ProofVerdict.Refused>().Which.Sentence
            .Should().Contain("differs from the blob").And.Contain("10 bytes").And.Contain("11 declared");
    }
}
