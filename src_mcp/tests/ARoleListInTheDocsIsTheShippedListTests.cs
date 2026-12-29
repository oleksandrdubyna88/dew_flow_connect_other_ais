using System.Text.RegularExpressions;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3 s8 t5 d1: the list of roles that <c>README.md</c> and <c>ARCHITECTURE.md</c> name after "Today:" and "Roles today:" is <see cref="RoleDescriptors.Shipped"/>, no more and no fewer. A role that ships and is not named in a doc, or a name in a doc that ships no role, is a red test.
/// </summary>
public sealed partial class ARoleListInTheDocsIsTheShippedListTests
{
    [GeneratedRegex("`([a-z]+)`")]
    private static partial Regex Quoted();
}
