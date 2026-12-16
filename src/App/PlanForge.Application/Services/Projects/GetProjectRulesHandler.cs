using PlanForge.Application.Contracts.Services.Documents;
using PlanForge.Application.Models.Projects;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Projects;

namespace PlanForge.Application.Services.Projects;

/// <summary>
/// Reports the project limits, the ingestion limits, and the extensions the registered extractors
/// read, so a new format shows up here without a change to this handler.
/// </summary>
public sealed class GetProjectRulesHandler(IngestionPolicy policy, IEnumerable<IDocumentTextExtractor> extractors)
{
    /// <summary>Synchronous: it reads in-memory values and does no I/O.</summary>
    public ProjectRulesResponse Handle() => new(
        ProjectLimits.MaxNameLength,
        ProjectLimits.MinDurationWeeks,
        ProjectLimits.MaxDurationWeeks,
        policy.MaxFileBytes,
        [.. extractors.SelectMany(extractor => extractor.AcceptedExtensions).Distinct(StringComparer.Ordinal)],
        policy.MaxChunksPerDocument);
}
