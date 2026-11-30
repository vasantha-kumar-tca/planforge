using System.Text;

namespace ReqMapper.Infrastructure.Documents;

/// <summary>
/// Collects the markup an <see cref="System.Xml.XmlWriter"/> writes and throws
/// <see cref="PackageElementTooLargeException"/> the moment it would pass the limit, so an oversized
/// element is never held in memory whole.
/// </summary>
internal sealed class BoundedElementWriter(int maxCharacters) : TextWriter
{
    private readonly StringBuilder _markup = new();

    public override Encoding Encoding => Encoding.Unicode;

    public override void Write(char value) => Append(new ReadOnlySpan<char>(in value));

    public override void Write(char[] buffer, int index, int count) => Append(buffer.AsSpan(index, count));

    public override void Write(ReadOnlySpan<char> buffer) => Append(buffer);

    public override void Write(string? value) => Append(value);

    public override string ToString() => _markup.ToString();

    private void Append(ReadOnlySpan<char> text)
    {
        if (_markup.Length + (long)text.Length > maxCharacters)
        {
            throw new PackageElementTooLargeException(maxCharacters);
        }

        _markup.Append(text);
    }
}
