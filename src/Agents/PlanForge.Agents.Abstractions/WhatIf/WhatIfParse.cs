namespace PlanForge.Agents.Abstractions.WhatIf;

/// <summary>The result of reading one What-If message.</summary>
/// <param name="Outcome">Whether the parse completed, and if not, why.</param>
/// <param name="Changes">The verified changes; empty unless the outcome is <see cref="WhatIfParseOutcome.Completed"/>.</param>
/// <param name="HasUnrecognisedText">Whether the model says part of the message did not describe a change.</param>
public sealed record WhatIfParse(WhatIfParseOutcome Outcome, IReadOnlyList<ParsedWhatIfChange> Changes, bool HasUnrecognisedText);
