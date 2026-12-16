using System.Text;
using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Application.Helpers.Documents;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Tests.Helpers.Documents;

public sealed class DocumentContentInspectorTests
{
    private const int MaxEntries = 20;
    private const long MaxPartBytes = 1_000;
    private const int MaxElementCharacters = 1_000;
    private const int EndRecordSize = 22;

    private static readonly string _wordOverride =
        $"<Override PartName=\"/main.xml\" ContentType=\"{ZipFixtures.WordMainContentType}\"/>";

    private readonly DocumentContentInspector _inspector = new(new PackageLimits(MaxEntries, MaxPartBytes, MaxElementCharacters));

    [Fact]
    public async Task Plain_text_is_text()
    {
        Result<ContentSignature> result = await InspectAsync("Hello"u8.ToArray());

        result.Value.ShouldBe(ContentSignature.Text);
    }

    [Fact]
    public async Task A_pdf_is_a_pdf_whatever_it_is_called()
    {
        Result<ContentSignature> result = await InspectAsync("%PDF-1.7 ..."u8.ToArray());

        result.Value.ShouldBe(ContentSignature.Pdf);
    }

    [Fact]
    public async Task An_empty_file_is_text_and_left_to_the_extractor()
    {
        Result<ContentSignature> result = await InspectAsync([]);

        result.Value.ShouldBe(ContentSignature.Text);
    }

    [Fact]
    public async Task An_old_office_file_fails_with_the_legacy_office_reason()
    {
        byte[] ole = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0, 0, 0, 0];

