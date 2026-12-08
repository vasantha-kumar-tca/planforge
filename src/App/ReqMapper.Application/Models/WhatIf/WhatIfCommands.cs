using ReqMapper.Application.Models.Plans;

namespace ReqMapper.Application.Models.WhatIf;

/// <summary>Reads a sentence into changes and previews them against a version.</summary>
public sealed record ParseWhatIfCommand(Guid ProjectId, Guid VersionId, string? Message);

/// <summary>Checks changes the client already holds (for example after the user chose a person) without the model.</summary>
public sealed record CheckWhatIfCommand(Guid ProjectId, Guid VersionId, IReadOnlyList<WhatIfChangeRequest?>? Changes);

/// <summary>Applies the changes as a new plan version. The filter only shapes the answer.</summary>
public sealed record ApplyWhatIfCommand(Guid ProjectId, Guid VersionId, IReadOnlyList<WhatIfChangeRequest?>? Changes, PlanFilterRequest Filter);
