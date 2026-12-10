using ReqMapper.Domain.Results;

namespace ReqMapper.Domain.ResourcePool;

/// <summary>
/// The valid description of a team member: name, weekly capacity and skills. The only way to get
/// one is <see cref="Create"/>, which holds every rule about this data and reports all broken
/// rules at once.
/// </summary>
public sealed record TeamMemberProfile
{
    private TeamMemberProfile(
        string name,
        WeeklyCapacity weeklyCapacity,
        YearsOfExperience? yearsOfExperience,
        IReadOnlyList<MemberSkill> skills)
    {
        Name = name;
        WeeklyCapacity = weeklyCapacity;
        YearsOfExperience = yearsOfExperience;
        Skills = skills;
    }

    public string Name { get; }

    public WeeklyCapacity WeeklyCapacity { get; }

    /// <summary>Total years of experience; <c>null</c> when not recorded.</summary>
    public YearsOfExperience? YearsOfExperience { get; }

    /// <summary>The skills in the order they were entered.</summary>
    public IReadOnlyList<MemberSkill> Skills { get; }

    public static Result<TeamMemberProfile> Create(
        string name,
        decimal weeklyCapacityHours,
        int? yearsOfExperience,
        IReadOnlyList<SkillEntry> skills,
        WeeklyCapacityPolicy capacityPolicy,
        ExperiencePolicy experiencePolicy)
    {
        ArgumentNullException.ThrowIfNull(skills);
        ArgumentNullException.ThrowIfNull(capacityPolicy);
        ArgumentNullException.ThrowIfNull(experiencePolicy);

        var errors = new List<ResultError>();
        string? validName = ValidateName(name, errors);
        WeeklyCapacity? capacity = ValidateCapacity(weeklyCapacityHours, capacityPolicy, errors);
        YearsOfExperience? totalYears = ValidateYears(yearsOfExperience, experiencePolicy, errors);
        IReadOnlyList<MemberSkill> validSkills = ValidateSkills(skills, totalYears, experiencePolicy, errors);

        if (errors.Count > 0 || validName is null || capacity is null)
        {
            return Result.Failure<TeamMemberProfile>(errors);
        }

        return Result.Success(new TeamMemberProfile(validName, capacity, totalYears, validSkills));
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

    // A blank value is "not recorded", not an error.
    private static YearsOfExperience? ValidateYears(int? years, ExperiencePolicy policy, List<ResultError> errors)
    {
        if (years is null)
        {
            return null;
        }

        Result<YearsOfExperience> result = YearsOfExperience.Create(years.Value, policy);
        errors.AddRange(result.Errors);
        return result.IsSuccess ? result.Value : null;
    }

    private static List<MemberSkill> ValidateSkills(
        IReadOnlyList<SkillEntry> entries,
        YearsOfExperience? totalYears,
        ExperiencePolicy experiencePolicy,
        List<ResultError> errors)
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
            MemberSkill? skill = ValidateSkill(entries[position], position, experiencePolicy, errors);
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
            ValidateSkillYearsAgainstTotal(skill, totalYears, position, errors);
        }

        return skills;
    }

    // Only valid values are compared, so a bad total or skill value reports one error, not two.
    // The position is the entry index, so the error lands on the row the user typed.
    private static void ValidateSkillYearsAgainstTotal(
        MemberSkill skill,
        YearsOfExperience? total,
        int position,
        List<ResultError> errors)
    {
        if (total is not null && skill.YearsOfExperience is not null && skill.YearsOfExperience.Value > total.Value)
        {
            errors.Add(ResourcePoolErrors.SkillYearsAboveTotal(position, total.Value));
        }
    }

    private static MemberSkill? ValidateSkill(
        SkillEntry entry,
        int position,
        ExperiencePolicy experiencePolicy,
        List<ResultError> errors)
    {
        Result<SkillName> name = SkillName.Create(entry.Name);
        Result<Proficiency> proficiency = Proficiency.Create(entry.Proficiency);
        YearsOfExperience? years = ValidateSkillYears(entry.YearsOfExperience, position, experiencePolicy, errors);

        errors.AddRange(name.Errors.Select(error => AtSkill(error, position)));
        errors.AddRange(proficiency.Errors.Select(error => AtSkill(error, position)));

        bool yearsValid = entry.YearsOfExperience is null || years is not null;

        return name.IsSuccess && proficiency.IsSuccess && yearsValid
            ? new MemberSkill(name.Value, proficiency.Value, years)
            : null;
    }

    private static YearsOfExperience? ValidateSkillYears(
        int? years,
        int position,
        ExperiencePolicy policy,
        List<ResultError> errors)
    {
        var skillErrors = new List<ResultError>();
        YearsOfExperience? valid = ValidateYears(years, policy, skillErrors);
        errors.AddRange(skillErrors.Select(error => AtSkill(error, position)));
        return valid;
    }

    // SkillName and Proficiency name only their own property; the position is known only here.
    private static ResultError AtSkill(ResultError error, int position) =>
        error with { Target = ResourcePoolErrors.SkillTarget(position, error.Target ?? string.Empty) };
}
