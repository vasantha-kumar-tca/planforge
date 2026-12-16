namespace PlanForge.Application.Models.Planning;

/// <summary>The choice that a swap by the user replaced.</summary>
public sealed record ReplacedChoiceResponse(string Technology, string Origin, bool MandatedSwapConfirmed);
