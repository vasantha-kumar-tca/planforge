using ReqMapper.Agents.Agents;

namespace ReqMapper.Agents.Tests.Agents;

public sealed class StreamedTextExtractorTests
{
    private const string Answer =
        """{"epics":[{"epicKey":"platform","title":"Platform","description":"Hidden.","stories":[{"storyKey":"s","title":"A story","tasks":[{"taskKey":"t","title":"A task","dependsOn":["Not watched"]}]}]}]}""";

    private static readonly string[] _titles = ["epics.title", "epics.stories.title", "epics.stories.tasks.title"];

    /// <summary>Feeds the answer in pieces of the given size and keeps the last update of every line.</summary>
    private static Dictionary<int, StreamedLine> Read(string answer, int chunkSize, params string[] watched)
    {
        StreamedTextExtractor extractor = new(watched);
        Dictionary<int, StreamedLine> lines = [];
        for (int start = 0; start < answer.Length; start += chunkSize)
        {
            foreach (StreamedLine line in extractor.Feed(answer.Substring(start, Math.Min(chunkSize, answer.Length - start))))
            {
                lines[line.Number] = line;
            }
        }

        return lines;
    }

    private static string[] TextsOf(Dictionary<int, StreamedLine> lines) => [.. lines.OrderBy(line => line.Key).Select(line => line.Value.Text)];

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(7)]
    [InlineData(1000)]
    public void The_same_lines_come_out_whatever_the_chunk_size(int chunkSize)
    {
        Dictionary<int, StreamedLine> lines = Read(Answer, chunkSize, _titles);

        TextsOf(lines).ShouldBe(["Platform", "A story", "A task"]);
        lines.Values.ShouldAllBe(line => line.IsComplete);
    }

    [Fact]
    public void Lines_are_numbered_in_the_order_their_strings_start()
    {
        Dictionary<int, StreamedLine> lines = Read(Answer, 5, _titles);

        lines.Keys.OrderBy(key => key).ShouldBe([1, 2, 3]);
    }

    [Fact]
    public void A_value_that_is_still_open_is_reported_as_it_is_so_far()
    {
        StreamedTextExtractor extractor = new(["title"]);

        StreamedLine line = extractor.Feed("""{"title":"Set up C""").ShouldHaveSingleItem();

        line.ShouldBe(new StreamedLine(1, "Set up C", IsComplete: false));
    }

    [Fact]
    public void A_line_is_reported_complete_when_its_string_closes()
    {
        StreamedTextExtractor extractor = new(["title"]);
        extractor.Feed("""{"title":"Set up CI""");

        StreamedLine line = extractor.Feed("\",\"other\":1}").ShouldHaveSingleItem();

        line.ShouldBe(new StreamedLine(1, "Set up CI", IsComplete: true));
    }

    [Fact]
    public void A_chunk_that_changes_nothing_reports_nothing()
    {
        StreamedTextExtractor extractor = new(["title"]);
        extractor.Feed("""{"title":"Done"}""");

        extractor.Feed("   ").ShouldBeEmpty();
    }

    [Fact]
    public void A_chunk_that_ends_inside_a_property_name_still_finds_the_property()
    {
        StreamedTextExtractor extractor = new(["title"]);

        extractor.Feed("""{"ti""").ShouldBeEmpty();
        extractor.Feed("""tle":"Hi""").ShouldHaveSingleItem().Text.ShouldBe("Hi");
    }

    [Fact]
    public void A_chunk_that_ends_inside_an_escape_waits_for_the_escaped_character()
    {
        StreamedTextExtractor extractor = new(["title"]);

        extractor.Feed("""{"title":"Say \""").ShouldHaveSingleItem().Text.ShouldBe("Say");
        extractor.Feed("\"hi\\\" now\"}").ShouldHaveSingleItem().Text.ShouldBe("Say \"hi\" now");
    }

    [Fact]
    public void A_chunk_that_ends_inside_a_unicode_escape_waits_for_the_last_digit()
    {
        StreamedTextExtractor extractor = new(["title"]);

        extractor.Feed("""{"title":"Caf\u00""").ShouldHaveSingleItem().Text.ShouldBe("Caf");
        extractor.Feed("""e9 ok"}""").ShouldHaveSingleItem().Text.ShouldBe("Café ok");
    }

    [Fact]
    public void A_surrogate_pair_written_as_two_escapes_is_never_reported_half_done()
    {
        StreamedTextExtractor extractor = new(["title"]);

        extractor.Feed("""{"title":"Go \ud83d""").ShouldHaveSingleItem().Text.ShouldBe("Go");
        extractor.Feed("""\ude80"}""").ShouldHaveSingleItem().Text.ShouldBe("Go \U0001F680");
    }

    [Fact]
    public void An_escaped_backslash_before_a_quote_does_not_hide_the_closing_quote()
    {
        Dictionary<int, StreamedLine> lines = Read("""{"title":"a\\","next":"b"}""", 1, "title", "next");

        TextsOf(lines).ShouldBe(["a\\", "b"]);
    }

    [Fact]
    public void Line_breaks_and_tabs_become_spaces_and_the_edges_are_trimmed()
    {
        Dictionary<int, StreamedLine> lines = Read("""{"title":"  one\ntwo\tthree  "}""", 4, "title");

        TextsOf(lines).ShouldBe(["one two three"]);
    }

    [Fact]
    public void A_property_that_is_not_watched_is_never_reported_even_when_it_holds_a_watched_looking_string()
    {
        Dictionary<int, StreamedLine> lines = Read("""{"description":"\"title\":\"Fake\"","title":"Real"}""", 3, "title");

        TextsOf(lines).ShouldBe(["Real"]);
    }

    [Fact]
    public void A_string_in_an_array_of_strings_is_not_reported()
    {
        Dictionary<int, StreamedLine> lines = Read("""{"title":["a","b"],"x":{"title":"c"}}""", 2, "title");

        lines.ShouldBeEmpty();
    }

    [Fact]
    public void A_watched_name_is_matched_by_its_whole_path_not_by_its_last_part()
    {
        const string Document = """{"explanations":[{"text":"Why"}],"suggestions":[{"reason":"Move it","text":"Not an explanation"}]}""";

        Dictionary<int, StreamedLine> lines = Read(Document, 6, "explanations.text");

        TextsOf(lines).ShouldBe(["Why"]);
    }

    [Fact]
    public void A_property_name_is_not_taken_for_a_value()
    {
        Dictionary<int, StreamedLine> lines = Read("""{"title":"title","x":"y"}""", 1, "title");

        TextsOf(lines).ShouldBe(["title"]);
    }

    [Fact]
    public void A_value_is_cut_at_the_character_limit()
    {
        string answer = $$"""{"title":"{{new string('a', AgentTextLimits.MaxCharactersPerLine + 50)}}"}""";

        Dictionary<int, StreamedLine> lines = Read(answer, 25, "title");

        lines[1].Text.Length.ShouldBe(AgentTextLimits.MaxCharactersPerLine);
        lines[1].IsComplete.ShouldBeTrue();
    }

    [Fact]
    public void Lines_beyond_the_line_limit_are_dropped()
    {
        string items = string.Join(',', Enumerable.Range(0, AgentTextLimits.MaxLinesPerAttempt + 5).Select(number => $$"""{"title":"t{{number}}"}"""));

        Dictionary<int, StreamedLine> lines = Read($$"""{"epics":[{{items}}]}""", 40, "epics.title");

        lines.Count.ShouldBe(AgentTextLimits.MaxLinesPerAttempt);
        lines.Keys.Max().ShouldBe(AgentTextLimits.MaxLinesPerAttempt);
    }

    [Fact]
    public void An_answer_nested_deeper_than_the_limit_stops_the_scan()
    {
        string deep = string.Concat(Enumerable.Repeat("""{"a":""", AgentTextLimits.MaxNestingDepth + 1));

        Dictionary<int, StreamedLine> lines = Read($$"""{{deep}}{"title":"Never"}""", 9, "title");

        lines.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("not json at all")]
    [InlineData("\"}]]]{{{,,::\"\"")]
    [InlineData("{\"title\":")]
    [InlineData("{\"title\":\"unterminated \\u12")]
    public void Malformed_input_never_throws(string input)
    {
        Should.NotThrow(() => Read(input, 3, "title"));
    }

    [Fact]
    public void A_property_name_longer_than_the_limit_never_matches()
    {
        string name = new('t', AgentTextLimits.MaxPropertyNameCharacters + 10);

        Dictionary<int, StreamedLine> lines = Read($$"""{"{{name}}":"x"}""", 8, name);

        lines.ShouldBeEmpty();
    }
}
