namespace ReqMapper.Infrastructure.SwapChat;

/// <summary>The limits of a swap-suggestion conversation. Bound from <c>SwapChat</c>.</summary>
public sealed class SwapChatOptions
{
    public const string SectionName = "SwapChat";

    /// <summary>The most messages one conversation can hold, the new message included.</summary>
    public int MaxTurns { get; init; } = 6;

    /// <summary>The most characters one message can have.</summary>
    public int MaxMessageCharacters { get; init; } = 500;
}
