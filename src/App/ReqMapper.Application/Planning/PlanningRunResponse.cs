namespace ReqMapper.Application.Planning;

/// <summary>A run as the client sees it: where it is, how far, and why it failed when it did.</summary>
public sealed record PlanningRunResponse(
    Guid RunId,
    Guid ProjectId,
    string Status,
    string Stage,
    int ChunksAnalysed,
    int ChunkTotal,
    PlanningFailureResponse? Failure,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
