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
