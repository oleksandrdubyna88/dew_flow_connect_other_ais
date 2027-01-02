using System.Net;
using System.Net.Sockets;
using System.Text.Json;

namespace CoaiMcp.Runners.Reviewers;

/// <summary>
/// Where a local reviewer without an address of its own goes (issue #1281): to Ollama's port, and to vLLM's when nothing
/// listens on the first and the second one lists the model that was asked for.
/// </summary>
/// <remarks>
/// The card in the panel looks in the same two places, in the same order, and says "empty uses whatever was found". The first
/// place is taken when it accepts a connection. The second one gets the change under review only when it lists the model: port 8000 is
/// used by many programs that are no model server.
/// </remarks>
/// <param name="Endpoint">The OpenAI-compatible base to ask.</param>
/// <param name="Looked">What the look found when it did not help, for the sentence that says the engine could not be reached; or empty.</param>
/// <param name="Found">Nobody typed this address: no proxy and no redirect may carry the change under review away from this machine.</param>
public sealed record LocalEngineAddress(string Endpoint, string Looked = "", bool Found = true)
{
    /// <summary>A list of models is a few kilobytes; a program that is no engine may answer without an end.</summary>
    private const int LongestList = 1 << 20;

    /// <summary>vLLM's default: what <c>vllm serve</c> binds. The extension's <c>VLLM_PROBE</c> is the same number.</summary>
    public const string VllmEndpoint = "http://127.0.0.1:8000/v1";

    private static readonly TimeSpan ConnectBound = TimeSpan.FromSeconds(1);

    /// <summary>Longer than the connect: an engine in the middle of an answer may be slow to list its models.</summary>
    private static readonly TimeSpan ListBound = TimeSpan.FromSeconds(5);

    /// <summary>The two places. Settable, as <see cref="EngineLease.Directory"/> is, so that a test uses ports of its own.</summary>
    public static (string First, string Second) Places { get; set; } = (LocalRuntime.DefaultEndpoint, VllmEndpoint);

    /// <summary>The address that was typed, as it is; else the one that was found.</summary>
    /// <param name="within">What the reviewer has left: the look is part of its time.</param>
    public static async Task<LocalEngineAddress> OfAsync(string typed, string model, TimeSpan within) =>
        typed.Length > 0 ? new(LocalRuntime.OpenAiBaseOf(typed), Found: false)
        : await ListensAsync(Places.First, within) ? new(Places.First)
        : await SecondAsync(model, within);

    /// <summary>
    /// Why this address may not be sent the change now, after a wait for the engine in which the program on the port may have changed;
    /// empty when it may. Only the second place is asked again.
    /// </summary>
    public async Task<string> WhyNotNowAsync(string model, TimeSpan within) =>
        Found && Endpoint == Places.Second ? await WhyNotAsync(Endpoint, model, within) : string.Empty;

    /// <summary>The client that carries the change to this address.</summary>
    public HttpClient Client(TimeSpan timeout) =>
        new(new SocketsHttpHandler { AllowAutoRedirect = !Found, UseProxy = !Found }) { Timeout = timeout };

    private static async Task<LocalEngineAddress> SecondAsync(string model, TimeSpan within)
    {
        var refusal = await WhyNotAsync(Places.Second, model, within);

        return refusal.Length == 0 ? new(Places.Second) : new(Places.First, refusal);
    }

    private static TimeSpan Shorter(TimeSpan one, TimeSpan other) => one < other ? one : other;

    private static async Task<bool> ListensAsync(string endpoint, TimeSpan within)
    {
        var at = new Uri(endpoint);
        using var bound = new CancellationTokenSource(Shorter(ConnectBound, within));
        using var client = new TcpClient();
        try
        {
            await client.ConnectAsync(at.Host, at.Port, bound.Token);

            return true;
        }
        catch (Exception e) when (e is SocketException or OperationCanceledException)
        {
            return false;
        }
    }

    /// <summary>Why the second place cannot be asked for this model; empty when it can.</summary>
    private static async Task<string> WhyNotAsync(string endpoint, string model, TimeSpan within)
    {
        using var http = new LocalEngineAddress(endpoint).Client(Shorter(ListBound, within));
        http.MaxResponseContentBufferSize = LongestList;
        try
        {
            using var response = await http.GetAsync($"{endpoint}/models");

            return response.StatusCode != HttpStatusCode.OK
                ? $"{endpoint} answered {(int)response.StatusCode} instead of a list of models"
                : Lists(await response.Content.ReadAsByteArrayAsync(), model) ? string.Empty
                : $"{endpoint} answers, but does not list the model '{model}'; choose one of its models on the card";
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException)
        {
            return $"no list of models from {endpoint} either";
        }
    }

    private static bool Lists(byte[] body, string model)
    {
        using var document = JsonDocument.Parse(body);

        return document.RootElement is { ValueKind: JsonValueKind.Object } root
            && root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array
            && data.EnumerateArray().Any(one => IdOf(one) == model);
    }

    private static string? IdOf(JsonElement one) =>
        one.ValueKind == JsonValueKind.Object && one.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String ? id.GetString() : null;
}
