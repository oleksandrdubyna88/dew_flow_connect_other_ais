namespace CoaiMcp.Server;

/// <summary>Where one installation's backups live inside the folder a person named (D3 of <c>research/PLAN_data_folder_backup.md</c>): <c>&lt;folder&gt;/coai-backups/&lt;name&gt;/</c>.</summary>
/// <param name="Name">The data side when one is set, else <see cref="DefaultName"/>.</param>
/// <param name="Location">The home's path. Never made by this type — a home is made only by a person's press.</param>
public sealed record BackupHome(string Name, string Location)
{
    public const string DefaultName = "default";

    /// <summary>The folder inside the named one that holds every installation's home.</summary>
    public const string SeriesFolder = "coai-backups";

    /// <summary>The home of the installation whose data side is <paramref name="side"/> (empty: none) inside <paramref name="folder"/>. Pure: no disk is asked.</summary>
    public static BackupHome Of(string folder, string side)
    {
        var name = NameOf(side);

        return new BackupHome(name, Path.Combine(folder, SeriesFolder, name));
    }

    /// <summary>The name for a data side (empty: none).</summary>
    public static string NameOf(string side) => side.Length > 0 ? side : DefaultName;
}
