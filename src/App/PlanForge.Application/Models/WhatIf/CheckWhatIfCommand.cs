namespace PlanForge.Application.Models.WhatIf;

/// <summary>Checks changes the client already holds (for example after the user chose a person) without the model.</summary>
public sealed record CheckWhatIfCommand(Guid ProjectId, Guid VersionId, IReadOnlyList<WhatIfChangeRequest?>? Changes);
