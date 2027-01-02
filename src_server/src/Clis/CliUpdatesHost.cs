namespace CoaiServer;

/// <summary>What <see cref="CliUpdates"/> needs of the server around it.</summary>
public sealed class CliUpdatesHost(string dataDir, JsonFileStore files, CancellationToken stopping)
{
    private readonly string _path = Path.Combine(dataDir, "cli-operation.json");

    public CancellationToken Stopping { get; } = stopping;

    public string? SearchPath { get; init; } = Environment.GetEnvironmentVariable("PATH");

    /// <summary>Whether a review is running that began before the given moment.</summary>
    public Func<DateTimeOffset, bool> ReviewsRunSinceBefore { get; init; } = _ => false;

    /// <summary>Drops what is remembered of a runtime's version, so that the next catalog tells the new one.</summary>
    public Action<string> Forget { get; init; } = _ => { };

    public Action<string> Log { get; init; } = _ => { };

    public Action<string, Exception> Report { get; init; } = (_, _) => { };

    public CliOperationDto? Load() => files.Read(_path, ServerJsonContext.Default.CliOperationDto);

    public void Save(CliOperationDto operation) => files.Write(_path, operation, ServerJsonContext.Default.CliOperationDto);
}
