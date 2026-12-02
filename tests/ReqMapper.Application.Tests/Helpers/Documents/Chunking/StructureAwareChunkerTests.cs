using System.Diagnostics;
using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Application.Helpers.Documents.Chunking;
using ReqMapper.Domain.Documents;

namespace ReqMapper.Application.Tests.Helpers.Documents.Chunking;

public sealed class StructureAwareChunkerTests
{
    private const int Budget = 100;
    private const int Overlap = 20;

    private static readonly ChunkingSettings _settings = new(Budget, Overlap);

    [Fact]
    public void Whitespace_only_text_gives_no_chunks()
    {
        List<ChunkDraft> chunks = Chunk(Part(Line(1, "   "), Line(2, ""), Line(3, "\t")));

        chunks.ShouldBeEmpty();
    }

    [Fact]
    public void A_document_without_parts_gives_no_chunks()
    {
        new StructureAwareChunker(_settings).Finish().ShouldBeEmpty();
    }

    [Fact]
    public void Small_sections_are_merged_up_to_the_budget_with_the_first_heading_path()
    {
        List<ChunkDraft> chunks = Chunk(Part(
            Line(1, "Billing", 1),
            Line(2, "Invoices are monthly."),
            Line(3, "Payments", 2),
            Line(4, "Cards only.")));

        ChunkDraft chunk = chunks.ShouldHaveSingleItem();
        chunk.Text.ShouldContain("Invoices are monthly.");
        chunk.Text.ShouldContain("Cards only.");
        chunk.Location.HeadingPath.ShouldBe("Billing");
        chunk.Location.StartLine.ShouldBe(1);
        chunk.Location.EndLine.ShouldBe(4);
    }

    [Fact]
    public void A_new_section_starts_a_new_chunk_when_it_would_not_fit()
    {
        string body = new('a', 60);

        List<ChunkDraft> chunks = Chunk(Part(
            Line(1, "First", 1),
            Line(2, body),
            Line(3, "Second", 1),
            Line(4, body)));

        chunks.Count.ShouldBe(2);
        chunks[0].Location.HeadingPath.ShouldBe("First");
        chunks[1].Location.HeadingPath.ShouldBe("Second");
        chunks[1].Location.StartLine.ShouldBe(3);
        chunks[1].Location.EndLine.ShouldBe(4);
    }

    [Fact]
    public void A_heading_closes_deeper_headings_in_the_path()
    {
        string body = new('b', 98);

        List<ChunkDraft> chunks = Chunk(Part(
            Line(1, "A", 1),
            Line(2, "B", 2),
            Line(3, body),
            Line(4, "C", 1),
            Line(5, body)));

        chunks.Select(chunk => chunk.Location.HeadingPath).ShouldBe(["A", "A > B", "C"]);
    }

    [Fact]
    public void Text_before_the_first_heading_has_no_heading_path()
    {
        List<ChunkDraft> chunks = Chunk(Part(Line(1, "Intro text."), Line(2, "More text.")));

        chunks.ShouldHaveSingleItem().Location.HeadingPath.ShouldBeNull();
    }

    [Fact]
    public void A_line_that_looks_like_a_heading_but_has_no_heading_level_is_text()
    {
        List<ChunkDraft> chunks = Chunk(Part(
            Line(1, "Setup", 1),
            Line(2, "```"),
            Line(3, "# not a heading"),
            Line(4, "```")));

        ChunkDraft chunk = chunks.ShouldHaveSingleItem();
        chunk.Location.HeadingPath.ShouldBe("Setup");
        chunk.Text.ShouldContain("# not a heading");
    }

    [Fact]
    public void A_heading_with_an_empty_title_is_text()
    {
        List<ChunkDraft> chunks = Chunk(Part(Line(1, "Top", 1), Line(2, "  ", 2), Line(3, "Body.")));

        chunks.ShouldHaveSingleItem().Location.HeadingPath.ShouldBe("Top");
    }

    [Fact]
    public void A_page_change_starts_a_new_section_with_the_page_number()
    {
        string body = new('p', 60);

        List<ChunkDraft> chunks = Chunk(
            PartOn(page: 1, slide: null, Line(1, body)),
            PartOn(page: 2, slide: null, Line(2, body)));

        chunks.Count.ShouldBe(2);
        chunks[0].Location.PageNumber.ShouldBe(1);
        chunks[1].Location.PageNumber.ShouldBe(2);
        chunks[1].Location.SlideNumber.ShouldBeNull();
    }

