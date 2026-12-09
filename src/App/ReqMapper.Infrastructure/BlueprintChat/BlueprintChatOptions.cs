namespace ReqMapper.Infrastructure.BlueprintChat;

/// <summary>The limits of a blueprint discussion. Bound from <c>BlueprintChat</c>.</summary>
public sealed class BlueprintChatOptions
{
    public const string SectionName = "BlueprintChat";

    /// <summary>The most messages one discussion can hold, the new message included.</summary>
    public int MaxTurns { get; init; } = 8;

    /// <summary>The most characters one message can have.</summary>
    public int MaxMessageCharacters { get; init; } = 500;
}
