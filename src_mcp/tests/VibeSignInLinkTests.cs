using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Vibe;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The maker of the ONE link an owned Vibe home may hold (DL2 of <c>research/PLAN_kimi_and_vibe_on_linux.md</c>; A1 spec §3.2; S-V3, S-V5,
/// S-V6, S-V14, S-V15): judged through a descriptor, names scanned, the buffer zeroed, the link made at a path that does not exist and read
/// back RAW — and a failure leaves NOTHING at the name and never a copy.
/// </summary>
/// <remarks>
/// The first half runs on every host over <see cref="SignInSteps"/> stand-ins (a dictionary for a filesystem), so a Windows machine that
/// cannot make a symbolic link proves the maker's decisions. The second half runs the REAL steps on a Linux file and skips elsewhere.
/// </remarks>
public sealed class VibeSignInLinkTests : IDisposable
{
    private const string Persons = "/home/p/.vibe/.env";

    private readonly TempDir _home = TempDir.For("vsl-");

    public void Dispose() => _home.Dispose();

    private string Link => Path.Combine(_home, ".env");

    private static VibeSignIn SignIn => new(Persons);

    private SignInLink Make(FakeSignInDisk disk) => VibeSignInLink.Make(SignIn, _home, disk.Steps);

    /// <summary>
    /// The A1 spec §3.2 step 2 said the right link on a second turn is `Linked` with nothing touched. It is not safe: the person's file can
    /// change between turns (a variable appended, chmod 666, replaced by a FIFO) and the second turn would run un-judged. The target is
    /// judged again on EVERY turn; the link is not remade.
    /// </summary>
    [Theory]
    [InlineData("content", "VIBE_MCP_SERVERS=[]\nMISTRAL_API_KEY=sk-test-canary\n", "line 1")]
    [InlineData("content", "MISTRAL_API_KEY=sk-test-canary\nVIBE_X=1\n", "line 2")]
    [InlineData("unreadable", "writable by group or others (mode 666)", "chmod 600")]
    [InlineData("unreadable", "not a regular file (a FIFO)", "Vibe itself can read a FIFO sign-in")]
    [InlineData("unreadable", "a symbolic link, never followed", "never chains links")]
    public void TheSameHomesSecondTurn_JudgesTheTargetAgain_AndRefusesWhatChangedUnderIt(string how, string what, string said)
    {
        var disk = new FakeSignInDisk();
        Make(disk).Should().BeOfType<SignInLink.Linked>();
        disk.Judged = how == "content" ? new FileReadResult.Content(System.Text.Encoding.UTF8.GetBytes(what)) : new FileReadResult.Unreadable(what);

        var second = Make(disk);

        second.Should().BeOfType<SignInLink.Refused>("a second turn ran on a sign-in nobody judged: the person's file changed between the turns").Which.Sentence.Should().Contain(said);
        disk.LinkCalls.Should().Be(1, "the link is not remade");
        disk.RemoveCalls.Should().Be(0, "and not removed: it is the person's file that changed, not coai's link");
    }

    /// <summary>S-V6 and S-V14, on every host: what the descriptor judge answers, the sentence carries with the cure that reason has.</summary>
    [Theory]
    [InlineData("writable by group or others (mode 620)", "chmod 600")]
    [InlineData("a symbolic link, never followed", "never chains links")]
    [InlineData("not a regular file (a FIFO)", "Vibe itself can read a FIFO sign-in")]
    [InlineData("not a regular file (a socket)", "check the file's owner and type")]
    [InlineData("owned by uid 1000, not uid 1001", "check the file's owner and type")]
    [InlineData("larger than 65536 bytes", "keep only `MISTRAL_API_KEY=…`")]
    public void ATargetThatIsNotAFileCoaiLinks_IsRefused_WithTheCureItsReasonHas(string reason, string cure)
    {
        var disk = new FakeSignInDisk { Judged = new FileReadResult.Unreadable(reason) };

        var made = Make(disk);

        made.Should().BeOfType<SignInLink.Refused>().Which.Sentence.Should().Contain(reason).And.Contain(cure).And.Contain(Persons);
        disk.LinkCalls.Should().Be(0);
    }

    // ------------------------------------------------------------------------ the real steps, on a Linux file

    private static void OnLinux() => Assert.SkipUnless(OperatingSystem.IsLinux(), "the real steps judge a Linux file through a descriptor: runs on the Linux legs");

    private string PersonsFile(string text, UnixFileMode mode = UnixFileMode.UserRead | UnixFileMode.UserWrite)
    {
        var path = Path.Combine(Directory.CreateDirectory(Path.Combine(_home, "person")).FullName, ".env");
        File.WriteAllText(path, text);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, mode);
        }

        return path;
    }

    private string OwnedHome() => Directory.CreateDirectory(Path.Combine(_home, "owned")).FullName;

    [Fact]
    public void RealSteps_MakeTheLinkAsTheFileItself_AndTheNextTurnFindsIt()
    {
        OnLinux();
        var persons = PersonsFile("MISTRAL_API_KEY=sk-test-canary\n");
        var signIn = new VibeSignIn(persons);
        var home = OwnedHome();

        VibeSignInLink.Make(signIn, home).Should().BeOfType<SignInLink.Linked>();

        new FileInfo(Path.Combine(home, ".env")).LinkTarget.Should().Be(persons, "the home's .env is a symlink to the person's file, by its absolute spelling");
        File.ReadAllText(persons).Should().Be("MISTRAL_API_KEY=sk-test-canary\n", "the person's file is untouched");
        VibeSignInLink.Make(signIn, home).Should().BeOfType<SignInLink.Linked>("the same home's second turn");
    }
}
