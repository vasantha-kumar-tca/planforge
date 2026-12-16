namespace PlanForge.Agents.Agents.SwapSuggester;

/// <summary>The current technology of the layer and its skill, as the prompt's <c>&lt;current_choice&gt;</c> block carries them.</summary>
/// <param name="Technology">The current technology.</param>
/// <param name="SkillName">The skill it needs.</param>
internal sealed record SwapCurrentChoice(string Technology, string SkillName);
