using Microsoft.Extensions.Options;

namespace ReqMapper.Infrastructure.Documents;

public sealed class IngestionOptionsValidator : IValidateOptions<IngestionOptions>
{
    /// <summary>The overlap must stay under this share of the budget, or it would crowd out the new text in a chunk.</summary>
    private const int OverlapBudgetDivisor = 4;

    private const string Section = IngestionOptions.SectionName;

    public ValidateOptionsResult Validate(string? name, IngestionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<string> failures = [];

        if (string.IsNullOrWhiteSpace(options.DataFolder))
        {
            failures.Add($"{Section}:{nameof(IngestionOptions.DataFolder)} must be set.");
        }

        AddNotPositiveFailure(failures, nameof(IngestionOptions.MaxFileBytes), options.MaxFileBytes);
        AddNotPositiveFailure(failures, nameof(IngestionOptions.MaxChunksPerDocument), options.MaxChunksPerDocument);
        AddNotPositiveFailure(failures, nameof(IngestionOptions.ChunkCharacterBudget), options.ChunkCharacterBudget);
        AddNotPositiveFailure(failures, nameof(IngestionOptions.MaxProcessingAttempts), options.MaxProcessingAttempts);

        if (options.ChunkOverlapCharacters < 0)
        {
            failures.Add($"{Section}:{nameof(IngestionOptions.ChunkOverlapCharacters)} ({options.ChunkOverlapCharacters}) must not be negative.");
        }
        else if (options.ChunkCharacterBudget > 0
            && (long)options.ChunkOverlapCharacters * OverlapBudgetDivisor >= options.ChunkCharacterBudget)
        {
            failures.Add(
                $"{Section}:{nameof(IngestionOptions.ChunkOverlapCharacters)} ({options.ChunkOverlapCharacters}) must be less than a quarter of "
                + $"{Section}:{nameof(IngestionOptions.ChunkCharacterBudget)} ({options.ChunkCharacterBudget}).");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static void AddNotPositiveFailure(List<string> failures, string setting, long value)
    {
        if (value <= 0)
        {
            failures.Add($"{Section}:{setting} ({value}) must be more than 0.");
        }
    }
}