    [Fact]
    public void A_slide_change_starts_a_new_section_with_the_slide_number()
    {
        string body = new('s', 60);

        List<ChunkDraft> chunks = Chunk(
            PartOn(page: null, slide: 1, Line(1, body)),
            PartOn(page: null, slide: 2, Line(2, body)));

        chunks.Select(chunk => chunk.Location.SlideNumber).ShouldBe([1, 2]);
    }

    [Fact]
    public void Parts_of_the_same_page_are_one_section()
    {
        List<ChunkDraft> chunks = Chunk(
            PartOn(page: 1, slide: null, Line(1, "one")),
            PartOn(page: 1, slide: null, Line(2, "two")));

        ChunkDraft chunk = chunks.ShouldHaveSingleItem();
        chunk.Location.StartLine.ShouldBe(1);
        chunk.Location.EndLine.ShouldBe(2);
    }

    [Fact]
    public void A_chunk_never_exceeds_the_budget()
    {
        string longParagraph = string.Join(' ', Enumerable.Repeat("Requirement sentence number one.", 40));
        string noSpaces = new('x', 450);

        List<ChunkDraft> chunks = Chunk(Part(
            Line(1, "Big", 1),
            Line(2, longParagraph),
            Line(3, ""),
            Line(4, noSpaces),
            Line(5, "tail")));

        chunks.Count.ShouldBeGreaterThan(5);
        chunks.ShouldAllBe(chunk => chunk.Text.Length <= Budget);
    }

    [Fact]
    public void A_split_section_repeats_the_end_of_the_previous_piece()
    {
        List<ChunkDraft> chunks = Chunk(Part(NumberedLines(12)));

        chunks.Count.ShouldBeGreaterThan(1);
        for (int i = 1; i < chunks.Count; i++)
        {
            string lastLineBefore = chunks[i - 1].Text.Split('\n')[^1];
            chunks[i].Text.ShouldStartWith(lastLineBefore);
            chunks[i].Location.StartLine.ShouldBeLessThanOrEqualTo(chunks[i - 1].Location.EndLine);
        }
    }

    [Fact]
    public void Every_line_ends_up_in_some_chunk()
    {
        ExtractedLine[] lines = NumberedLines(30);

        List<ChunkDraft> chunks = Chunk(Part(lines));

        string all = string.Join('\n', chunks.Select(chunk => chunk.Text));
        lines.ShouldAllBe(line => all.Contains(line.Text, StringComparison.Ordinal));
        chunks[0].Location.StartLine.ShouldBe(1);
        chunks[^1].Location.EndLine.ShouldBe(30);
    }

    [Fact]
    public void Without_overlap_pieces_do_not_repeat_text()
    {
        var noOverlap = new ChunkingSettings(Budget, 0);

        List<ChunkDraft> chunks = Chunk(noOverlap, Part(NumberedLines(12)));

        chunks.Count.ShouldBeGreaterThan(1);
        for (int i = 1; i < chunks.Count; i++)
        {
            chunks[i].Location.StartLine.ShouldBeGreaterThan(chunks[i - 1].Location.EndLine);
        }
    }

    [Fact]
    public void A_path_of_deeply_nested_headings_keeps_the_deepest_ones_within_the_limit()
    {
        string padding = new('h', 40);
        List<ExtractedLine> lines =
        [
            .. Enumerable.Range(1, 40).Select(level => Line(level, $"Heading level {level:00} {padding}", level)),
            Line(41, "Body."),
        ];

        ChunkDraft chunk = Chunk(Part([.. lines]))[^1];

        string path = chunk.Location.HeadingPath.ShouldNotBeNull();
        path.Length.ShouldBeLessThanOrEqualTo(SourceLocation.MaxHeadingPathLength);
        path.ShouldStartWith("… > ");
        path.ShouldEndWith($"Heading level 40 {padding}");
        path.ShouldNotContain("Heading level 01 ");
    }

    [Fact]
    public void A_single_heading_over_the_limit_is_cut_and_ends_with_an_ellipsis()
    {
        string title = new('t', SourceLocation.MaxHeadingPathLength + 500);

        ChunkDraft chunk = Chunk(Part(Line(1, title, 1), Line(2, "Body.")))[0];

        string path = chunk.Location.HeadingPath.ShouldNotBeNull();
        path.Length.ShouldBeLessThanOrEqualTo(SourceLocation.MaxHeadingPathLength);
        path.ShouldEndWith("…");
        path.ShouldStartWith("ttt");
    }

