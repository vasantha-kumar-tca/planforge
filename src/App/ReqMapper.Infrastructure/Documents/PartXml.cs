using System.Xml;

namespace ReqMapper.Infrastructure.Documents;

/// <summary>An element cut out of a part's XML: its local name and its complete markup.</summary>
internal readonly record struct PartElement(string LocalName, string OuterXml);

/// <summary>
/// Forward-only reading of an Open XML part's XML. The SDK's own forward-only readers take a part,
/// not a stream, so they cannot read through <see cref="ReqMapper.Application.Contracts.Models.Documents.LimitedReadStream"/>. Here
/// the XML reader sits on the capped stream, DTDs are prohibited, and only the small elements
/// that carry text (a paragraph, a shape, a style) are handed to the SDK to be parsed into typed
/// objects, one at a time.
/// </summary>
/// <remarks>
/// <c>Ingestion:MaxPackageElementCharacters</c> bounds the markup copied out of one element, counted as it
/// is written. It does not bound a single text node or attribute value: <see cref="XmlReader"/> builds
/// those whole before the copy sees them, so one huge text run is limited only by the part-size cap
/// (<c>Ingestion:MaxPackagePartBytes</c>, enforced by <see cref="ReqMapper.Application.Contracts.Models.Documents.LimitedReadStream"/>).
/// </remarks>
internal static class PartXml
{
    public const string WordprocessingNamespace = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    public const string PresentationNamespace = "http://schemas.openxmlformats.org/presentationml/2006/main";
    public const string DrawingNamespace = "http://schemas.openxmlformats.org/drawingml/2006/main";

    public static XmlReader CreateReader(Stream part)
    {
        ArgumentNullException.ThrowIfNull(part);

        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
        return XmlReader.Create(part, settings);
    }

    /// <summary>
    /// Skips ahead to the next element for which <paramref name="isWanted"/> is true and returns it whole
    /// (its children are not visited separately); <see langword="null"/> at the end of the part.
    /// </summary>
    /// <param name="reader">Positioned anywhere in the part; afterwards it is just past the returned element.</param>
    /// <param name="isWanted">Tells from the element's namespace and local name whether to return it.</param>
    /// <param name="maxElementCharacters">The most characters of markup the copy of one element may have (see the class remarks for what this does not bound).</param>
    /// <exception cref="PackageElementTooLargeException">An element is larger than the limit; it was not read whole.</exception>
    public static PartElement? ReadNext(XmlReader reader, Func<string, string, bool> isWanted, int maxElementCharacters)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(isWanted);

        while (!reader.EOF)
        {
            if (reader.NodeType == XmlNodeType.Element && isWanted(reader.NamespaceURI, reader.LocalName))
            {
                string localName = reader.LocalName;
                return new PartElement(localName, CopyElement(reader, maxElementCharacters));
            }

            reader.Read();
        }

        return null;
    }

    // ReadOuterXml would build the whole element before any size check; here the copy stops at the limit,
    // though a single text node or attribute value is still read whole by the reader first.
    private static string CopyElement(XmlReader reader, int maxElementCharacters)
    {
        using var markup = new BoundedElementWriter(maxElementCharacters);
        var settings = new XmlWriterSettings { ConformanceLevel = ConformanceLevel.Fragment, OmitXmlDeclaration = true };
        using (XmlWriter writer = XmlWriter.Create(markup, settings))
        {
            writer.WriteNode(reader, defattr: true);
        }

        return markup.ToString();
    }
}
