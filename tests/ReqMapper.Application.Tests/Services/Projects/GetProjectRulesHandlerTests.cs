using ReqMapper.Application.Contracts.Services.Documents;
using ReqMapper.Application.Models.Projects;
using ReqMapper.Application.Services.Projects;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Projects;

namespace ReqMapper.Application.Tests.Services.Projects;

public sealed class GetProjectRulesHandlerTests
{
    private static readonly IngestionPolicy _policy = new(
        maxFileBytes: 104_857_600, maxChunksPerDocument: 500, maxProcessingAttempts: 3);

    [Fact]
    public void The_rules_report_the_project_limits_of_the_domain()
    {
        ProjectRulesResponse rules = HandlerWith().Handle();

        rules.MaxNameLength.ShouldBe(ProjectLimits.MaxNameLength);
        rules.MinDurationWeeks.ShouldBe(ProjectLimits.MinDurationWeeks);
        rules.MaxDurationWeeks.ShouldBe(ProjectLimits.MaxDurationWeeks);
    }

    [Fact]
    public void The_rules_report_the_ingestion_limits_of_the_policy()
    {
        ProjectRulesResponse rules = HandlerWith().Handle();

        rules.MaxFileBytes.ShouldBe(104_857_600);
        rules.MaxChunksPerDocument.ShouldBe(500);
    }

    [Fact]
    public void The_accepted_extensions_come_from_every_registered_extractor_without_duplicates()
    {
        ProjectRulesResponse rules = HandlerWith(
            ExtractorFor(".txt"), ExtractorFor(".md", ".markdown"), ExtractorFor(".txt")).Handle();

        rules.AcceptedFileExtensions.ShouldBe([".txt", ".md", ".markdown"]);
    }

    [Fact]
    public void Without_extractors_no_extension_is_accepted()
    {
        HandlerWith().Handle().AcceptedFileExtensions.ShouldBeEmpty();
    }

    private static GetProjectRulesHandler HandlerWith(params IDocumentTextExtractor[] extractors) =>
        new(_policy, extractors);

    private static IDocumentTextExtractor ExtractorFor(params string[] extensions)
    {
        IDocumentTextExtractor extractor = Substitute.For<IDocumentTextExtractor>();
        extractor.AcceptedExtensions.Returns(extensions);
        return extractor;
    }
}
