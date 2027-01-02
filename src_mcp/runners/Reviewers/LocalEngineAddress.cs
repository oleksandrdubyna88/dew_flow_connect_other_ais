using System.Net.Sockets;
using System.Text.Json;

namespace CoaiMcp.Runners.Reviewers;

/// <summary>
/// Where a local reviewer without an address of its own goes (issue #1281): to Ollama's port, and to vLLM's when nothing
/// listens on the first and the second one lists the model that was asked for.
/// </summary>
/// <remarks>
/// The card in the panel looks in the same two places, in the same order, and says "empty uses whatever was found". The change under
/// review is never sent to a place that did not name the model: port 8000 is used by many programs that are no model server.
/// </remarks>
/// <param name="Endpoint">The OpenAI-compatible base to ask.</param>
/// <param name="Looked">What the look found when it did not help, for the sentence that says the engine could not be reached; or empty.</param>
public sealed record LocalEngineAddress(string Endpoint, string Looked = "")
{
    /// <summary>vLLM's default: what <c>vllm serve</c> binds. The extension's <c>VLLM_PROBE</c> is the same number.</summary>
    public const string VllmEndpoint = "http://127.0.0.1:8000/v1";

    private static readonly TimeSpan ConnectBound = TimeSpan.FromSeconds(1);

    /// <summary>Longer than the connect: an engine in the middle of an answer may be slow to list its models.</summary>
    private static readonly TimeSpan ListBound = TimeSpan.FromSeconds(5);

    /// <summary>The two places. Settable, as <see cref="EngineLease.Directory"/> is, so that a test uses ports of its own.</summary>
    public static (string First, string Second) Places { get; set; } = (LocalRuntime.DefaultEndpoint, VllmEndpoint);

    /// <summary>The address that was typed, as it is; else the one that was found.</summary>
    public static async Task<LocalEngineAddress> OfAsync(string typed, string model) =>
        typed.Length > 0 ? new(LocalRuntime.OpenAiBaseOf(typed))
        : await ListensAsync(Places.First) ? new(Places.First)
        : await SecondAsync(model);

    private static async Task<LocalEngineAddress> SecondAsync(string model)
    {
        var refusal = await WhyNotAsync(Places.Second, model);

        return refusal.Length == 0 ? new(Places.Second) : new(Places.First, refusal);
    }

    private static async Task<bool> ListensAsync(string endpoint)
    {
        var at = new Uri(endpoint);
        using var bound = new CancellationTokenSource(ConnectBound);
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
    private static async Task<string> WhyNotAsync(string endpoint, string model)
    {
        // No redirects: a program on this port must not be able to point the look, and then the review, somewhere else.
        using var http = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false }) { Timeout = ListBound };
        try
        {
            using var response = await http.GetAsync($"{endpoint}/models");

            return !response.IsSuccessStatusCode
                ? $"{endpoint} answered {(int)response.StatusCode} instead of a list of models"
                : Lists(await response.Content.ReadAsStringAsync(), model) ? string.Empty
                : $"{endpoint} answers, but does not list the model '{model}'; choose one of its models on the card";
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException)
        {
            return $"no list of models from {endpoint} either";
        }
    }

    private static bool Lists(string body, string model)
    {
        using var document = JsonDocument.Parse(body);

        return document.RootElement is { ValueKind: JsonValueKind.Object } root
            && root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array
            && data.EnumerateArray().Any(one => IdOf(one) == model);
    }

    private static string? IdOf(JsonElement one) =>
        one.ValueKind == JsonValueKind.Object && one.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String ? id.GetString() : null;
}
