using ReqMapper.Agents.Presentation.Fitting;
using ReqMapper.Agents.Presentation.Planning;

namespace ReqMapper.Agents.Presentation.Tests.Planning;

public sealed class DeckPaginatorTests
{
    private static TableLayout Layout(params double[] rows) => new([10], 0.5, rows);

    [Fact]
    public void A_table_with_no_rows_has_no_pages()
    {
        DeckPaginator.Paginate(Layout(), 5, 5).ShouldBeEmpty();
    }

    [Fact]
    public void Rows_that_fit_make_one_page()
    {
        DeckPaginator.Paginate(Layout(1, 1, 1), 4, 4).ShouldBe([new RowPage(0, 3)]);
    }

    [Fact]
    public void A_row_exactly_at_the_bottom_stays_on_the_page()
    {
        // header 0.5 + 3 rows of 1 = 3.5
        DeckPaginator.Paginate(Layout(1, 1, 1), 3.5, 3.5).ShouldBe([new RowPage(0, 3)]);
    }

    [Fact]
    public void A_row_that_would_cross_the_bottom_starts_the_next_page()
    {
        DeckPaginator.Paginate(Layout(1, 1, 1), 3.49, 3.49).ShouldBe([new RowPage(0, 2), new RowPage(2, 1)]);
    }

    [Fact]
    public void The_first_page_may_be_shorter_than_the_later_pages()
    {
        DeckPaginator.Paginate(Layout(1, 1, 1, 1, 1), 2.5, 4.5).ShouldBe([new RowPage(0, 2), new RowPage(2, 3)]);
    }

    [Fact]
    public void A_row_taller_than_a_page_still_gets_a_page_of_its_own()
    {
        DeckPaginator.Paginate(Layout(9, 1), 3, 3).ShouldBe([new RowPage(0, 1), new RowPage(1, 1)]);
    }

    [Fact]
    public void Every_row_lands_on_exactly_one_page()
    {
        double[] rows = [.. Enumerable.Range(0, 57).Select(index => 0.3 + ((index % 4) * 0.2))];

        IReadOnlyList<RowPage> pages = DeckPaginator.Paginate(Layout(rows), 4, 5);

        pages.Sum(page => page.Count).ShouldBe(rows.Length);
        pages.Select(page => page.Start).ShouldBe([.. pages.Select((_, index) => pages.Take(index).Sum(previous => previous.Count))]);
    }
}
