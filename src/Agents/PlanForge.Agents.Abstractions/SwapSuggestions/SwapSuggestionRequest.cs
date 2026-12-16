using PlanForge.Agents.Abstractions.Matching;

namespace PlanForge.Agents.Abstractions.SwapSuggestions;

/// <summary>One turn of the swap conversation. Every text in it is untrusted data.</summary>
/// <param name="Layer">The blueprint layer the user wants to swap a technology in.</param>
/// <param name="CurrentTechnology">The technology the layer has now; never suggested back.</param>
/// <param name="CurrentSkillName">The skill the layer's current technology needs.</param>
/// <param name="OtherChoices">The choices of the other layers of the proposed blueprint.</param>
/// <param name="MandatedTechnologies">The blueprint technologies that the requirements mandate.</param>
/// <param name="EarlierTurns">The turns before this one, oldest first.</param>
/// <param name="Message">What the user wrote this turn; may be empty.</param>
/// <param name="Scope">The pool scope of the run the plan came from, or <see langword="null"/> for the whole pool.</param>
public sealed record SwapSuggestionRequest(
    string Layer,
    string CurrentTechnology,
    string CurrentSkillName,
    IReadOnlyList<BlueprintLayerChoice> OtherChoices,
    IReadOnlyList<string> MandatedTechnologies,
    IReadOnlyList<SwapChatTurn> EarlierTurns,
    string Message,
    PlanningPoolScope? Scope = null);
