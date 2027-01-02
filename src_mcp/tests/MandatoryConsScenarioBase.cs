using System.Text.Json;
using CoaiMcp.Core.Consultation;
using CoaiMcp.Core.GateVariants;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>A session that owes its consultations, two scripted consultants, and the log they leave (issue #1266).</summary>
public abstract class MandatoryConsScenarioBase : ConsultGroupScenarioBase
{
    protected const string Branch = "main";
    protected const string Plan = "# Plan\n\nUI change: no — a parser has no screen\nArchitecture change: no — one function in one file\n\n1. Count the separator.\n";

    protected static string Ask(string about) => $"{about}: the parser counts the separator as a field, and I do not know whether to fix the count or the writer of the files. What would you do?";

    protected PanelService Owing(
        IReadOnlyDictionary<string, IReadOnlyList<ConsultantChoice>> consultants, IProcessLauncher? launcher = null, bool mandatory = true, TimeSpan? hello = null, TimeProvider? clock = null, TimeSpan? silence = null) => new(
        new PanelSettings
        {
            ConsultantHomesRoot = string.Empty,
            Providers = [new("codex") { ExecutablePath = FakeCliExe }],
            Rounds = PanelConfig.Uniform(3, 2),
            DataDir = _data,
            ReviewerTimeout = TimeSpan.FromSeconds(30),
            ConsultTurns = 5,
            ConsultCallsPerSession = 10,
            Consultants = consultants,
            ConsultMandatory = mandatory,
            ConsultHelloEvery = hello ?? TimeSpan.Zero,
            ConsultIdle = silence ?? TimeSpan.FromMinutes(15),
        },
        VaultKeys.None("no vault in tests"), default, launcher ?? _launcher, Logger.None, Noticing.None, clock: clock);

    protected SessionStore Sessions => new(_data);

    protected PersistedSession Session => Sessions.Load(_repo, Branch)!;

    /// <summary>The session as <c>open</c> makes it, put where the test needs it.</summary>
    protected void Given(Func<SessionState, SessionState>? at = null, List<ConsultDuty>? duties = null, bool older = false)
    {
        var fresh = new SessionState("s-owes", _repo, Branch, PanelConfig.Uniform(3, 2));
        Sessions.Save(new PersistedSession(at?.Invoke(fresh) ?? fresh, []) { OpenedUtc = DateTime.UtcNow, Duties = older ? null : duties ?? [] });
    }

    protected static ConsultDuty Had(string step, int file = 0) => new(step, file, ConsultDutyStates.Answered, "call", "2027-01-02T00:00:00Z", ConsultDuties.HashOf(step));

    protected async Task<JsonElement> Step(PanelService service, string step, string? problem = null, string id = "", string plan = "", CancellationToken? ct = null) =>
        JsonDocument.Parse(await service.ConsultAsync(
            new ConsultCallInput(_repo, problem ?? Ask(step), "[]", id) { Step = step, Plan = new PlanInput(plan, string.Empty, string.Empty) },
            ct ?? TestContext.Current.CancellationToken)).RootElement;

    protected async Task<JsonElement> ReviewPlan(PanelService service) =>
        JsonDocument.Parse(await service.ReviewPlanAsync(_repo, Branch, Plan, TestContext.Current.CancellationToken)).RootElement;

    protected async Task<JsonElement> Show(PanelService service, string? file = null) =>
        JsonDocument.Parse(await service.ShowVariantsAsync(
            _repo, Branch, "design", string.Empty, file ?? GateVariantsSamples.File(GateKind.Design), TestContext.Current.CancellationToken)).RootElement;

    protected static string ErrorOf(JsonElement reply) => reply.TryGetProperty("error", out var error) ? error.GetString()! : string.Empty;

    protected static bool Settled(JsonElement reply) => reply.GetProperty("step").GetProperty("settled").GetBoolean();

    protected ConsultStats Stats(string work = "", string step = "", string since = "", int limit = 1) =>
        RoundsQuery.Read(_data, limit, since: since, consult: new ConsultAsked(new ConsultCallsAsked(work, step))).ConsultStats!;
}