    [Fact]
    public void An_oversized_last_heading_under_outer_headings_is_cut_after_the_elision_prefix()
    {
        string title = new('t', SourceLocation.MaxHeadingPathLength + 500);

        ChunkDraft chunk = Chunk(Part(Line(1, "Outer", 1), Line(2, title, 2), Line(3, "Body.")))[^1];

        string path = chunk.Location.HeadingPath.ShouldNotBeNull();
        path.Length.ShouldBeLessThanOrEqualTo(SourceLocation.MaxHeadingPathLength);
        path.ShouldStartWith("… > ttt");
        path.ShouldEndWith("…");
    }

    [Fact]
    public void Cutting_a_long_heading_never_leaves_half_of_a_surrogate_pair()
    {
        string title = string.Concat(Enumerable.Repeat("\U0001F600", SourceLocation.MaxHeadingPathLength));

        ChunkDraft chunk = Chunk(Part(Line(1, title, 1), Line(2, "Body.")))[0];

        string path = chunk.Location.HeadingPath.ShouldNotBeNull();
        path.Length.ShouldBeLessThanOrEqualTo(SourceLocation.MaxHeadingPathLength);
        string withoutEllipsis = path[..^1];
        withoutEllipsis.ShouldAllBe(character => !char.IsSurrogate(character) || withoutEllipsis.Length % 2 == 0);
        (withoutEllipsis.Length % 2).ShouldBe(0);
    }

    [Fact]
    public void A_heading_path_of_exactly_the_limit_is_kept_whole()
    {
        string title = new('e', SourceLocation.MaxHeadingPathLength);

        ChunkDraft chunk = Chunk(Part(Line(1, title, 1), Line(2, "Body.")))[0];

        chunk.Location.HeadingPath.ShouldBe(title);
    }

    [Fact]
    public void The_same_input_gives_the_same_chunks()
    {
        ExtractedPart[] parts =
        [
            .. Enumerable.Range(1, 8).Select(page => PartOn(
                page,
                slide: null,
                Line(page * 10, $"Section {page}", 1),
                Line((page * 10) + 1, string.Join(' ', Enumerable.Repeat($"Sentence of page {page}.", 15))))),
        ];

        List<ChunkDraft> first = Chunk(parts);
        List<ChunkDraft> second = Chunk(parts);

        second.Count.ShouldBe(first.Count);
        for (int i = 0; i < first.Count; i++)
        {
            second[i].Text.ShouldBe(first[i].Text);
            second[i].Location.ShouldBe(first[i].Location);
        }
    }

