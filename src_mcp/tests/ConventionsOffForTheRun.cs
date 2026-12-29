using System.Runtime.CompilerServices;

namespace CoaiMcp.Tests;

/// <summary>
/// No test reaches the network for the shared conventions: every round a test runs would otherwise clone the default
/// source. The tests of the copy itself give it a source of their own.
/// </summary>
internal static class ConventionsOffForTheRun
{
    [ModuleInitializer]
    internal static void Start()
    {
        // Always: a source set in the developer's own environment must not make the suite clone either.
        Environment.SetEnvironmentVariable("COAI_CONVENTIONS_SOURCE", "off");
    }
}
