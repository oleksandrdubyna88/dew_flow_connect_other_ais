using CoaiMcp.Server.Keys;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The start sync against THIS process's own environment (the second security judgement): the default unset of <see cref="KeyStartup"/> is the real one. In the serial collection of the tests that read or set <c>COAI_CLAUDE_KEY_*</c> in the process.
/// </summary>
[Collection("key-process-environment")]
public sealed class AKeyStartupEnvironmentTests
{
}
