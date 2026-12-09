using Microsoft.Extensions.Options;

namespace ReqMapper.Infrastructure.SwapChat;

public sealed class SwapChatOptionsValidator : IValidateOptions<SwapChatOptions>
{
    /// <summary>The most turns a conversation can be set to; each turn is one model call.</summary>
    public const int MaximumTurnsLimit = 20;

    /// <summary>The most characters a message can be set to.</summary>
    public const int MaximumMessageCharactersLimit = 2000;

    private const string TurnsSetting = $"{SwapChatOptions.SectionName}:{nameof(SwapChatOptions.MaxTurns)}";
    private const string CharactersSetting = $"{SwapChatOptions.SectionName}:{nameof(SwapChatOptions.MaxMessageCharacters)}";

    public ValidateOptionsResult Validate(string? name, SwapChatOptions options)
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
