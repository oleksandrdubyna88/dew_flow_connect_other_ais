using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Reviewers;

namespace CoaiMcp.Server;

/// <summary>One consultant as a hello asks it: the name the routing gives it and the model row it runs on.</summary>
internal sealed record HelloSeat(string Name, ProviderSettings Row)
{
    /// <summary>
    /// What makes two seats ONE thing to ask: the program, the account, the model and the endpoint. Hashed, because it names a file and
    /// carries a path and an address.
    /// </summary>
    public string Key => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Account + '\n' + Row.Model)))[..16];

    /// <summary>The same without the model: who is asked, whatever is asked of them.</summary>
    public string Account => string.Join('\n', RuntimeResolution.NameOf(Row.Identity()), Row.Provider, Row.ExecutablePath, Row.BaseUrl);
}

/// <summary>What the last hello to a consultant came to, on one side of one machine (issue #1266).</summary>
public sealed record HelloState
{
    public string Consultant { get => field ?? string.Empty; init; } = string.Empty;

    public string Model { get => field ?? string.Empty; init; } = string.Empty;

    public bool Answers { get; init; }

    /// <summary>One of <see cref="ConsultReasons"/>; empty when it answers.</summary>
    public string Reason { get => field ?? string.Empty; init; } = string.Empty;

    /// <summary>The failure's own sentence, made safe; empty when it answers.</summary>
    public string Said { get => field ?? string.Empty; init; } = string.Empty;

    /// <summary>Since when it is so: kept while the answer and the reason stay the same.</summary>
    public string SinceUtc { get => field ?? string.Empty; init; } = string.Empty;

    /// <summary>When the hello was sent: a slow one that ends late does not replace a later one.</summary>
    public string StartedUtc { get => field ?? string.Empty; init; } = string.Empty;

    public string CheckedUtc { get => field ?? string.Empty; init; } = string.Empty;

    /// <summary>When the vendor said the limit ends; empty when it named no time.</summary>
    public string ResetUtc { get => field ?? string.Empty; init; } = string.Empty;
}

/// <summary>What a remembered hello is worth now.</summary>
internal enum HelloWorth
{
    /// <summary>Nothing is known, or what is known is too old: ask first.</summary>
    Unknown,
    Answers,
    Refuses,
}

/// <summary>The times of a hello. Pure: every one is a function of what was remembered and the clock.</summary>
internal static class HelloPace
{
    /// <summary>A hello that has no answer after this is a refusal, so a dead program costs a minute once and not a whole turn.</summary>
    public static readonly TimeSpan Limit = TimeSpan.FromSeconds(60);

    /// <summary>Without work in coai for this long the hellos rest: nobody would read them, and each one is paid.</summary>
    public static readonly TimeSpan QuietAfter = TimeSpan.FromMinutes(30);

    /// <summary>How often to ask where only a person or a date can change the answer: a missing sign-in, a spent quota. One with a named end is asked at that end.</summary>
    public static readonly TimeSpan Slow = TimeSpan.FromMinutes(30);

    public static HelloWorth Worth(HelloState? state, TimeSpan every, DateTime nowUtc)
    {
        if (state is null || ResetPassed(state, nowUtc))
        {
            return HelloWorth.Unknown;
        }

        // A limit with a named end is believed as long as its slow pace: the vendor said when to come back.
        var believed = ResetAhead(state, nowUtc) && Slow > every ? Slow : every;

        return Age(state, nowUtc) > believed * 2 ? HelloWorth.Unknown
            : state.Answers ? HelloWorth.Answers
            : HelloWorth.Refuses;
    }

    public static bool Due(HelloState? state, TimeSpan every, DateTime nowUtc) =>
        state is null || ResetPassed(state, nowUtc) || Age(state, nowUtc) >= PaceOf(state, every, nowUtc);

    /// <summary>Whether the last look is older than the pace allows: the hellos rest, or no server runs.</summary>
    public static bool Resting(HelloState state, TimeSpan every, DateTime nowUtc) => Age(state, nowUtc) > PaceOf(state, every, nowUtc) * 2;

