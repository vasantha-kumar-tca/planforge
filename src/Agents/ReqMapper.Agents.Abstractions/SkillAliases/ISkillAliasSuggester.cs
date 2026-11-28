namespace ReqMapper.Agents.Abstractions.SkillAliases;

/// <summary>
/// Asks a model which differently written skill names mean the same skill. The model only proposes:
/// the library verifies every proposal before returning it, and the host decides what to keep.
/// </summary>
public interface ISkillAliasSuggester
{
    /// <summary>Suggests alias groups for the skill names in <paramref name="request"/>.</summary>
    /// <param name="request">The skill names to consider.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>
    /// The verified groups and an outcome. A missing or failing model is reported through
    /// <see cref="AliasSuggestions.Outcome"/>, not thrown.
    /// </returns>
    Task<AliasSuggestions> SuggestAsync(AliasSuggestionRequest request, CancellationToken cancellationToken);
}
