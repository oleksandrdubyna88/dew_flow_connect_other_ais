using CoaiMcp;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// v2 removed three one-shot modes (<c>--cadence</c>, <c>--security-prompt-text</c>, <c>--check-security</c>). A mode this binary
/// no longer knows must answer what every unknown mode answers: <b>64</b>, "never heard of it" — the code an extension that still
/// launches it reads as "this server does not have that", never as a request fault (PROJECT.md, one-shot modes).
/// </summary>
[Collection("console-out")]
public sealed class TheRemovedOneShotModesAreUnknownTests
{
    public static TheoryData<string> Removed => new()
    {
        "--cadence",
        "--security-prompt-text",
        "--check-security",
    };
}
