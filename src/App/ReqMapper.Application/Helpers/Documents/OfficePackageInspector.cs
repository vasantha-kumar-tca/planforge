using System.Buffers.Binary;
using System.IO.Compression;
using System.Xml;
using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Helpers.Documents;

/// <summary>
/// Looks inside a ZIP file without trusting it, and says whether it is a Word document, a
/// PowerPoint presentation or some other ZIP. It uses the base class library only, and it runs
/// before any Open XML reader sees the file. Three steps, cheapest first:
/// <list type="number">
/// <item>Count the entries from the ZIP end-of-central-directory record, which we read ourselves.
/// <see cref="ZipArchive"/> builds an object per entry when it opens, so a file with millions of
/// entries must be refused before it is opened.</item>
/// <item>Open the archive (it fails on an end record whose count does not match the file) and check every entry's declared unpacked size.</item>
/// <item>Read <c>[Content_Types].xml</c> (small, no DTDs) to find the main part's content type.</item>
/// </list>
/// </summary>
internal static class OfficePackageInspector
{
    private const string ContentTypesEntry = "[Content_Types].xml";
    private const string OverrideElement = "Override";
    private const string DefaultElement = "Default";
    private const string ContentTypeAttribute = "ContentType";

    private const string WordMainContentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml";
    private const string PowerPointMainContentType = "application/vnd.openxmlformats-officedocument.presentationml.presentation.main+xml";

    // The record is 22 bytes and may be followed by a comment of up to 65 535 bytes.
    private const int EndRecordSize = 22;
    private const int MaxCommentBytes = ushort.MaxValue;
    private const uint EndRecordSignature = 0x06054B50;
    private const int EntryCountOffset = 10;
    private const ushort Zip64CountMarker = ushort.MaxValue;

    /// <param name="package">A seekable stream over the whole ZIP file. Left open and at an unspecified position.</param>
    /// <param name="limits">The entry count and part size above which the file is refused.</param>
    /// <param name="cancellationToken">Stops the inspection between entries.</param>
    /// <returns>
    /// <see cref="ContentSignature.WordDocument"/>, <see cref="ContentSignature.PowerPointPresentation"/>
    /// or <see cref="ContentSignature.ZipPackage"/>; or a failure: package limit exceeded, damaged file.
    /// </returns>
    public static Result<ContentSignature> Inspect(Stream package, PackageLimits limits, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(limits);

        ResultError limitExceeded = DocumentErrors.PackageLimitExceeded(limits.MaxEntries, limits.MaxPartBytes);

        int? declaredEntries = ReadDeclaredEntryCount(package);
        if (declaredEntries is null)
        {
            return Result.Failure<ContentSignature>(DocumentErrors.DamagedFile);
        }

        if (declaredEntries > limits.MaxEntries)
        {
            return Result.Failure<ContentSignature>(limitExceeded);
        }

        try
        {
            using var archive = new ZipArchive(package, ZipArchiveMode.Read, leaveOpen: true);
            return InspectEntries(archive, limits, limitExceeded, cancellationToken);
        }
        catch (Exception exception) when (exception is InvalidDataException or XmlException or EndOfStreamException)
        {
            return Result.Failure<ContentSignature>(DocumentErrors.DamagedFile);
        }
    }

    // Only the tail of the file is read here. Null when there is no end record (not a complete ZIP file).
    private static int? ReadDeclaredEntryCount(Stream package)
    {
        int tailLength = (int)Math.Min(package.Length, EndRecordSize + MaxCommentBytes);
        byte[] tail = new byte[tailLength];
        package.Seek(-tailLength, SeekOrigin.End);
        package.ReadExactly(tail);

        for (int start = tailLength - EndRecordSize; start >= 0; start--)
        {
            if (BinaryPrimitives.ReadUInt32LittleEndian(tail.AsSpan(start)) != EndRecordSignature)
            {
                continue;
            }

            ushort count = BinaryPrimitives.ReadUInt16LittleEndian(tail.AsSpan(start + EntryCountOffset));
            return count == Zip64CountMarker ? int.MaxValue : count;
        }

        return null;
    }

    private static Result<ContentSignature> InspectEntries(
        ZipArchive archive, PackageLimits limits, ResultError limitExceeded, CancellationToken cancellationToken)
    {
        ZipArchiveEntry? contentTypes = null;
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (entry.Length > limits.MaxPartBytes)
            {
                return Result.Failure<ContentSignature>(limitExceeded);
            }

            if (string.Equals(entry.FullName, ContentTypesEntry, StringComparison.OrdinalIgnoreCase))
            {
                contentTypes = entry;
            }
        }

        return contentTypes is null
            ? Result.Success(ContentSignature.ZipPackage)
            : ReadMainContentType(contentTypes, limits, limitExceeded);
    }

    private static Result<ContentSignature> ReadMainContentType(
        ZipArchiveEntry contentTypes, PackageLimits limits, ResultError limitExceeded)
    {
        using Stream entryStream = contentTypes.Open();
        using var limited = new LimitedReadStream(entryStream, limits.MaxPartBytes);

        // Prohibit: a DTD (entity expansion) fails the file instead of being processed.
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
        using var reader = XmlReader.Create(limited, settings);

        // The Open XML SDK declares the main type as a Default for ".xml" instead of an Override for the
        // main part, and both are valid, so both are read.
        ContentSignature signature = ContentSignature.ZipPackage;
        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.Element && reader.LocalName is OverrideElement or DefaultElement)
            {
                signature = MainPartSignature(reader.GetAttribute(ContentTypeAttribute)) ?? signature;
            }
        }

        return limited.ExceededLimit
            ? Result.Failure<ContentSignature>(limitExceeded)
            : Result.Success(signature);
    }

    private static ContentSignature? MainPartSignature(string? contentType) => contentType switch
    {
        WordMainContentType => ContentSignature.WordDocument,
        PowerPointMainContentType => ContentSignature.PowerPointPresentation,
        _ => null,
    };
}