        Result<ContentSignature> result = await InspectAsync(ole);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("Documents.LegacyOfficeFile");
    }

    [Fact]
    public async Task A_package_with_the_word_main_part_is_a_word_document()
    {
        Result<ContentSignature> result = await InspectAsync(ZipFixtures.Package(ZipFixtures.WordMainContentType));

        result.Value.ShouldBe(ContentSignature.WordDocument);
    }

    [Fact]
    public async Task A_package_with_the_presentation_main_part_is_a_powerpoint_presentation()
    {
        Result<ContentSignature> result = await InspectAsync(ZipFixtures.Package(ZipFixtures.PowerPointMainContentType));

        result.Value.ShouldBe(ContentSignature.PowerPointPresentation);
    }

    [Fact]
    public async Task A_package_that_declares_the_word_main_type_as_a_default_is_a_word_document()
    {
        byte[] contentTypes = ZipFixtures.ContentTypes($"<Default Extension=\"xml\" ContentType=\"{ZipFixtures.WordMainContentType}\"/>");

        Result<ContentSignature> result = await InspectAsync(ZipFixtures.Zip(contentTypes));

        result.Value.ShouldBe(ContentSignature.WordDocument);
    }

    [Theory]
    [InlineData(ZipFixtures.SpreadsheetMainContentType)]
    [InlineData(ZipFixtures.MacroWordMainContentType)]
    public async Task A_spreadsheet_or_macro_enabled_package_is_an_other_zip(string mainContentType)
    {
        Result<ContentSignature> result = await InspectAsync(ZipFixtures.Package(mainContentType));

        result.Value.ShouldBe(ContentSignature.ZipPackage);
    }

    [Fact]
    public async Task A_plain_zip_without_content_types_is_an_other_zip()
    {
        Result<ContentSignature> result = await InspectAsync(ZipFixtures.Zip(contentTypes: null, extraEntries: 3));

        result.Value.ShouldBe(ContentSignature.ZipPackage);
    }

    [Fact]
    public async Task Exactly_the_entry_limit_is_accepted()
    {
        byte[] zip = ZipFixtures.Package(ZipFixtures.WordMainContentType, extraEntries: MaxEntries - 1);

        Result<ContentSignature> result = await InspectAsync(zip);

        result.Value.ShouldBe(ContentSignature.WordDocument);
    }

    [Fact]
    public async Task One_entry_over_the_limit_fails_with_the_package_limit_reason()
    {
        byte[] zip = ZipFixtures.Package(ZipFixtures.WordMainContentType, extraEntries: MaxEntries);

        Result<ContentSignature> result = await InspectAsync(zip);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("Documents.PackageLimitExceeded");
        error.Message.ShouldContain($"more than {MaxEntries} internal parts");
    }

    [Fact]
    public async Task The_entry_count_is_read_from_the_end_record_alone_so_the_archive_is_never_opened()
    {
        byte[] zip = ZipFixtures.PaddedWordPackageWithEndRecordCount(50_000, paddingBytes: 100_000);
        using var stream = new TailOnlyStream(zip, EndRecordSize + ushort.MaxValue);

        Result<ContentSignature> result = await _inspector.InspectAsync(stream, TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("Documents.PackageLimitExceeded");
    }

    [Fact]
    public async Task The_zip64_count_marker_fails_with_the_package_limit_reason()
    {
        byte[] zip = ZipFixtures.WordPackageWithEndRecordCount(ushort.MaxValue);

        Result<ContentSignature> result = await InspectAsync(zip);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("Documents.PackageLimitExceeded");
    }

    [Fact]
    public async Task An_end_record_that_understates_the_count_fails_as_a_damaged_file()
    {
        byte[] honest = ZipFixtures.Package(ZipFixtures.WordMainContentType, extraEntries: MaxEntries + 5);
        byte[] lying = ZipFixtures.WithEndRecordCount(honest, 1);

        Result<ContentSignature> result = await InspectAsync(lying);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("Documents.DamagedFile");
    }

    [Fact]
    public async Task A_part_whose_declared_size_is_over_the_limit_fails_with_the_package_limit_reason()
    {
        byte[] zip = ZipFixtures.Zip(
            ZipFixtures.ContentTypes(_wordOverride), extraEntries: 1, extraEntryBytes: (int)MaxPartBytes + 1);

        Result<ContentSignature> result = await InspectAsync(zip);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("Documents.PackageLimitExceeded");
        error.Message.ShouldContain("a part larger than");
    }

    [Fact]
    public async Task A_part_exactly_at_the_size_limit_is_accepted()
    {
        byte[] zip = ZipFixtures.Zip(
            ZipFixtures.ContentTypes(_wordOverride), extraEntries: 1, extraEntryBytes: (int)MaxPartBytes);

        Result<ContentSignature> result = await InspectAsync(zip);

        result.Value.ShouldBe(ContentSignature.WordDocument);
    }

    [Fact]
    public async Task A_truncated_zip_fails_as_a_damaged_file()
    {
        byte[] zip = ZipFixtures.Package(ZipFixtures.WordMainContentType, extraEntries: 3);

        Result<ContentSignature> result = await InspectAsync(zip[..^(EndRecordSize + 5)]);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("Documents.DamagedFile");
    }

    [Fact]
    public async Task Content_types_that_are_not_xml_fail_as_a_damaged_file()
    {
        byte[] zip = ZipFixtures.Zip("this is not xml"u8.ToArray());

        Result<ContentSignature> result = await InspectAsync(zip);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("Documents.DamagedFile");
    }

    [Fact]
    public async Task Content_types_with_a_dtd_are_refused_instead_of_expanded()
    {
        byte[] withDtd = Encoding.UTF8.GetBytes(
            "<?xml version=\"1.0\"?><!DOCTYPE Types [<!ENTITY a \"aaaa\">]><Types>&a;</Types>");

        Result<ContentSignature> result = await InspectAsync(ZipFixtures.Zip(withDtd));

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("Documents.DamagedFile");
    }

    [Fact]
    public async Task Cancellation_is_not_swallowed()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        using var stream = new MemoryStream(ZipFixtures.Package(ZipFixtures.WordMainContentType));

        await Should.ThrowAsync<OperationCanceledException>(() => _inspector.InspectAsync(stream, cancellation.Token));
    }

    private async Task<Result<ContentSignature>> InspectAsync(byte[] file)
    {
        using var stream = new MemoryStream(file);
        return await _inspector.InspectAsync(stream, TestContext.Current.CancellationToken);
    }
}
