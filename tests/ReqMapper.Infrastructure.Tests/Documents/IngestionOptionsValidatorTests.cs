using Microsoft.Extensions.Options;
using ReqMapper.Infrastructure.Documents;

namespace ReqMapper.Infrastructure.Tests.Documents;

public sealed class IngestionOptionsValidatorTests
{
    private readonly IngestionOptionsValidator _validator = new();

    [Fact]
    public void The_checked_in_values_are_accepted()
    {
        _validator.Validate(name: null, Valid()).Succeeded.ShouldBeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_missing_data_folder_is_rejected_naming_the_setting(string folder)
    {
        _validator.Validate(name: null, Valid(dataFolder: folder)).FailureMessage.ShouldNotBeNull().ShouldContain("Ingestion:DataFolder");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_file_limit_of_zero_or_less_is_rejected(long value)
    {
        _validator.Validate(name: null, Valid(maxFileBytes: value)).FailureMessage.ShouldNotBeNull().ShouldContain("Ingestion:MaxFileBytes");
    }

    [Fact]
    public void Zero_chunks_per_document_is_rejected()
    {
        _validator.Validate(name: null, Valid(maxChunks: 0)).FailureMessage.ShouldNotBeNull().ShouldContain("Ingestion:MaxChunksPerDocument");
    }

    [Fact]
    public void A_budget_of_zero_is_rejected()
    {
        _validator.Validate(name: null, Valid(budget: 0)).FailureMessage.ShouldNotBeNull().ShouldContain("Ingestion:ChunkCharacterBudget");
    }

    [Fact]
    public void Zero_processing_attempts_are_rejected()
    {
        _validator.Validate(name: null, Valid(attempts: 0)).FailureMessage.ShouldNotBeNull().ShouldContain("Ingestion:MaxProcessingAttempts");
    }

    [Fact]
    public void A_negative_overlap_is_rejected()
    {
        _validator.Validate(name: null, Valid(overlap: -1)).FailureMessage.ShouldNotBeNull().ShouldContain("Ingestion:ChunkOverlapCharacters");
    }

    [Fact]
    public void An_overlap_of_exactly_a_quarter_of_the_budget_is_rejected()
    {
        _validator.Validate(name: null, Valid(budget: 1_000, overlap: 250)).FailureMessage.ShouldNotBeNull().ShouldContain("a quarter");
    }

    [Fact]
    public void An_overlap_just_under_a_quarter_of_the_budget_is_accepted()
    {
        _validator.Validate(name: null, Valid(budget: 1_000, overlap: 249)).Succeeded.ShouldBeTrue();
    }

    [Fact]
    public void Several_problems_are_reported_together()
    {
        ValidateOptionsResult result = _validator.Validate(name: null, Valid(dataFolder: "", maxChunks: 0));

        result.Failures.ShouldNotBeNull().Count().ShouldBe(2);
    }

    private static IngestionOptions Valid(
        string dataFolder = "data",
        long maxFileBytes = 104_857_600,
        int maxChunks = 500,
        int budget = 48_000,
        int overlap = 400,
        int attempts = 3) =>
        new()
        {
            DataFolder = dataFolder,
            MaxFileBytes = maxFileBytes,
            MaxChunksPerDocument = maxChunks,
            ChunkCharacterBudget = budget,
            ChunkOverlapCharacters = overlap,
            MaxProcessingAttempts = attempts,
        };
}
