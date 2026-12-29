using System.Text;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E4 s5 t2 (F1): the format commit is <c>style: format (coai)</c>, made by coai through the one commit road after the turn's commit; it holds only files the formatter was given; no change means no commit; a second run on that commit changes nothing; nothing else moves HEAD.
/// </summary>
[Collection("fakecli-env")]
public sealed class AFormatCommitTests
{
    private static string Toolchain() =>
        new StringBuilder("version: 1\nprojects:\n  - path: \".\"\n    adapter: node\n    format:\n      - \"/bin/sh\"\n      - \"-c\"\n      - \"sed -i 's/BAD/GOOD/g' \\\"$@\\\"\"\n      - \"fmt\"\n      - \"{file}\"\n")
            .Append("    build:\n      - \"/bin/sh\"\n      - \"-c\"\n      - \"echo built\"\n    test:\n      - \"/bin/sh\"\n      - \"-c\"\n      - \"if grep -rq 'state: red' src 2>/dev/null; then echo FAILED the state is red; exit 1; fi; echo tested\"\n").ToString();
}
