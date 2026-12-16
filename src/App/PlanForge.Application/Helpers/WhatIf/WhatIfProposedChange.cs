using PlanForge.Application.Models.WhatIf;

namespace PlanForge.Application.Helpers.WhatIf;

/// <summary>
/// One change on its way to the checks: the request, the words the user used, and what resolving them already decided.
/// <paramref name="Unresolved"/> is a reason found while reading the sentence (an unknown name or task, a missing detail);
/// <paramref name="Candidates"/> holds the people a name could mean when it matched more than one.
/// </summary>
public sealed record WhatIfProposedChange(
    WhatIfChangeRequest Request,
    string? MentionedName,
    string? TaskMention,
    WhatIfRejectionReason? Unresolved,
    IReadOnlyList<WhatIfPerson> Candidates)
{
    public static WhatIfProposedChange Of(WhatIfChangeRequest request) => new(request, null, null, null, []);
}
