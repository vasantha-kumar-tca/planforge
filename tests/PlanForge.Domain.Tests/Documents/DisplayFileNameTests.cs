using System.Text;
using PlanForge.Domain.Documents;

namespace PlanForge.Domain.Tests.Documents;

public sealed class DisplayFileNameTests
{
    private const string Bell = "\u0007";
    private const string RightToLeftOverride = "\u202E";
    private const string ZeroWidthSpace = "\u200B";
    private const string TagCharacter = "\U000E0001";
    private const string Emoji = "\U0001F600";

    [Theory]
    [InlineData("spec.md", "spec.md")]
    [InlineData("My Requirements v2.txt", "My Requirements v2.txt")]
    [InlineData("Anforderungen Überblick.md", "Anforderungen Überblick.md")]
    public void A_plain_name_is_kept(string input, string expected)
    {
        DisplayFileName.Create(input).Value.ShouldBe(expected);
    }

    [Theory]
    [InlineData(@"..\..\x.md", "x.md")]
    [InlineData("../../x.md", "x.md")]
    [InlineData("/etc/x", "x")]
    [InlineData(@"C:\Users\me\Spec.md", "Spec.md")]
    [InlineData("a/b\\c/d.md", "d.md")]
    public void Only_the_last_path_segment_is_kept(string input, string expected)
    {
        DisplayFileName.Create(input).Value.ShouldBe(expected);
    }

    [Theory]
    [InlineData("a" + Bell + "b.md", "ab.md")]
    [InlineData("a\0b.md", "ab.md")]
    [InlineData("report" + RightToLeftOverride + "fdp.exe", "reportfdp.exe")]
    [InlineData("a" + ZeroWidthSpace + "b.md", "ab.md")]
    [InlineData("a" + TagCharacter + "b.md", "ab.md")]
    public void Control_and_format_characters_are_removed(string input, string expected)
    {
        DisplayFileName.Create(input).Value.ShouldBe(expected);
    }

    [Theory]
    [InlineData("a  b.md", "a b.md")]
    [InlineData("a\t\n b.md", "a b.md")]
    [InlineData("  spec.md  ", "spec.md")]
    [InlineData("a\u00A0\u2003b.md", "a b.md")]
    public void Whitespace_is_collapsed_and_trimmed(string input, string expected)
    {
        DisplayFileName.Create(input).Value.ShouldBe(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("dir/")]
    [InlineData(@"dir\")]
    [InlineData(Bell)]
    [InlineData(RightToLeftOverride)]
    public void A_name_with_nothing_left_becomes_untitled(string? input)
    {
        DisplayFileName name = DisplayFileName.Create(input);

        name.Value.ShouldBe("Untitled document");
        name.Extension.ShouldBe(string.Empty);
    }

    [Fact]
    public void A_name_of_exactly_the_maximum_length_is_kept_whole()
    {
        string input = new string('a', DisplayFileName.MaxLength - 3) + ".md";

        DisplayFileName.Create(input).Value.ShouldBe(input);
    }

    [Fact]
    public void A_name_one_over_the_maximum_length_is_cut_and_keeps_its_extension()
    {
        string input = new string('a', DisplayFileName.MaxLength - 2) + ".md";

        string value = DisplayFileName.Create(input).Value;

        value.Length.ShouldBe(DisplayFileName.MaxLength);
        value.ShouldEndWith(".md");
        value.ShouldBe(new string('a', DisplayFileName.MaxLength - 3) + ".md");
    }

    [Fact]
    public void A_name_of_300_characters_is_cut_to_255_and_keeps_its_extension()
    {
        DisplayFileName name = DisplayFileName.Create(new string('a', 300) + ".md");

        name.Value.Length.ShouldBe(255);
        name.Value.ShouldEndWith(".md");
        name.Extension.ShouldBe(".md");
    }

    [Fact]
    public void A_long_name_without_an_extension_is_cut_to_255()
    {
        DisplayFileName name = DisplayFileName.Create(new string('a', 300));

        name.Value.ShouldBe(new string('a', 255));
        name.Extension.ShouldBe(string.Empty);
    }

    [Fact]
    public void An_extension_that_alone_fills_the_maximum_length_cuts_the_whole_name()
    {
        DisplayFileName name = DisplayFileName.Create("a." + new string('b', 300));

        name.Value.Length.ShouldBe(255);
    }

    [Fact]
    public void Spaces_left_at_the_cut_are_trimmed_before_the_extension()
    {
        string input = new string('a', 250) + " " + new string('b', 50) + ".md";

        string value = DisplayFileName.Create(input).Value;

        value.ShouldNotContain(" .md");
        value.ShouldEndWith(".md");
        value.Length.ShouldBeLessThanOrEqualTo(DisplayFileName.MaxLength);
    }

    [Fact]
    public void Cutting_never_leaves_half_of_a_surrogate_pair()
    {
        // The stem budget is 252 UTF-16 units, so the cut falls between the two halves of a pair.
        string input = "x" + string.Concat(Enumerable.Repeat(Emoji, 200)) + ".md";

        string value = DisplayFileName.Create(input).Value;

        value.ShouldEndWith(".md");
        value.Length.ShouldBeLessThanOrEqualTo(DisplayFileName.MaxLength);
        value.EnumerateRunes().ShouldNotContain(Rune.ReplacementChar);
        value.Length.ShouldBe(1 + (125 * 2) + 3);
    }

    [Theory]
    [InlineData("Spec.MD", ".md")]
    [InlineData("notes.TXT", ".txt")]
    [InlineData("archive.tar.GZ", ".gz")]
    [InlineData("README", "")]
    [InlineData(".gitignore", "")]
    [InlineData("notes.", "")]
    public void The_extension_is_lower_case_with_its_dot_or_empty(string input, string expectedExtension)
    {
        DisplayFileName.Create(input).Extension.ShouldBe(expectedExtension);
    }

    [Fact]
    public void The_extension_survives_cleaning()
    {
        DisplayFileName.Create(@"..\..\x" + Bell + ".MD").Extension.ShouldBe(".md");
    }

    [Fact]
    public void Pasted_text_has_its_own_name_and_no_extension()
    {
        DisplayFileName.Pasted.Value.ShouldBe("Pasted text");
        DisplayFileName.Pasted.Extension.ShouldBe(string.Empty);
    }

    [Theory]
    [InlineData(@"..\..\x.md")]
    [InlineData("a  b\t.md")]
    [InlineData("")]
    public void Cleaning_a_clean_name_changes_nothing(string input)
    {
        DisplayFileName once = DisplayFileName.Create(input);

        DisplayFileName.Create(once.Value).ShouldBe(once);
    }
}
