namespace ReqMapper.Application.Models.BlueprintDiscussion;

/// <summary>One turn the client replays: the question, the assistant's answer and the changes it proposed.</summary>
public sealed record BlueprintTurnInput(string Message, string Answer, IReadOnlyList<BlueprintChangeInput> ProposedChanges);
