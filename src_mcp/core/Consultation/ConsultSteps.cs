using CoaiMcp.Core.GateVariants;
using CoaiMcp.Core.Rounds;

namespace CoaiMcp.Core.Consultation;

/// <summary>
/// Where in the work a question to other models was asked (issue #1266). The same words stand in the tool's <c>step</c>
/// argument, in the session's duties, in the log tables and in <c>--log</c>'s <c>consultStats</c>.
/// </summary>
public static class ConsultSteps
{
    public const string BeforePlan = "before_plan";
    public const string AfterPlan = "after_plan";
    public const string GateArchitecture = "gate_architecture";
    public const string GateDesign = "gate_design";

    /// <summary>The manual tests gate (issue #1264). The word is reserved here; the gate itself ships separately, and it is wired in <see cref="ConsultDuties"/>.</summary>
    public const string GateManual = "gate_manual";
    public const string Code = "code";
    public const string Tests = "tests";

    /// <summary>A document, a feature review, a finished session, or no session at all.</summary>
    public const string Other = "other";

    /// <summary>A row written before the calls were counted by step.</summary>
    public const string BeforeVersion = "before_version";

    /// <summary>Every step, in the order a page shows them.</summary>
    public static IReadOnlyList<string> All { get; } =
        [BeforePlan, AfterPlan, GateArchitecture, GateDesign, GateManual, Code, Tests, Other, BeforeVersion];

    /// <summary>The steps a caller may name in <c>cons</c>: the ones a session can owe.</summary>
    public static IReadOnlyList<string> Owable { get; } = [BeforePlan, AfterPlan, GateArchitecture, GateDesign];

    public static string OfGate(GateKind gate) => gate == GateKind.Design ? GateDesign : GateArchitecture;

    /// <summary>The gate a step belongs to, or nothing when the step is no gate's.</summary>
    public static GateKind? GateOf(string step) => step switch
    {
        GateDesign => GateKind.Design,
        GateArchitecture => GateKind.Architecture,
        _ => null,
    };

    /// <summary>The step of a call that named none: where the session stands, and never a guess from the words of the question.</summary>
    public static string Of(SessionState? state) => state switch
    {
        null or { IsDocumentSession: true } or { IsFeatureSession: true } => Other,
        _ => OfStage(state),
    };

    private static string OfStage(SessionState state) => state.Stage switch
    {
        Stage.PlanReview => ConsultDuties.NoPlanRoundYet(state) ? BeforePlan : AfterPlan,
        Stage.ArchitectureGate => GateArchitecture,
        Stage.DesignGate => GateDesign,
        Stage.CodeReview => Code,
        Stage.TestsReview => Tests,
        _ => Other,
    };
}
