using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2, the retention of what a coder job leaves beside its record (<see cref="CoderJobFolders"/>): the mounts at the end of the work, the job's own folder with its record's retention — and nothing that is not a coder job's folder by name.
/// </summary>
public sealed class ACoderJobFoldersTests : IDisposable
{
    private const string Job = "r20261125223442-ad0c362a";

    private const string Other = "r20261125223442-bbbbbbbb";

    private readonly TempDir _jobs = TempDir.For("coai-coder-jobs-");

    private readonly List<string> _failures = [];

    public void Dispose() => _jobs.Dispose();

    private string Folder(string name) => Path.Combine(_jobs.Path, name);

    private string Make(string name, string file = "marker.txt")
    {
        var folder = Folder(name);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, file), "x\n");

        return folder;
    }

    private Func<string, string?> Settings => name => name == CoderOsLayer.JobsVariable ? _jobs.Path : null;

    [Fact]
    public void ALinkInsideAJobFolder_IsRemovedByItsOwnName_AndItsTargetIsNeverRead()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "a symbolic link needs a privilege on Windows");
        using var elsewhere = TempDir.For("coai-elsewhere-");
        File.WriteAllText(Path.Combine(elsewhere.Path, "precious.txt"), "keep\n");
        var home = Path.Combine(Make(Job), "coder", "claude", "home");
        Directory.CreateDirectory(home);
        Directory.CreateSymbolicLink(Path.Combine(home, "to-a-folder"), elsewhere.Path);
        Directory.CreateSymbolicLink(Path.Combine(home, "to-proc"), "/proc");
        var read = new List<string>();
        GitScratch.Reading = read.Add;
        try
        {
            CoderJobFolders.RemoveOf(Settings, Job, _failures.AsFailureSink()).Should().BeTrue(string.Join("; ", _failures));
        }
        finally
        {
            GitScratch.Reading = null;
        }

        Directory.Exists(Folder(Job)).Should().BeFalse("a link made by a check, to /proc or to anywhere, does not stop the job folder's removal");
        read.Should().BeEmpty("the target of a link in a job folder is not listed, before or after: it may be /proc or a dropped share");
        File.ReadAllText(Path.Combine(elsewhere.Path, "precious.txt")).Should().Be("keep\n");
    }

    [Fact]
    public void ARetainedCoderJob_TakesItsFolderAndItsMountsWithIt_AndNothingElseUnderTheCoderJobsFolder()
    {
        Make(Job);
        Make(Job + ".mounts");
        Make(Other);
        Make(Other + ".mounts");
        Make("notes-of-the-person");

        CoderJobFolders.RemoveOf(Settings, Job, _failures.AsFailureSink());

        Directory.Exists(Folder(Job)).Should().BeFalse();
        Directory.Exists(Folder(Job + ".mounts")).Should().BeFalse();
        Directory.Exists(Folder(Other)).Should().BeTrue();
        Directory.Exists(Folder(Other + ".mounts")).Should().BeTrue();
        Directory.Exists(Folder("notes-of-the-person")).Should().BeTrue();
        _failures.Should().BeEmpty();
    }

    [Theory]
    [InlineData("..")]
    [InlineData("../x")]
    [InlineData("")]
    [InlineData("A B")]
    public void AnIdThatIsNoJobId_RemovesNothing(string id)
    {
        Make(Job);
        var parent = Path.GetDirectoryName(_jobs.Path)!;

        CoderJobFolders.RemoveOf(Settings, id, _failures.AsFailureSink());

        Directory.Exists(Folder(Job)).Should().BeTrue();
        Directory.Exists(parent).Should().BeTrue();
        Directory.Exists(_jobs.Path).Should().BeTrue();
    }
}

internal static class FailureSink
{
    /// <summary>An <see cref="Action{T}"/> that writes the failure's message into <paramref name="list"/>.</summary>
    public static Action<Exception> AsFailureSink(this List<string> list) => e => list.Add(e.Message);
}
