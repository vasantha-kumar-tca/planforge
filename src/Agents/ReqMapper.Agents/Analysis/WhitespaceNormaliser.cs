using System.Text;

namespace ReqMapper.Agents.Analysis;

/// <summary>
/// Collapses every run of white space (spaces, tabs, line breaks, non-breaking spaces) to one space and trims
/// the ends. Documents wrap lines and pad text differently from how a model copies it, so quotes and chunk
/// text are compared after this step. Letters are never changed.
/// </summary>
internal static class WhitespaceNormaliser
{
    public static string Normalise(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        StringBuilder builder = new(text.Length);
        bool pendingSpace = false;

        foreach (char character in text)
        {
            if (char.IsWhiteSpace(character))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(character);
        }

        return builder.ToString();
    }

    /// <summary>
    /// Maps an index in the normalised text back to the index of the character that produced it in the original.
    /// A space that stands for a run of white space maps to the first character of the run.
    /// </summary>
    /// <param name="text">The original text.</param>
    /// <param name="normalisedOffset">A 0-based index into <c>Normalise(text)</c>.</param>
    /// <returns>The original index, or the text length when the offset is past the normalised text.</returns>
    public static int OriginalOffset(string text, int normalisedOffset)
    {
        ArgumentNullException.ThrowIfNull(text);

        int normalisedIndex = 0;
        int whitespaceRunStart = -1;

        for (int index = 0; index < text.Length; index++)
        {
            if (char.IsWhiteSpace(text[index]))
            {
                if (whitespaceRunStart < 0 && normalisedIndex > 0)
                {
                    whitespaceRunStart = index;
                }

                continue;
            }

            if (whitespaceRunStart >= 0)
            {
                if (normalisedIndex == normalisedOffset)
                {
                    return whitespaceRunStart;
                }

                normalisedIndex++;
                whitespaceRunStart = -1;
            }

            if (normalisedIndex == normalisedOffset)
            {
                return index;
            }

            normalisedIndex++;
        }

        return text.Length;
    }
}
