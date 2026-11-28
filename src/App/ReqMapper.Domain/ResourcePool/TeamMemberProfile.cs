using ReqMapper.Domain.Results;

namespace ReqMapper.Domain.ResourcePool;

/// <summary>
/// The valid description of a team member: name, weekly capacity and skills. The only way to get
/// one is <see cref="Create"/>, which holds every rule about this data and reports all broken
/// rules at once.
/// </summary>
public sealed record TeamMemberProfile
{
    private TeamMemberProfile(string name, WeeklyCapacity weeklyCapacity, IReadOnlyList<MemberSkill> skills)
    {
        Name = name;
        WeeklyCapacity = weeklyCapacity;
        Skills = skills;
    }

    public string Name { get; }

    public WeeklyCapacity WeeklyCapacity { get; }

    /// <summary>The skills in the order they were entered.</summary>
    public IReadOnlyList<MemberSkill> Skills { get; }

    public static Result<TeamMemberProfile> Create(
        string name,
        decimal weeklyCapacityHours,
        IReadOnlyList<SkillEntry> skills,
        WeeklyCapacityPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(skills);
        ArgumentNullException.ThrowIfNull(policy);

        var errors = new List<ResultError>();
        string? validName = ValidateName(name, errors);
        WeeklyCapacity? capacity = ValidateCapacity(weeklyCapacityHours, policy, errors);
        IReadOnlyList<MemberSkill> validSkills = ValidateSkills(skills, errors);

        if (errors.Count > 0 || validName is null || capacity is null)
        {
            return Result.Failure<TeamMemberProfile>(errors);
        }

        return Result.Success(new TeamMemberProfile(validName, capacity, validSkills));
    }

    private static string? ValidateName(string name, List<ResultError> errors)
    {
        string trimmed = name?.Trim() ?? string.Empty;

        if (trimmed.Length == 0)
        {
            errors.Add(ResourcePoolErrors.NameRequired);
            return null;
        }

        if (trimmed.Length > ResourcePoolLimits.MaxNameLength)
        {
            errors.Add(ResourcePoolErrors.NameTooLong);
            return null;
        }

        return trimmed;
    }

    private static WeeklyCapacity? ValidateCapacity(decimal hours, WeeklyCapacityPolicy policy, List<ResultError> errors)
    {
        Result<WeeklyCapacity> result = WeeklyCapacity.Create(hours, policy);
        if (result.IsFailure)
        {
            errors.AddRange(result.Errors);
            return null;
        }

        return result.Value;
    }

    private static List<MemberSkill> ValidateSkills(IReadOnlyList<SkillEntry> entries, List<ResultError> errors)
    {
        if (entries.Count == 0)
        {
            errors.Add(ResourcePoolErrors.SkillsRequired);
        }
        else if (entries.Count > ResourcePoolLimits.MaxSkillsPerMember)
        {
            errors.Add(ResourcePoolErrors.TooManySkills);
        }

        var skills = new List<MemberSkill>(entries.Count);
        var firstByKey = new Dictionary<string, SkillName>(StringComparer.Ordinal);

        for (int position = 0; position < entries.Count; position++)
        {
            MemberSkill? skill = ValidateSkill(entries[position], position, errors);
            if (skill is null)
            {
                continue;
            }

            if (firstByKey.TryGetValue(skill.Name.Key, out SkillName? first))
            {
                errors.Add(ResourcePoolErrors.DuplicateSkill(skill.Name, first, position));
                continue;
            }

            firstByKey.Add(skill.Name.Key, skill.Name);
            skills.Add(skill);
        }

        return skills;
    }

    private static MemberSkill? ValidateSkill(SkillEntry entry, int position, List<ResultError> errors)
    {
        Result<SkillName> name = SkillName.Create(entry.Name);
        Result<Proficiency> proficiency = Proficiency.Create(entry.Proficiency);

        errors.AddRange(name.Errors.Select(error => AtSkill(error, position)));
        errors.AddRange(proficiency.Errors.Select(error => AtSkill(error, position)));

        return name.IsSuccess && proficiency.IsSuccess
            ? new MemberSkill(name.Value, proficiency.Value)
            : null;
    }

    // SkillName and Proficiency name only their own property; the position is known only here.
    private static ResultError AtSkill(ResultError error, int position) =>
        error with { Target = ResourcePoolErrors.SkillTarget(position, error.Target ?? string.Empty) };
}
