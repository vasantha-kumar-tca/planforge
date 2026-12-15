using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Wordprocessing;

namespace ReqMapper.Infrastructure.Documents;

/// <summary>
/// Which list levels of a Word document are numbered and which are bullets, from the numbering
/// part. A level is ordered unless its number format is a bullet or none. Per-list overrides
/// (<c>w:lvlOverride</c>) are not followed, and a list without a numbering definition counts as a
/// bullet list.
/// </summary>
internal sealed class WordListNumbering
{
    private const string AbstractNumElement = "abstractNum";
    private const string NumElement = "num";

    private readonly Dictionary<int, int> _abstractNumberByNumberId;
    private readonly Dictionary<(int AbstractNumberId, int Level), bool> _orderedByLevel;

    private WordListNumbering(
        Dictionary<int, int> abstractNumberByNumberId, Dictionary<(int AbstractNumberId, int Level), bool> orderedByLevel)
    {
        _abstractNumberByNumberId = abstractNumberByNumberId;
        _orderedByLevel = orderedByLevel;
    }

    /// <summary>A document without a numbering part has no numbered lists.</summary>
    public static WordListNumbering None { get; } = new([], []);

    /// <summary>Reads the numbering part forward-only, keeping one definition in memory at a time.</summary>
    public static WordListNumbering Read(Stream numberingPart, int maxElementCharacters)
    {
        ArgumentNullException.ThrowIfNull(numberingPart);

        Dictionary<int, int> abstractNumberByNumberId = [];
        Dictionary<(int, int), bool> orderedByLevel = [];
        using System.Xml.XmlReader reader = PartXml.CreateReader(numberingPart);

        while (PartXml.ReadNext(reader, IsDefinition, maxElementCharacters) is PartElement element)
        {
            if (element.LocalName == AbstractNumElement)
            {
                AddLevels(orderedByLevel, new AbstractNum(element.OuterXml));
            }
            else
            {
                AddInstance(abstractNumberByNumberId, new NumberingInstance(element.OuterXml));
            }
        }

        return new WordListNumbering(abstractNumberByNumberId, orderedByLevel);
    }

    /// <summary>Whether level <paramref name="level"/> of list <paramref name="numberId"/> counts 1, 2, 3 (or a, b, c) rather than bullets.</summary>
    public bool IsOrdered(int numberId, int level) =>
        _abstractNumberByNumberId.TryGetValue(numberId, out int abstractNumberId)
        && _orderedByLevel.TryGetValue((abstractNumberId, level), out bool ordered)
        && ordered;

    private static bool IsDefinition(string xmlNamespace, string localName) =>
        xmlNamespace == PartXml.WordprocessingNamespace && localName is AbstractNumElement or NumElement;

    private static void AddLevels(Dictionary<(int, int), bool> orderedByLevel, AbstractNum abstractNum)
    {
        if (abstractNum.AbstractNumberId?.Value is not int abstractNumberId)
        {
            return;
        }

        foreach (Level level in abstractNum.Elements<Level>())
        {
            if (level.LevelIndex?.Value is int index)
            {
                EnumValue<NumberFormatValues>? format = level.NumberingFormat?.Val;
                orderedByLevel[(abstractNumberId, index)] =
                    format?.Value is NumberFormatValues value && value != NumberFormatValues.Bullet && value != NumberFormatValues.None;
            }
        }
    }

    private static void AddInstance(Dictionary<int, int> abstractNumberByNumberId, NumberingInstance instance)
    {
        if (instance.NumberID?.Value is int numberId && instance.AbstractNumId?.Val?.Value is int abstractNumberId)
        {
            abstractNumberByNumberId[numberId] = abstractNumberId;
        }
    }
}
