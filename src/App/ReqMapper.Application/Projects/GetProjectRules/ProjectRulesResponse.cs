namespace ReqMapper.Application.Projects.GetProjectRules;

/// <summary>The limits the project and upload forms check before they send anything.</summary>
public sealed record ProjectRulesResponse(
    int MaxNameLength,
    int MinDurationWeeks,
    int MaxDurationWeeks,
    long MaxFileBytes,
    IReadOnlyList<string> AcceptedFileExtensions,
    int MaxChunksPerDocument);
