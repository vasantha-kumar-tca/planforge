namespace PlanForge.Agents.Allocation;

/// <summary>The bounds C# puts on what the Resource Matcher may return. The prompt receives them as inputs.</summary>
internal static class AllocationReviewLimits
{
    /// <summary>The most suggestions kept from one answer; the rest are dropped.</summary>
    public const int MaxSuggestions = 5;

    /// <summary>The most pins one suggestion may hold.</summary>
    public const int MaxPinsPerSuggestion = 3;

    /// <summary>The most characters an explanation or a suggestion reason may have.</summary>
    public const int MaxTextCharacters = 400;
}
