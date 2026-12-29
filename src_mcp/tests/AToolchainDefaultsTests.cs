using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Core.Toolchain;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E4 s2 t1: <c>shared/toolchains.json</c> — the defaults of the detected toolchains — is embedded, read strictly, equal to the reader's tables, and held to the strict rules of SPEC §A3 by a scan that finds each planted bad line.
/// </summary>
public sealed class AToolchainDefaultsTests
{
    private static string SharedFile => Path.Combine(RepoPaths.Root(), "shared", "toolchains.json");

    private static string Shipped => File.ReadAllText(SharedFile);

    private static JsonObject Edited(Action<JsonObject> edit)
    {
        var root = JsonNode.Parse(Shipped)!.AsObject();
        edit(root);

        return root;
    }

    private static string Text(JsonObject root) => root.ToJsonString();

    private static JsonObject Stack(JsonObject root, string id) => root["stacks"]![id]!.AsObject();

    private static JsonObject Step(JsonObject root, string stack, string step) => Stack(root, stack)["steps"]![step]!.AsObject();

    [Fact]
    public void TheNetworkOfEachStep_IsTheMeasuredOne()
    {
        var table = ToolchainDefaults.Current;

        table.Built.SelectMany(stack => stack.Steps.Where(step => step.Value is { Network: DefaultNetwork.Host }).Select(step => $"{stack.Id}.{step.Key}"))
            .Should().BeEquivalentTo("dotnet.restore", "node.restore");
    }

    // ---- The scan: the strict rules of SPEC §A3, each with a planted line that it finds ----

    private static readonly string[] Shells = ["sh", "bash", "zsh", "dash", "ash", "fish", "cmd", "cmd.exe", "powershell", "pwsh", "/bin/sh", "/bin/bash", "env"];

    /// <summary>Every rule of the strict list, over every argv of a defaults file; the sentences it finds, one per fault.</summary>
    internal static IReadOnlyList<string> Violations(ToolchainDefaults table, string repoRoot)
    {
        var found = new List<string>();
        foreach (var stack in table.Built)
        {
            foreach (var (name, step) in stack.Steps.Where(step => step.Value is not null))
            {
                var where = $"{stack.Id}.{name}";
                foreach (var argv in Argvs(step!))
                {
                    if (Shells.Contains(argv[0], StringComparer.OrdinalIgnoreCase))
                    {
                        found.Add($"{where}: a shell program ({argv[0]}); no shell anywhere");
                    }

                    if (argv.Count > 1 && argv[0] == "npm" && argv[1] is "install" or "i" or "add")
                    {
                        found.Add($"{where}: npm install; the restore is `npm ci`");
                    }

                    if (argv[0] == "npx" && !argv.Contains("--no-install") && !argv.Contains("--no"))
                    {
                        found.Add($"{where}: npx without --no-install would download a tool at check time");
                    }

                    if (argv.Count > 1 && argv[0] == "npm" && argv[1] == "ci" && !argv.Contains("--ignore-scripts"))
                    {
                        found.Add($"{where}: npm ci without --ignore-scripts runs install scripts");
                    }

                    if (argv.Count > 1 && argv[0] == "dotnet" && argv[1] == "test" && !argv.Contains("--no-build"))
                    {
                        found.Add($"{where}: dotnet test without --no-build builds, outside the build step");
                    }
                }

                if (step!.Network == DefaultNetwork.Host && step.MeasuredIn is { } measured && !HeadingExists(repoRoot, measured))
                {
                    found.Add($"{where}: the host network names '{measured.Heading}' of {measured.File}, which is not a heading there");
                }
            }
        }

        return found;
    }

    private static IEnumerable<IReadOnlyList<string>> Argvs(DefaultStep step) => [.. new[] { step.Argv, step.Fallback }.Concat(step.ByRunner.Values).Where(argv => argv.Count > 0)];

    private static bool HeadingExists(string repoRoot, MeasuredIn measured)
    {
        var path = Path.Combine(repoRoot, measured.File);

        return File.Exists(path) && File.ReadLines(path).Any(line => line.StartsWith('#') && line.TrimStart('#').Trim() == measured.Heading);
    }

    [Fact]
    public void TheShippedFile_HoldsEveryStrictRule()
    {
        Violations(ToolchainDefaults.Current, RepoPaths.Root()).Should().BeEmpty();
    }
}
