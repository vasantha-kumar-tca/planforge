namespace ReqMapper.Agents.Abstractions.SwapSuggestions;

/// <summary>The bounds the library applies to a model's suggestions; a host applies the same bounds to the turns it replays.</summary>
public static class SwapSuggestionLimits
{
    /// <summary>The most suggestions one turn returns.</summary>
    public const int MaxSuggestions = 3;

    /// <summary>The longest technology or skill name, in characters; equals the host's limit on a swap's text.</summary>
    public const int MaxNameLength = 100;

    /// <summary>The longest reason, in characters.</summary>
    public const int MaxReasonLength = 300;
}
