using System.Security.Cryptography;

namespace CoaiMcp.Server;

/// <summary>SHA-256 of a stream in blocks, telling a counter about each block as it is read, so a long local hash is progress for the stall limit (code gate of E1, fix 6).</summary>
internal static class BackupHashing
{
    private const int Block = 80 * 1024;

    public static string Sha256(Stream input, Action<int>? onBytes)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[Block];
        int got;
        while ((got = input.Read(buffer, 0, buffer.Length)) > 0)
        {
            hash.AppendData(buffer, 0, got);
            onBytes?.Invoke(got);
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }
}
