using System.Buffers.Binary;
using Microsoft.Win32.SafeHandles;

namespace CoaiMcp;

/// <summary>
/// Whether a commit is an object of a repository, read from its object folder without starting git (<see cref="PlanRepository"/>): a loose object is the file <c>objects/ab/cdef…</c>; a packed one is
/// a name in a pack index (<c>objects/pack/*.idx</c>, <c>gitformat-pack</c>: version 2, or the older version 1). Only the fan-out table and the sorted names are read, by a binary search; a pack
/// index that cannot be read, or whose counts do not fit its size, holds nothing.
/// </summary>
internal sealed class GitObjectNames(string objectsFolder)
{
    private const int FanOutEntries = 256;
    private const int FanOutBytes = FanOutEntries * 4;
    private const int VersionTwoHeader = 8;
    private const int VersionOneEntryPrefix = 4;
    private static readonly byte[] VersionTwoMagic = [0xff, 0x74, 0x4f, 0x63];

    private List<string>? _indexes;

    /// <summary>Whether <paramref name="name"/> (40 hex digits, or 64 for a SHA-256 repository) is an object here. Anything that is not such a name is not.</summary>
    internal bool Has(string name)
    {
        if (name.Length is not (40 or 64) || !name.All(char.IsAsciiHexDigit))
        {
            return false;
        }

        var lower = name.ToLowerInvariant();
        if (File.Exists(Path.Combine(objectsFolder, lower[..2], lower[2..])))
        {
            return true;
        }

        var bytes = Convert.FromHexString(lower);

        return Indexes().Any(index => Holds(index, bytes));
    }

    private List<string> Indexes()
    {
        if (_indexes is null)
        {
            var pack = Path.Combine(objectsFolder, "pack");
            try
            {
                _indexes = Directory.Exists(pack) ? [.. Directory.EnumerateFiles(pack, "*.idx")] : [];
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _indexes = [];
            }
        }

        return _indexes;
    }

    private static bool Holds(string index, byte[] name)
    {
        try
        {
            using var file = File.OpenHandle(index);
            var length = RandomAccess.GetLength(file);
            var head = new byte[VersionTwoHeader];
            if (RandomAccess.Read(file, head, 0) != head.Length)
            {
                return false;
            }

            var two = head.AsSpan(0, 4).SequenceEqual(VersionTwoMagic) && BinaryPrimitives.ReadUInt32BigEndian(head.AsSpan(4)) == 2;
            var fanOut = two ? VersionTwoHeader : 0;
            var (prefix, stride) = two ? (0, name.Length) : (VersionOneEntryPrefix, VersionOneEntryPrefix + name.Length);
            var first = fanOut + FanOutBytes;

            return Search(file, length, name, fanOut, first, prefix, stride);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>The binary search over the names that start with the name's first byte (the fan-out gives their range).</summary>
    private static bool Search(SafeFileHandle file, long length, byte[] name, int fanOut, long first, int prefix, int stride)
    {
        var low = name[0] == 0 ? 0 : Count(file, fanOut, name[0] - 1);
        var high = Count(file, fanOut, name[0]);
        var total = Count(file, fanOut, FanOutEntries - 1);
        if (low < 0 || high < low || total < high || first + (total * stride) > length)
        {
            return false;
        }

        var probe = new byte[name.Length];
        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            RandomAccess.Read(file, probe, first + (middle * stride) + prefix);
            var order = probe.AsSpan().SequenceCompareTo(name);
            if (order == 0)
            {
                return true;
            }

            (low, high) = order < 0 ? (middle + 1, high) : (low, middle);
        }

        return false;
    }

    /// <summary>The fan-out count at <paramref name="at"/>: how many names start with a byte no greater than it; -1 when it cannot be read.</summary>
    private static long Count(SafeFileHandle file, int fanOut, int at)
    {
        var word = new byte[4];

        return RandomAccess.Read(file, word, fanOut + (at * 4L)) == 4 ? BinaryPrimitives.ReadUInt32BigEndian(word) : -1;
    }
}
