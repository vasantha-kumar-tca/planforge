namespace PlanForge.Application.Models.Documents;

/// <summary>One block; <see cref="Kind"/> is the <c>WordBlockKind</c> name. Which other members are set follows the kind.</summary>
public sealed record WordBlockResponse(
    string Kind,
    string? Text,
    int? Level,
    bool? Ordered,
    bool? HasHeaderRow,
    IReadOnlyList<IReadOnlyList<string>>? Rows);
