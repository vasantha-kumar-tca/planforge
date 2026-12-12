namespace ReqMapper.Agents.Abstractions.Streaming;

/// <summary>Why the guard refused an external tool call.</summary>
public enum ExternalCallRefusal
{
    /// <summary>A URL argument is not https, or not on an allowed host.</summary>
    UrlNotAllowed,

    /// <summary>The step has used up its external call budget.</summary>
    BudgetUsedUp,

    /// <summary>The arguments are longer than the limit.</summary>
    ArgumentTooLong,

    /// <summary>An argument contains a hidden or line-break character.</summary>
    HiddenCharacter,

    /// <summary>An argument has a type the guard cannot check.</summary>
    UnsupportedArgument,
}
