using System.Text;
using ReqMapper.Application.Helpers.Documents;

namespace ReqMapper.Application.Tests.Helpers.Documents;

public sealed class TextPreviewReaderTests
{
    private const int Cap = 5;

    [Fact]
    public async Task An_empty_stream_is_empty_text_that_is_not_truncated()
    {
        TextPreview preview = await ReadAsync([]);

        preview.Text.ShouldBeEmpty();
        preview.IsTruncated.ShouldBeFalse();
    }

    [Fact]
    public async Task Text_of_exactly_the_cap_is_returned_whole()
    {
        TextPreview preview = await ReadAsync("abcde"u8.ToArray());

        preview.Text.ShouldBe("abcde");
        preview.IsTruncated.ShouldBeFalse();
    }

    [Fact]
    public async Task Text_one_character_over_the_cap_is_cut_at_the_cap()
    {
        TextPreview preview = await ReadAsync("abcdef"u8.ToArray());

        preview.Text.ShouldBe("abcde");
        preview.IsTruncated.ShouldBeTrue();
    }

    [Fact]
    public async Task A_cut_never_falls_inside_a_surrogate_pair()
    {
        // The emoji is two UTF-16 characters and would start at index 4, the last place under the cap.
        TextPreview preview = await ReadAsync(Encoding.UTF8.GetBytes("abcd\U0001F600ef"));

        preview.Text.ShouldBe("abcd");
        preview.IsTruncated.ShouldBeTrue();
    }

    [Fact]
    public async Task A_utf8_byte_order_mark_is_not_part_of_the_text()
    {
        byte[] withBom = [.. Encoding.UTF8.GetPreamble(), .. "hi"u8.ToArray()];

        TextPreview preview = await ReadAsync(withBom);

        preview.Text.ShouldBe("hi");
    }

    [Fact]
    public async Task Markup_is_returned_as_the_text_it_is()
    {
        TextPreview preview = await ReadAsync("<b>x</b>"u8.ToArray(), maxCharacters: 100);

        preview.Text.ShouldBe("<b>x</b>");
    }

    [Fact]
    public async Task A_cap_of_zero_is_refused()
    {
        await Should.ThrowAsync<ArgumentOutOfRangeException>(() => ReadAsync([], maxCharacters: 0));
    }

    private static Task<TextPreview> ReadAsync(byte[] bytes, int maxCharacters = Cap) =>
        TextPreviewReader.ReadAsync(new MemoryStream(bytes), maxCharacters, TestContext.Current.CancellationToken);
}
