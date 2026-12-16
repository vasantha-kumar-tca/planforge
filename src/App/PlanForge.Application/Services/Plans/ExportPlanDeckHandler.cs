using PlanForge.Agents.Abstractions.Presentation;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Application.Contracts.Repositories.Plans;
using PlanForge.Application.Contracts.Repositories.Projects;
using PlanForge.Application.Helpers.Plans;
using PlanForge.Application.Helpers.Projects;
using PlanForge.Application.Models.Planning;
using PlanForge.Application.Models.Plans;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.Plans;

/// <summary>
/// Makes the PowerPoint deck of one plan version. The tone must be executive or technical (Validation otherwise). A project that
/// does not exist or is another owner's is ProjectNotFound; a version the project does not have is VersionNotFound. The figures
/// come from the same presenter as the plan view, so the deck matches the page. When the deck add-on is not installed the result
/// is DeckExportNotAvailable (Unavailable). A model that cannot write the wording is not an error: the deck uses fixed text and
/// says so in <see cref="PlanDeckFile.NarrativeSource"/>.
/// </summary>
public sealed class ExportPlanDeckHandler(
    IProjectRepository projects,
    IPlanVersionRepository plans,
    IPlanningRunRepository runs,
    PlanVersionPresenter presenter,
    IDeckGenerator generator)
{
    public async Task<Result<PlanDeckFile>> HandleAsync(ExportPlanDeckRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!TryParseTone(request.Tone, out DeckTone tone))
        {
            return Result.Failure<PlanDeckFile>(PlanVersionErrors.DeckToneInvalid);
        }

        Result<Project> project = await projects.FindAsync(request.ProjectId, cancellationToken);
        if (project.IsFailure)
        {
            return Result.Failure<PlanDeckFile>(project.Errors);
        }

        StoredPlanVersion? stored = request.VersionId == Guid.Empty
            ? null
            : await plans.FindAsync(project.Value.Id, new PlanVersionId(request.VersionId), cancellationToken);
        if (stored is null)
        {
            return Result.Failure<PlanDeckFile>(PlanVersionErrors.VersionNotFound);
        }

        PlanVersionResponse plan = await presenter.ViewAsync(stored, PlanBreakdownFilter.None, cancellationToken);
        StoredBlueprint? blueprint = await runs.FindBlueprintAsync(stored.Version.RunId, cancellationToken);
        DeckRequest deck = DeckRequestMapper.Map(project.Value.Name, plan, blueprint?.ToResponse(stored.Version.RunId, discussionLimits: null), tone);

        DeckResult result = await generator.GenerateAsync(deck, cancellationToken);

        return result is { Outcome: DeckOutcome.Created, Content: not null }
            ? Result.Success(new PlanDeckFile(result.Content, DeckFileName.Of(project.Value.Name, plan.Number, tone), result.NarrativeSource.ToString()))
            : Result.Failure<PlanDeckFile>(PlanVersionErrors.DeckExportNotAvailable);
    }

    // Only the names count: Enum.TryParse would also accept "1".
    private static bool TryParseTone(string? text, out DeckTone tone)
    {
        tone = default;
        string? name = Enum.GetNames<DeckTone>().FirstOrDefault(candidate => string.Equals(candidate, text, StringComparison.OrdinalIgnoreCase));

        return name is not null && Enum.TryParse(name, out tone);
    }
}
