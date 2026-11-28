namespace ReqMapper.Application.SkillAliases.SuggestSkillAliases;

/// <summary>What one "suggest aliases" run did.</summary>
/// <param name="CreatedGroups">The new Suggested groups, in the order the assistant proposed them.</param>
/// <param name="ConsideredSkillCount">How many pool skills were sent to the assistant.</param>
/// <param name="DiscardedGroupCount">How many proposals were dropped, by the library's checks or by this handler's.</param>
public sealed record SkillAliasSuggestionsResponse(
    IReadOnlyList<SkillAliasGroupResponse> CreatedGroups, int ConsideredSkillCount, int DiscardedGroupCount);
