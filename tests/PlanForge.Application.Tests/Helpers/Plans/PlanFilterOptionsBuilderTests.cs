using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Helpers.Plans;
using PlanForge.Application.Models.Plans;
using PlanForge.Application.Tests.TestData;

namespace PlanForge.Application.Tests.Helpers.Plans;

public sealed class PlanFilterOptionsBuilderTests
{
    private static readonly Guid _zed = Guid.Parse("00000000-0000-4000-8000-0000000000e1");
    private static readonly Guid _gone = Guid.Parse("00000000-0000-4000-8000-0000000000e2");
    private readonly PlanContent _content = PlanVersionBuilder.First().Content;

    [Fact]
    public void People_are_the_members_with_an_assignment_by_name_and_a_deleted_member_comes_last()
    {
        List<ClassifiedTask> tasks =
        [
            Assigned("T1", PlanVersionBuilder.MemberId, _zed, _gone),
            Assigned("T2", _zed),
            new(PlanVersionBuilder.Task("T3", 5m), PlanTaskStatus.Unassigned, [], null),
        ];
        Dictionary<Guid, string> names = new() { [PlanVersionBuilder.MemberId] = "asha", [_zed] = "Zed" };

        PlanFilterOptionsResponse options = PlanFilterOptionsBuilder.Build(_content, tasks, names);

        options.People.ShouldBe(
        [
            new MemberOptionResponse(PlanVersionBuilder.MemberId, "asha"),
            new MemberOptionResponse(_zed, "Zed"),
            new MemberOptionResponse(_gone, null),
        ]);
    }

    [Fact]
    public void A_plan_without_assignments_has_no_people()
    {
        List<ClassifiedTask> tasks = [new(PlanVersionBuilder.Task("T1", 5m), PlanTaskStatus.SkillGap, [], null)];

        PlanFilterOptionsBuilder.Build(_content, tasks, new Dictionary<Guid, string>()).People.ShouldBeEmpty();
    }

    [Fact]
    public void Layers_are_the_layers_in_use_in_blueprint_order_then_unknown_layers_by_name()
    {
        string[] blueprintLayers = [.. _content.Blueprint.Choices.Select(choice => choice.Layer)];
        string first = blueprintLayers[0];
        string last = blueprintLayers[^1];
        List<ClassifiedTask> tasks =
        [
            Unassigned("T1", "Zebra"),
            Unassigned("T2", last),
            Unassigned("T3", "Alpha"),
            Unassigned("T4", first),
            Unassigned("T5", last),
        ];

        PlanFilterOptionsResponse options = PlanFilterOptionsBuilder.Build(_content, tasks, new Dictionary<Guid, string>());

        options.Layers.ShouldBe([first, last, "Alpha", "Zebra"]);
    }

    private static ClassifiedTask Assigned(string taskId, params Guid[] members) => new(
        PlanVersionBuilder.Task(taskId, 10m),
        PlanTaskStatus.Assigned,
        [.. members.Select(member => new Assignment(taskId, new MemberId(member), 5m))],
        null);

    private static ClassifiedTask Unassigned(string taskId, string layer) =>
        new(PlanVersionBuilder.Task(taskId, 1m, layer), PlanTaskStatus.Unassigned, [], null);
}
