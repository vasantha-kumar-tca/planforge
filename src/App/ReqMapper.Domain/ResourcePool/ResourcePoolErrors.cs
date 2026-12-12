using System.Globalization;
using ReqMapper.Domain.Results;

namespace ReqMapper.Domain.ResourcePool;

/// <summary>
/// Every named failure of the resource pool. All validation errors carry a <c>Target</c>.
/// The skill errors made by <see cref="SkillName"/> and <see cref="Proficiency"/> name only
/// their own property (<c>Name</c>, <c>Proficiency</c>); <see cref="TeamMemberProfile"/> prefixes
/// them with the skill's position, for example <c>Skills[1].Proficiency</c>.
/// </summary>
public static class ResourcePoolErrors
{
    public const string NameProperty = "Name";
    public const string WeeklyCapacityHoursProperty = "WeeklyCapacityHours";
    public const string SkillsProperty = "Skills";
    public const string ProficiencyProperty = "Proficiency";
    public const string YearsOfExperienceProperty = "YearsOfExperience";
    public const string TeamIdProperty = "TeamId";
    public const string MemberIdsProperty = "MemberIds";

    public static ResultError NameRequired { get; } = new(
        "ResourcePool.NameRequired", "Enter a name.", ErrorType.Validation, NameProperty);

    public static ResultError NameTooLong { get; } = new(
        "ResourcePool.NameTooLong",
        $"The name can have at most {ResourcePoolLimits.MaxNameLength} characters.",
        ErrorType.Validation,
        NameProperty);

    public static ResultError SkillsRequired { get; } = new(
        "ResourcePool.SkillsRequired", "Add at least one skill.", ErrorType.Validation, SkillsProperty);

    public static ResultError TooManySkills { get; } = new(
        "ResourcePool.TooManySkills",
        $"A member can have at most {ResourcePoolLimits.MaxSkillsPerMember} skills.",
        ErrorType.Validation,
        SkillsProperty);

    public static ResultError SkillNameRequired { get; } = new(
        "ResourcePool.SkillNameRequired", "Enter a skill name.", ErrorType.Validation, NameProperty);

    public static ResultError SkillNameTooLong { get; } = new(
        "ResourcePool.SkillNameTooLong",
        $"A skill name can have at most {ResourcePoolLimits.MaxSkillNameLength} characters.",
        ErrorType.Validation,
        NameProperty);

    public static ResultError ProficiencyOutOfRange { get; } = new(
        "ResourcePool.ProficiencyOutOfRange",
        $"Proficiency must be from {Proficiency.Minimum} to {Proficiency.Maximum}.",
        ErrorType.Validation,
        ProficiencyProperty);

    public static ResultError WeeklyCapacityOutOfRange(decimal maximumHours) => new(
        "ResourcePool.WeeklyCapacityOutOfRange",
        $"Weekly capacity must be more than 0 and at most {FormatHours(maximumHours)} hours.",
        ErrorType.Validation,
        WeeklyCapacityHoursProperty);

    public static ResultError WeeklyCapacityTooPrecise { get; } = new(
        "ResourcePool.WeeklyCapacityTooPrecise",
        $"Weekly capacity can have at most {ResourcePoolLimits.MaxWeeklyCapacityDecimalPlaces} decimal places.",
        ErrorType.Validation,
        WeeklyCapacityHoursProperty);

    /// <summary>Used for the member total and, prefixed with the skill position, for one skill.</summary>
    public static ResultError YearsOfExperienceOutOfRange(int maximumYears) => new(
        "ResourcePool.YearsOfExperienceOutOfRange",
        $"Years of experience must be a whole number from {YearsOfExperience.Minimum} to {maximumYears}.",
        ErrorType.Validation,
        YearsOfExperienceProperty);

