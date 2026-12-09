using ReqMapper.Agents.Abstractions.ExternalTools;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Contracts.Models.BlueprintDiscussion;
using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Contracts.Repositories.Planning;
using ReqMapper.Application.Models.BlueprintDiscussion;
using ReqMapper.Application.Models.Planning;
using ReqMapper.Application.Services.Planning;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.Services.Planning;

public sealed class GetPlanningRunBlueprintHandlerTests
{
    private readonly IPlanningRunRepository _runs = Substitute.For<IPlanningRunRepository>();
    private static readonly BlueprintChatLimits _limits = new(MaxTurns: 3, MaxMessageCharacters: 300);
    private readonly ProjectId _projectId = ProjectId.New();

    [Fact]
    public async Task A_proposed_blueprint_is_returned_mandated_first_and_without_an_approval_time()
    {
        PlanningRun run = Given(PlanningRunBuilder.AwaitingReview(_projectId));
        _runs.FindBlueprintAsync(run.Id, Arg.Any<CancellationToken>()).Returns(new StoredBlueprint(PlanningUpdates.Blueprint, null, null));

        Result<BlueprintResponse> result = await HandleAsync(run.Id.Value);

        BlueprintResponse blueprint = result.Value;
        blueprint.Status.ShouldBe(nameof(PlanningRunStatus.AwaitingBlueprintReview));
        blueprint.ApprovedAt.ShouldBeNull();
        blueprint.Choices.Select(choice => choice.Layer).ShouldBe(["Database", "Frontend", "Backend"]);
        blueprint.Choices[0].Origin.ShouldBe("Mandated");
        blueprint.Choices[0].Evidence.ShouldHaveSingleItem().DocumentName.ShouldBe("spec.md");
    }

    [Fact]
    public async Task A_choice_shows_its_verified_references_and_one_without_shows_none()
    {
        PlanningRun run = Given(PlanningRunBuilder.AwaitingReview(_projectId));
        ExternalReference reference = new("MicrosoftLearn", "Azure SQL overview", new Uri("https://learn.microsoft.com/azure/azure-sql"));
        TechBlueprint proposed = new(
        [
            PlanningUpdates.Choice("Database", "Azure SQL", "Azure SQL", OriginTag.Mandated) with { ExternalReferences = [reference] },
            PlanningUpdates.Choice("Frontend", "Angular", "Angular", OriginTag.Preferred),
        ]);
        _runs.FindBlueprintAsync(run.Id, Arg.Any<CancellationToken>()).Returns(new StoredBlueprint(proposed, null, null));

        Result<BlueprintResponse> result = await HandleAsync(run.Id.Value);

        result.Value.Choices[0].References.ShouldBe([new ExternalReferenceResponse("MicrosoftLearn", "Microsoft Learn", "Azure SQL overview", "https://learn.microsoft.com/azure/azure-sql")]);
        result.Value.Choices[1].References.ShouldBeEmpty();
    }

    [Fact]
    public async Task The_usage_is_mapped_and_a_page_two_choices_cite_is_listed_once()
    {
        PlanningRun run = Given(PlanningRunBuilder.AwaitingReview(_projectId));
        ExternalReference reference = new("MicrosoftLearn", "Azure SQL overview", new Uri("https://learn.microsoft.com/azure/azure-sql"));
        TechBlueprint proposed = new(
        [
            PlanningUpdates.Choice("Database", "Azure SQL", "Azure SQL", OriginTag.Mandated) with { ExternalReferences = [reference] },
            PlanningUpdates.Choice("Backend", "Azure Functions", "Azure Functions", OriginTag.Preferred) with { ExternalReferences = [reference] },
        ])
        {
            ExternalTools = new ExternalToolUsage("SolutionArchitect", [new ExternalSourceUsage("MicrosoftLearn", 2, 0, 1, false)]),
        };
        _runs.FindBlueprintAsync(run.Id, Arg.Any<CancellationToken>()).Returns(new StoredBlueprint(proposed, null, null));

        Result<BlueprintResponse> result = await HandleAsync(run.Id.Value);

        ExternalToolUsageResponse usage = result.Value.ExternalTools.ShouldNotBeNull();
        usage.AgentName.ShouldBe("SolutionArchitect");
        usage.AgentDisplayName.ShouldBe("Solution Architect");
        usage.Sources.ShouldBe([new ExternalSourceUsageResponse("MicrosoftLearn", "Microsoft Learn", 2, 0, 1, false)]);
        result.Value.CitedPages.ShouldHaveSingleItem().Url.ShouldBe("https://learn.microsoft.com/azure/azure-sql");
    }

