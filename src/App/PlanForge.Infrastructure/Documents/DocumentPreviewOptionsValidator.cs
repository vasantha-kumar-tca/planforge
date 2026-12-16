using Microsoft.Extensions.Options;

namespace PlanForge.Infrastructure.Documents;

public sealed class DocumentPreviewOptionsValidator : IValidateOptions<DocumentPreviewOptions>
{
    public ValidateOptionsResult Validate(string? name, DocumentPreviewOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<string> failures = [];
        AddNotPositiveFailure(failures, nameof(DocumentPreviewOptions.MaxWordBlocks), options.MaxWordBlocks);
        AddNotPositiveFailure(failures, nameof(DocumentPreviewOptions.MaxTextCharacters), options.MaxTextCharacters);

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static void AddNotPositiveFailure(List<string> failures, string setting, int value)
    {
        if (value <= 0)
        {
            failures.Add($"{DocumentPreviewOptions.SectionName}:{setting} ({value}) must be more than 0.");
        }
    }
}
