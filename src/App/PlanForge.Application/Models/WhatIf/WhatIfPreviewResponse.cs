namespace PlanForge.Application.Models.WhatIf;

/// <summary>
/// The checked changes of a message and their effect, based on one plan version. Nothing is saved.
/// <paramref name="CanApply"/> is true when there is at least one change, every change is ready and no question is open.
/// <paramref name="Impact"/> is null when there is nothing to show an effect for (no change could be edited in).
/// </summary>
public sealed record WhatIfPreviewResponse(
    Guid BasedOnVersionId,
    int BasedOnVersionNumber,
    IReadOnlyList<WhatIfChangeResponse> Changes,
    IReadOnlyList<WhatIfQuestionResponse> Questions,
    bool HasUnrecognisedText,
    bool CanApply,
    WhatIfImpactResponse? Impact);
