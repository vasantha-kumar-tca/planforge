using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.Projects;

namespace ReqMapper.Domain.Tests.Projects;

public sealed class ProjectTests
{
    private static readonly DateTimeOffset _now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    private static readonly UserId _owner = new(Guid.Parse("8b0f8f5e-2c4a-4f53-9d3e-6a1d2b7c9e01"));

    [Fact]
    public void A_new_project_carries_owner_details_and_time()
    {
        Project project = Project.Create(_owner, Details("Billing", 12), _now);

        project.Id.Value.ShouldNotBe(Guid.Empty);
        project.OwnerId.ShouldBe(_owner);
        project.Name.ShouldBe("Billing");
        project.DurationWeeks.ShouldBe(12);
        project.CreatedAt.ShouldBe(_now);
        project.UpdatedAt.ShouldBe(_now);
    }

    [Fact]
    public void Two_projects_get_different_ids()
    {
        Project.Create(_owner, Details("A", 1), _now).Id.ShouldNotBe(Project.Create(_owner, Details("A", 1), _now).Id);
    }

    [Fact]
    public void A_project_without_an_owner_is_a_programmer_error()
    {
        Should.Throw<ArgumentException>(() => Project.Create(default, Details("A", 1), _now));
    }

    [Fact]
    public void A_project_without_details_is_a_programmer_error()
    {
        Should.Throw<ArgumentNullException>(() => Project.Create(_owner, null!, _now));
    }

    [Fact]
    public void Update_replaces_name_and_duration_and_moves_the_update_time()
    {
        Project project = Project.Create(_owner, Details("Billing", 12), _now);
        DateTimeOffset later = _now.AddHours(2);

        project.Update(Details("Billing v2", 20), later);

        project.Name.ShouldBe("Billing v2");
        project.DurationWeeks.ShouldBe(20);
        project.UpdatedAt.ShouldBe(later);
    }

    [Fact]
    public void Update_keeps_id_owner_and_creation_time()
    {
        Project project = Project.Create(_owner, Details("Billing", 12), _now);
        ProjectId id = project.Id;

        project.Update(Details("Billing v2", 20), _now.AddHours(2));

        project.Id.ShouldBe(id);
        project.OwnerId.ShouldBe(_owner);
        project.CreatedAt.ShouldBe(_now);
    }

    [Fact]
    public void Update_without_details_is_a_programmer_error()
    {
        Project project = Project.Create(_owner, Details("Billing", 12), _now);

        Should.Throw<ArgumentNullException>(() => project.Update(null!, _now));
    }

    private static ProjectDetails Details(string name, int weeks) => ProjectDetails.Create(name, weeks).Value;
}
