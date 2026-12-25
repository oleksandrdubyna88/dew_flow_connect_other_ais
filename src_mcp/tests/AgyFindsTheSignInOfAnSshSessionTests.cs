using CoaiMcp.Core.QuestionConsult;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// agy 1.6 finds a sign-in made in an SSH terminal only when it sees the SSH names (measured 2026-12-25: without them every
/// launch by coai waited 60 s and failed with "authentication timed out"). Both roads that start agy carry the names coai
/// itself has, and never the agent socket. In the <c>fakecli-env</c> collection: these tests set variables of this process.
/// </summary>
[Collection("fakecli-env")]
public sealed class AgyFindsTheSignInOfAnSshSessionTests
{
    private const string Connection = "192.0.2.10 50000 192.0.2.20 22";
    private const string Client = "192.0.2.10 50000 22";
    private const string AgentSocket = "agent-socket-of-this-test";

    private static Func<string, string?> Host(params (string Name, string Value)[] variables) =>
        name => variables.FirstOrDefault(pair => pair.Name == name).Value;

    [Fact]
    public void TheSshNamesOfTheHost_AreGiven_AndTheAgentSocketIsNot()
    {
        var variables = AntigravityEnvironment.For(string.Empty, Host(("SSH_CONNECTION", Connection), ("SSH_CLIENT", Client), ("SSH_AUTH_SOCK", AgentSocket)));

        variables.Should().BeEquivalentTo(new Dictionary<string, string?> { ["SSH_CONNECTION"] = Connection, ["SSH_CLIENT"] = Client });
    }

    [Fact]
    public void AHostWithNoSshSession_GivesOnlyTheKey_AsBefore()
    {
        AntigravityEnvironment.For(string.Empty, Host(("SSH_CONNECTION", string.Empty))).Should().BeEmpty("an empty value is no session");
        AntigravityEnvironment.For("k-0123456789abcdef", Host()).Should().BeEquivalentTo(new Dictionary<string, string?> { [AntigravityEnvironment.KeyVariable] = "k-0123456789abcdef" });
    }

    [Fact]
    public void TheReviewRoad_AndTheQuestionRoad_CarryTheSshNamesOfThisProcess()
    {
        using var connection = new Variable("SSH_CONNECTION", Connection);
        using var socket = new Variable("SSH_AUTH_SOCK", AgentSocket);
        var answers = TempDir.For("coai-agy-ssh-").Path;
        try
        {
            var review = new AntigravityRuntime().Build("Architecture", "review this", answers, "schema.json", answers, new ReviewerSettings("antigravity")).Request;
            var plan = (Confinement.Planned)ConfinementPlanner.Plan("antigravity", CapabilityGrant.None);
            var launch = new ConsultantLaunch("D:/repo", "q", string.Empty, answers, new ReviewerSettings("antigravity"), Path.Combine(answers, "s.json"))
            {
                Confinement = new LaunchConfinement.Planned(plan),
                ScratchDir = answers,
            };
            File.WriteAllText(launch.AnswerSchemaFile, "{}");
            var question = new AntigravityConsultant(new AntigravityRuntime()).Build(launch).Request;

            foreach (var request in (ProcessRequest[])[review, question])
            {
                request.Environment.Should().Contain("SSH_CONNECTION", Connection).And.NotContainKey("SSH_AUTH_SOCK");
            }
        }
        finally
        {
            Directory.Delete(answers, recursive: true);
        }
    }

    [Fact]
    public async Task ARealChild_OnTheMinimalList_ReceivesTheSshNames_AndNotTheAgentSocket()
    {
        using var socket = new Variable("SSH_AUTH_SOCK", AgentSocket);
        var request = ConsultantLaunches.ForQuestion(
            new ProcessRequest(FakeCliInvocations.Exe, ["env-names"], AppContext.BaseDirectory)
            {
                Environment = AntigravityEnvironment.For(string.Empty, Host(("SSH_CONNECTION", Connection), ("SSH_CLIENT", Client))),
                Timeout = TimeSpan.FromMinutes(1),
            });

        var result = await new ProcessLauncher().RunAsync(request, TestContext.Current.CancellationToken);

        result.ExitCode.Should().Be(0, "the child said: {0}", result.StdErr);
        var names = result.StdOut.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.TrimEnd('\r')).ToList();
        names.Should().Contain(["SSH_CONNECTION", "SSH_CLIENT"]).And.NotContain("SSH_AUTH_SOCK");
    }

    /// <summary>A variable of THIS process for one test, restored to what it was when the test ends.</summary>
    private sealed class Variable : IDisposable
    {
        private readonly string _name;
        private readonly string? _before;

        public Variable(string name, string value)
        {
            _name = name;
            _before = Environment.GetEnvironmentVariable(name);
            Environment.SetEnvironmentVariable(name, value);
        }

        public void Dispose() => Environment.SetEnvironmentVariable(_name, _before);
    }
}
