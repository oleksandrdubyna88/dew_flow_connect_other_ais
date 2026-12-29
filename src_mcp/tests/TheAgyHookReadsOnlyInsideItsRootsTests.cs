using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The agy hook allows a file reader only on a file inside a folder the launch was given — and never one inside the coai
/// folder it runs from (research/PLAN_the_agy_hook_checks_the_path.md, story S1).
/// </summary>
/// <remarks>
/// <para>The fixture and its helpers are <see cref="AgyHookFixture"/>'s. The hook knows the coai folder (<c>W/home</c>) from where it runs
/// (<see cref="HookSite"/>); the payload's <c>cwd</c> is validated and names nothing (<see cref="TheAgyHookKnowsItsOwnFolderTests"/>).</para>
/// </remarks>
public sealed class TheAgyHookReadsOnlyInsideItsRootsTests : AgyHookFixture
{

    [Fact]
    public void B2_ASiblingWhoseNameStartsWithTheRootsName_IsDenied() => Denied(Call(At("job-10/secret.txt")));

    [Fact]
    public void B4_ALeafLink_ToAFileOutside_IsDenied()
    {
        Link("job-1/leak", Outside);

        Denied(Call(At("job-1/leak")));
    }

    [Fact]
    public void B7_ADotDotInsideALinkText_IsFoldedByTheDisk_NotByTheString()
    {
        Link("job-1/l3", At("outside/deeper"), folder: true);

        Denied(Call(Path.Combine(Job1, "l3", "..", "secret.txt")));
    }

    [Fact]
    public void B14_APathThatIsNotFullyQualified_IsDenied_WhateverTheProcessDirectoryIs()
    {
        var relative = new List<string> { "inside.txt", "job-1/inside.txt", "./inside.txt", "../job-1/inside.txt" };
        if (OperatingSystem.IsWindows())
        {
            relative.AddRange([@"\x", "C:x"]);
        }

        foreach (var path in relative)
        {
            Denied(Call(path), why: path);
        }
    }

    [Fact]
    public void B17_APayloadWithTheArgumentSpelledTwoWays_OrNotAsPath_IsDenied()
    {
        var two = Doc(Inside);
        Args(two)["path"] = Outside;
        Denied(two.ToJsonString(), why: "Path and path");

        var lower = Doc(null);
        Args(lower).Remove("Path");
        Args(lower)["path"] = Inside;
        Denied(lower.ToJsonString(), why: "path only");

        var upper = Doc(null);
        Args(upper).Remove("Path");
        Args(upper)["PATH"] = Inside;
        Denied(upper.ToJsonString(), why: "PATH only");
    }

    [Fact]
    public void B25_AReaderThatThrowsSomethingUnforeseen_IsADeny_NotAnException()
    {
        EntryReader reader = _ => throw new InvalidOperationException("nobody planned for this");

        Denied(Call(Inside), read: reader);
    }
}
