using PlanForge.Infrastructure.Documents;

namespace PlanForge.Infrastructure.Tests.Documents;

public sealed class DocumentPreviewOptionsValidatorTests
{
    private readonly DocumentPreviewOptionsValidator _validator = new();

    [Fact]
    public void The_defaults_are_accepted()
    {
        _validator.Validate(name: null, new DocumentPreviewOptions()).Succeeded.ShouldBeTrue();
    }

    [Fact]
    public void The_defaults_are_the_numbers_of_the_plan()
    {
        var options = new DocumentPreviewOptions();

        options.MaxWordBlocks.ShouldBe(5000);
        options.MaxTextCharacters.ShouldBe(200_000);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Zero_or_fewer_word_blocks_are_rejected_naming_the_setting(int value)
    {
        _validator.Validate(name: null, new DocumentPreviewOptions { MaxWordBlocks = value })
            .FailureMessage.ShouldNotBeNull().ShouldContain("DocumentPreview:MaxWordBlocks");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Zero_or_fewer_text_characters_are_rejected_naming_the_setting(int value)
    {
        _validator.Validate(name: null, new DocumentPreviewOptions { MaxTextCharacters = value })
            .FailureMessage.ShouldNotBeNull().ShouldContain("DocumentPreview:MaxTextCharacters");
    }

    [Fact]
    public void One_is_the_smallest_accepted_value()
    {
        _validator.Validate(name: null, new DocumentPreviewOptions { MaxWordBlocks = 1, MaxTextCharacters = 1 })
            .Succeeded.ShouldBeTrue();
    }
}
