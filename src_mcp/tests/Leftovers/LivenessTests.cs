using System.Diagnostics;
using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests.Leftovers;

/// <summary>The process probe and the reads of the record's start and namespace (rule §3): the facts a
/// liveness verdict is built from. Every answer is three-valued — only "no such process" is dead — and
/// nothing here spawns a process on the helper's side.</summary>
public sealed partial class LivenessTests
{

    [GeneratedRegex(@"^pid:\[([0-9]+)\]\z")]
    private static partial Regex NamespaceInode();
}
