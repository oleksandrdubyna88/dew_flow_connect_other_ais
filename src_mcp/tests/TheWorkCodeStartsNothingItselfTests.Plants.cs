using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The plants of the security verify of epoch 3 E5 s6 t2 (<c>RESULTS_e5_s6_t2_security_verify.md</c>, E5-M13 to E5-M18, E5-S49, E5-S50): each one is a change that breaks a rule of SPEC section I and, before this file, left the scans green. A plant is made in a temporary
/// copy of the files the scans read (the copy passes the scan first: <see cref="OverACopy"/>), and the scan must say something about it. One Fact for each family; a plant that was NOT caught is named in the message, so a red run shows which.
/// </summary>
public sealed partial class TheWorkCodeStartsNothingItselfTests
{
    private const string Planted = "src_mcp/src/Server/Work/Planted.cs";

    private sealed record PlantCase(string Name, string Key, Action<string> Make);

    /// <summary>Adds <paramref name="text"/> to the end of a real file; the file is copied from the repository first when the copy does not hold it (a file the old scans did not read).</summary>
    private static void AddTo(string root, string path, string text)
    {
        var target = Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(target))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(Path.Combine(ProductionSources.RepositoryRoot(), path.Replace('/', Path.DirectorySeparatorChar)), target);
        }

        File.AppendAllText(target, text);
    }

    private static PlantCase Add(string name, string key, string path, string text) => new(name, key, root => AddTo(root, path, text));

    private static PlantCase New(string name, string key, string path, string text) => new(name, key, root => Plant(root, path, text));
}
