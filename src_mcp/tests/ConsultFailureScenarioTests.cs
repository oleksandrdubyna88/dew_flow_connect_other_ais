using System.Diagnostics;
using System.Text.Json;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A consultation turn that fails says WHICH failure it was and what to do about it — to the caller, on
/// the record, in the database and in the caller kind's health file — and a failure that was not the
/// caller's doing gives the call back.
/// </summary>
/// <remarks>
/// <para>Epic 2 of PLAN_the_consultant_works_on_every_vendor.md. Before it, every failed turn was one of a
/// handful of sentences, classified nowhere and persisted nowhere the panel could read; an empty answer
/// told the caller to "try once more with a sharper problem statement" whatever had actually happened,
/// and the call it had spent stayed spent.</para>
/// <para>The whole <c>consult</c> flow over the fake CLI standing in for codex (the shipped legacy map),
/// with the real launcher — a deadline is reproduced by a decorator that lifts the launch's OWN timeout,
/// so only the turn's deadline can end it, which is what the real launcher reports as a cancelled kill.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class ConsultFailureScenarioTests : ConsultScenarioBase
{
    private static void Fails(string stderr, int exit, string? stdout = null)
    {
        Environment.SetEnvironmentVariable("FAKECLI_OUTFILE_TEXT", null);
        Environment.SetEnvironmentVariable("FAKECLI_STDOUT", stdout);
        Environment.SetEnvironmentVariable("FAKECLI_STDERR", stderr);
        Environment.SetEnvironmentVariable("FAKECLI_EXIT", exit.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    private JsonElement RecordFile() =>
        JsonDocument.Parse(File.ReadAllText(Directory.EnumerateFiles(Path.Combine(_data, "consultations"), "*.json").Single())).RootElement;

    private static string Field(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.GetString() ?? string.Empty : string.Empty;

    private string HealthFile(string name) => Path.Combine(_data, "consultations", "health", name);

    [Fact]
    public async Task WhatAVendorSaid_IsRedacted_BeforeItIsWrittenAnywhere()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        const string Secret = "abcdefghijklmnopqrstuvwxyz0123456789";
        Fails($"error: unknown option '--restricted' (Authorization: Bearer {Secret})", 1);

        var refused = Refusal(await Consult(Service(), "why is the count wrong"));

        refused.Should().NotContain(Secret).And.Contain("[redacted]");
        File.ReadAllText(Directory.EnumerateFiles(Path.Combine(_data, "consultations"), "*.json").Single()).Should().NotContain(Secret);
        File.ReadAllText(HealthFile("claude.failure.json")).Should().NotContain(Secret);
        Directory.EnumerateFiles(Path.Combine(_data, "unparseable"), "*", SearchOption.AllDirectories)
            .Should().NotBeEmpty().And.OnlyContain(file => !File.ReadAllText(file).Contains(Secret));
    }

    /// <summary>A directory this process cannot list — an ACL deny on Windows, mode 000 elsewhere — undone on dispose.</summary>
    private sealed class Unreadable : IDisposable
    {
        private readonly string _dir;
        private readonly System.Security.AccessControl.FileSystemAccessRule? _rule;

        private Unreadable(string dir, System.Security.AccessControl.FileSystemAccessRule? rule)
        {
            _dir = dir;
            _rule = rule;
        }

        public static Unreadable Make(string dir)
        {
            if (OperatingSystem.IsWindows())
            {
                var rule = new System.Security.AccessControl.FileSystemAccessRule(
                    System.Security.Principal.WindowsIdentity.GetCurrent().User!,
                    System.Security.AccessControl.FileSystemRights.ListDirectory,
                    System.Security.AccessControl.AccessControlType.Deny);
                var info = new DirectoryInfo(dir);
                var acl = info.GetAccessControl();
                acl.AddAccessRule(rule);
                info.SetAccessControl(acl);

                return Proven(new Unreadable(dir, rule));
            }

            File.SetUnixFileMode(dir, UnixFileMode.None);

            return Proven(new Unreadable(dir, null));
        }

        /// <summary>
        /// A fixture the code does not reject proves nothing, so a machine where the denial does not bite SKIPS the test
        /// rather than passing it or failing it: as root a mode bites nobody, and the release workflow's Windows runners
        /// list a directory their own account was denied (mcp-v0.42.0's build, 2026-10-03). The denial is undone first.
        /// </summary>
        private static Unreadable Proven(Unreadable made)
        {
            bool bites;
            try
            {
                bites = Bites(made._dir);
            }
            catch
            {
                // Any other failure of the probe must not leave the denial behind (CodeRabbit, #667).
                made.Dispose();
                throw;
            }

            if (!bites)
            {
                made.Dispose();
                Assert.Skip("this machine lists a directory its own account was denied (root, or an elevated runner), so the fixture cannot bite");
            }

            return made;
        }

        private static bool Bites(string dir)
        {
            try
            {
                _ = Directory.EnumerateFiles(dir).ToList();

                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return true;
            }
        }

        public void Dispose()
        {
            if (OperatingSystem.IsWindows() && _rule is { } rule)
            {
                var info = new DirectoryInfo(_dir);
                var acl = info.GetAccessControl();
                acl.RemoveAccessRule(rule);
                info.SetAccessControl(acl);

                return;
            }

            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(_dir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }
    }
}
