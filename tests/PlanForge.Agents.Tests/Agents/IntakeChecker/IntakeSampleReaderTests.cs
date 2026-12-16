using Microsoft.Extensions.Options;
using PlanForge.Agents.Agents.IntakeChecker;
using PlanForge.Agents.Tests.TestDoubles;

namespace PlanForge.Agents.Tests.Agents.IntakeChecker;

public sealed class IntakeSampleReaderTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static IntakeSampleReader Reader(MultiDocumentSource source, int maxCharacters = 12_000) =>
        new(source, Options.Create(new PlanForgeAgentsOptions { IntakeCheck = { MaxSampleCharacters = maxCharacters } }));

    private static IEnumerable<string> Texts(IntakeSample sample) => sample.Documents.SelectMany(document => document.Excerpts);

    [Fact]
    public async Task The_first_chunk_of_every_document_comes_before_any_second_chunk()
    {
        MultiDocumentSource source = new(["a0", "a1", "a2"], ["b0", "b1"], ["c0"]);

        IntakeSample sample = await Reader(source).ReadAsync(source.Project, Token);

        sample.Documents.Select(document => document.Excerpts).ShouldBe([["a0", "a1", "a2"], ["b0", "b1"], ["c0"]]);
    }

    [Fact]
    public async Task The_sample_never_exceeds_the_character_cap_and_each_document_is_cut_to_its_share()
    {
        MultiDocumentSource source = new([new string('a', 600), new string('b', 600)], [new string('c', 600)]);

        IntakeSample sample = await Reader(source, maxCharacters: 1_000).ReadAsync(source.Project, Token);

        Texts(sample).Sum(text => text.Length).ShouldBe(1_000);
        sample.Documents[0].Excerpts.ShouldBe([new string('a', 500)]);
        sample.Documents[1].Excerpts.ShouldBe([new string('c', 500)]);
    }

    [Fact]
    public async Task Every_document_is_represented_when_each_first_chunk_is_larger_than_the_whole_budget()
    {
        MultiDocumentSource source = new([new string('a', 48_000)], [new string('b', 48_000)], [new string('c', 48_000)]);

        IntakeSample sample = await Reader(source, maxCharacters: 12_000).ReadAsync(source.Project, Token);

        sample.Documents.Count.ShouldBe(3);
        Texts(sample).ShouldAllBe(text => text.Length == 4_000);
        sample.Documents.Select(document => document.Excerpts[0][0]).ShouldBe(['a', 'b', 'c']);
    }

    [Fact]
    public async Task What_a_short_document_leaves_unused_goes_to_the_documents_after_it()
    {
        MultiDocumentSource source = new([new string('a', 100)], [new string('b', 5_000)], [new string('c', 5_000)]);

        IntakeSample sample = await Reader(source, maxCharacters: 1_000).ReadAsync(source.Project, Token);

        Texts(sample).Select(text => text.Length).ShouldBe([100, 450, 450]);
        Texts(sample).Sum(text => text.Length).ShouldBeLessThanOrEqualTo(1_000);
    }

    [Fact]
    public async Task One_document_is_read_chunk_by_chunk_until_the_cap()
    {
        MultiDocumentSource source = new([new string('a', 400), new string('b', 400), new string('c', 400)]);

        IntakeSample sample = await Reader(source, maxCharacters: 1_000).ReadAsync(source.Project, Token);

        Texts(sample).Sum(text => text.Length).ShouldBe(1_000);
        sample.Documents.ShouldHaveSingleItem().Excerpts.Count.ShouldBe(3);
    }

    [Fact]
    public async Task A_document_without_chunks_is_skipped_and_the_others_are_read()
    {
        MultiDocumentSource source = new([], ["b0"]);

        IntakeSample sample = await Reader(source).ReadAsync(source.Project, Token);

        IntakeSampleDocument document = sample.Documents.ShouldHaveSingleItem();
        document.Number.ShouldBe(2);
        document.Excerpts.ShouldBe(["b0"]);
    }

    [Fact]
    public async Task A_project_without_documents_gives_an_empty_sample()
    {
        MultiDocumentSource source = new();

        (await Reader(source).ReadAsync(source.Project, Token)).Documents.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_large_document_is_not_read_beyond_what_the_cap_needs()
    {
        MultiDocumentSource source = new([.. Enumerable.Range(0, 500).Select(_ => new string('x', 500))]);

        await Reader(source, maxCharacters: 1_000).ReadAsync(source.Project, Token);

        source.ReadCalls.ShouldBeLessThanOrEqualTo(4);
    }

    [Fact]
    public async Task Documents_are_numbered_from_one_in_run_order_with_the_file_names_of_their_chunks()
    {
        MultiDocumentSource source = new(["a0"], ["b0"]) { FileNames = ["TalentFlowAI.pdf", "Event Planning PRD.pdf"] };

        IntakeSample sample = await Reader(source).ReadAsync(source.Project, Token);

        sample.Documents.Select(document => (document.Number, document.FileName)).ShouldBe([(1, "TalentFlowAI.pdf"), (2, "Event Planning PRD.pdf")]);
    }

    [Fact]
    public async Task A_document_without_chunks_keeps_the_numbers_of_the_others()
    {
        MultiDocumentSource source = new(["a0"], [], ["c0"]);

        IntakeSample sample = await Reader(source).ReadAsync(source.Project, Token);

        sample.Documents.Select(document => document.Number).ShouldBe([1, 3]);
    }
}
