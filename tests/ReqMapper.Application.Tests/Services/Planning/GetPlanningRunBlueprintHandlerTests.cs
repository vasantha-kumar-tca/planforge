using ReqMapper.Agents.Abstractions.ExternalTools;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Contracts.Repositories.Planning;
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

        result.Value.Choices[0].References.ShouldBe([new ExternalReferenceResponse("MicrosoftLearn", "Azure SQL overview", "https://learn.microsoft.com/azure/azure-sql")]);
        result.Value.Choices[1].References.ShouldBeEmpty();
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
        new GetPlanningRunBlueprintHandler(_runs).HandleAsync(
            new GetPlanningRunBlueprintQuery(_projectId.Value, runId), TestContext.Current.CancellationToken);

    private PlanningRun Given(PlanningRun run)
    {
        _runs.FindAsync(run.Id, Arg.Any<CancellationToken>()).Returns(run);
        return run;
    }
}
