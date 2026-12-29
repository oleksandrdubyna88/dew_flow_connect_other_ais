using System.Text.Json;
using CoaiMcp.Core.Roles;
using CoaiMcp.Core.Work;
using CoaiMcp.Roles;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E1 s3 t2, scenario A12 — the router is a pure function and <c>shared/role-route-vectors.json</c> is its contract: every vector gets the models, in the order, or the refusal it expects. Beside the
/// vectors: the table they run on IS the shipped claude table (so the vectors cannot drift from <c>shared/role-defaults.json</c>), the router and the validator ask the SAME important rule, and the router's
/// source holds no IO.
/// </summary>
public sealed class ARoleIsRoutedTests
{
    private sealed record Vector(string Name, string Table, RouteRequest Request, IReadOnlyList<string> Models, string Why, string Refusal, string Narrow);

    private static JsonElement Document() => JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoPaths.Root(), "shared", "role-route-vectors.json"))).RootElement.Clone();

    private static RouteTable TableOf(JsonElement table) => new(
        [.. table.GetProperty("roles").EnumerateObject().Select(role => (role.Name, (IReadOnlyList<ModelRef>)[.. role.Value.EnumerateArray().Select(ModelOf)]))],
        [.. table.GetProperty("bands").EnumerateArray().Select(band => new Band(band.GetProperty("min").GetInt32(), band.GetProperty("max").GetInt32(), band.GetProperty("model").GetString()!, band.GetProperty("vendor").GetString()!))]);

    private static ModelRef ModelOf(JsonElement model) => new(model.GetProperty("model").GetString()!, model.GetProperty("vendor").GetString()!);

    private static IReadOnlyList<Vector> Vectors() =>
    [
        .. Document().GetProperty("vectors").EnumerateArray().Select(vector =>
        {
            var task = vector.TryGetProperty("task", out var facts) ? facts : default;
            var request = new RouteRequest(
                vector.GetProperty("role").GetString()!,
                vector.TryGetProperty("model", out var model) ? model.GetString()! : string.Empty,
                task.ValueKind == JsonValueKind.Object && task.TryGetProperty("kind", out var kind) ? kind.GetString()! : string.Empty,
                task.ValueKind == JsonValueKind.Object && task.TryGetProperty("complexity", out var complexity) ? complexity.GetInt32() : RouteRequest.NoComplexity,
                task.ValueKind == JsonValueKind.Object && task.TryGetProperty("security", out var security) && security.GetBoolean());
            var expect = vector.GetProperty("expect");

            return new Vector(
                vector.GetProperty("name").GetString()!,
                vector.GetProperty("table").GetString()!,
                request,
                expect.TryGetProperty("models", out var models) ? [.. models.EnumerateArray().Select(entry => entry.GetString()!)] : [],
                expect.TryGetProperty("why", out var why) ? why.GetString()! : string.Empty,
                expect.TryGetProperty("refused", out var refused) ? refused.GetString()! : string.Empty,
                vector.TryGetProperty("narrow", out var narrow) ? narrow.GetString()! : string.Empty);
        }),
    ];

    public static TheoryData<string> VectorNames => [.. Vectors().Select(vector => vector.Name)];

    [Theory]
    [MemberData(nameof(VectorNames))]
    public void AVector_GetsTheRouteOrTheRefusalItExpects(string name)
    {
        var vector = Vectors().Single(one => one.Name == name);
        var table = TableOf(Document().GetProperty("tables").GetProperty(vector.Table));

        var routed = RoleRouter.Route(vector.Request, table);
        var result = vector.Narrow == "judge" ? JudgeRoute.Narrow(routed, vector.Request.Model, table.Roles.FirstOrDefault(role => role.Role == RoleRouter.ImportantRole).Models ?? []) : routed;

        if (vector.Refusal.Length > 0)
        {
            result.Should().BeOfType<RouteResult.Refused>().Which.Reason.Should().Contain(vector.Refusal);

            return;
        }

        var chosen = result.Should().BeOfType<RouteResult.Routed>(result is RouteResult.Refused refused ? refused.Reason : string.Empty).Subject;
        chosen.Models.Select(model => $"{model.Model}@{model.Vendor}").Should().Equal(vector.Models);
        if (vector.Why.Length > 0)
        {
            chosen.Why.Should().Contain(vector.Why);
        }
    }
}
