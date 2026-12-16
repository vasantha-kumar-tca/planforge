using PlanForge.Application.Models.Plans;

namespace PlanForge.Application.Models.WhatIf;

/// <summary>Applies the changes as a new plan version. The filter only shapes the answer.</summary>
public sealed record ApplyWhatIfCommand(Guid ProjectId, Guid VersionId, IReadOnlyList<WhatIfChangeRequest?>? Changes, PlanFilterRequest Filter);
