namespace PlanForge.Application.Contracts.Models.Documents;

/// <summary>
/// One block of a Word document. Which members are set depends on <see cref="Kind"/>: a heading has
/// <see cref="Text"/> and <see cref="Level"/> (1 to 6); a list item has <see cref="Text"/>,
/// <see cref="Level"/> (nesting, 0 to 8) and <see cref="Ordered"/>; a paragraph has <see cref="Text"/>;
/// a table has <see cref="Rows"/> (cell text) and <see cref="HasHeaderRow"/>.
/// </summary>
public sealed record WordBlock(
    WordBlockKind Kind,
    string? Text,
    int? Level,
    bool? Ordered,
    bool? HasHeaderRow,
    IReadOnlyList<IReadOnlyList<string>>? Rows);
