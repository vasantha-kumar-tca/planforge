using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Domain.Planning;

namespace ReqMapper.Application.Models.Planning;

/// <summary>Maps planning runs and digests to what the client receives.</summary>
internal static class PlanningMappings
{
    public static PlanningRunResponse ToResponse(this PlanningRun run, bool canRetry) => new(
        run.Id.Value,
        run.ProjectId.Value,
        run.Status.ToString(),
        run.Stage.ToString(),
        run.ChunksAnalysed,
        run.ChunkTotal,
        run.Failure is null ? null : new PlanningFailureResponse(run.Failure.Code, run.Failure.Message),
        canRetry,
        run.CreatedAt,
        run.UpdatedAt,
        [.. run.Warnings.Select(warning => new PlanningWarningResponse(warning.Stage.ToString(), warning.Code.ToString(), PlanningWarningMessages.For(warning)))],
        run.Clarification is null ? null : new PlanningClarificationResponse(run.Clarification.Summary, run.Clarification.Questions));

    public static RequirementsDigestResponse ToResponse(this RequirementsDigest digest) => new(
        [.. digest.Capabilities.Select(capability => new CapabilityResponse(
            capability.Name, capability.Statement, ToIds(capability.EvidenceIds)))],
        [.. digest.Technologies.Select(technology => new TechnologyResponse(
            technology.Technology, technology.Stance.ToString(), technology.Statement, ToIds(technology.EvidenceIds)))],
        [.. digest.Evidence.Select(ToResponse)],
        digest.ChunksAnalysed);

    private static EvidenceResponse ToResponse(Evidence evidence) => new(
        evidence.Id.Value,
        evidence.Quote,
        evidence.Location.DocumentId,
        evidence.Location.DocumentName,
        evidence.Location.HeadingPath,
        evidence.Location.StartLine,
        evidence.Location.EndLine,
        evidence.Location.PageNumber,
        evidence.Location.SlideNumber);

    private static IReadOnlyList<int> ToIds(IReadOnlyList<EvidenceId> ids) => [.. ids.Select(id => id.Value)];
}
