using CoaiMcp.Runners.Files;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The Windows rules of <see cref="PrivateFolder"/> (D7 of <c>research/PLAN_vibe_live_round_fixes.md</c>) as pure functions of a DACL:
/// what a private folder's DACL is, whether a given one is that, who could use a folder that is not, and every refusal sentence.
/// Nothing here needs Windows — the facts are plain values — so these run on Linux too, which is where SonarCloud measures them.
/// </summary>
public sealed class PrivateAclTests
{
    private static readonly Sid Me = new("S-1-5-21-1111-2222-3333-1001");
    private static readonly Sid Everyone = new("S-1-1-0");
    private static readonly Sid Users = new("S-1-5-32-545");

    private const int Read = 0x1200A9;
    private const int Modify = 0x1301BF;

    /// <summary>The names the real shell would resolve; anything else reads as its own text.</summary>
    private static string NameOf(Sid sid) => sid.Value switch
    {
        "S-1-1-0" => "Everyone",
        "S-1-5-18" => @"NT AUTHORITY\SYSTEM",
        "S-1-5-32-545" => @"BUILTIN\Users",
        "" => "unknown",
        _ => sid.Value,
    };

    private static AceFact Ace(Sid sid, int mask = PrivateAcl.FullControl, bool allow = true, bool inherited = false, AceInheritance inheritance = PrivateAcl.Inheriting) =>
        new(sid, allow, inherited, mask, inheritance);

    private static AclFacts Facts(Sid owner, bool isProtected, params AceFact[] aces) => new(owner, isProtected, true, aces);

    private static AclFacts Ours() => PrivateAcl.Wanted(Me);

    private static readonly Dictionary<string, AclFacts> NotOurs = new()
    {
        ["an extra Everyone entry"] = Facts(Sid.None, true, [.. Ours().Aces, Ace(Everyone, Read)]),
        ["only two of the three"] = Facts(Sid.None, true, Ace(Me), Ace(Sid.System)),
        ["not protected"] = Facts(Sid.None, false, [.. Ours().Aces]),
        ["an inherited entry"] = Facts(Sid.None, true, Ace(Me), Ace(Sid.System), Ace(Sid.Administrators, inherited: true)),
        ["a Deny entry in place of an Allow"] = Facts(Sid.None, true, Ace(Me), Ace(Sid.System), Ace(Sid.Administrators, allow: false)),
        ["a mask short of full control"] = Facts(Sid.None, true, Ace(Me), Ace(Sid.System), Ace(Sid.Administrators, Modify)),
        ["an entry that does not reach the files"] = Facts(Sid.None, true, Ace(Me), Ace(Sid.System), Ace(Sid.Administrators, inheritance: AceInheritance.ContainerInherit)),
        ["an inherit-only entry"] = Facts(Sid.None, true, Ace(Me), Ace(Sid.System), Ace(Sid.Administrators, inheritance: PrivateAcl.Inheriting | AceInheritance.InheritOnly)),
        ["the person twice, Administrators never"] = Facts(Sid.None, true, Ace(Me), Ace(Sid.System), Ace(Me)),
        ["another person in place of the person"] = Facts(Sid.None, true, Ace(new Sid("S-1-5-21-9-9-9-1002")), Ace(Sid.System), Ace(Sid.Administrators)),
    };

    public static TheoryData<string> NotExactlyOurs() => [.. NotOurs.Keys];

    [Theory]
    [MemberData(nameof(NotExactlyOurs))]
    public void ADaclThatIsNotExactlyTheThree_IsNotOurs(string why)
    {
        PrivateAcl.IsExactlyOurs(NotOurs[why], Me).Should().BeFalse(why);
    }
}
