namespace ReqMapper.Testing.Documents.Samples;

/// <summary>One line of a sample page: its text, size and weight. An empty text is a blank line.</summary>
internal readonly record struct SampleLine(string Text, double FontSize, bool Bold)
{
    private const double LineSpacing = 4;

    /// <summary>The vertical space the line takes, so a page knows when it is full.</summary>
    public double Height => FontSize + LineSpacing;
}
