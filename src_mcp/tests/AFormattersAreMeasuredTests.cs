using CoaiMcp.Runners.Toolchain;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E4 s1 t3 (M7, M8): the formatters of the two adapters, run INSIDE the check unit of E2 exactly as a coder job's steps are — the product's own <see cref="CheckBoundary"/> and <see cref="BoundaryJob"/>, no property changed. <c>dotnet format</c> on three named files of a
/// scratch clone of this repository, with only a loopback device and <c>--no-restore</c>; prettier through <c>npx --no-install</c> on three named files of a scratch project. The numbers are in <c>v2/epoch-3/e4-adapters-coder-hardening/RESULTS_s1_format.md</c>.
/// </summary>
/// <remarks>
/// Skipped unless <c>COAI_RECORD_FORMAT</c> names an ABSENT folder on a real disk with a short path. It needs the network (a cold restore of this repository, the registry) and about 10 minutes. The real home is not used (the stand-in of <see cref="MeasureBed"/>). No model is started.
/// </remarks>
[Collection("fakecli-env")]
public sealed class AFormattersAreMeasuredTests
{
    private const string RecordVariable = "COAI_RECORD_FORMAT";

    private static string Root => Environment.GetEnvironmentVariable(RecordVariable) ?? string.Empty;
}
