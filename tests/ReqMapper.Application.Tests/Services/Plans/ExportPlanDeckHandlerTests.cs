using ReqMapper.Agents.Abstractions.Presentation;
using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Contracts.Repositories.Planning;
using ReqMapper.Application.Contracts.Repositories.Plans;
using ReqMapper.Application.Contracts.Repositories.Projects;
using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Helpers.Plans;
using ReqMapper.Application.Models.Plans;
using ReqMapper.Application.Services.Plans;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.Services.Plans;

public sealed class ExportPlanDeckHandlerTests
{
    private readonly byte[] _deckBytes = [1, 2, 3];

    private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
    private readonly IPlanVersionRepository _plans = Substitute.For<IPlanVersionRepository>();
    private readonly IPlanningRunRepository _runs = Substitute.For<IPlanningRunRepository>();
    private readonly ITeamMemberRepository _members = Substitute.For<ITeamMemberRepository>();
    private readonly IDeckGenerator _generator = Substitute.For<IDeckGenerator>();
    private readonly Project _project = ProjectBuilder.Valid("Harbourview portal");
    private readonly StoredPlanVersion _stored;
    private readonly ExportPlanDeckHandler _handler;

    public ExportPlanDeckHandlerTests()
    {
        _stored = PlanVersionBuilder.First(_project.Id);
        _projects.FindAsync(_project.Id, Arg.Any<CancellationToken>()).Returns(_project);
        _plans.FindAsync(_project.Id, _stored.Version.Id, Arg.Any<CancellationToken>()).Returns(_stored);
        _members.ListAsync(Arg.Any<CancellationToken>()).Returns(new List<TeamMember>());
        _runs.FindBlueprintAsync(Arg.Any<PlanningRunId>(), Arg.Any<CancellationToken>()).Returns((StoredBlueprint?)null);
        _generator
            .GenerateAsync(Arg.Any<DeckRequest>(), Arg.Any<CancellationToken>())
            .Returns(new DeckResult(DeckOutcome.Created, _deckBytes, DeckNarrativeSource.Agent, DeckFallbackReason.None));
        PlanRiskFinder finder = PlanRiskFinderBuilder.Create();
        _handler = new ExportPlanDeckHandler(
            _projects, _plans, _runs, new PlanVersionPresenter(_members, FakeSkillAliasGroups.Empty(), _plans, FakePlanningRunScopes.Empty(), finder), _generator);
    }

    [Fact]
    public async Task The_deck_is_returned_with_its_file_name_and_narrative_source()
    {
        Result<PlanDeckFile> result = await ExportAsync("executive");

        result.IsSuccess.ShouldBeTrue();
        result.Value.Content.ShouldBe(_deckBytes);
        result.Value.FileName.ShouldBe("harbourview-portal-v1-executive.pptx");
        result.Value.NarrativeSource.ShouldBe("Agent");
    }

    [Fact]
    public async Task A_deck_written_with_fixed_wording_says_so()
    {
        _generator
            .GenerateAsync(Arg.Any<DeckRequest>(), Arg.Any<CancellationToken>())
            .Returns(new DeckResult(DeckOutcome.Created, _deckBytes, DeckNarrativeSource.Fallback, DeckFallbackReason.LlmUnavailable));

        Result<PlanDeckFile> result = await ExportAsync("technical");

        result.Value.NarrativeSource.ShouldBe("Fallback");
        result.Value.FileName.ShouldBe("harbourview-portal-v1-technical.pptx");
    }

    [Theory]
    [InlineData("Executive")]
    [InlineData("TECHNICAL")]
    public async Task The_tone_is_not_case_sensitive(string tone)
    {
        Result<PlanDeckFile> result = await ExportAsync(tone);

        result.IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("casual")]
    [InlineData("0")]
    [InlineData("1")]
    public async Task A_missing_or_unknown_tone_is_a_validation_failure(string? tone)
    {
        Result<PlanDeckFile> result = await ExportAsync(tone);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("Plans.DeckToneInvalid");
        error.Type.ShouldBe(ErrorType.Validation);
        error.Target.ShouldBe("tone");
        await _generator.DidNotReceive().GenerateAsync(Arg.Any<DeckRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_unknown_project_is_not_found()
    {
        var request = new ExportPlanDeckRequest(Guid.NewGuid(), _stored.Version.Id.Value, "executive");

        Result<PlanDeckFile> result = await _handler.HandleAsync(request, TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.NotFound);
        await _generator.DidNotReceive().GenerateAsync(Arg.Any<DeckRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_unknown_version_is_not_found()
    {
        var request = new ExportPlanDeckRequest(_project.Id.Value, Guid.NewGuid(), "executive");

        Result<PlanDeckFile> result = await _handler.HandleAsync(request, TestContext.Current.CancellationToken);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Type.ShouldBe(ErrorType.NotFound);
        error.Code.ShouldBe(PlanVersionErrors.VersionNotFound.Code);
    }

    [Fact]
    public async Task A_missing_add_on_is_reported_as_unavailable()
    {
        _generator
            .GenerateAsync(Arg.Any<DeckRequest>(), Arg.Any<CancellationToken>())
            .Returns(new DeckResult(DeckOutcome.NotInstalled, null, DeckNarrativeSource.Fallback, DeckFallbackReason.None));

        Result<PlanDeckFile> result = await ExportAsync("executive");

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("Plans.DeckExportNotAvailable");
        error.Type.ShouldBe(ErrorType.Unavailable);
    }

    [Fact]
    public async Task The_request_carries_the_plan_figures_unchanged()
    {
        DeckRequest? sent = null;
        _generator
            .GenerateAsync(Arg.Do<DeckRequest>(request => sent = request), Arg.Any<CancellationToken>())
            .Returns(new DeckResult(DeckOutcome.Created, _deckBytes, DeckNarrativeSource.Agent, DeckFallbackReason.None));

        await ExportAsync("technical");

        sent.ShouldNotBeNull();
        sent.ProjectName.ShouldBe("Harbourview portal");
        sent.VersionNumber.ShouldBe(1);
        sent.Tone.ShouldBe(DeckTone.Technical);
        sent.Totals.EstimatedHours.ShouldBe(35m);
        sent.Totals.AssignedHours.ShouldBe(20m);
        sent.Totals.UnassignedHours.ShouldBe(5m);
        sent.Totals.SkillGapHours.ShouldBe(10m);
        sent.Totals.SkillGapTaskCount.ShouldBe(1);
        sent.Epics.Select(epic => epic.Title).ShouldBe(["Invoicing", "Reporting"]);
        sent.Epics[0].Tasks.Select(task => task.EstimatedHours).ShouldBe([20m, 10m]);
        DeckSkillGap gap = sent.SkillGaps.ShouldHaveSingleItem();
        gap.SkillName.ShouldBe("C#");
        gap.TaskCount.ShouldBe(1);
        gap.Hours.ShouldBe(10m);
        gap.Recommendation.ShouldNotBeNullOrWhiteSpace();
        DeckMember member = sent.Members.ShouldHaveSingleItem();
        member.AssignedHours.ShouldBe(20m);
        member.AvailableHours.ShouldBe(PlanVersionBuilder.AvailableHours);
    }

    private Task<Result<PlanDeckFile>> ExportAsync(string? tone) =>
        _handler.HandleAsync(new ExportPlanDeckRequest(_project.Id.Value, _stored.Version.Id.Value, tone), TestContext.Current.CancellationToken);
}
