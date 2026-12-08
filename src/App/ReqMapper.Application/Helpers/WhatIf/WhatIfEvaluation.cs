using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Models.WhatIf;
using ReqMapper.Domain.Planning;

namespace ReqMapper.Application.Helpers.WhatIf;

/// <summary>
/// A built preview plus what applying it needs: the edited content (allocated) and the stored changes, both set only
/// when <see cref="WhatIfPreviewResponse.CanApply"/> is true.
/// </summary>
public sealed record WhatIfEvaluation(WhatIfPreviewResponse Preview, PlanContent? Content, IReadOnlyList<WhatIfChange> Changes);
