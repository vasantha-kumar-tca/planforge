using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Agents.RequirementsAnalyst;
using ReqMapper.Agents.Analysis;
using ReqMapper.Agents.Tests.TestDoubles;

namespace ReqMapper.Agents.Tests.Analysis;

public sealed class EvidenceReducerTests
{
    private static readonly EvidenceReducer _reducer = new(new UpperCaseSkillNameNormaliser());

    private static readonly Guid _otherDocument = Guid.Parse("44444444-4444-4444-4444-444444444444");

    private static ChunkFindings Chunk(int index, IReadOnlyList<CapabilityFinding> capabilities, IReadOnlyList<TechnologyFinding> technologies, Guid? document = null)
    {
        RequirementsChunk source = InMemoryDocumentSource.ChunkAt(index);
        SourceLocation location = document is { } id ? source.Location with { DocumentId = id } : source.Location;

        return new ChunkFindings(source.Position, location, capabilities, technologies, []);
    }

    private static TechnologyFinding Tech(string name, TechnologyStance stance, string quote) => new(name, stance, $"{stance} {name}.", [quote]);

    [Fact]
    public void Technologies_that_normalise_to_the_same_key_become_one_entry()
    {
        RequirementsDigest digest = _reducer.Reduce(
        [
            Chunk(0, [], [Tech("postgresql", TechnologyStance.Preferred, "first quote text")]),
            Chunk(1, [], [Tech(" PostgreSQL ", TechnologyStance.Preferred, "second quote text")]),
        ]);

        TechEvidence technology = digest.Technologies.ShouldHaveSingleItem();
        technology.Technology.ShouldBe("postgresql");
        technology.EvidenceIds.Count.ShouldBe(2);
    }

    [Fact]
    public void Mandated_beats_preferred_when_the_mandate_comes_later()
    {
        RequirementsDigest digest = _reducer.Reduce(
        [
            Chunk(0, [], [Tech("Oracle", TechnologyStance.Preferred, "a preference quote")]),
            Chunk(1, [], [Tech("Oracle", TechnologyStance.Mandated, "a condition quote")]),
        ]);

        TechEvidence technology = digest.Technologies.ShouldHaveSingleItem();
        technology.Stance.ShouldBe(TechnologyStance.Mandated);
        technology.Statement.ShouldBe("Mandated Oracle.");
    }

    [Fact]
    public void Mandated_stays_mandated_when_a_preference_comes_later()
    {
        RequirementsDigest digest = _reducer.Reduce(
        [
            Chunk(0, [], [Tech("Oracle", TechnologyStance.Mandated, "a condition quote")]),
            Chunk(1, [], [Tech("Oracle", TechnologyStance.Preferred, "a preference quote")]),
        ]);

        digest.Technologies.ShouldHaveSingleItem().Stance.ShouldBe(TechnologyStance.Mandated);
    }

    [Fact]
    public void The_same_quote_in_the_same_document_is_one_piece_of_evidence_and_in_another_document_a_second()
    {
        CapabilityFinding capability = new("Export", "Exports.", ["the same quote text"]);

        RequirementsDigest digest = _reducer.Reduce(
        [
            Chunk(0, [capability], []),
            Chunk(1, [capability with { Name = "Other" }], []),
            Chunk(2, [capability with { Name = "Third" }], [], _otherDocument),
        ]);

        digest.Evidence.Count.ShouldBe(2);
        digest.Capabilities.Count.ShouldBe(3);
        digest.Evidence.Select(item => item.Id.Value).ShouldBe([1, 2]);
    }

    [Fact]
    public void Evidence_cites_the_location_of_its_quote_not_the_first_section_of_the_chunk()
    {
        ChunkFindings chunk = Chunk(0, [new CapabilityFinding("Export", "Exports.", ["quote on page two"])], []);
        SourceLocation pageTwo = chunk.Location with { PageNumber = 2 };

        RequirementsDigest digest = _reducer.Reduce([chunk with { QuoteLocations = [new QuoteLocation("quote on page two", pageTwo)] }]);

        digest.Evidence.ShouldHaveSingleItem().Location.ShouldBe(pageTwo);
    }

    [Fact]
    public void A_quote_found_again_keeps_the_location_of_its_first_occurrence()
    {
        CapabilityFinding capability = new("Export", "Exports.", ["the same quote text"]);
        ChunkFindings first = Chunk(0, [capability], []);
        ChunkFindings second = Chunk(1, [capability with { Name = "Other" }], []);
        SourceLocation pageTwo = first.Location with { PageNumber = 2 };
        SourceLocation pageThree = second.Location with { PageNumber = 3 };

        RequirementsDigest digest = _reducer.Reduce(
        [
            first with { QuoteLocations = [new QuoteLocation("the same quote text", pageTwo)] },
            second with { QuoteLocations = [new QuoteLocation("the same quote text", pageThree)] },
        ]);

        digest.Evidence.ShouldHaveSingleItem().Location.ShouldBe(pageTwo);
        digest.Capabilities.Count.ShouldBe(2);
    }

    [Fact]
    public void Capabilities_with_the_same_name_ignoring_case_merge_their_evidence()
    {
        RequirementsDigest digest = _reducer.Reduce(
        [
            Chunk(0, [new CapabilityFinding("Report Export", "Exports.", ["first quote text"])], []),
            Chunk(1, [new CapabilityFinding("report  export", "Exports.", ["second quote text"])], []),
        ]);

        digest.Capabilities.ShouldHaveSingleItem().EvidenceIds.Count.ShouldBe(2);
    }

    [Fact]
    public void The_digest_is_the_same_whatever_order_the_chunks_arrive_in()
    {
        ChunkFindings[] chunks =
        [
            Chunk(0, [new CapabilityFinding("A", "a", ["quote number one"])], [Tech("X", TechnologyStance.Preferred, "quote number two")]),
            Chunk(1, [new CapabilityFinding("B", "b", ["quote number three"])], []),
            Chunk(2, [], [Tech("Y", TechnologyStance.Mandated, "quote number four")]),
        ];

        RequirementsDigest ordered = _reducer.Reduce(chunks);
        RequirementsDigest shuffled = _reducer.Reduce([chunks[2], chunks[0], chunks[1]]);

        shuffled.Evidence.ShouldBe(ordered.Evidence);
        shuffled.Capabilities.Select(item => item.Name).ShouldBe(ordered.Capabilities.Select(item => item.Name));
        shuffled.Technologies.Select(item => item.Technology).ShouldBe(ordered.Technologies.Select(item => item.Technology));
        shuffled.ChunksAnalysed.ShouldBe(3);
    }
}
