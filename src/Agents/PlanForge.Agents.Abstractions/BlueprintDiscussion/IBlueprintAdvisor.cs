namespace PlanForge.Agents.Abstractions.BlueprintDiscussion;

/// <summary>
/// Discusses a proposed blueprint with the reviewer, as one turn of a short conversation the host keeps: answers why a
/// choice was made and proposes changes the reviewer may accept. The model only proposes: the library cleans every
/// change, never changes a mandated layer, and counts the pool's holders of each skill.
/// </summary>
public interface IBlueprintAdvisor
{
    /// <summary>Answers the message in <paramref name="request"/> and proposes changes.</summary>
    /// <param name="request">The blueprint's choices, the earlier turns and the new message.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>
    /// The answer and the cleaned changes. A missing or failing model, or an unusable answer, is reported through
    /// <see cref="BlueprintAdvice.Outcome"/>, not thrown.
    /// </returns>
    Task<BlueprintAdvice> DiscussAsync(BlueprintDiscussionRequest request, CancellationToken cancellationToken);
}
