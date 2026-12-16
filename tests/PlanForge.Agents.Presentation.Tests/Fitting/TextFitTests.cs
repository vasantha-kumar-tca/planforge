using PlanForge.Agents.Presentation.Fitting;

namespace PlanForge.Agents.Presentation.Tests.Fitting;

public sealed class TextFitTests
{
    private const double Width = 3.0;

    [Fact]
    public void The_first_step_that_fits_is_used()
    {
        TextFitResult result = TextFit.Fit("Short title", [new FitStep(28, 1), new FitStep(24, 2)], bold: true, 6);

        result.Points.ShouldBe(28);
        result.Shortened.ShouldBeFalse();
        result.Text.ShouldBe("Short title");
    }

    [Fact]
    public void A_text_too_long_for_the_first_step_moves_to_the_next()
    {
        string text = string.Join(' ', Enumerable.Repeat("planning", 6));

        TextFitResult result = TextFit.Fit(text, [new FitStep(28, 1), new FitStep(24, 3)], bold: true, 3.5);

        result.Points.ShouldBe(24);
        result.Lines.Count.ShouldBeLessThanOrEqualTo(3);
        result.Shortened.ShouldBeFalse();
    }

    [Fact]
    public void A_text_no_step_holds_is_shortened_with_an_ellipsis_and_fits_the_last_step()
    {
        string text = string.Join(' ', Enumerable.Repeat("planning", 100));

        TextFitResult result = TextFit.Fit(text, [new FitStep(28, 1), new FitStep(24, 2)], bold: true, Width);

        result.Shortened.ShouldBeTrue();
        result.Text.ShouldEndWith("…");
        result.Lines.Count.ShouldBeLessThanOrEqualTo(2);
        TextMeasure.LineCount(result.Text, 24, bold: true, Width).ShouldBeLessThanOrEqualTo(2);
    }

    [Theory]
    [InlineData(1.0, 12, 5)]
    [InlineData(0.1, 12, 1)]
    public void The_lines_that_fit_a_height_are_at_least_one(double height, double points, int expected)
    {
        TextFit.LinesThatFit(height, points).ShouldBe(expected);
    }

    [Fact]
    public void Steps_for_a_height_hold_fewer_lines_at_a_larger_size()
    {
        FitStep[] steps = TextFit.StepsForHeight(1.1, 16, 12);

        steps[0].MaxLines.ShouldBeLessThan(steps[1].MaxLines);
    }

    [Fact]
    public void Shorten_leaves_a_text_that_fits_alone()
    {
        TextFit.Shorten("Fits", 12, bold: false, Width, 2).ShouldBe("Fits");
    }

    [Fact]
    public void Shorten_cuts_at_a_word_boundary()
    {
        string result = TextFit.Shorten(string.Join(' ', Enumerable.Repeat("planning", 60)), 12, bold: false, Width, 2);

        result.ShouldEndWith("…");
        result.TrimEnd('…').ShouldNotEndWith("plan");
    }

    [Fact]
    public void ShortenBefore_always_keeps_the_suffix()
    {
        const string Suffix = " (Potential gap)";
        string result = TextFit.ShortenBefore(string.Join(' ', Enumerable.Repeat("Technology", 60)), Suffix, 12, bold: false, Width, 2);

        result.ShouldEndWith(Suffix);
        TextMeasure.LineCount(result, 12, bold: false, Width).ShouldBeLessThanOrEqualTo(2);
    }

    [Fact]
    public void ShortenBefore_adds_the_suffix_to_a_text_that_fits()
    {
        TextFit.ShortenBefore("Go", " (over)", 12, bold: false, Width, 2).ShouldBe("Go (over)");
    }

    [Theory]
    [InlineData(12, 1, 2.0)]
    [InlineData(12, 2, 3.0)]
    [InlineData(14, 3, 4.5)]
    [InlineData(16, 2, 1.6)]
    public void The_widest_possible_text_still_fits_its_line_cap_after_shortening(double points, int maxLines, double width)
    {
        string worstCase = new('W', 400);

        string shortened = TextFit.Shorten(worstCase, points, bold: false, width, maxLines);

        TextMeasure.LineCount(shortened, points, bold: false, width).ShouldBeLessThanOrEqualTo(maxLines);
        TextMeasure.Wrap(shortened, points, bold: false, width).ShouldAllBe(line => TextMeasure.Width(line, points, bold: false) <= width);
    }

    [Fact]
    public void Titles_at_their_caps_fit_the_title_box_in_the_worst_case()
    {
        FitStep[] steps = [new FitStep(28, 1), new FitStep(24, 2)];

        TextFitResult result = TextFit.Fit(new string('W', 300), steps, bold: true, 12.13);

        result.Lines.Count.ShouldBeLessThanOrEqualTo(2);
        result.Lines.ShouldAllBe(line => TextMeasure.Width(line, result.Points, bold: true) <= 12.13);
    }
}
