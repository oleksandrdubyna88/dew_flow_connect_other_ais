using System.Text.Json.Serialization;

namespace CoaiMcp.Server.Work;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(GreenRecord))]
internal sealed partial class IntegrationJsonContext : JsonSerializerContext;
