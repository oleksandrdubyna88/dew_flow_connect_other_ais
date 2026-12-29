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
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("COAI_CONVENTIONS_SOURCE")))
        {
            Environment.SetEnvironmentVariable("COAI_CONVENTIONS_SOURCE", "off");
        }
    }
}
