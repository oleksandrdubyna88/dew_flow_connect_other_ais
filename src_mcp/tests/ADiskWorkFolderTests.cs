using CoaiMcp.Core.Work;
using CoaiMcp.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary><c>DiskWorkFolder</c> (epoch 3 E1 s2 t3): the working tree as an <c>IWorkFolder</c> — names of folders, a file as text or as one of its three other answers, and a link never followed.</summary>
public sealed class ADiskWorkFolderTests : IDisposable
{
    private readonly TempDir _root = TempDir.For("coai-work-folder-");

    private DiskWorkFolder Folder => new(_root.At("feature"));

    private void Write(string relative, string text)
    {
        var path = Path.Combine(_root.At("feature"), relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    [Fact]
    public void ALinkToAFolderOrAFile_IsNotFollowed()
    {
        var outside = _root.At("outside");
        Directory.CreateDirectory(outside);
        File.WriteAllText(Path.Combine(outside, "secret.yaml"), "id: leaked\n");
        Directory.CreateDirectory(_root.At("feature"));
        Directory.CreateSymbolicLink(Path.Combine(_root.At("feature"), "epoch-9"), outside);
        File.CreateSymbolicLink(Path.Combine(_root.At("feature"), "linked.yaml"), Path.Combine(outside, "secret.yaml"));

        Folder.Folders(string.Empty).Should().BeEmpty("a link that is a folder is not a folder here");
        Folder.Read("linked.yaml", 100).Should().BeOfType<WorkFile.Missing>("a link that is a file is not a file here");
    }

    public void Dispose() => _root.Dispose();
}
