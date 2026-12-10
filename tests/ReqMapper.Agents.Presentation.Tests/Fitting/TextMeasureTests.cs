using ReqMapper.Agents.Presentation.Fitting;

namespace ReqMapper.Agents.Presentation.Tests.Fitting;

public sealed class TextMeasureTests
{
    [Fact]
    public void A_wider_character_makes_a_wider_text()
    {
        TextMeasure.Width("WWWW", 12, bold: false).ShouldBeGreaterThan(TextMeasure.Width("iiii", 12, bold: false));
    }

    [Fact]
    public void Bold_text_is_wider_than_regular_text()
    {
        TextMeasure.Width("Utilisation", 12, bold: true).ShouldBeGreaterThan(TextMeasure.Width("Utilisation", 12, bold: false));
    }

    [Fact]
    public void Width_grows_with_the_font_size()
    {
        TextMeasure.Width("Plan", 24, bold: false).ShouldBe(TextMeasure.Width("Plan", 12, bold: false) * 2, 1e-9);
    }

    [Fact]
    public void A_line_is_one_point_two_times_the_font_size_tall()
    {
        TextMeasure.LineHeight(36).ShouldBe(0.6, 1e-9);
        TextMeasure.LinesHeight(3, 36).ShouldBe(1.8, 1e-9);
    }

    [Fact]
    public void Empty_text_has_no_lines()
    {
        TextMeasure.Wrap(string.Empty, 12, bold: false, 3).ShouldBeEmpty();
    }

    [Fact]
    public void Text_that_fits_stays_on_one_line()
    {
        TextMeasure.Wrap("Short text", 12, bold: false, 5).ShouldBe(["Short text"]);
    }

    [Fact]
    public void Text_wraps_at_a_space_when_the_next_word_does_not_fit()
    {
        double width = TextMeasure.Width("alpha beta", 12, bold: false) + 0.01;

        TextMeasure.Wrap("alpha beta gamma", 12, bold: false, width).ShouldBe(["alpha beta", "gamma"]);
    }

    [Fact]
    public void A_word_wider_than_the_line_breaks_after_a_slash_or_dot_else_by_character()
    {
        double width = TextMeasure.Width("src/Agents/", 12, bold: false) + 0.01;

        IReadOnlyList<string> byPath = TextMeasure.Wrap("src/Agents/Presentation.Rendering", 12, bold: false, width);
        IReadOnlyList<string> byCharacter = TextMeasure.Wrap(new string('W', 40), 12, bold: false, 1);

        byPath.Count.ShouldBeGreaterThan(1);
        byPath[0].ShouldEndWith("/");
        byCharacter.Count.ShouldBeGreaterThan(1);
        string.Concat(byCharacter).ShouldBe(new string('W', 40));
        byCharacter.ShouldAllBe(line => TextMeasure.Width(line, 12, bold: false) <= 1);
    }

    [Fact]
    public void No_wrapped_line_is_wider_than_the_box()
    {
        const double Width = 2.5;
        string text = string.Join(' ', Enumerable.Repeat("WWWW mmmm iiii", 20));

        TextMeasure.Wrap(text, 14, bold: true, Width).ShouldAllBe(line => TextMeasure.Width(line, 14, bold: true) <= Width);
    }

    [Fact]
    public void The_line_count_is_the_number_of_wrapped_lines()
    {
        string text = string.Join(' ', Enumerable.Repeat("word", 50));

        TextMeasure.LineCount(text, 12, bold: false, 2).ShouldBe(TextMeasure.Wrap(text, 12, bold: false, 2).Count);
    }
}
