namespace PlanForge.Application.Contracts.Models.Documents;

/// <summary>
/// Reads at most <c>limit + 1</c> bytes from the source, then reports end of stream and sets
/// <see cref="ExceededLimit"/>. The one extra byte is how a file of exactly the limit is told apart
/// from a bigger one, and it stops us from reading an endless upload. Being over the limit is an
/// expected case, so no exception is thrown. Disposing it leaves the source open.
/// </summary>
public sealed class LimitedReadStream : Stream
{
    private readonly Stream _source;
    private readonly long _limit;
    private long _bytesRead;

    public LimitedReadStream(Stream source, long limit)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegative(limit);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(limit, long.MaxValue);

        _source = source;
        _limit = limit;
    }

    /// <summary>How many bytes the source has delivered so far (one past the limit at most).</summary>
    public long BytesRead => _bytesRead;

    /// <summary>True once the source has delivered more than the limit.</summary>
    public bool ExceededLimit => _bytesRead > _limit;

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        Span<byte> allowed = Allowed(buffer);
        if (allowed.IsEmpty)
        {
            return 0;
        }

        int read = _source.Read(allowed);
        _bytesRead += read;
        return read;
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        Memory<byte> allowed = buffer[..AllowedLength(buffer.Length)];
        if (allowed.IsEmpty)
        {
            return 0;
        }

        int read = await _source.ReadAsync(allowed, cancellationToken);
        _bytesRead += read;
        return read;
    }

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    private Span<byte> Allowed(Span<byte> buffer) => buffer[..AllowedLength(buffer.Length)];

    // One byte past the limit is allowed; after that nothing is.
    private int AllowedLength(int requested) =>
        (int)Math.Min(requested, _limit + 1 - _bytesRead);
}
