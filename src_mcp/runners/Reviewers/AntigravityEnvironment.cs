namespace CoaiMcp.Runners.Reviewers;

/// <summary>
/// The variables an agy launch is given on top of its confined environment — the one place both roads that start agy
/// (<see cref="AntigravityRuntime"/> for a review, <c>AntigravityConsultant</c> for a consult and a question row) read.
/// </summary>
/// <remarks>
/// <para><b>Why the SSH names travel (2026-12-25).</b> agy 1.6 keeps its sign-in in a file only when it sees an SSH
/// session (its log: "Using file-based token storage because SSH session detected"); otherwise it looks in the OS
/// keyring. A person who signs in to agy in an SSH terminal therefore has a sign-in that agy finds only with
/// <c>SSH_CONNECTION</c> or <c>SSH_CLIENT</c> set. The confined lists drop both, and every agy launch by coai waited
/// 60 s and failed with "authentication timed out" (measured on two Linux machines with <c>env -i</c>: with the names,
/// the answer came in 3 to 7 s). They are copied from coai's own environment, so agy sees what the terminal that
/// started coai saw. They hold the addresses and ports of the link, no secret; this helper never adds the agent socket
/// (<c>SSH_AUTH_SOCK</c>). What else of coai's environment reaches the child is the launch's choice, not this helper's:
/// a question row starts from the minimal list (so these names are what it was missing), while a review and the stuck
/// consultant inherit coai's environment as they did before, the socket included when coai has it.</para>
/// <para><b>Known limit.</b> A coai that was started outside an SSH session has neither name, and agy then looks in the
/// keyring as before; the remedy is to start the editor or the client from the SSH session.</para>
/// </remarks>
public static class AntigravityEnvironment
{
    /// <summary>The variable agy reads its API key from.</summary>
    public const string KeyVariable = "ANTIGRAVITY_API_KEY";

    /// <summary>The names by which agy recognises an SSH session — what its own binary reads.</summary>
    public static IReadOnlyList<string> SshNames { get; } = ["SSH_CONNECTION", "SSH_CLIENT"];

    /// <summary>The request variables of an agy launch: the key when one is set, and each SSH name that coai's own environment holds.</summary>
    public static Dictionary<string, string?> For(string apiKey, Func<string, string?> read)
    {
        var variables = new Dictionary<string, string?>(StringComparer.Ordinal);
        if (apiKey.Length > 0)
        {
            variables[KeyVariable] = apiKey;
        }

        foreach (var name in SshNames)
        {
            if (read(name) is { Length: > 0 } value)
            {
                variables[name] = value;
            }
        }

        return variables;
    }

    /// <summary><see cref="For(string, Func{string, string?})"/> read from this process's environment.</summary>
    public static Dictionary<string, string?> For(string apiKey) => For(apiKey, Environment.GetEnvironmentVariable);
}
