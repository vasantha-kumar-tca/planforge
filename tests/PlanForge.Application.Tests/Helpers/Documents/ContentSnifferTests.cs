using System.Text;
using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Application.Helpers.Documents;

namespace PlanForge.Application.Tests.Helpers.Documents;

public sealed class ContentSnifferTests
{
    [Fact]
    public void Plain_ascii_is_text()
    {
        Identify("Users can log in.").ShouldBe(ContentSignature.Text);
    }

    [Fact]
    public void Utf8_with_multi_byte_characters_is_text()
    {
        Identify("Zahlungen für Kunden: 5 € – 日本語").ShouldBe(ContentSignature.Text);
    }

    [Fact]
    public void Utf8_with_a_byte_order_mark_is_text()
    {
        byte[] bytes = [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("Hello")];

        ContentSniffer.Identify(bytes).ShouldBe(ContentSignature.Text);
    }

    [Fact]
    public void An_empty_window_is_text()
    {
        ContentSniffer.Identify([]).ShouldBe(ContentSignature.Text);
    }

    [Fact]
    public void A_pdf_is_recognised_by_its_header()
    {
        Identify("%PDF-1.7\n1 0 obj").ShouldBe(ContentSignature.Pdf);
    }

    [Fact]
    public void A_zip_package_such_as_docx_is_recognised_by_its_header()
    {
        ContentSniffer.Identify([0x50, 0x4B, 0x03, 0x04, 0x14, 0x00]).ShouldBe(ContentSignature.ZipPackage);
    }

    [Fact]
    public void An_old_office_compound_file_is_recognised_by_its_header()
    {
        ContentSniffer.Identify([0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1]).ShouldBe(ContentSignature.OleCompound);
    }

    [Theory]
    [InlineData(new byte[] { 0xFF, 0xFE, 0x48, 0x00 })]
    [InlineData(new byte[] { 0xFE, 0xFF, 0x00, 0x48 })]
    [InlineData(new byte[] { 0x00, 0x00, 0xFE, 0xFF, 0x00, 0x00, 0x00, 0x48 })]
    public void Text_in_utf16_or_utf32_is_not_utf8_text(byte[] bytes)
    {
        ContentSniffer.Identify(bytes).ShouldBe(ContentSignature.NotUtf8Text);
    }

    [Fact]
    public void Text_in_a_legacy_code_page_is_not_utf8_text()
    {
        byte[] bytes = [0x43, 0x61, 0x66, 0xE9, 0x20, 0x6D, 0x65, 0x6E, 0x75];

        ContentSniffer.Identify(bytes).ShouldBe(ContentSignature.NotUtf8Text);
    }

    [Fact]
    public void A_nul_byte_makes_it_binary()
    {
        ContentSniffer.Identify([0x41, 0x00, 0x42]).ShouldBe(ContentSignature.Binary);
    }

    [Fact]
    public void A_multi_byte_character_cut_off_at_the_end_of_the_window_is_still_text()
    {
        byte[] euro = Encoding.UTF8.GetBytes("€");
        byte[] bytes = [.. Encoding.UTF8.GetBytes("Price: "), euro[0], euro[1]];

        ContentSniffer.Identify(bytes).ShouldBe(ContentSignature.Text);
    }

    [Fact]
    public void An_invalid_byte_in_the_middle_is_not_utf8_text()
    {
        byte[] bytes = [0x41, 0xC3, 0x28, 0x42];

        ContentSniffer.Identify(bytes).ShouldBe(ContentSignature.NotUtf8Text);
    }

    private static ContentSignature Identify(string text) => ContentSniffer.Identify(Encoding.UTF8.GetBytes(text));
}
