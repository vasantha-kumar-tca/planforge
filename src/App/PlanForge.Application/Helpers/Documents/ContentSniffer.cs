using System.Buffers;
using System.Text;
using PlanForge.Application.Contracts.Models.Documents;

namespace PlanForge.Application.Helpers.Documents;

/// <summary>
/// Tells what a file really is from its first bytes, so a PDF renamed to <c>.txt</c> is not read
/// as text. Pure: bytes in, <see cref="ContentSignature"/> out.
/// </summary>
public static class ContentSniffer
{
    /// <summary>How many leading bytes to read for <see cref="Identify"/>.</summary>
    public const int WindowSize = 8 * 1024;

    private static readonly byte[] _pdf = "%PDF-"u8.ToArray();
    private static readonly byte[] _zipPackage = [0x50, 0x4B, 0x03, 0x04];
    private static readonly byte[] _oleCompound = [0xD0, 0xCF, 0x11, 0xE0];

    // UTF-16 (both byte orders) and UTF-32 little endian start with these.
    private static readonly byte[][] _nonUtf8ByteOrderMarks = [[0xFF, 0xFE], [0xFE, 0xFF], [0x00, 0x00, 0xFE, 0xFF]];

    /// <param name="window">The first bytes of the file, up to <see cref="WindowSize"/>.</param>
    public static ContentSignature Identify(ReadOnlySpan<byte> window)
    {
        if (window.StartsWith(_pdf))
        {
            return ContentSignature.Pdf;
        }

        if (window.StartsWith(_zipPackage))
        {
            return ContentSignature.ZipPackage;
        }

        if (window.StartsWith(_oleCompound))
        {
            return ContentSignature.OleCompound;
        }

        if (StartsWithNonUtf8ByteOrderMark(window))
        {
            return ContentSignature.NotUtf8Text;
        }

        if (window.Contains((byte)0))
        {
            return ContentSignature.Binary;
        }

        return IsUtf8(window) ? ContentSignature.Text : ContentSignature.NotUtf8Text;
    }

    private static bool StartsWithNonUtf8ByteOrderMark(ReadOnlySpan<byte> window)
    {
        foreach (byte[] mark in _nonUtf8ByteOrderMarks)
        {
            if (window.StartsWith(mark))
            {
                return true;
            }
        }

        return false;
    }

    // The window may cut a multi-byte character in two, so an incomplete character at the very end
    // is accepted. A file that really ends that way is caught by the extractor's strict reader.
    private static bool IsUtf8(ReadOnlySpan<byte> window)
    {
        ReadOnlySpan<byte> remaining = window;
        while (!remaining.IsEmpty)
        {
            OperationStatus status = Rune.DecodeFromUtf8(remaining, out _, out int consumed);
            if (status == OperationStatus.NeedMoreData)
            {
                return true;
            }

            if (status != OperationStatus.Done)
            {
                return false;
            }

            remaining = remaining[consumed..];
        }

        return true;
    }
}
