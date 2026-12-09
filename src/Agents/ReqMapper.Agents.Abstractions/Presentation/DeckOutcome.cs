namespace ReqMapper.Agents.Abstractions.Presentation;

/// <summary>How a deck request ended.</summary>
public enum DeckOutcome
{
    /// <summary>The deck was built.</summary>
    Created,

    /// <summary>The host has not installed the deck add-on, so no deck can be built.</summary>
    NotInstalled,
}
