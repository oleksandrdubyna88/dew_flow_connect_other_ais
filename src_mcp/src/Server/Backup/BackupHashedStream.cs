using System.Security.Cryptography;

namespace CoaiMcp.Server;

/// <summary>A read-only stream that hashes and counts every byte read through it: the stored bytes of a file of the backup, whatever is made of them after.</summary>
internal sealed class BackupHashedStream(Stream inner) : Stream
{
    private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

    public long Count { get; private set; }

    /// <summary>The SHA-256 of what has been read, lower-case hex. Reads what is left first, so a decoder that stopped early does not leave bytes out.</summary>
    public string Finish()
    {
        CopyTo(Stream.Null);

        return Convert.ToHexStringLower(_hash.GetHashAndReset());
    }

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) => Take(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer) => Take(buffer);

    private int Take(Span<byte> buffer)
    {
        var got = inner.Read(buffer);
        _hash.AppendData(buffer[..got]);
        Count += got;

        return got;
    }

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
