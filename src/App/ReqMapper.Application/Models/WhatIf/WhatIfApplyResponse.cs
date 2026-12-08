using ReqMapper.Application.Models.Plans;

namespace ReqMapper.Application.Models.WhatIf;

/// <summary>
/// The answer of an apply: either the new plan version, or the changes that could not be applied (never both). The
/// rejected list travels beside the failure because a <c>Result</c> error carries no data; the endpoint turns it into
/// the <c>rejected</c> extension of the problem response.
/// </summary>
public sealed record WhatIfApplyResponse(PlanVersionResponse? Version, IReadOnlyList<WhatIfChangeResponse>? Rejected);
