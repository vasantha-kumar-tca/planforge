using PlanForge.Domain.Documents;

namespace PlanForge.Domain.Tests.Documents;

public sealed class SourceLocationTests
{
    [Fact]
    public void A_text_location_has_a_heading_path_and_lines_but_no_page_or_slide()
    {
        var location = new SourceLocation("Billing > Invoices", 10, 42);

        location.HeadingPath.ShouldBe("Billing > Invoices");
        location.StartLine.ShouldBe(10);
        location.EndLine.ShouldBe(42);
        location.PageNumber.ShouldBeNull();
        location.SlideNumber.ShouldBeNull();
    }

    [Fact]
    public void A_location_before_the_first_heading_has_no_heading_path()
    {
        new SourceLocation(null, 1, 1).HeadingPath.ShouldBeNull();
    }

    [Fact]
    public void A_location_can_carry_a_page_and_a_slide()
    {
        var location = new SourceLocation(null, 1, 5, pageNumber: 3, slideNumber: 2);

        location.PageNumber.ShouldBe(3);
        location.SlideNumber.ShouldBe(2);
    }

    [Fact]
    public void A_single_line_chunk_starts_and_ends_on_the_same_line()
    {
        new SourceLocation(null, 7, 7).EndLine.ShouldBe(7);
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(-1, 5)]
    [InlineData(5, 4)]
    public void Lines_below_1_or_an_end_before_the_start_are_a_programmer_error(int start, int end)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new SourceLocation(null, start, end));
    }

    [Fact]
    public void A_heading_path_of_exactly_the_maximum_length_is_accepted()
    {
        string headingPath = new('h', SourceLocation.MaxHeadingPathLength);

        new SourceLocation(headingPath, 1, 1).HeadingPath.ShouldBe(headingPath);
    }

    [Fact]
    public void A_heading_path_longer_than_the_maximum_is_a_programmer_error()
    {
        string headingPath = new('h', SourceLocation.MaxHeadingPathLength + 1);

        Should.Throw<ArgumentOutOfRangeException>(() => new SourceLocation(headingPath, 1, 1));
    }

    [Fact]
    public void A_page_below_1_is_a_programmer_error()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new SourceLocation(null, 1, 1, pageNumber: 0));
    }

    [Fact]
    public void A_slide_below_1_is_a_programmer_error()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new SourceLocation(null, 1, 1, slideNumber: 0));
    }
}
