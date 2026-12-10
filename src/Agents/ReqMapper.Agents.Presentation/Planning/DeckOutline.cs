namespace ReqMapper.Agents.Presentation.Planning;

/// <summary>The planned deck: its slides in order, with the sections the narrative may write about.</summary>
/// <param name="Slides">The slides, in order.</param>
internal sealed record DeckOutline(IReadOnlyList<DeckSlide> Slides)
{
    /// <summary>The sections that have narrative text on a slide, in slide order.</summary>
    public IReadOnlyList<string> Sections => [.. Slides.Select(slide => slide.Section).OfType<string>().Distinct(StringComparer.Ordinal)];

    /// <summary>
    /// The slides a section's text sits on: the slide that carries the section and the slides that follow it without a section of
    /// their own. A divider ends a section, so its slides never run into the next group.
    /// </summary>
    public IReadOnlyList<DeckSlide> SlidesOf(string section)
    {
        int start = Slides.ToList().FindIndex(slide => slide.Section == section);
        if (start < 0)
        {
            return [];
        }

        return [.. Slides.Skip(start).Take(1).Concat(Slides.Skip(start + 1).TakeWhile(slide => slide.Section is null && slide.Kind != SlideKind.Divider))];
    }
}
