using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using CoaiMcp.Core.Collecting;
using FluentAssertions;
using Xunit;

namespace CoaiBugs.Tests;

/// <summary>Every test here sets process-global environment variables, so they run one at a time.</summary>
[CollectionDefinition("the-server", DisableParallelization = true)]
public sealed class TheServerCollection;

/// <summary>
/// The route, over real HTTP, against the real serializer.
/// </summary>
/// <remarks>
/// <b>What the unit tests cannot see.</b> `Ingest.Take` is pure and covered; the bearer header, the
/// 401, the batch cap and the AOT JSON binding are not part of it. The last one is why this file
/// exists at all: an AOT binding failure once made a released `coai-server` answer 500 to everything,
/// and `BugsJson` is new code of exactly that kind — a serializer context that compiles perfectly and
/// can still bind nothing at runtime.
/// </remarks>
[Collection("the-server")]
public sealed class TheRouteTests
{
    private static readonly object Good = new
    {
        items = new[]
        {
            new
            {
                language = "CSharp",
                skeletonBefore = "method_1(var_1) { }",
                skeletonAfter = "method_1(var_1) { lock (var_2) { } }",
            },
        },
    };

    /// <summary>The same pair as <see cref="Good"/>, with words a person typed about it.</summary>
    private static readonly object Said = new
    {
        items = new[]
        {
            new
            {
                language = "CSharp",
                skeletonBefore = "method_1(var_1) { }",
                skeletonAfter = "method_1(var_1) { lock (var_2) { } }",
                comment = "this one bit us in production",
            },
        },
    };

    /// <summary>The answer's shape, as a reader of it sees it.</summary>
    private sealed record Answer(IReadOnlyList<Item> Items, int Contract = 0);

    private sealed record Item(string EntryId, string Took, string Why);
}
