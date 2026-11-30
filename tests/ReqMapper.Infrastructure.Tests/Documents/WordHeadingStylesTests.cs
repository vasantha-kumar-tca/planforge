using System.Text;
using ReqMapper.Infrastructure.Documents;

namespace ReqMapper.Infrastructure.Tests.Documents;

public sealed class WordHeadingStylesTests
{
    private const string WordNamespace = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

    [Fact]
    public void A_style_named_heading_n_is_a_heading_of_level_n()
    {
        WordHeadingStyles styles = Read(Style("Heading2", "heading 2"));

        styles.LevelOf("Heading2").ShouldBe(2);
    }

    [Fact]
    public void A_localised_style_id_is_found_through_the_built_in_name()
    {
        WordHeadingStyles styles = Read(Style("berschrift2", "heading 2"));

        styles.LevelOf("berschrift2").ShouldBe(2);
    }

    [Fact]
    public void The_built_in_name_is_matched_whatever_its_case()
    {
        WordHeadingStyles styles = Read(Style("Heading1", "Heading 1"));

        styles.LevelOf("Heading1").ShouldBe(1);
    }

    [Fact]
    public void A_style_with_an_outline_level_is_a_heading_one_level_deeper_than_the_zero_based_value()
    {
        WordHeadingStyles styles = Read(Style("Chapter", "Chapter title", outlineLevel: 0), Style("Section", "Section title", outlineLevel: 1));

        styles.LevelOf("Chapter").ShouldBe(1);
        styles.LevelOf("Section").ShouldBe(2);
    }

    [Fact]
    public void An_outline_level_of_body_text_is_not_a_heading()
    {
        WordHeadingStyles styles = Read(Style("Plain", "Plain", outlineLevel: 9));

        styles.LevelOf("Plain").ShouldBeNull();
    }

    [Theory]
    [InlineData("Normal")]
    [InlineData("heading")]
    [InlineData("heading x")]
    [InlineData("heading 0")]
    [InlineData("Heading Text")]
    public void Other_styles_are_body_text(string styleName)
    {
        WordHeadingStyles styles = Read(Style("Other", styleName));

        styles.LevelOf("Other").ShouldBeNull();
    }

    [Fact]
    public void An_unknown_or_missing_style_id_is_body_text()
    {
        WordHeadingStyles styles = Read(Style("Heading1", "heading 1"));

        styles.LevelOf("Nothing").ShouldBeNull();
        styles.LevelOf(null).ShouldBeNull();
    }

    [Fact]
    public void A_document_without_a_styles_part_has_no_headings()
    {
        WordHeadingStyles.None.LevelOf("Heading1").ShouldBeNull();
    }

    private const int MaxElementCharacters = 1_000_000;

    private static WordHeadingStyles Read(params string[] styles)
    {
        string xml = $"<w:styles xmlns:w=\"{WordNamespace}\"><w:docDefaults/>{string.Concat(styles)}</w:styles>";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        return WordHeadingStyles.Read(stream, MaxElementCharacters);
    }

    private static string Style(string id, string name, int? outlineLevel = null)
    {
        string outline = outlineLevel is int level ? $"<w:pPr><w:outlineLvl w:val=\"{level}\"/></w:pPr>" : string.Empty;
        return $"<w:style w:type=\"paragraph\" w:styleId=\"{id}\"><w:name w:val=\"{name}\"/>{outline}</w:style>";
    }
}
