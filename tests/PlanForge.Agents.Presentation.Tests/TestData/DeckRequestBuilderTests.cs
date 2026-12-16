using PlanForge.Agents.Abstractions.Presentation;

namespace PlanForge.Agents.Presentation.Tests.TestData;

public sealed class DeckRequestBuilderTests
{
    public static TheoryData<string, DeckTone> Fixtures => new()
    {
        { "TalentPool", DeckTone.Executive },
        { "TalentPool", DeckTone.Technical },
        { "Northmere", DeckTone.Executive },
        { "Northmere", DeckTone.Technical },
    };

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Showcase_fixtures_assign_only_pool_members(string fixture, DeckTone tone)
    {
        DeckRequest request = Fixture(fixture, tone);

        string[] names = [.. request.Members.Select(member => member.Name)];

        request.Epics.SelectMany(epic => epic.Tasks).SelectMany(task => task.Assignments).ShouldAllBe(assignment => names.Contains(assignment.MemberName));
    }

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Showcase_fixtures_derive_member_hours_from_their_assignments(string fixture, DeckTone tone)
    {
        DeckRequest request = Fixture(fixture, tone);
        DeckAssignment[] assignments = [.. request.Epics.SelectMany(epic => epic.Tasks).SelectMany(task => task.Assignments)];

        foreach (DeckMember member in request.Members)
        {
            decimal expected = assignments.Where(assignment => assignment.MemberName == member.Name).Sum(assignment => assignment.Hours);
            member.AssignedHours.ShouldBe(expected);
            member.UtilisationPercent.ShouldBe(member.AvailableHours == 0m ? null : expected / member.AvailableHours * 100m);
        }
    }

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Showcase_fixtures_back_every_skill_gap_with_unassigned_tasks_and_consistent_totals(string fixture, DeckTone tone)
    {
        DeckRequest request = Fixture(fixture, tone);
        DeckTask[] tasks = [.. request.Epics.SelectMany(epic => epic.Tasks)];

        foreach (DeckSkillGap gap in request.SkillGaps)
        {
            DeckTask[] gapTasks = [.. tasks.Where(task => task.SkillName == gap.SkillName)];
            gapTasks.ShouldNotBeEmpty();
            gapTasks.ShouldAllBe(task => task.Assignments.Count == 0 && !string.IsNullOrEmpty(task.UnassignedReason));
            gap.TaskCount.ShouldBe(gapTasks.Length);
            gap.Hours.ShouldBe(gapTasks.Sum(task => task.EstimatedHours));
        }

        request.Totals.EstimatedHours.ShouldBe(request.Totals.AssignedHours + request.Totals.UnassignedHours);
        request.Totals.SkillGapHours.ShouldBeLessThanOrEqualTo(request.Totals.UnassignedHours);
        request.Totals.UnassignedHours.ShouldBe(tasks.Where(task => task.Assignments.Count == 0).Sum(task => task.EstimatedHours));
    }

    private static DeckRequest Fixture(string name, DeckTone tone) =>
        name == "Northmere" ? DeckRequestBuilder.Northmere(tone) : DeckRequestBuilder.TalentPool(tone);
}
