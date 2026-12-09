namespace ReqMapper.Agents.Presentation.Planning;

/// <summary>
/// The slides of one section of the deck while the planner fits the deck to its cap. A section can lose pages, down to one;
/// what it lost is counted so the last page can say so.
/// </summary>
internal sealed class DeckSection
{
    private readonly List<DeckSlide> _pages;

    public DeckSection(string name, string rowNoun, IEnumerable<DeckSlide> pages, bool hasNarrative = true)
    {
        Name = name;
        RowNoun = rowNoun;
        HasNarrative = hasNarrative;
        _pages = [.. pages];
    }

    public string Name { get; }

    /// <summary>What a row is, plural, for the "N more ..." line.</summary>
    public string RowNoun { get; }

    /// <summary>Whether the narrative writes a text for this section. The title and the summary slides do not use section texts.</summary>
    public bool HasNarrative { get; }

    public int PageCount => _pages.Count;

    public int HiddenRows { get; private set; }

    /// <summary>Drops the last page and counts its rows as hidden. The first page is never dropped.</summary>
    public void DropLastPage()
    {
        if (_pages.Count < 2)
        {
            throw new InvalidOperationException($"The section {Name} has one page and cannot lose it.");
        }

        HiddenRows += _pages[^1].RowCount;
        _pages.RemoveAt(_pages.Count - 1);
    }

    /// <summary>The final slides: the narrative section on the first page, page numbers in titles, and the "N more" line on the last page.</summary>
    public IEnumerable<DeckSlide> Finish()
    {
        for (int index = 0; index < _pages.Count; index++)
        {
            DeckSlide page = _pages[index];
            string title = NumberedTitle(page.Title, index);
            bool isLast = index == _pages.Count - 1;

            yield return page with
            {
                Title = title,
                Section = index == 0 && HasNarrative ? Name : null,
                MoreLine = isLast && HiddenRows > 0 ? MoreLine(HiddenRows, RowNoun) : page.MoreLine,
            };
        }
    }

    // Pages that share a title are numbered among themselves, after any trimming: "Assignments: Asha (1 of 2)".
    private string NumberedTitle(string title, int index)
    {
        int total = _pages.Count(page => page.Title == title);

        return total > 1 ? $"{title} ({_pages.Take(index + 1).Count(page => page.Title == title)} of {total})" : title;
    }

    public static string MoreLine(int count, string rowNoun) => $"{DeckFormat.Count(count)} more {rowNoun} — see the app for the full list";
}
