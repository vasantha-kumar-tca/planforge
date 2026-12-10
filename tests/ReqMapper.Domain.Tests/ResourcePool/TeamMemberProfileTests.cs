using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;
using ReqMapper.Domain.Tests.TestData;

namespace ReqMapper.Domain.Tests.ResourcePool;

public sealed class TeamMemberProfileTests
{
    private static readonly SkillEntry[] _oneSkill = [new SkillEntry("C#", 4)];

    private static Result<TeamMemberProfile> Create(string name, decimal hours, params SkillEntry[] skills) =>
        TeamMemberProfile.Create(name, hours, null, skills, TestPolicy.Standard, TestPolicy.Experience);

    private static Result<TeamMemberProfile> CreateWithYears(int? totalYears, params SkillEntry[] skills) =>
        TeamMemberProfile.Create("Alex", 40m, totalYears, skills, TestPolicy.Standard, TestPolicy.Experience);

    private static string[] TargetsOf(Result<TeamMemberProfile> result) =>
        [.. result.Errors.Select(error => error.Target ?? "(none)")];

    [Fact]
    public void A_valid_profile_keeps_the_trimmed_name_the_hours_and_the_skills_in_order()
    {
        Result<TeamMemberProfile> result = Create(
            "  Rahul Mehta ", 37.5m, new SkillEntry("C#", 5), new SkillEntry(" asp.net  core ", 4));

        TeamMemberProfile profile = result.Value;
        profile.Name.ShouldBe("Rahul Mehta");
        profile.WeeklyCapacity.Hours.ShouldBe(37.5m);
        profile.Skills.Select(skill => skill.Name.DisplayName).ShouldBe(["C#", "asp.net core"]);
        profile.Skills.Select(skill => skill.Proficiency.Value).ShouldBe([5, 4]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_missing_or_blank_name_is_rejected_with_the_name_as_target(string? name)
    {
        Result<TeamMemberProfile> result = Create(name ?? string.Empty, 40m, _oneSkill);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.ShouldBe(ResourcePoolErrors.NameRequired);
        error.Target.ShouldBe("Name");
        error.Message.ShouldBe("Enter a name.");
    }

    [Fact]
    public void A_name_of_100_characters_is_accepted()
    {
        Create(new string('n', ResourcePoolLimits.MaxNameLength), 40m, _oneSkill).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void A_name_of_101_characters_is_rejected()
    {
        Result<TeamMemberProfile> result = Create(new string('n', ResourcePoolLimits.MaxNameLength + 1), 40m, _oneSkill);

        result.Errors.ShouldHaveSingleItem().ShouldBe(ResourcePoolErrors.NameTooLong);
    }

    [Fact]
    public void Two_members_may_have_the_same_name()
    {
        Create("Alex", 40m, _oneSkill).IsSuccess.ShouldBeTrue();
        Create("Alex", 40m, _oneSkill).IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("61")]
    public void Capacity_outside_the_policy_is_rejected_with_the_hours_as_target(string hours)
    {
        Result<TeamMemberProfile> result = Create("Alex", decimal.Parse(hours, System.Globalization.CultureInfo.InvariantCulture), _oneSkill);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Target.ShouldBe("WeeklyCapacityHours");
        error.Message.ShouldBe("Weekly capacity must be more than 0 and at most 60 hours.");
    }

    [Fact]
    public void Fractional_hours_are_accepted()
    {
        Create("Alex", 37.5m, _oneSkill).Value.WeeklyCapacity.Hours.ShouldBe(37.5m);
    }

    [Fact]
    public void No_skills_is_rejected_with_the_skills_as_target()
    {
        Result<TeamMemberProfile> result = Create("Alex", 40m);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.ShouldBe(ResourcePoolErrors.SkillsRequired);
        error.Target.ShouldBe("Skills");
    }

    [Fact]
    public void Thirty_skills_are_accepted()
    {
        SkillEntry[] skills = ManySkills(ResourcePoolLimits.MaxSkillsPerMember);

        Create("Alex", 40m, skills).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Thirty_one_skills_are_rejected_with_the_skills_as_target()
    {
        SkillEntry[] skills = ManySkills(ResourcePoolLimits.MaxSkillsPerMember + 1);

        Result<TeamMemberProfile> result = Create("Alex", 40m, skills);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.ShouldBe(ResourcePoolErrors.TooManySkills);
        error.Target.ShouldBe("Skills");
    }

    [Fact]
    public void A_proficiency_outside_the_scale_targets_that_skill_row()
    {
        Result<TeamMemberProfile> result = Create("Alex", 40m, new SkillEntry("C#", 4), new SkillEntry("SQL", 6));

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Target.ShouldBe("Skills[1].Proficiency");
        error.Message.ShouldBe("Proficiency must be from 1 to 5.");
    }

    [Fact]
    public void A_blank_skill_name_targets_that_skill_row()
    {
        Result<TeamMemberProfile> result = Create("Alex", 40m, new SkillEntry("  ", 3));

        result.Errors.ShouldHaveSingleItem().Target.ShouldBe("Skills[0].Name");
    }

    [Fact]
    public void A_skill_name_that_is_too_long_targets_that_skill_row()
    {
        Result<TeamMemberProfile> result = Create(
            "Alex", 40m, new SkillEntry("C#", 3), new SkillEntry(new string('s', ResourcePoolLimits.MaxSkillNameLength + 1), 3));

        result.Errors.ShouldHaveSingleItem().Target.ShouldBe("Skills[1].Name");
    }

    [Fact]
    public void A_skill_that_repeats_after_normalising_is_rejected_at_the_later_row()
    {
        Result<TeamMemberProfile> result = Create("Alex", 40m, new SkillEntry("C#", 4), new SkillEntry(" c# ", 3));

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("ResourcePool.DuplicateSkill");
        error.Target.ShouldBe("Skills[1].Name");
        error.Message.ShouldBe("'c#' is the same skill as 'C#'.");
        error.Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public void A_skill_repeated_three_times_reports_each_later_row()
    {
        Result<TeamMemberProfile> result = Create(
            "Alex", 40m, new SkillEntry("C#", 4), new SkillEntry("c#", 3), new SkillEntry("C# ", 2));

        TargetsOf(result).ShouldBe(["Skills[1].Name", "Skills[2].Name"]);
        result.Errors[1].Message.ShouldBe("'C#' is the same skill as 'C#'.");
    }

    [Fact]
    public void Skills_that_differ_only_by_a_symbol_are_not_duplicates()
    {
        Create("Alex", 40m, new SkillEntry("C#", 4), new SkillEntry("C", 3)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Every_broken_rule_is_reported_together_with_its_target()
    {
        Result<TeamMemberProfile> result = Create(
            " ", 0m, new SkillEntry("C#", 4), new SkillEntry(" c# ", 9), new SkillEntry("", 2), new SkillEntry("c#", 3));

        TargetsOf(result).ShouldBe(
            ["Name", "WeeklyCapacityHours", "Skills[1].Proficiency", "Skills[2].Name", "Skills[3].Name"]);
        result.Errors.ShouldAllBe(error => error.Type == ErrorType.Validation);
    }

    [Fact]
    public void Every_validation_error_has_a_target()
    {
        Result<TeamMemberProfile> result = Create(
            string.Empty, 99m, new SkillEntry("", 0), new SkillEntry(new string('x', 61), 7));

        result.Errors.Count.ShouldBeGreaterThan(1);
        result.Errors.ShouldAllBe(error => !string.IsNullOrEmpty(error.Target));
    }

    [Fact]
    public void A_null_skills_list_is_a_programmer_error()
    {
        Should.Throw<ArgumentNullException>(
            () => TeamMemberProfile.Create("Alex", 40m, null, null!, TestPolicy.Standard, TestPolicy.Experience));
    }

    [Fact]
    public void Total_and_skill_years_are_stored()
    {
        TeamMemberProfile profile = CreateWithYears(8, new SkillEntry(".NET", 4, 5), new SkillEntry("SQL", 3)).Value;

        profile.YearsOfExperience.ShouldNotBeNull().Value.ShouldBe(8);
        profile.Skills[0].YearsOfExperience.ShouldNotBeNull().Value.ShouldBe(5);
        profile.Skills[1].YearsOfExperience.ShouldBeNull();
    }

    [Fact]
    public void Blank_years_are_not_recorded()
    {
        TeamMemberProfile profile = CreateWithYears(null, new SkillEntry("C#", 4)).Value;

        profile.YearsOfExperience.ShouldBeNull();
        profile.Skills[0].YearsOfExperience.ShouldBeNull();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(51)]
    public void Total_years_outside_the_policy_target_the_total(int years)
    {
        Result<TeamMemberProfile> result = CreateWithYears(years, _oneSkill);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Target.ShouldBe("YearsOfExperience");
        error.Message.ShouldBe("Years of experience must be a whole number from 0 to 50.");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(51)]
    public void Skill_years_outside_the_policy_target_that_skill_row(int years)
    {
        Result<TeamMemberProfile> result = CreateWithYears(null, new SkillEntry("C#", 4), new SkillEntry("SQL", 3, years));

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Target.ShouldBe("Skills[1].YearsOfExperience");
        error.Message.ShouldBe("Years of experience must be a whole number from 0 to 50.");
    }

    [Fact]
    public void Skill_years_above_the_total_target_that_skill_row()
    {
        Result<TeamMemberProfile> result = CreateWithYears(8, new SkillEntry(".NET", 4, 9));

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("ResourcePool.SkillYearsAboveTotal");
        error.Target.ShouldBe("Skills[0].YearsOfExperience");
        error.Message.ShouldBe("Years in this skill cannot be more than the member's total years of experience (8).");
    }

    [Fact]
    public void Skill_years_above_the_total_are_reported_on_the_entered_row_after_an_invalid_row()
    {
        Result<TeamMemberProfile> result = CreateWithYears(8, new SkillEntry("", 3), new SkillEntry(".NET", 4, 9));

        TargetsOf(result).ShouldBe(["Skills[0].Name", "Skills[1].YearsOfExperience"]);
    }

    [Fact]
    public void Skill_years_equal_to_the_total_are_accepted()
    {
        CreateWithYears(8, new SkillEntry(".NET", 4, 8)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Skill_years_with_a_blank_total_are_accepted()
    {
        CreateWithYears(null, new SkillEntry(".NET", 4, 30)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void An_invalid_total_skips_the_cross_check()
    {
        Result<TeamMemberProfile> result = CreateWithYears(51, new SkillEntry(".NET", 4, 60));

        TargetsOf(result).ShouldBe(["YearsOfExperience", "Skills[0].YearsOfExperience"]);
    }

    [Fact]
    public void Year_errors_are_reported_together_with_the_other_broken_rules()
    {
        Result<TeamMemberProfile> result = TeamMemberProfile.Create(
            " ", 40m, 5, [new SkillEntry("C#", 4, 6)], TestPolicy.Standard, TestPolicy.Experience);

        TargetsOf(result).ShouldBe(["Name", "Skills[0].YearsOfExperience"]);
    }

    private static SkillEntry[] ManySkills(int count) =>
        [.. Enumerable.Range(1, count).Select(number => new SkillEntry($"Skill {number}", 3))];
}
