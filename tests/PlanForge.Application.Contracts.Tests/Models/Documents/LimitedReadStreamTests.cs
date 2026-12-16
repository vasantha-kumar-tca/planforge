using PlanForge.Application.Contracts.Models.Documents;

namespace PlanForge.Application.Contracts.Tests.Models.Documents;

public sealed class LimitedReadStreamTests
{
    private const int Limit = 10;

    [Fact]
    public async Task A_source_exactly_at_the_limit_is_served_whole_and_is_not_over_the_limit()
    {
        using var source = new MemoryStream(new byte[Limit]);
        await using var limited = new LimitedReadStream(source, Limit);

        long served = await ReadToEndAsync(limited);

        served.ShouldBe(Limit);
        limited.ExceededLimit.ShouldBeFalse();
    }

    [Fact]
    public async Task A_source_one_byte_over_the_limit_is_detected()
    {
        using var source = new MemoryStream(new byte[Limit + 1]);
        await using var limited = new LimitedReadStream(source, Limit);

        long served = await ReadToEndAsync(limited);

        served.ShouldBe(Limit + 1);
        limited.ExceededLimit.ShouldBeTrue();
    }

    [Fact]
    public async Task A_huge_source_is_read_no_further_than_one_byte_past_the_limit()
    {
        using var source = new MemoryStream(new byte[1_000]);
        await using var limited = new LimitedReadStream(source, Limit);

        await ReadToEndAsync(limited);

        source.Position.ShouldBe(Limit + 1);
        limited.ExceededLimit.ShouldBeTrue();
    }

    [Fact]
    public void Synchronous_reads_obey_the_same_limit()
    {
        using var source = new MemoryStream(new byte[100]);
        using var limited = new LimitedReadStream(source, Limit);
        byte[] buffer = new byte[100];

        int first = limited.Read(buffer, 0, buffer.Length);
        int second = limited.Read(buffer, 0, buffer.Length);

        first.ShouldBe(Limit + 1);
        second.ShouldBe(0);
        limited.ExceededLimit.ShouldBeTrue();
    }

    [Fact]
    public async Task The_bytes_read_so_far_are_counted()
    {
        using var source = new MemoryStream(new byte[100]);
        await using var limited = new LimitedReadStream(source, Limit);
        byte[] buffer = new byte[4];

        await limited.ReadExactlyAsync(buffer, TestContext.Current.CancellationToken);
        limited.BytesRead.ShouldBe(4);

        await ReadToEndAsync(limited);
        limited.BytesRead.ShouldBe(Limit + 1);
    }

    [Fact]
    public async Task An_empty_source_is_not_over_the_limit()
    {
        using var source = new MemoryStream();
        await using var limited = new LimitedReadStream(source, Limit);

        long served = await ReadToEndAsync(limited);

        served.ShouldBe(0);
        limited.ExceededLimit.ShouldBeFalse();
    }

    [Fact]
    public async Task Disposing_it_leaves_the_source_open()
    {
        using var source = new MemoryStream(new byte[Limit]);
        var limited = new LimitedReadStream(source, Limit);

        await limited.DisposeAsync();

        source.CanRead.ShouldBeTrue();
    }

    [Fact]
    public void It_can_only_be_read_forward()
    {
        using var source = new MemoryStream();
        using var limited = new LimitedReadStream(source, Limit);

        limited.CanRead.ShouldBeTrue();
        limited.CanSeek.ShouldBeFalse();
        limited.CanWrite.ShouldBeFalse();
        Should.Throw<NotSupportedException>(() => limited.Seek(0, SeekOrigin.Begin));
    }

    private static async Task<long> ReadToEndAsync(Stream stream)
    {
        using var copy = new MemoryStream();
        await stream.CopyToAsync(copy, TestContext.Current.CancellationToken);
        return copy.Length;
    }
}
