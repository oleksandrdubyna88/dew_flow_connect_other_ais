using System.Net;
using System.Net.Sockets;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A local model without an address (issue #1281): the first place wins when it accepts a connection; the second one is sent the change only when it lists the model.
/// </summary>
[Collection("fakecli-env")]
public sealed class ALocalReviewWithoutAnAddressFindsTheEngineTests : IDisposable
{
    private const string Prompt = "the change under review";
    private readonly string _dir = TempDir.For("coai-localfind-").Path;
    private readonly (string, string) _places = LocalEngineAddress.Places;
    private readonly string _leases = EngineLease.Directory;
    private readonly ApiEndpointStub _second = ApiEndpointStub.Start();

    public ALocalReviewWithoutAnAddressFindsTheEngineTests() => EngineLease.Directory = Path.Combine(_dir, "leases");

    public void Dispose()
    {
        LocalEngineAddress.Places = _places;
        EngineLease.Directory = _leases;
        _second.Dispose();
    }

    private static string ClosedPort()
    {
        using var taken = new TcpListener(IPAddress.Loopback, 0);
        taken.Start();

        return $"http://127.0.0.1:{((IPEndPoint)taken.LocalEndpoint).Port}/v1";
    }

    private static ApiEndpointStub.Answer Models(string id) => new(200, "{\"object\":\"list\",\"data\":[{\"id\":\"" + id + "\"}]}");

    private async Task<(int Code, string Err)> AskAsync()
    {
        var (prompt, schema) = (Path.Combine(_dir, "prompt.txt"), Path.Combine(_dir, "schema.json"));
        await File.WriteAllTextAsync(prompt, Prompt, TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(schema, """{"type":"object"}""", TestContext.Current.CancellationToken);
        var (said, was) = (new StringWriter(), Console.Error);
        try
        {
            Console.SetError(said);

            return (await Program.AskLocalAsync(
                ["--ask-local", "--model", "gemma4", "--prompt-file", prompt, "--schema-file", schema, "--out", Path.Combine(_dir, "answer.json"), "--timeout-seconds", "20"]), said.ToString());
        }
        finally
        {
            Console.SetError(was);
        }
    }

    private IEnumerable<ApiEndpointStub.Seen> Sent(ApiEndpointStub to) => to.Requests.Where(one => one.Body.Contains(Prompt, StringComparison.Ordinal));

    [Fact]
    public async Task NothingOnTheFirstPlace_TheSecondListsTheModel_AndIsAsked()
    {
        LocalEngineAddress.Places = (ClosedPort(), _second.Endpoint);
        _second.Answers = seen => seen.Method == "GET" ? Models("gemma4") : new(200, ApiEndpointStub.Completion("{}"));

        var (code, err) = await AskAsync();

        code.Should().Be(0, err);
        Sent(_second).Should().ContainSingle();
    }

    [Fact]
    public async Task AProgramThatDoesNotNameTheModel_OrPointsElsewhere_IsNeverSentTheChange()
    {
        using var elsewhere = ApiEndpointStub.Start();
        elsewhere.Answers = _ => Models("gemma4");
        LocalEngineAddress.Places = (ClosedPort(), _second.Endpoint);

        _second.Answers = _ => Models("another");
        var (_, unlisted) = await AskAsync();
        _second.Answers = seen => new(307, string.Empty, new Dictionary<string, string> { ["Location"] = elsewhere.Endpoint + "/models" });
        await AskAsync();
        _second.Answers = seen => seen.Method == "GET" ? Models("gemma4")
            : new(307, string.Empty, new Dictionary<string, string> { ["Location"] = elsewhere.Endpoint + "/chat/completions" });
        await AskAsync();

        unlisted.Should().Contain("does not list the model 'gemma4'");
        Sent(_second).Should().ContainSingle("only the third time did it name the model");
        elsewhere.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task AnEngineThatListensOnTheFirstPlace_IsTaken_EvenWhileItSaysNothing()
    {
        using var silent = new TcpListener(IPAddress.Loopback, 0);
        silent.Start();
        var first = $"http://127.0.0.1:{((IPEndPoint)silent.LocalEndpoint).Port}/v1";
        LocalEngineAddress.Places = (first, _second.Endpoint);
        _second.Answers = _ => Models("gemma4");

        (await LocalEngineAddress.OfAsync(string.Empty, "gemma4", TimeSpan.FromSeconds(20))).Endpoint.Should().Be(first);
        _second.Requests.Should().BeEmpty();
    }
}
