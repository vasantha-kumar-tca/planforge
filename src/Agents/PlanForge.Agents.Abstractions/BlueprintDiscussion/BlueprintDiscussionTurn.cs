namespace PlanForge.Agents.Abstractions.BlueprintDiscussion;

/// <summary>An earlier turn: what the reviewer wrote, what the advisor answered and the changes it proposed.</summary>
/// <param name="Message">The reviewer's message.</param>
/// <param name="Answer">The advisor's answer.</param>
/// <param name="ProposedChanges">The changes proposed in reply, without pool counts.</param>
public sealed record BlueprintDiscussionTurn(string Message, string Answer, IReadOnlyList<BlueprintChangeIdea> ProposedChanges);
