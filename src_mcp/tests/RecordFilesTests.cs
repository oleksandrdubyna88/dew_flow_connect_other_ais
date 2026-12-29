using System.Text.Json.Serialization;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>A record shaped like the stores' own, for the one test that reads a file through <see cref="RecordFiles.Read"/>.</summary>
internal sealed record TestRecord(string Id, string Answer);

[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(TestRecord))]
internal sealed partial class RecordFilesTestContext : JsonSerializerContext;