    [Fact]
    public void Chunks_are_returned_while_parts_arrive_and_not_only_at_the_end()
    {
        var chunker = new StructureAwareChunker(_settings);
        string body = new('z', 90);

        int returnedEarly = 0;
        for (int i = 1; i <= 5; i++)
        {
            returnedEarly += chunker.Add(Part(Line(i, body))).Count;
        }

        returnedEarly.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void One_line_of_several_megabytes_is_split_within_the_budget_in_linear_time()
    {
        const int LineLength = 5_000_000;
        string minified = string.Concat(Enumerable.Repeat("word ", LineLength / 5));
        TimeSpan generousLimit = TimeSpan.FromSeconds(20);

        long started = Stopwatch.GetTimestamp();
        List<ChunkDraft> chunks = Chunk(Part(Line(1, minified)));
        TimeSpan elapsed = Stopwatch.GetElapsedTime(started);

        chunks.ShouldAllBe(chunk => chunk.Text.Length <= Budget);
        chunks.Count.ShouldBeGreaterThanOrEqualTo(LineLength / Budget);
        chunks.ShouldAllBe(chunk => chunk.Location.StartLine == 1 && chunk.Location.EndLine == 1);
        elapsed.ShouldBeLessThan(generousLimit);
    }

    [Fact]
    public void Millions_of_blank_lines_give_no_chunks_in_linear_time()
    {
        const int BlankLines = 2_000_000;
        var largeBudget = new ChunkingSettings(1_000_000, 1_000);
        ExtractedLine[] blanks = [.. Enumerable.Range(1, BlankLines).Select(number => Line(number, ""))];
        TimeSpan generousLimit = TimeSpan.FromSeconds(20);

        long started = Stopwatch.GetTimestamp();
        List<ChunkDraft> chunks = Chunk(largeBudget, Part(blanks));
        TimeSpan elapsed = Stopwatch.GetElapsedTime(started);

        chunks.ShouldBeEmpty();
        elapsed.ShouldBeLessThan(generousLimit);
    }

    [Fact]
    public void Many_short_lines_in_one_section_become_one_chunk_in_linear_time()
    {
        const int ShortLines = 400_000;
        var largeBudget = new ChunkingSettings(1_000_000, 1_000);
        ExtractedLine[] lines = [.. Enumerable.Range(1, ShortLines).Select(number => Line(number, "x"))];
        TimeSpan generousLimit = TimeSpan.FromSeconds(20);

        long started = Stopwatch.GetTimestamp();
        List<ChunkDraft> chunks = Chunk(largeBudget, Part(lines));
        TimeSpan elapsed = Stopwatch.GetElapsedTime(started);

        ChunkDraft chunk = chunks.ShouldHaveSingleItem();
        chunk.Location.StartLine.ShouldBe(1);
        chunk.Location.EndLine.ShouldBe(ShortLines);
        chunk.Text.Length.ShouldBe((ShortLines * 2) - 1);
        elapsed.ShouldBeLessThan(generousLimit);
    }

    [Fact]
    public void A_chunk_merging_pages_one_two_and_three_records_where_each_page_begins_in_its_text()
    {
        List<ChunkDraft> chunks = Chunk(
            PartOn(1, null, Line(1, "Page one text.")),
            PartOn(2, null, Line(2, "Page two text.")),
            PartOn(3, null, Line(3, "Page three text.")));

        ChunkDraft chunk = chunks.ShouldHaveSingleItem();
        chunk.Text.ShouldBe("Page one text.\nPage two text.\nPage three text.");
        chunk.Sections.Select(section => section.CharacterOffset).ShouldBe([0, 15, 30]);
        chunk.Sections.Select(section => section.Location.PageNumber).ShouldBe([1, 2, 3]);
        foreach (ChunkSection section in chunk.Sections)
        {
            chunk.Text[section.CharacterOffset..].ShouldStartWith("Page ");
        }
    }

    [Fact]
    public void Each_merged_section_keeps_its_own_heading_and_line_range()
    {
        List<ChunkDraft> chunks = Chunk(Part(
            Line(1, "Billing", 1),
            Line(2, "Invoices are monthly."),
            Line(3, "Payments", 2),
            Line(4, "Cards only.")));

        IReadOnlyList<ChunkSection> sections = chunks.ShouldHaveSingleItem().Sections;
        sections.Count.ShouldBe(2);
        sections[0].CharacterOffset.ShouldBe(0);
        sections[0].Location.ShouldBe(new SourceLocation("Billing", 1, 2));
        sections[1].CharacterOffset.ShouldBe("Billing\nInvoices are monthly.\n".Length);
        sections[1].Location.ShouldBe(new SourceLocation("Billing > Payments", 3, 4));
    }

    [Fact]
    public void Leading_blank_lines_are_trimmed_so_the_first_section_still_starts_at_zero()
    {
        List<ChunkDraft> chunks = Chunk(
            PartOn(1, null, Line(1, ""), Line(2, "Page one text.")),
            PartOn(2, null, Line(3, "Page two text.")));

        IReadOnlyList<ChunkSection> sections = chunks.ShouldHaveSingleItem().Sections;
        sections.Select(section => section.CharacterOffset).ShouldBe([0, 15]);
        sections[0].Location.StartLine.ShouldBe(2);
    }

    [Fact]
    public void A_split_section_gives_each_piece_one_section_at_zero()
    {
        List<ChunkDraft> chunks = Chunk(Part(NumberedLines(30)));

        chunks.Count.ShouldBeGreaterThan(1);
        foreach (ChunkDraft chunk in chunks)
        {
            ChunkSection section = chunk.Sections.ShouldHaveSingleItem();
            section.CharacterOffset.ShouldBe(0);
            section.Location.ShouldBe(chunk.Location);
        }
    }

    private static List<ChunkDraft> Chunk(params ExtractedPart[] parts) => Chunk(_settings, parts);

    private static List<ChunkDraft> Chunk(ChunkingSettings settings, params ExtractedPart[] parts)
    {
        var chunker = new StructureAwareChunker(settings);
        List<ChunkDraft> drafts = [];
        foreach (ExtractedPart part in parts)
        {
            drafts.AddRange(chunker.Add(part));
        }

        drafts.AddRange(chunker.Finish());
        return drafts;
    }

    private static ExtractedPart Part(params ExtractedLine[] lines) => new(lines, null, null, null);

    private static ExtractedPart PartOn(int? page, int? slide, params ExtractedLine[] lines) =>
        new(lines, page, slide, null);

    private static ExtractedLine[] NumberedLines(int count) =>
        [.. Enumerable.Range(1, count).Select(number => Line(number, $"Line {number:00} of text."))];

    private static ExtractedLine Line(int number, string text, int? headingLevel = null) =>
        new(number, text, headingLevel);
}
