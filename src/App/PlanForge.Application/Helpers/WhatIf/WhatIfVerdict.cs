using PlanForge.Application.Models.WhatIf;
using PlanForge.Domain.Planning;

namespace PlanForge.Application.Helpers.WhatIf;

/// <summary>
/// What the checks decided about one change. <paramref name="Request"/> is the request with what the checks filled in
/// (the person of an unpin, the ID of a placeholder). A ready change has a <paramref name="Change"/>; a rejected one has a
/// <paramref name="Reason"/>; a change that has neither waits for the user to choose a person.
/// </summary>
public sealed record WhatIfVerdict(WhatIfProposedChange Item, WhatIfChangeRequest Request, WhatIfChange? Change, WhatIfRejectionReason? Reason)
{
    public string Status => Reason is not null
        ? WhatIfChangeStatuses.Rejected
        : Change is not null ? WhatIfChangeStatuses.Ready : WhatIfChangeStatuses.NeedsChoice;

    public bool IsReady => Status == WhatIfChangeStatuses.Ready;

    public WhatIfVerdict Reject(WhatIfRejectionReason reason) => this with { Change = null, Reason = reason };
}
