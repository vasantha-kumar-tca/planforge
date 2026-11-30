using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.Projects;

namespace ReqMapper.Application.Tests.TestData;

internal static class ProjectBuilder
{
    public static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    public static readonly UserId Owner = new(Guid.Parse("8b0f8f5e-2c4a-4f53-9d3e-6a1d2b7c9e01"));

    public static Project Valid(string name = "Billing rewrite", int durationWeeks = 12)
    {
        var details = ProjectDetails.Create(name, durationWeeks);
        return Project.Create(Owner, details.Value, Now);
    }
}
