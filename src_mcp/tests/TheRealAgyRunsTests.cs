using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using CoaiMcp.Core.Toolchain;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Toolchain;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Two real runs of the agy coder's boundary with NO model (0 paid calls), run only when asked: <c>COAI_REAL_AGY=1</c> and <c>COAI_REAL_AGY_RESULTS</c> naming the file to write. A skip is not a pass.
/// (a) One real <c>agy models</c> on a stale copy that coai's own <see cref="SignInRefresh"/> made, in the refresh unit, on a temp job folder. (b) The product's own road before a launch — the sign-in copy, the guard folder, the preflight — in the real unit, with the real
/// <c>agy</c> as the program, and no launch of it. The real sign-in file is only read (a byte copy); its sha256 before and after is compared and only "equal" or "changed" is written. No token, environment or file content is ever written.
/// </summary>
[Collection("fakecli-env")]
public sealed partial class TheRealAgyRunsTests
{
    [GeneratedRegex("(?=[A-Za-z0-9_\\-\\.]*[0-9A-Z])[A-Za-z0-9_\\-\\.]{40,}", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex LongToken();

    private static string Redact(string text) => LongToken().Replace(text, "<redacted>");

    private static string HashOf(string file) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file)));

    /// <summary>Records every process the road starts: the program, its argv (secrets redacted), the exit code and the time.</summary>
    private sealed class Recording(IProcessLauncher inner, List<string> log) : IProcessLauncher
    {
        public async Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            var watch = Stopwatch.StartNew();
            var result = await inner.RunAsync(request, ct);
            var argv = Redact(string.Join(' ', request.Arguments.Select(argument => argument.Length > 300 ? argument[..300] + "…" : argument)));
            log.Add($"- `{request.Executable}` ({watch.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)} s, exit {result.ExitCode.ToString(CultureInfo.InvariantCulture)}{(result.TimedOut ? ", timed out" : string.Empty)}): {argv}");

            return result;
        }
    }
}
