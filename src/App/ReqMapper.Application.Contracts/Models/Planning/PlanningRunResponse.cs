using System.Text.Json.Serialization;
using ReqMapper.Domain.Planning;

namespace ReqMapper.Application.Contracts.Models.Planning;

/// <summary>A run as the client sees it: where it is, how far, why it failed when it did, its warnings, and whether Retry is offered.</summary>
public sealed record PlanningRunResponse(
    Guid RunId,
    Guid ProjectId,
    string Status,
    string Stage,
    int ChunksAnalysed,
    int ChunkTotal,
    PlanningFailureResponse? Failure,
    bool CanRetry,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<PlanningWarningResponse> Warnings)
{
    /// <summary>Nothing more is published for this run until the user acts: it waits, is approved, failed or completed.</summary>
    [JsonIgnore]
    public bool IsFinished => Status != nameof(PlanningRunStatus.Running);
}
