using CoaiMcp.Core.Consultation;

namespace CoaiMcp.Server;

/// <summary>What a consultant is told at each step of the work (issue #1266): the prompt for an AI that is not stuck, and the question this step is for.</summary>
internal static class ConsultStepPrompt
{
    private const string Resource = "CoaiMcp.consult-step.md";

    private static readonly string Shipped = Read();

    public static string For(string step) => Shipped.TrimEnd() + "\n\n" + Question(step);

    public static string Question(string step) => step switch
    {
        ConsultSteps.BeforePlan =>
            "THIS STEP: the plan is not written yet. Say which way you would take and why, which case the caller has not named, what in this "
            + "repository already does part of the job, and which question has to be answered before anybody writes a plan.",
        ConsultSteps.AfterPlan =>
            "THIS STEP: the plan is written and is below; no code exists yet. Say where it breaks: a case it does not cover, a step in the wrong "
            + "order, a claim about this repository that is not true (open the files and look), work that is not needed, a test it lacks.",
        ConsultSteps.GateArchitecture =>
            "THIS STEP: a person will choose between the architectures in the file below. Say whether the variants are really different and fairly "
            + "described, which cost or risk is missing, whether a better one is absent, and which one you would choose and why.",
        ConsultSteps.GateDesign =>
            "THIS STEP: a person will choose between the designs in the file below. Say whether each really solves the stated problem, what is hard "
            + "to understand or to reach with the keyboard, which state is not drawn (empty, long, failed), and which one you would choose and why.",
        ConsultSteps.GateManual =>
            "THIS STEP: a person will be asked to try the checks below by hand. Say which of them a program or the AI could do itself, which step a "
            + "person who did not write the code would not understand or could not do, what they cannot tell apart from a failure, and which critical check is missing.",
        _ => string.Empty,
    };

    /// <summary>The heading over what coai hands over itself.</summary>
    public static string MaterialName(string step) => step switch
    {
        ConsultSteps.AfterPlan => "The written plan",
        ConsultSteps.GateManual => "The checks for the person",
        _ => "The file with the variants",
    };

    private static string Read()
    {
        using var stream = typeof(ConsultStepPrompt).Assembly.GetManifestResourceStream(Resource)
            ?? throw new InvalidOperationException($"the embedded resource {Resource} is missing from this build");
        using var reader = new StreamReader(stream);

        return reader.ReadToEnd();
    }
}
