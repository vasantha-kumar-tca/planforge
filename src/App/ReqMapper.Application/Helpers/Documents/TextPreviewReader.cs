using System.Text;

namespace ReqMapper.Application.Helpers.Documents;

/// <summary>
/// Reads a text document as UTF-8 (a byte order mark is detected and removed) up to a character
/// limit, so a huge file is never held whole. One character more than the limit is read to know
/// whether the text was cut; the cut never falls inside a surrogate pair.
/// </summary>
public static class TextPreviewReader
{
    public static async Task<TextPreview> ReadAsync(Stream content, int maxCharacters, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxCharacters);

        using var reader = new StreamReader(content, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        char[] buffer = new char[maxCharacters + 1];
        int read = await reader.ReadBlockAsync(buffer.AsMemory(), cancellationToken);

        if (read <= maxCharacters)
        {
            return new TextPreview(new string(buffer, 0, read), IsTruncated: false);
        }

        int length = char.IsHighSurrogate(buffer[maxCharacters - 1]) ? maxCharacters - 1 : maxCharacters;
        return new TextPreview(new string(buffer, 0, length), IsTruncated: true);
    }
}
