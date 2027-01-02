using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace CoaiMcp.Store;

/// <summary>How often other models were asked at one step, and what came of it. <c>Cons</c> is the sum of the four that follow <c>Mandatory</c>.</summary>
/// <param name="NotCounted">Calls that were cancelled or withheld and that nobody answered: neither an answer nor a failure to answer.</param>
public sealed record ConsultStepCount(string Step, int Cons, int Mandatory, int AllAnswered, int Partly, int Nobody, int Consask, int NotCounted);

/// <summary>One step of one work, and how its owed consultation stands.</summary>
public sealed record ConsultCell(string Step, int Cons, int Mandatory, int AllAnswered, int Partly, int Nobody, int Consask, int NotCounted, string Duty);

/// <param name="Key">What <c>--calls-work</c> takes: a path and a branch do not survive the road to another side.</param>
public sealed record ConsultWork(string Key, string RepoPath, string Repo, string Branch, string NewestUtc, IReadOnlyList<ConsultCell> Cells)
{
    public static string KeyOf(string repoPath, string branch) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(repoPath + "\n" + branch)))[..16];
}

public sealed record ConsultWhy(string Why, int Count);

public sealed record ConsultantCount(
    string Consultant,
    string Model,
    int Asked,
    int Answered,
    int Refused,
    IReadOnlyList<ConsultWhy> RefusedWhy,
    int Failed,
    IReadOnlyList<ConsultWhy> FailedWhy,
    int Checks,
    int ChecksFailed);

public sealed record ConsultCallConsultant(
    string Consultant, string Model, string Outcome, string Reason, string SinceUtc, string ResetUtc, long TokensIn, long TokensOut,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? CostUsd,
    string Advice);

public sealed record ConsultCall(
    string Id,
    string Tool,
    string Step,
    bool Mandatory,
    string SessionId,
    string RepoPath,
    string Repo,
    string Branch,
    string CallerKind,
    string CallerModel,
    string StartedUtc,
    string EndedUtc,
    string Problem,
    string Outcome,
    string OutcomeBy,
    string ConsultationId,
    string Kind,
    string Plan,
    string Epics,
    int Turn,
    IReadOnlyList<ConsultCallConsultant> Consultants);

/// <summary>What <c>--log</c> says about <c>cons</c> and <c>consask</c> in the period it was asked for (issue #1266).</summary>
public sealed record ConsultStats(
    IReadOnlyList<ConsultStepCount> Steps,
    IReadOnlyList<ConsultWork> Works,
    int WorksTotal,
    IReadOnlyList<ConsultantCount> Consultants,
    IReadOnlyList<ConsultCall> Calls,
    int CallsTotal);

/// <summary>Which calls to list: one work, one step, one step of one work, or all. The counts do not follow it.</summary>
public sealed record ConsultCallsAsked(string Work = "", string Step = "");

/// <summary>How a work's owed consultations stand: the step and its word, for a repository and a branch. Empty where coai does not know.</summary>
public delegate IReadOnlyDictionary<string, string> ConsultDutiesOf(string repoPath, string branch);

/// <summary>One piece of work that owes consultations, called for or not, and when it was last touched.</summary>
public sealed record OpenWork(string RepoPath, string Branch, string NewestUtc);

/// <summary>The works that owe consultations and were touched since then: one that never asked anybody has no call to be counted by.</summary>
public delegate IReadOnlyList<OpenWork> OpenWorksSince(string sinceUtc);

/// <summary>That a reader wants the statistics, which of the calls it lists, and where the duties and the works that asked nobody are read from.</summary>
public sealed record ConsultAsked(ConsultCallsAsked Calls, ConsultDutiesOf? Duties = null, OpenWorksSince? Open = null);
