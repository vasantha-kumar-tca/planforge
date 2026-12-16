using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Agents.Blueprint;

/// <summary>The outcome of checking a proposal: a blueprint, or the reasons it was rejected.</summary>
/// <param name="Blueprint">The verified blueprint, or <see langword="null"/> when the proposal was rejected.</param>
/// <param name="Errors">Why it was rejected, one line each. Never contains document text beyond the model's own words. Empty on success.</param>
internal sealed record BlueprintVerification(TechBlueprint? Blueprint, IReadOnlyList<string> Errors)
{
    public bool IsValid => Blueprint is not null;
}
