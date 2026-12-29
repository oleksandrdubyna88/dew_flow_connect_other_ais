using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// One place in <c>coai-mcp</c> builds and starts a child process: <c>ProcessLauncher</c>. The executable resolution
/// (npm shims), the UTF-8 streams without a byte-order mark and the environment rule (inherited, or the allowlist) are
/// written there once; a second launch path keeps a copy of some of them and drifts from the rest.
/// </summary>
/// <remarks>
/// The code gate of epic 4 of <c>todo/PLAN_vibe_and_kimi_runtimes.md</c> (2026-10-12, codex, Conventions and
/// Architecture): <c>AcpTransport.Start</c> built its own <c>ProcessStartInfo</c> — the encodings and the resolver copied,
/// the environment rule left out — because it needs a long-lived duplex pipe the one-shot <c>RunAsync</c> does not give.
/// </remarks>
public sealed partial class OnlyTheLauncherStartsAProcessTests
{
    [GeneratedRegex(@"new\s+ProcessStartInfo\s*\(|new\s+Process\s*\{|Process\.Start\s*\(")]
    private static partial Regex Starts();
}
