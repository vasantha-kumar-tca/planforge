using PlanForge.Agents.Abstractions.SkillAliases;
using PlanForge.Application.Contracts.Repositories.ResourcePool;
using PlanForge.Application.Contracts.Repositories.SkillAliases;
using PlanForge.Application.Contracts.Services.Ownership;
using PlanForge.Application.Helpers.SkillAliases;
using PlanForge.Application.Models.SkillAliases;
using PlanForge.Domain.ResourcePool;
using PlanForge.Domain.Results;
using PlanForge.Domain.SkillAliases;

namespace PlanForge.Application.Services.SkillAliases;

/// <summary>
/// Asks the assistant which pool skills mean the same thing and stores the answers as Suggested groups.
/// Pending Suggested groups stay, and their skills are not sent again. The assistant's answer is checked
/// again here against the owner's groups (<see cref="SuggestionScreen"/>). The number of skills sent is
/// capped by the agents library, not here, so the limit is configured in one place; the response reports
/// how many names the library actually sent.
/// </summary>
public sealed class SuggestSkillAliasesHandler(
    ITeamMemberRepository memberRepository,
    ISkillAliasGroupRepository groupRepository,
    ISkillAliasSuggester suggester,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
{
    public async Task<Result<SkillAliasSuggestionsResponse>> HandleAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<SkillAliasGroup> groups = await groupRepository.ListAsync(cancellationToken);
        IReadOnlyList<string> skillNames = await UngroupedSkillNamesAsync(groups, cancellationToken);

        // One name has nothing to be the same as, so no model call is made.
        if (skillNames.Count < 2)
        {
            return Result.Success(new SkillAliasSuggestionsResponse([], skillNames.Count, 0));
        }

        AliasSuggestions suggestions = await suggester.SuggestAsync(
            new AliasSuggestionRequest(skillNames), cancellationToken);

        ResultError? failure = ToError(suggestions.Outcome);
        if (failure is not null)
        {
            return Result.Failure<SkillAliasSuggestionsResponse>(failure);
        }

        return Result.Success(await StoreAsync(groups, suggestions, cancellationToken));
    }

    // Skills already in a Suggested or Confirmed group are not sent: they are under review or settled.
    private async Task<IReadOnlyList<string>> UngroupedSkillNamesAsync(
        IReadOnlyList<SkillAliasGroup> groups, CancellationToken cancellationToken)
    {
        IReadOnlyList<TeamMember> members = await memberRepository.ListAsync(cancellationToken);
        HashSet<string> groupedKeys =
        [
            .. groups
                .Where(group => group.Status is SkillAliasGroupStatus.Suggested or SkillAliasGroupStatus.Confirmed)
                .SelectMany(group => group.AllNames)
                .Select(name => name.Key),
        ];

        return
        [
            .. PoolSkillNames.ByKey(members)
                .Where(skill => !groupedKeys.Contains(skill.Key))
                .OrderBy(skill => skill.Key, StringComparer.Ordinal)
                .Select(skill => skill.Value),
        ];
    }

    private async Task<SkillAliasSuggestionsResponse> StoreAsync(
        IReadOnlyList<SkillAliasGroup> existingGroups,
        AliasSuggestions suggestions,
        CancellationToken cancellationToken)
    {
        var screen = new SuggestionScreen(existingGroups);
        DateTimeOffset now = timeProvider.GetUtcNow();
        var created = new List<SkillAliasGroup>();

        foreach (ProposedAliasGroup proposal in suggestions.Groups)
        {
            Result<AliasGroupDefinition> definition = AliasGroupDefinition.Create(proposal.CanonicalName, proposal.AliasNames);
            if (definition.IsSuccess && screen.Allows(definition.Value))
            {
                created.Add(SkillAliasGroup.Suggest(currentUser.Id, definition.Value, now));
            }
        }

        foreach (SkillAliasGroup group in created)
        {
            groupRepository.Add(group);
        }

        if (created.Count > 0)
        {
            await groupRepository.SaveChangesAsync(cancellationToken);
        }

        int discardedHere = suggestions.Groups.Count - created.Count;
        return new SkillAliasSuggestionsResponse(
            [.. created.Select(group => group.ToResponse())],
            suggestions.SubmittedSkillCount,
            suggestions.DiscardedGroupCount + discardedHere);
    }

    // Null means the run completed. An unknown outcome is a programmer error, not a user-facing failure.
    private static ResultError? ToError(AliasSuggestionOutcome outcome) => outcome switch
    {
        AliasSuggestionOutcome.Completed => null,
        AliasSuggestionOutcome.LlmNotConfigured => SkillAliasErrors.LlmNotConfigured,
        AliasSuggestionOutcome.LlmUnavailable => SkillAliasErrors.LlmUnavailable,
        AliasSuggestionOutcome.InvalidModelResponse => SkillAliasErrors.InvalidModelResponse,
        _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Unknown suggestion outcome."),
    };
}
