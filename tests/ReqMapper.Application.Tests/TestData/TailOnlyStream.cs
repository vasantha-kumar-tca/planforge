namespace ReqMapper.Application.Tests.TestData;

/// <summary>
/// A stream that throws when anything but the first bytes (the sniffing window) or the last
/// <c>tailBytes</c> are read. It proves a reader looked at the end record alone.
/// </summary>
internal sealed class TailOnlyStream(byte[] content, int tailBytes, int headBytes = 8 * 1024) : MemoryStream(content)
{
    public override int Read(byte[] buffer, int offset, int count)
    {
        EnsureAllowed(count);
        return base.Read(buffer, offset, count);
    }

    // MemoryStream's own span overload calls back into Read(byte[]...) in a derived type, so route it there.
    public override int Read(Span<byte> buffer)
    {
        byte[] temporary = new byte[buffer.Length];
        int read = Read(temporary, 0, temporary.Length);
        temporary.AsSpan(0, read).CopyTo(buffer);
        return read;
    }

    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(Read(buffer.Span));

    private void EnsureAllowed(int count)
    {
        long end = Position + count;
        bool inHead = end <= headBytes;
        bool inTail = Position >= Length - tailBytes;
        if (!inHead && !inTail)
        {
            throw new InvalidOperationException($"Read bytes {Position}..{end} of {Length}, which is neither the head nor the end record.");
        }
    }
}
