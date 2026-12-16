namespace PlanForge.Agents.Agents.TaskDecomposer;

/// <summary>The approved blueprint as the Task Decomposer reads it: plain data for the user message.</summary>
/// <param name="Layers">One entry per layer of the blueprint.</param>
internal sealed record DecomposerBlueprint(IReadOnlyList<DecomposerLayer> Layers);

/// <summary>One layer of the approved blueprint.</summary>
/// <param name="Layer">The layer's name.</param>
/// <param name="Technology">The approved technology.</param>
/// <param name="SkillName">The skill a person needs to build with it.</param>
internal sealed record DecomposerLayer(string Layer, string Technology, string SkillName);
