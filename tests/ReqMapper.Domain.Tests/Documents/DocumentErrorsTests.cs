using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Results;

namespace ReqMapper.Domain.Tests.Documents;

public sealed class DocumentErrorsTests
{
    private const long OneHundredMegabytes = 104_857_600;

    public static TheoryData<ResultError, string, ErrorType, string?, string> Errors => new()
    {
        { DocumentErrors.DocumentNotFound, "Documents.DocumentNotFound", ErrorType.NotFound, null, "This document no longer exists." },
        { DocumentErrors.FileMissing, "Documents.FileMissing", ErrorType.NotFound, null, "The original file is no longer stored." },
        { DocumentErrors.PreviewNotSupported, "Documents.PreviewNotSupported", ErrorType.Unprocessable, null, "Only PDF, Word and text files can be previewed. You can download the original." },
        { DocumentErrors.PreviewUnreadable, "Documents.PreviewUnreadable", ErrorType.Unprocessable, null, "This file could not be read for preview. You can download the original." },
        { DocumentErrors.Empty, "Documents.Empty", ErrorType.Validation, "Content", "The document is empty." },
        { DocumentErrors.TooLarge(OneHundredMegabytes), "Documents.TooLarge", ErrorType.TooLarge, null, "The file is larger than the 100 MB limit. Split it into smaller documents." },
        { DocumentErrors.UnsupportedType([".txt", ".md"]), "Documents.UnsupportedType", ErrorType.Failure, null, "This file type is not supported. Accepted types: .txt or .md. Paste the text instead, or save it as .txt or .md." },
        { DocumentErrors.NotUtf8Text, "Documents.NotUtf8Text", ErrorType.Failure, null, "The file is not UTF-8 text. Save it as UTF-8 and upload it again." },
        { DocumentErrors.NoText, "Documents.NoText", ErrorType.Failure, null, "The document contains no text." },
        { DocumentErrors.LegacyOfficeFile, "Documents.LegacyOfficeFile", ErrorType.Failure, null, "This is an older Word or PowerPoint file (.doc, .ppt) or a password-protected Office file, and it cannot be read. Open it in Word or PowerPoint, save it as .docx or .pptx without a password, and upload it again." },
        { DocumentErrors.EncryptedPdf, "Documents.EncryptedPdf", ErrorType.Failure, null, "This PDF is password-protected, so its text cannot be read. Save a copy without a password and upload that." },
        { DocumentErrors.ScannedPdf, "Documents.ScannedPdf", ErrorType.Failure, null, "This PDF has almost no selectable text; it looks like a scanned image. Upload a PDF with selectable text, or paste the text instead." },
        { DocumentErrors.DamagedFile, "Documents.DamagedFile", ErrorType.Failure, null, "The file could not be read; it may be damaged. Open it, save a new copy and upload that." },
        { DocumentErrors.PackageLimitExceeded(10000, 268_435_456), "Documents.PackageLimitExceeded", ErrorType.Failure, null, "This file has more than 10000 internal parts or a part larger than 256 MB when unpacked, so it was not opened. Split it into smaller documents." },
        { DocumentErrors.ElementTooLarge, "Documents.ElementTooLarge", ErrorType.Failure, null, "One paragraph or shape in this file is too large to read. Split it into smaller paragraphs or slides and upload it again." },
        { DocumentErrors.TooManyChunks(500), "Documents.TooManyChunks", ErrorType.Failure, null, "This document needs more than 500 chunks; the limit is 500. Split the document into smaller documents." },
        { DocumentErrors.ProcessingInterrupted(3), "Documents.ProcessingInterrupted", ErrorType.Failure, null, "Processing was interrupted 3 times. Upload the document again." },
        { DocumentErrors.ProcessingError, "Documents.ProcessingError", ErrorType.Failure, null, "Processing failed unexpectedly. Upload the document again." },
        { DocumentErrors.InvalidStatusChange(DocumentStatus.Ready, DocumentStatus.Queued), "Documents.InvalidStatusChange", ErrorType.Conflict, null, "A document that is Ready cannot become Queued." },
    };

    [Theory]
    [MemberData(nameof(Errors))]
    public void Each_error_has_the_code_type_target_and_message_of_the_plan(
        ResultError error, string code, ErrorType type, string? target, string message)
    {
        error.Code.ShouldBe(code);
        error.Type.ShouldBe(type);
        error.Target.ShouldBe(target);
        error.Message.ShouldBe(message);
    }

    [Theory]
    [InlineData(1_048_576, "1")]
    [InlineData(524_288, "0.5")]
    [InlineData(10_485_760, "10")]
    [InlineData(1_572_864, "1.5")]
    public void The_size_limit_is_shown_in_megabytes_of_1_048_576_bytes(long bytes, string expected)
    {
        DocumentErrors.TooLarge(bytes).Message.ShouldBe(
            $"The file is larger than the {expected} MB limit. Split it into smaller documents.");
    }

    [Fact]
    public void The_chunk_limit_message_uses_the_configured_number()
    {
        DocumentErrors.TooManyChunks(12).Message.ShouldContain("more than 12 chunks; the limit is 12");
    }

    [Fact]
    public void The_unsupported_type_message_names_a_single_extension_alone()
    {
        DocumentErrors.UnsupportedType([".txt"]).Message.ShouldBe(
            "This file type is not supported. Accepted types: .txt. "
                + "Paste the text instead, or save it as .txt.");
    }

    [Fact]
    public void The_unsupported_type_message_joins_two_extensions_with_or()
    {
        DocumentErrors.UnsupportedType([".txt", ".md"]).Message.ShouldBe(
            "This file type is not supported. Accepted types: .txt or .md. "
                + "Paste the text instead, or save it as .txt or .md.");
    }

    [Fact]
    public void The_unsupported_type_message_separates_three_extensions_with_commas_and_a_final_or()
    {
        DocumentErrors.UnsupportedType([".txt", ".md", ".markdown"]).Message.ShouldBe(
            "This file type is not supported. Accepted types: .txt, .md or .markdown. "
                + "Paste the text instead, or save it as .txt, .md or .markdown.");
    }

    [Fact]
    public void The_package_limit_message_uses_the_configured_numbers()
    {
        DocumentErrors.PackageLimitExceeded(20, 1_048_576).Message.ShouldBe(
            "This file has more than 20 internal parts or a part larger than 1 MB when unpacked, so it was not opened. "
                + "Split it into smaller documents.");
    }

    [Fact]
    public void The_unsupported_type_message_lists_the_six_supported_extensions()
    {
        DocumentErrors.UnsupportedType([".txt", ".md", ".markdown", ".pdf", ".docx", ".pptx"]).Message.ShouldBe(
            "This file type is not supported. Accepted types: .txt, .md, .markdown, .pdf, .docx or .pptx. "
                + "Paste the text instead, or save it as .txt, .md, .markdown, .pdf, .docx or .pptx.");
    }
}
