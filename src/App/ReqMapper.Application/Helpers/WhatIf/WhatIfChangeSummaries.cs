using ReqMapper.Application.Helpers.Plans;
using ReqMapper.Application.Models.WhatIf;
using ReqMapper.Domain.Planning;

namespace ReqMapper.Application.Helpers.WhatIf;

/// <summary>Shows a stored What-If change for the version list, naming the person as they are called now.</summary>
public static class WhatIfChangeSummaries
{
    public static WhatIfChangeSummary Of(WhatIfChange change, IReadOnlyDictionary<Guid, string> names)
    {
        ArgumentNullException.ThrowIfNull(change);

        return new WhatIfChangeSummary(
            WhatIfChangeKinds.Of(change.Kind),
            change.MemberId,
            PlanMemberNames.Of(change.MemberId, names),
            change.TaskId,
            change.LeaveWeeks,
            change.LeaveHours,
            change.FromWeeklyHours,
            change.ToWeeklyHours,
            change.PlaceholderLabel);
    }
}
