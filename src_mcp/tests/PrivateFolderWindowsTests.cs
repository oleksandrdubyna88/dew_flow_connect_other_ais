using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Vibe;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The one type that enters <c>&lt;homes root&gt;\coai-*</c> (D7 of <c>research/PLAN_vibe_live_round_fixes.md</c>, per the security
/// review of 2026-10-15): the folder is made with a protected DACL of the person, SYSTEM and Administrators — or an existing one
/// is verified BY HANDLE (its path, its owner, its DACL), re-ACLed when only its DACL is wrong, and refused when its owner is
/// another — and the handle is held for the reservation's life.
/// </summary>
/// <remarks>
/// Windows only (E1–E8), plus E9 on the Unix legs. Every root is a <c>vh-*</c> folder, never the machine's own. The
/// CI runner is ELEVATED, so a folder it makes may be owned by Administrators rather than the user: E1 asserts the owner is either.
/// </remarks>
[SupportedOSPlatform("windows")]
[Collection("process-privileges")]
public sealed class PrivateFolderWindowsTests : IDisposable
{
    private readonly TempDir _root = TempDir.For("vh-private-");

    public void Dispose() => _root.Dispose();

    private static SecurityIdentifier Me => WindowsIdentity.GetCurrent().User!;
    private static SecurityIdentifier System => new(WellKnownSidType.LocalSystemSid, null);
    private static SecurityIdentifier Admins => new(WellKnownSidType.BuiltinAdministratorsSid, null);
    private static SecurityIdentifier Everyone => new(WellKnownSidType.WorldSid, null);

    private static void OnWindows() => Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows ACLs: the Unix leg is E9");

    private static DirectorySecurity Security(string path) => new DirectoryInfo(path).GetAccessControl();

    private static void Reset(string path, DirectorySecurity security) => new DirectoryInfo(path).SetAccessControl(security);

    private static PrivateFolderOutcome.Opened Opened(PrivateFolderOutcome outcome) =>
        outcome.Should().BeOfType<PrivateFolderOutcome.Opened>(outcome is PrivateFolderOutcome.Refused r ? r.Sentence : string.Empty).Subject;

    /// <summary>The DACL as exactly the three full-control Allow ACEs, container- and object-inheriting, protected.</summary>
    private static void ShouldBeExactlyThePersonSystemAndAdministrators(string path)
    {
        var security = Security(path);
        security.AreAccessRulesProtected.Should().BeTrue("inheritance from the parent is cut");
        var rules = security.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().ToList();
        rules.Select(rule => rule.IdentityReference.Value).Should().BeEquivalentTo([Me.Value, System.Value, Admins.Value]);
        rules.Should().OnlyContain(rule => rule.AccessControlType == AccessControlType.Allow && !rule.IsInherited
            && rule.FileSystemRights == FileSystemRights.FullControl
            && rule.InheritanceFlags == (InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit)
            && rule.PropagationFlags == PropagationFlags.None);
    }

    [Fact]
    public void E2_AFolderWithAnExtraAce_IsMadePrivate_AndTheLogNamesWhoCouldReadIt()
    {
        OnWindows();
        var path = Directory.CreateDirectory(Path.Combine(_root, "coai-vh")).FullName;
        var wide = Security(path);
        wide.AddAccessRule(new FileSystemAccessRule(Everyone, FileSystemRights.ReadAndExecute, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        Reset(path, wide);
        var notes = new List<string>();

        using var held = Opened(PrivateFolder.Open(_root, "coai-vh", notes.Add)).Held;

        ShouldBeExactlyThePersonSystemAndAdministrators(path);
        notes.Should().ContainSingle().Which.Should().Contain(path).And.Contain("made").And.Contain("private").And.Contain("Everyone").And.Contain("read");
    }

    private static FileSystemAccessRule EveryoneReads() =>
        new(Everyone, FileSystemRights.ReadAndExecute, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow);

    /// <summary>A parent that is not ours (an Everyone entry), so the next Open must re-ACL it.</summary>
    private string WideFolder(string name)
    {
        var path = Directory.CreateDirectory(Path.Combine(_root, name)).FullName;
        var wide = Security(path);
        wide.AddAccessRule(EveryoneReads());
        Reset(path, wide);

        return path;
    }

    private static List<FileSystemAccessRule> RulesOf(FileSystemSecurity security) =>
        [.. security.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>()];

    /// <summary>A descendant after the re-ACL: not protected, no explicit entry, exactly the person, SYSTEM and Administrators, all inherited.</summary>
    private static void ShouldInheritExactlyTheThree(FileSystemSecurity security, string what)
    {
        security.AreAccessRulesProtected.Should().BeFalse($"{what} inherits from its parent again");
        var rules = RulesOf(security);
        rules.Select(rule => rule.IdentityReference.Value).Should().BeEquivalentTo([Me.Value, System.Value, Admins.Value], what);
        rules.Should().OnlyContain(rule => rule.IsInherited, $"{what} holds no explicit entry");
    }

    [Fact]
    public void E3b_AnExplicitEntryOnAChild_AndAProtectedChild_AreMadePrivateToo()
    {
        OnWindows();
        var parent = WideFolder("coai-vibe");
        var explicitChild = Path.Combine(parent, "id", "h", "transcript.jsonl");
        var protectedChild = Path.Combine(parent, "id", "h", "protected.jsonl");
        Directory.CreateDirectory(Path.GetDirectoryName(explicitChild)!);
        File.WriteAllText(explicitChild, "the reviewed code");
        File.WriteAllText(protectedChild, "the reviewed code");
        var one = new FileInfo(explicitChild).GetAccessControl();
        one.AddAccessRule(new FileSystemAccessRule(Everyone, FileSystemRights.Read, AccessControlType.Allow));
        new FileInfo(explicitChild).SetAccessControl(one);
        var two = new FileInfo(protectedChild).GetAccessControl();
        two.SetAccessRuleProtection(isProtected: true, preserveInheritance: true);
        two.AddAccessRule(new FileSystemAccessRule(Everyone, FileSystemRights.Read, AccessControlType.Allow));
        new FileInfo(protectedChild).SetAccessControl(two);

        using var held = Opened(PrivateFolder.Open(_root, "coai-vibe")).Held;

        ShouldInheritExactlyTheThree(new FileInfo(explicitChild).GetAccessControl(), "a child with an explicit Everyone entry");
        ShouldInheritExactlyTheThree(new FileInfo(protectedChild).GetAccessControl(), "a child with a protected DACL");
        ShouldInheritExactlyTheThree(new DirectoryInfo(Path.Combine(parent, "id", "h")).GetAccessControl(), "a child folder");
    }

    /// <summary>The real shell with every path it is asked about written down — what proves the walk never crossed the junction.</summary>
    private sealed class Recording(IFolderShell inner) : IFolderShell
    {
        public List<string> Asked { get; } = [];

        public Sid Me => inner.Me;

        public void Create(string path, AclFacts wanted) => inner.Create(path, wanted);

        public ShellOpen Open(string path) => inner.Open(path);

        public string FinalPathOf(IDisposable handle) => inner.FinalPathOf(handle);

        public AclFacts Read(IDisposable handle) => inner.Read(handle);

        public bool Replace(IDisposable handle, AclFacts wanted) => inner.Replace(handle, wanted);

        public string Name(Sid who) => inner.Name(who);

        public AclFacts AclOf(string entry, bool isFolder)
        {
            Asked.Add(entry);

            return inner.AclOf(entry, isFolder);
        }

        public void ResetToInherit(string entry, bool isFolder)
        {
            Asked.Add(entry);
            inner.ResetToInherit(entry, isFolder);
        }
    }
}
