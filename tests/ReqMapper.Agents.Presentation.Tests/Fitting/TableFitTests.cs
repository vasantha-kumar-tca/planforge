using ReqMapper.Agents.Presentation.Fitting;

namespace ReqMapper.Agents.Presentation.Tests.Fitting;

public sealed class TableFitTests
{
    private const double Points = 12;
    private const double TableWidth = 12.13;

    private static readonly string[] _headers = ["Epic", "Task", "Hours"];
    private static readonly bool[] _numeric = [false, false, true];

    private static IReadOnlyList<IReadOnlyList<string>> Rows(params string[][] rows) => [.. rows.Select(row => (IReadOnlyList<string>)row)];

    [Fact]
    public void The_column_widths_add_up_to_the_table_width()
    {
        IReadOnlyList<double> widths = TableFit.ColumnWidths(_headers, _numeric, Rows(["Portal", "Build the login page", "8"], ["Billing", "Integrate the payment provider", "16"]), Points, TableWidth);

        widths.Sum().ShouldBe(TableWidth, 1e-6);
    }

    [Fact]
    public void A_numeric_column_is_as_wide_as_its_widest_value_and_no_wider()
    {
        IReadOnlyList<double> widths = TableFit.ColumnWidths(_headers, _numeric, Rows(["Portal", "Task", "1234.5"]), Points, TableWidth);

        double expected = Math.Max(TextMeasure.Width("Hours", Points, bold: true), TextMeasure.Width("1234.5", Points, bold: false)) + (2 * TableFit.InsetX);
        widths[2].ShouldBe(expected, 1e-6);
    }

    [Fact]
    public void Every_column_is_wide_enough_for_its_bold_header()
    {
        IReadOnlyList<double> widths = TableFit.ColumnWidths(_headers, _numeric, Rows(["P", "T", "1"]), Points, TableWidth);

        for (int column = 0; column < _headers.Length; column++)
        {
            widths[column].ShouldBeGreaterThanOrEqualTo(TextMeasure.Width(_headers[column], Points, bold: true) + (2 * TableFit.InsetX) - 1e-6);
        }
    }

    [Fact]
    public void A_column_with_longer_text_gets_more_of_the_width()
    {
        IReadOnlyList<double> widths = TableFit.ColumnWidths(_headers, _numeric, Rows(["A", string.Join(' ', Enumerable.Repeat("long task description", 8)), "8"]), Points, TableWidth);

        widths[1].ShouldBeGreaterThan(widths[0]);
    }

    [Fact]
    public void A_row_is_one_line_tall_plus_the_insets_when_its_text_is_short()
    {
        double height = TableFit.RowHeight(["A", "B", "1"], [3, 3, 1], Points, bold: false);

        height.ShouldBe(TextMeasure.LinesHeight(1, Points) + (2 * TableFit.InsetY), 1e-9);
    }

    [Fact]
    public void A_row_is_as_tall_as_its_tallest_cell()
    {
        double[] widths = [2, 2, 1];
        string tall = string.Join(' ', Enumerable.Repeat("wrapping", 20));

        double height = TableFit.RowHeight(["A", tall, "1"], widths, Points, bold: false);

        int lines = TextMeasure.LineCount(tall, Points, bold: false, 2 - (2 * TableFit.InsetX));
        lines.ShouldBeGreaterThan(1);
        height.ShouldBe(TextMeasure.LinesHeight(lines, Points) + (2 * TableFit.InsetY), 1e-9);
    }

    [Fact]
    public void A_measured_table_has_a_header_height_and_one_height_per_row()
    {
        TableLayout layout = TableFit.Fit(_headers, _numeric, Rows(["A", "B", "1"], ["C", "D", "2"], ["E", "F", "3"]), Points, TableWidth);

        layout.RowHeights.Count.ShouldBe(3);
        layout.HeaderHeight.ShouldBeGreaterThan(0);
        layout.TotalHeight.ShouldBe(layout.HeaderHeight + layout.RowHeights.Sum(), 1e-9);
        layout.TotalWidth.ShouldBe(TableWidth, 1e-6);
    }

    [Fact]
    public void An_empty_table_still_has_its_header()
    {
        TableLayout layout = TableFit.Fit(_headers, _numeric, [], Points, TableWidth);

        layout.RowHeights.ShouldBeEmpty();
        layout.TotalHeight.ShouldBe(layout.HeaderHeight, 1e-9);
    }
}
