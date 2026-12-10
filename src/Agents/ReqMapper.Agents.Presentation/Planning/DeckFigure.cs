namespace ReqMapper.Agents.Presentation.Planning;

/// <summary>How a figure card looks: the usual card, the emphasised first card, or a card about a skill gap.</summary>
internal enum FigureTone
{
    Normal,
    Lead,
    Gap,
}

/// <summary>A labelled figure shown large on a card.</summary>
/// <param name="Label">What the figure is.</param>
/// <param name="Value">The figure, already formatted.</param>
/// <param name="Tone">How the card looks. A gap card also says "gap" in its label.</param>
internal sealed record DeckFigure(string Label, string Value, FigureTone Tone = FigureTone.Normal);