    [Fact]
    public async Task A_blueprint_stored_without_usage_has_none_and_lists_no_pages()
    {
        PlanningRun run = Given(PlanningRunBuilder.AwaitingReview(_projectId));
        _runs.FindBlueprintAsync(run.Id, Arg.Any<CancellationToken>()).Returns(new StoredBlueprint(PlanningUpdates.Blueprint, null, null));

        Result<BlueprintResponse> result = await HandleAsync(run.Id.Value);

        result.Value.ExternalTools.ShouldBeNull();
        result.Value.CitedPages.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_approved_blueprint_is_returned_instead_of_the_proposed_one()
    {
        PlanningRun run = Given(PlanningRunBuilder.Approved(_projectId));
        TechBlueprint approved = new([PlanningUpdates.Choice("Database", "MySQL", "MySQL", OriginTag.Mandated)]);
        _runs.FindBlueprintAsync(run.Id, Arg.Any<CancellationToken>()).Returns(
            new StoredBlueprint(PlanningUpdates.Blueprint, approved, ProjectBuilder.Now));

        Result<BlueprintResponse> result = await HandleAsync(run.Id.Value);

        result.Value.Status.ShouldBe(nameof(PlanningRunStatus.BlueprintApproved));
        result.Value.ApprovedAt.ShouldBe(ProjectBuilder.Now);
        result.Value.Choices.ShouldHaveSingleItem().Technology.ShouldBe("MySQL");
    }

    [Fact]
    public async Task A_blueprint_awaiting_review_carries_the_configured_discussion_limits()
    {
        PlanningRun run = Given(PlanningRunBuilder.AwaitingReview(_projectId));
        _runs.FindBlueprintAsync(run.Id, Arg.Any<CancellationToken>()).Returns(new StoredBlueprint(PlanningUpdates.Blueprint, null, null));

        Result<BlueprintResponse> result = await HandleAsync(run.Id.Value);

        result.Value.DiscussionLimits.ShouldBe(new BlueprintDiscussionLimitsResponse(3, 300));
    }

    [Fact]
    public async Task An_approved_blueprint_carries_no_discussion_limits()
    {
        PlanningRun run = Given(PlanningRunBuilder.Approved(_projectId));
        _runs.FindBlueprintAsync(run.Id, Arg.Any<CancellationToken>()).Returns(
            new StoredBlueprint(PlanningUpdates.Blueprint, PlanningUpdates.Blueprint, ProjectBuilder.Now));

        Result<BlueprintResponse> result = await HandleAsync(run.Id.Value);

        result.Value.DiscussionLimits.ShouldBeNull();
    }

    [Fact]
    public async Task A_proposed_blueprint_of_a_run_still_running_carries_no_discussion_limits()
    {
        PlanningRun run = Given(PlanningRunBuilder.Running(_projectId));
        _runs.FindBlueprintAsync(run.Id, Arg.Any<CancellationToken>()).Returns(new StoredBlueprint(PlanningUpdates.Blueprint, null, null));

        Result<BlueprintResponse> result = await HandleAsync(run.Id.Value);

        result.Value.DiscussionLimits.ShouldBeNull();
    }

    [Fact]
    public async Task A_run_without_a_stored_blueprint_has_no_blueprint_yet()
    {
        PlanningRun run = Given(PlanningRunBuilder.Running(_projectId));

        Result<BlueprintResponse> result = await HandleAsync(run.Id.Value);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.NoBlueprintYet);
    }

    [Fact]
    public async Task An_unknown_run_is_not_found()
    {
        Result<BlueprintResponse> result = await HandleAsync(Guid.NewGuid());

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunNotFound);
    }

    private Task<Result<BlueprintResponse>> HandleAsync(Guid runId) =>
        new GetPlanningRunBlueprintHandler(_runs, _limits).HandleAsync(
            new GetPlanningRunBlueprintQuery(_projectId.Value, runId), TestContext.Current.CancellationToken);

    private PlanningRun Given(PlanningRun run)
    {
        _runs.FindAsync(run.Id, Arg.Any<CancellationToken>()).Returns(run);
        return run;
    }
}