    /// <summary>The skill at the zero-based <paramref name="skillPosition"/> claims more years than the member has in total.</summary>
    public static ResultError SkillYearsAboveTotal(int skillPosition, int totalYears) => new(
        "ResourcePool.SkillYearsAboveTotal",
        $"Years in this skill cannot be more than the member's total years of experience ({totalYears}).",
        ErrorType.Validation,
        SkillTarget(skillPosition, YearsOfExperienceProperty));

    /// <summary>The later skill (at the zero-based <paramref name="skillPosition"/>) repeats the <paramref name="first"/>.</summary>
    public static ResultError DuplicateSkill(SkillName duplicate, SkillName first, int skillPosition) => new(
        "ResourcePool.DuplicateSkill",
        $"'{duplicate.DisplayName}' is the same skill as '{first.DisplayName}'.",
        ErrorType.Validation,
        SkillTarget(skillPosition, NameProperty));

    public static ResultError TeamNameRequired { get; } = new(
        "ResourcePool.TeamNameRequired", "Enter a team name.", ErrorType.Validation, NameProperty);

    public static ResultError TeamNameTooLong { get; } = new(
        "ResourcePool.TeamNameTooLong",
        $"A team name can have at most {ResourcePoolLimits.MaxTeamNameLength} characters.",
        ErrorType.Validation,
        NameProperty);

    public static ResultError TooManyTeamMembers { get; } = new(
        "ResourcePool.TooManyTeamMembers",
        $"A team can have at most {ResourcePoolLimits.MaxMembersPerTeam} members.",
        ErrorType.Validation,
        MemberIdsProperty);

    public static ResultError DuplicateTeamName(TeamName name) => new(
        "ResourcePool.DuplicateTeamName",
        $"A team named '{name.DisplayName}' already exists.",
        ErrorType.Validation,
        NameProperty);

    /// <summary>For a team route: no team has this ID, or it is another owner's.</summary>
    public static ResultError TeamNotFound(Guid id) => new(
        "ResourcePool.TeamNotFound",
        $"No team with ID {id} was found.",
        ErrorType.NotFound);

    /// <summary>For a member form that names a team that does not exist.</summary>
    public static ResultError MemberTeamNotFound(Guid id) => new(
        "ResourcePool.TeamNotFound",
        $"No team with ID {id} was found.",
        ErrorType.Validation,
        TeamIdProperty);

    /// <summary>For a member form that names a team with no room left.</summary>
    public static ResultError MemberTeamFull { get; } = new(
        "ResourcePool.TooManyTeamMembers",
        $"This team is full. A team can have at most {ResourcePoolLimits.MaxMembersPerTeam} members.",
        ErrorType.Validation,
        TeamIdProperty);

    /// <summary>For a team's member list that names a member that does not exist.</summary>
    public static ResultError UnknownTeamMember(Guid id) => new(
        "ResourcePool.TeamMemberNotFound",
        $"No team member with ID {id} was found.",
        ErrorType.Validation,
        MemberIdsProperty);

    public static ResultError TeamMemberNotFound(MemberId id) => TeamMemberNotFound(id.Value);

    /// <summary>
    /// For a raw GUID from a request, which can be <see cref="Guid.Empty"/> and so cannot be a
    /// <see cref="MemberId"/>. No member has that ID, so it is simply not found.
    /// </summary>
    public static ResultError TeamMemberNotFound(Guid id) => new(
        "ResourcePool.TeamMemberNotFound",
        $"No team member with ID {id} was found.",
        ErrorType.NotFound);

    /// <summary>The target of one property of one skill, such as <c>Skills[1].Proficiency</c>.</summary>
    public static string SkillTarget(int skillPosition, string property) =>
        string.Create(CultureInfo.InvariantCulture, $"{SkillsProperty}[{skillPosition}].{property}");

    // "0.##" prints 60 for 60.0m and 37.5 for 37.5m, whatever scale the configuration gave.
    private static string FormatHours(decimal hours) => hours.ToString("0.##", CultureInfo.InvariantCulture);
}
