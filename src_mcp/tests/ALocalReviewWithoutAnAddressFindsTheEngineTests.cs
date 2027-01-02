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
    private readonly IWebProxy _proxy = HttpClient.DefaultProxy;
    private readonly ApiEndpointStub _second = ApiEndpointStub.Start();

    public ALocalReviewWithoutAnAddressFindsTheEngineTests() => EngineLease.Directory = Path.Combine(_dir, "leases");

    public void Dispose()
    {
        LocalEngineAddress.Places = _places;
        EngineLease.Directory = _leases;
        HttpClient.DefaultProxy = _proxy;
        _second.Dispose();
    }

    /// <summary>A company's proxy, for this test's engine only: other tests run beside it in the same process.</summary>
    private sealed class ProxyFor(string engine, string proxy) : IWebProxy
    {
        public ICredentials? Credentials { get; set; }

        public Uri GetProxy(Uri destination) => new(proxy);

        public bool IsBypassed(Uri host) => host.Port != new Uri(engine).Port;
    }

    private static string ClosedPort()
    {
        using var taken = new TcpListener(IPAddress.Loopback, 0);
        taken.Start();

        return $"http://127.0.0.1:{((IPEndPoint)taken.LocalEndpoint).Port}/v1";
    }

    private static ApiEndpointStub.Answer Models(string id) => new(200, "{\"object\":\"list\",\"data\":[{\"id\":\"" + id + "\"}]}");

    /// <summary>The shim, run with the words the product itself gives it for a card whose address is empty.</summary>
    private async Task<(int Code, string Err)> AskAsync()
    {
        var schema = Path.Combine(_dir, "schema.json");
        await File.WriteAllTextAsync(schema, """{"type":"object"}""", TestContext.Current.CancellationToken);
        var words = WordsOf(string.Empty, schema);
        var (said, was) = (new StringWriter(), Console.Error);
        try
        {
            Console.SetError(said);

            return (await Program.AskLocalAsync([.. words]), said.ToString());
        }
        finally
        {
            Console.SetError(was);
        }
    }

    private IEnumerable<string> WordsOf(string typed, string schema) =>
        new LocalRuntime("local", typed).Build("Architecture", Prompt, _dir, schema, _dir, new ReviewerSettings("local") { Model = "gemma4", Timeout = TimeSpan.FromMinutes(1) })
            .Request.Arguments.SkipWhile(word => word != "--ask-local");

    private IEnumerable<ApiEndpointStub.Seen> Sent() => _second.Requests.Where(one => one.Body.Contains(Prompt, StringComparison.Ordinal));

    private static ApiEndpointStub.Answer MovedTo(string url) => new(307, string.Empty, new Dictionary<string, string> { ["Location"] = url });

    [Fact]
    public async Task NothingOnTheFirstPlace_TheSecondListsTheModel_AndIsAsked()
    {
        using var proxy = ApiEndpointStub.Start();
        HttpClient.DefaultProxy = new ProxyFor(_second.Origin, proxy.Origin);
        LocalEngineAddress.Places = (ClosedPort(), _second.Endpoint);
        _second.Answers = seen => seen.Method == "GET" ? Models("gemma4") : new(200, ApiEndpointStub.Completion("{}"));

        var (code, err) = await AskAsync();

        code.Should().Be(0, err);
        Sent().Should().ContainSingle();
        proxy.Requests.Should().BeEmpty("a change for an engine of this machine does not leave it through a proxy");
        WordsOf("http://127.0.0.1:9/v1", "s").Should().Contain("http://127.0.0.1:9/v1", "an address that was typed is used as it is");
    }

    [Fact]
    public async Task AProgramThatDoesNotNameTheModel_OrPointsElsewhere_IsNeverSentTheChange()
    {
        using var elsewhere = ApiEndpointStub.Start();
        elsewhere.Answers = _ => Models("gemma4");
        LocalEngineAddress.Places = (ClosedPort(), _second.Endpoint);

        async Task<string> RefusedAsync(Func<int, ApiEndpointStub.Answer> list, int looks = 1)
        {
            var (before, look) = (_second.Requests.Count, 0);
            _second.Answers = seen => seen.Method == "GET" ? list(++look) : new(200, ApiEndpointStub.Completion("{}"));
            var (code, err) = await AskAsync();
            code.Should().Be(69, err);
            (_second.Requests.Count - before).Should().Be(looks, "it was asked for its models");
            Sent().Should().BeEmpty();

            return err;
        }

        (await RefusedAsync(_ => Models("another"))).Should().Contain("does not list the model 'gemma4'");
        await RefusedAsync(_ => Models("gemma4") with { Status = 203 });
        await RefusedAsync(_ => MovedTo(elsewhere.Endpoint + "/models"));
        await RefusedAsync(look => Models(look == 1 ? "gemma4" : "another"), looks: 2);

        _second.Answers = seen => seen.Method == "GET" ? Models("gemma4") : MovedTo(elsewhere.Endpoint + "/chat/completions");
        (await AskAsync()).Code.Should().NotBe(0);
        elsewhere.Requests.Should().BeEmpty("neither the look nor the change follows a redirect");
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
