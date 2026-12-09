namespace ReqMapper.Agents.Abstractions.Presentation;

/// <summary>Where the prose of a deck came from.</summary>
public enum DeckNarrativeSource
{
    /// <summary>The Presentation agent wrote it and C# verified it.</summary>
    Agent,

    /// <summary>The fixed wording of the add-on, because the agent could not supply usable text.</summary>
    Fallback,
}
