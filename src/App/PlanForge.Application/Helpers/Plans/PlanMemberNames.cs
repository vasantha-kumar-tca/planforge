namespace PlanForge.Application.Helpers.Plans;

/// <summary>
/// The one rule for naming a person in a plan response: the team member's current name, or null for a member who
/// was deleted since the plan was made (a former member).
/// </summary>
public static class PlanMemberNames
{
    public static string? Of(Guid memberId, IReadOnlyDictionary<Guid, string> names)
    {
        ArgumentNullException.ThrowIfNull(names);

        return names.TryGetValue(memberId, out string? name) ? name : null;
    }

    public static string? Of(Guid? memberId, IReadOnlyDictionary<Guid, string> names) =>
        memberId is null ? null : Of(memberId.Value, names);
}
