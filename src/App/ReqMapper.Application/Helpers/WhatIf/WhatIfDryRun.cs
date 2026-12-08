using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Models.WhatIf;

namespace ReqMapper.Application.Helpers.WhatIf;

/// <summary>The result of allocating the edited plan once: its content (with the new allocation), the verdicts after pin failures, and the effect.</summary>
public sealed record WhatIfDryRun(PlanContent Content, IReadOnlyList<WhatIfVerdict> Verdicts, WhatIfImpactResponse Impact);