    private static TimeSpan PaceOf(HelloState state, TimeSpan every, DateTime nowUtc) =>
        !state.Answers && (state.Reason is ConsultReasons.SignIn or ConsultReasons.Quota) && Slow > every ? Slow : every;

    private static bool ResetPassed(HelloState state, DateTime nowUtc) => At(state.ResetUtc) is { } reset && reset <= nowUtc && At(state.StartedUtc) is { } asked && asked < reset;

    private static bool ResetAhead(HelloState state, DateTime nowUtc) => At(state.ResetUtc) is { } reset && reset > nowUtc;

    private static TimeSpan Age(HelloState state, DateTime nowUtc) => At(state.StartedUtc) is { } asked ? nowUtc - asked : TimeSpan.MaxValue / 4;

    private static DateTime? At(string utc) =>
        DateTime.TryParse(utc, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var at) ? at : null;
}

/// <summary>
/// The hellos' own files: one per consultant, side and machine, apart from the files of real consultations — a hello that is answered must
/// not wipe out a failure that only a real call can show.
/// </summary>
internal sealed class HelloStore(string dataDir, Action<string> warn)
{
    /// <summary>The hello in the background and the one before a call end in one process, and the later one must win.</summary>
    private static readonly Lock OneAtATime = new();

    /// <summary>A lock does not cross the border between Windows and WSL, and two machines share a folder: every name here carries both.</summary>
    public static string Here { get; } = FileName.Safe($"{ConsultHealth.Side()}-{Environment.MachineName}").ToLowerInvariant();

    public string Folder => Path.Combine(ConsultHealthPaths.HealthDirectory(dataDir), "hello");

    public string LockFor(string callerKind) => Path.Combine(Folder, $"{Here}.{FileName.Safe(callerKind)}.lock");

    /// <summary>Held while one server says hello to this consultant: whoever finds it busy waits for that result and pays for none of its own.</summary>
    public Hold Alone(HelloSeat seat)
    {
        Quietly(() => { });

        return HeldFile.Take(Path.Combine(Folder, $"{Here}.{seat.Key}.lock"));
    }

    private string ActivePath => Path.Combine(Folder, $"{Here}.active");

    private string PathOf(HelloSeat seat) => Path.Combine(Folder, $"{Here}.{seat.Key}.json");

    public HelloState? Read(HelloSeat seat)
    {
        try
        {
            var path = PathOf(seat);

            return File.Exists(path) ? JsonSerializer.Deserialize(SharedRead.Text(path), HelloJsonContext.Default.HelloState) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null; // unreadable is unknown: the next hello writes it again
        }
    }

    /// <summary>Keeps <paramref name="state"/> unless a hello sent later is already there, and answers what is kept.</summary>
    public HelloState Keep(HelloSeat seat, HelloState state)
    {
        lock (OneAtATime)
        {
            return Kept(seat, state);
        }
    }

    private HelloState Kept(HelloSeat seat, HelloState state)
    {
        var before = Read(seat);
        if (before is not null && string.CompareOrdinal(before.StartedUtc, state.StartedUtc) > 0)
        {
            return before;
        }

        var kept = before is not null && before.Answers == state.Answers && before.Reason == state.Reason && before.SinceUtc.Length > 0
            ? state with { SinceUtc = before.SinceUtc }
            : state;
        Quietly(() => Runners.Files.AtomicFile.Write(PathOf(seat), JsonSerializer.Serialize(kept, HelloJsonContext.Default.HelloState), ConsultHealthPaths.SharingRetry));

        return kept;
    }

    /// <summary>Says that coai is being worked with on this side, for whichever server says the hellos.</summary>
    public void Touch() => Quietly(() => File.WriteAllText(ActivePath, string.Empty));

    public bool WorkedWithin(TimeSpan window, DateTime nowUtc)
    {
        try
        {
            return File.Exists(ActivePath) && nowUtc - File.GetLastWriteTimeUtc(ActivePath) <= window;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private void Quietly(Action write)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            write();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            warn($"consultants' hello: {Folder} could not be written: {e.Message}");
        }
    }
}

[JsonSourceGenerationOptions(
    PropertyNameCaseInsensitive = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = true)]
[JsonSerializable(typeof(HelloState))]
internal sealed partial class HelloJsonContext : JsonSerializerContext;
