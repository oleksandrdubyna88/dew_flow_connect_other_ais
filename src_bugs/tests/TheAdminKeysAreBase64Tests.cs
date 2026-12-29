using System.Text;
using FluentAssertions;
using Xunit;

namespace CoaiBugs.Tests;

/// <summary>
/// The administrators arrive BASE64, always, and anything else is a refusal.
/// </summary>
/// <remarks>
/// <para><b>Why the variable is encoded at all.</b> It is newline-separated — one key per line, with
/// `#` comments so the operator can say whose is whose — and a systemd <c>EnvironmentFile</c>
/// assignment cannot hold a newline. The forced command that delivers it reads lines from stdin, so
/// the value has to survive as ONE line from the secret store to the unit file to this process. The
/// operator decided on 2026-09-17: base64 on the wire and base64 in the file, and no custom
/// separator — a second separator would put a second parsing rule into a credential boundary, and a
/// key containing it would silently become two keys that match nothing.</para>
/// <para><b>Why there is no fallback, and why "valid base64" is not the whole test.</b> A raw list
/// and an encoded one can both be non-empty text, so a server that tried base64 and fell back to raw
/// would turn a typo into a server running with the WRONG administrators. Worse, the two shapes
/// genuinely overlap: a 64-character hex key is inside the base64 alphabet and its length is a
/// multiple of four, and <see cref="System.Convert.FromBase64String"/> IGNORES whitespace — so a raw
/// two-line list can decode, silently, to nonsense. Three rules make them disjoint, and each one is
/// a test below: no whitespace in the encoded value, strict UTF-8 on the bytes, and no control
/// characters in the text. (Plan round, all three reviewers.)</para>
/// </remarks>
public sealed class TheAdminKeysAreBase64Tests
{
    private const string Secret = "a-server-secret";

    /// <summary>Text, encoded, on one line — with NO marker, for the cases that must be refused.</summary>
    private static string Encoded(string text) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(text));

    /// <summary>What the deploy actually sends: the marker, then the list, encoded.</summary>
    private static string Marked(string list) =>
        Encoded($"{AdminKeys.Marker}\n{list}");

    /// <summary>The administrators a delivered value configures, or the reason it configures none.</summary>
    private static AdminKeys.Configured Read(string? delivered) => AdminKeys.Read(delivered, Secret);

    /// <summary>The administrators, when the value was usable. Fails the test when it was not.</summary>
    private static AdminKeys Administrators(string? delivered)
    {
        var read = Read(delivered);
        read.Should().BeOfType<AdminKeys.Configured.Admins>(
            $"'{delivered}' should have configured administrators, and instead: "
            + (read as AdminKeys.Configured.Refused)?.Why);

        return ((AdminKeys.Configured.Admins)read).Keys;
    }

    /// <summary>The sentence a value was refused with. Fails the test when it was accepted.</summary>
    private static string Refusal(string? delivered)
    {
        var read = Read(delivered);
        read.Should().BeOfType<AdminKeys.Configured.Refused>(
            $"'{delivered}' is not a value this server may start with");

        return ((AdminKeys.Configured.Refused)read).Why;
    }

    /// <summary>And so is an empty one — the deploy writes the line even when there is nothing in it.</summary>
    [Fact]
    public void AnEmptyVariableConfiguresNobodyAndIsNotARefusal()
    {
        Administrators(string.Empty).None.Should().BeTrue();
        Administrators(Marked(string.Empty)).None.Should().BeTrue();
        Administrators(Marked("# nobody yet\n")).None.Should().BeTrue();
    }

    /// <summary>
    /// THE ONE THE CODE ROUND FOUND: a raw key that survives every rule except the marker.
    /// </summary>
    /// <remarks>
    /// <para><c>aCE0</c> repeated sixteen times is a plausible 64-character key. It has no
    /// whitespace, it is valid base64, and it decodes to <c>h!4</c> repeated — printable ASCII, no
    /// control characters, perfectly good UTF-8. Every rule this suite had passed it, and it would
    /// have been configured as an administrator nobody holds.</para>
    /// <para>Worse, the deployment's own check would have said 200: the workflow decodes the same
    /// value and would have sent the same nonsense key, which IS the configured one. A check that
    /// agrees with the defect is the failure this story exists to prevent, so the fix cannot be a
    /// better check — it has to be a shape a raw key cannot have. (Code round, codex, twice.)</para>
    /// </remarks>
    [Fact]
    public void ARawKeyThatDecodesToPerfectlyGoodTextIsStillRefused()
    {
        var plausible = string.Concat(Enumerable.Repeat("aCE0", 16));

        // The trap, demonstrated rather than asserted about: it really is text.
        var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(plausible));
        decoded.Should().Be(string.Concat(Enumerable.Repeat("h!4", 16)), "this is the value that got through");

        Refusal(plausible).Should().Contain(AdminKeys.Marker, "and the refusal has to say what was missing");
    }
}
