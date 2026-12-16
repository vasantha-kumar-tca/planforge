using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Models.WhatIf;

namespace PlanForge.Application.Helpers.WhatIf;

/// <summary>The result of allocating the edited plan once: its content (with the new allocation), the verdicts after pin failures, and the effect.</summary>
public sealed record WhatIfDryRun(PlanContent Content, IReadOnlyList<WhatIfVerdict> Verdicts, WhatIfImpactResponse Impact);
