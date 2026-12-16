namespace PlanForge.Agents.Presentation.Narrative;

/// <summary>The prose of a deck: a summary and a short text per section. The agent writes it; C# verifies it before it is shown.</summary>
/// <param name="Summary">A short overview of the plan, at most 600 characters.</param>
/// <param name="Sections">One text per section the model chose to write about.</param>
internal sealed record DeckNarrative(string Summary, IReadOnlyList<DeckSectionText> Sections);

/// <summary>The text of one section of the deck.</summary>
/// <param name="Section">The section's name, one of those the request listed.</param>
/// <param name="Text">One or two sentences, at most 300 characters.</param>
internal sealed record DeckSectionText(string Section, string Text);
