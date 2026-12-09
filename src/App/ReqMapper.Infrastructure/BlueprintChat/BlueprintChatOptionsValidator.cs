using Microsoft.Extensions.Options;

namespace ReqMapper.Infrastructure.BlueprintChat;

public sealed class BlueprintChatOptionsValidator : IValidateOptions<BlueprintChatOptions>
{
    /// <summary>The most turns a conversation can be set to; each turn is one model call.</summary>
    public const int MaximumTurnsLimit = 20;

    /// <summary>The most characters a message can be set to.</summary>
    public const int MaximumMessageCharactersLimit = 2000;

    private const string TurnsSetting = $"{BlueprintChatOptions.SectionName}:{nameof(BlueprintChatOptions.MaxTurns)}";
    private const string CharactersSetting = $"{BlueprintChatOptions.SectionName}:{nameof(BlueprintChatOptions.MaxMessageCharacters)}";

    public ValidateOptionsResult Validate(string? name, BlueprintChatOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<string> failures = [];

        if (options.MaxTurns is < 1 or > MaximumTurnsLimit)
        {
            failures.Add($"{TurnsSetting} ({options.MaxTurns}) must be between 1 and {MaximumTurnsLimit}.");
        }

        if (options.MaxMessageCharacters is < 1 or > MaximumMessageCharactersLimit)
        {
            failures.Add($"{CharactersSetting} ({options.MaxMessageCharacters}) must be between 1 and {MaximumMessageCharactersLimit}.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
