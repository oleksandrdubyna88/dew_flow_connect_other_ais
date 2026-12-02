namespace CoaiMcp.Server.RoleJobs;

/// <summary>
/// The default <c>timeoutMinutes</c> of each role — ONE table (epoch 3 E4 s6 t3, SPEC H). The coder's is 60 (the owner's answer of 2026-11-25 to question 1: a round of this repository takes 9 minutes, and turn 0 with three fix turns does not fit in 30); the work run's is 480 (a run is hours, not a turn: epoch 3 E5 s5 t3);
/// every other role keeps 30. There is no second timer and no other constant of a default: <c>start_role</c>, <c>start_work</c>, the tool text and the refusal sentence all read this table. A value the caller gives is used as given.
/// </summary>
internal static class RoleTimeouts
{
    /// <summary>The default of every role that has no row of its own (and of a role no descriptor knows).</summary>
    public const int Others = 30;

    /// <summary>The default of the role <c>work</c>: a detached run of a whole plan.</summary>
    public const int WorkMinutes = 480;

    /// <summary>One row for each role that can be started: the minutes its job may run when the caller names none.</summary>
    public static readonly IReadOnlyList<(string Role, int Minutes)> Rows =
    [
        (RoleDescriptors.Probe, Others),
        (RoleDescriptors.Ba, Others),
        (RoleDescriptors.Coder, 60),
        (RoleDescriptors.Scout, Others),
        (RoleDescriptors.Judge, Others),
        (RoleDescriptors.Resolver, Others),
        (RoleDescriptors.Work, WorkMinutes),
    ];

    /// <summary>The default for <paramref name="role"/>.</summary>
    public static int DefaultMinutes(string role) => Rows.FirstOrDefault(row => string.Equals(row.Role, role, StringComparison.Ordinal)) is { Role: not null } found ? found.Minutes : Others;

    /// <summary>The table as a person reads it: <c>60 for the coder, 480 for the work and 30 for every other role</c>.</summary>
    public static string Text() =>
        string.Join(", ", Rows.Where(row => row.Minutes != Others).Select(row => $"{row.Minutes} for the {row.Role}")) + $" and {Others} for every other role";
}
