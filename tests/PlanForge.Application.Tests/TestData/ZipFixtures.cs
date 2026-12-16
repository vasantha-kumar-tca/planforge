using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace PlanForge.Application.Tests.TestData;

/// <summary>Builds small ZIP files in memory, so no binary fixture is committed.</summary>
internal static class ZipFixtures
{
    public const string WordMainContentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml";
    public const string PowerPointMainContentType = "application/vnd.openxmlformats-officedocument.presentationml.presentation.main+xml";
    public const string MacroWordMainContentType = "application/vnd.ms-word.document.macroEnabled.main+xml";
    public const string SpreadsheetMainContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml";

    private const int EndRecordSize = 22;
    private const int EntryCountOffset = 10;
    private const int EntryCountOnDiskOffset = 8;

    /// <summary>A package whose <c>[Content_Types].xml</c> names <paramref name="mainContentType"/> for the main part.</summary>
    public static byte[] Package(string mainContentType, int extraEntries = 0) =>
        Zip(ContentTypes($"<Override PartName=\"/main.xml\" ContentType=\"{mainContentType}\"/>"), extraEntries);

    public static byte[] ContentTypes(string overrides) =>
        Encoding.UTF8.GetBytes(
            "<?xml version=\"1.0\" encoding=\"UTF-8\"?>"
            + "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">"
            + $"{overrides}</Types>");

    /// <summary>A ZIP with the given <c>[Content_Types].xml</c> bytes (none when null) and some filler entries.</summary>
    public static byte[] Zip(byte[]? contentTypes, int extraEntries = 0, int extraEntryBytes = 10)
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            if (contentTypes is not null)
            {
                Add(archive, "[Content_Types].xml", contentTypes);
            }

            for (int index = 0; index < extraEntries; index++)
            {
                Add(archive, $"part{index}.xml", new byte[extraEntryBytes]);
            }
        }

        return buffer.ToArray();
    }

    /// <summary>A Word package whose end record claims <paramref name="count"/> entries (a lying or ZIP64 count).</summary>
    public static byte[] WordPackageWithEndRecordCount(ushort count) =>
        WithEndRecordCount(Package(WordMainContentType), count);

    /// <summary>
    /// Like <see cref="WordPackageWithEndRecordCount"/>, with zero bytes inserted after the ZIP signature so
    /// the file is longer than the sniffing window and the end record is far from the start.
    /// </summary>
    public static byte[] PaddedWordPackageWithEndRecordCount(ushort count, int paddingBytes)
    {
        const int SignatureLength = 4;
        byte[] package = WordPackageWithEndRecordCount(count);
        return [.. package[..SignatureLength], .. new byte[paddingBytes], .. package[SignatureLength..]];
    }

    /// <summary>Writes <paramref name="count"/> into the end record without touching anything else.</summary>
    public static byte[] WithEndRecordCount(byte[] zip, ushort count)
    {
        byte[] patched = [.. zip];
        int record = patched.Length - EndRecordSize;
        BinaryPrimitives.WriteUInt16LittleEndian(patched.AsSpan(record + EntryCountOffset), count);
        BinaryPrimitives.WriteUInt16LittleEndian(patched.AsSpan(record + EntryCountOnDiskOffset), count);
        return patched;
    }

    private static void Add(ZipArchive archive, string name, byte[] content)
    {
        ZipArchiveEntry entry = archive.CreateEntry(name);
        using Stream stream = entry.Open();
        stream.Write(content);
    }
}
