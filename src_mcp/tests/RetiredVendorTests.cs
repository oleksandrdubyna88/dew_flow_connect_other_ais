using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>Captures the request instead of launching it.</summary>
internal sealed class RecordingLauncher(string stdOut = "", int exitCode = 0) : IProcessLauncher
{
    public ProcessRequest? Last { get; private set; }

    public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
    {
        Last = request;
        return Task.FromResult(new ProcessResult(exitCode, stdOut, string.Empty, TimedOut: false));
    }
}
