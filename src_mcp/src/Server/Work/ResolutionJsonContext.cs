using System.Text.Json.Serialization;

namespace CoaiMcp.Server.Work;

/// <summary>The JSON of a run's pending resolutions and resolution records (epoch 3 E5 s4): its own context, so no task of E5 edits <c>ServerJsonContext</c>.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.Never, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(PendingResolution))]
[JsonSerializable(typeof(ResolutionRecord))]
internal sealed partial class ResolutionJsonContext : JsonSerializerContext;
