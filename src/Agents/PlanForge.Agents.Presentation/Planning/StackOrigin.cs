using PlanForge.Agents.Abstractions.Presentation;

namespace PlanForge.Agents.Presentation.Planning;

/// <summary>Where a technology choice comes from: the requirements mandate it, or the architect proposes it from the team's skills.</summary>
internal static class StackOrigin
{
    private const string Mandated = "Mandated";

    /// <summary>Whether the requirements mandate the technology.</summary>
    public static bool IsMandated(DeckStackChoice choice)
    {
        ArgumentNullException.ThrowIfNull(choice);

        return string.Equals(choice.Origin, Mandated, StringComparison.OrdinalIgnoreCase);
    }
}
