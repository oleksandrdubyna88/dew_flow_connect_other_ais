using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using FluentAssertions;
using FluentAssertions.Execution;
using Xunit;

namespace CoaiMcp.Tests.Leftovers;

/// <summary>The owner token (rule §1) and the owner record (rule §3): who a name and a claim belong to, in one
/// grammar every implementation of the contract reads — the conventions' Node helper and shell janitor included,
/// which is what the mounted vectors prove.</summary>
public sealed partial class OwnerTests
{

    private static string Other => OwnerFixtures.Other;

    private static Func<string, string?> Env(string name, string? value) => key => key == name ? value : null;

    [GeneratedRegex(@"^pid:\[([0-9]+)\]\z")]
    private static partial Regex NamespaceInode();
}
