using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using PlanForge.Domain.ResourcePool;
using PlanForge.Infrastructure.Persistence;
using PlanForge.Infrastructure.Tests.TestData;

namespace PlanForge.Infrastructure.Tests.Persistence;

/// <summary>The column types of the PostgreSQL schema, read from the EF Core model (no server needed).</summary>
public sealed class TeamMemberConfigurationTests
{
    private const int ExpectedPrecision = 5;

    [Fact]
    public void Weekly_hours_are_stored_as_numeric_5_2()
    {
        IProperty hours = WeeklyCapacityHours();

        hours.GetColumnType().ShouldBe("numeric(5,2)");
        hours.GetPrecision().ShouldBe(ExpectedPrecision);
    }

    [Fact]
    public void The_scale_of_the_hours_column_is_the_decimals_limit_of_the_domain()
    {
        WeeklyCapacityHours().GetScale().ShouldBe(ResourcePoolLimits.MaxWeeklyCapacityDecimalPlaces);
    }

    [Fact]
    public void Ids_are_stored_as_uuid()
    {
        IEntityType teamMember = TeamMemberEntity();

        teamMember.FindProperty(nameof(TeamMember.Id)).ShouldNotBeNull().GetColumnType().ShouldBe("uuid");
        teamMember.FindProperty(nameof(TeamMember.OwnerId)).ShouldNotBeNull().GetColumnType().ShouldBe("uuid");
    }

    [Fact]
    public void Each_skill_stores_its_place_in_the_list_in_a_Position_column()
    {
        IEntityType skill = TeamMemberEntity().FindNavigation(nameof(TeamMember.Skills)).ShouldNotBeNull().TargetEntityType;

        skill.FindProperty("Position").ShouldNotBeNull().GetColumnType().ShouldBe("integer");
    }

    private static IProperty WeeklyCapacityHours() =>
        TeamMemberEntity().FindComplexProperty(nameof(TeamMember.WeeklyCapacity)).ShouldNotBeNull()
            .ComplexType.FindProperty(nameof(WeeklyCapacity.Hours)).ShouldNotBeNull();

    private static IEntityType TeamMemberEntity()
    {
        using PlanForgeDbContext context = PlanForgeContexts.CreateWithoutServer();
        return context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(TeamMember)).ShouldNotBeNull();
    }
}
