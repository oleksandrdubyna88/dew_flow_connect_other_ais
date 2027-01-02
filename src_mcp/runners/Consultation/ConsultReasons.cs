using CoaiMcp.Runners.Reviewers;

namespace CoaiMcp.Runners.Consultation;

/// <summary>
/// Why a model did not answer, in one of seven words (issue #1266): what the statistics count by, what the settings page shows and what a
/// caller is told. The sentence of the failure itself stays beside it wherever there is room for a sentence.
/// </summary>
public static class ConsultReasons
{
    public const string Quota = "quota";
    public const string SignIn = "sign-in";
    public const string Disabled = "disabled";
    public const string MissingProgram = "missing program";
    public const string TimeLimit = "time limit";
    public const string NoAnswer = "no answer";
    public const string Error = "error";

    private static readonly string[] DisabledWords = ["disabled", "suspended", "deactivated", "terms of service", "banned"];

    private static readonly string[] SignInWords =
        ["sign in", "sign-in", "signed in", "signed out", "log in", "logged in", "login", "unauthorized", "401", "authentic", "credential", "api key", "api_key", "token expired"];

    private static readonly string[] MissingWords = ["not found", "could not be started", "no such file", "cannot find", "not recognized"];

    private static readonly string[] QuotaWords = ["quota", "rate limit", "rate_limit", "usage limit", "too many requests", "429"];

    public static string Of(ConsultFailure failure) => failure switch
    {
        ConsultFailure.Quota or ConsultFailure.RateLimited => Quota,
        ConsultFailure.CliNotFound => MissingProgram,
        ConsultFailure.Timeout or ConsultFailure.Deadline => TimeLimit,
        ConsultFailure.Empty or ConsultFailure.CommandDenied or ConsultFailure.ReadDenied => NoAnswer,
        _ => OfWords(failure.What(string.Empty)),
    };

    /// <summary>The same where only the failure's kind and sentence were kept, as a check's record has them.</summary>
    public static string Of(string kind, string what) => kind switch
    {
        ConsultFailureKinds.Quota or ConsultFailureKinds.RateLimited => Quota,
        ConsultFailureKinds.CliNotFound => MissingProgram,
        ConsultFailureKinds.Timeout or ConsultFailureKinds.Deadline => TimeLimit,
        ConsultFailureKinds.Empty or ConsultFailureKinds.CommandDenied or ConsultFailureKinds.ReadDenied => NoAnswer,
        _ => OfWords(what),
    };

    /// <summary>The word for a sentence, where only the sentence was kept. What it does not know is <see cref="Error"/>, never a guess.</summary>
    /// <remarks>The order is the meaning: a service disabled for an account often says "sign in" too, and a spent quota names the account.</remarks>
    public static string OfWords(string said) =>
        Has(said, DisabledWords) ? Disabled
        : RateLimit.Hopeless(said) || Has(said, QuotaWords) ? Quota
        : Has(said, SignInWords) ? SignIn
        : Has(said, MissingWords) ? MissingProgram
        : Error;

    private static bool Has(string said, string[] words) => Array.Exists(words, word => said.Contains(word, StringComparison.OrdinalIgnoreCase));
}
