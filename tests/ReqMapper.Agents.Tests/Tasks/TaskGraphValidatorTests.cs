using ReqMapper.Agents.Tasks;

namespace ReqMapper.Agents.Tests.Tasks;

public sealed class TaskGraphValidatorTests
{
    private static TaskNode Node(string key, params string[] dependsOn) => new(key, dependsOn);

    [Fact]
    public void A_chain_of_dependencies_is_valid()
    {
        TaskGraphCheck check = TaskGraphValidator.Check([Node("a"), Node("b", "a"), Node("c", "b")]);

        check.Valid.ShouldBeTrue();
        check.Cycles.ShouldBeEmpty();
    }

    [Fact]
    public void A_diamond_shape_is_not_a_cycle()
    {
        TaskGraphCheck check = TaskGraphValidator.Check([Node("a"), Node("b", "a"), Node("c", "a"), Node("d", "b", "c")]);

        check.Valid.ShouldBeTrue();
    }

    [Fact]
    public void Tasks_without_dependencies_are_valid()
    {
        TaskGraphValidator.Check([Node("a"), Node("b")]).Valid.ShouldBeTrue();
    }

    [Fact]
    public void An_empty_graph_is_valid()
    {
        TaskGraphValidator.Check([]).Valid.ShouldBeTrue();
    }

    [Fact]
    public void A_task_that_depends_on_itself_is_a_cycle()
    {
        TaskGraphCheck check = TaskGraphValidator.Check([Node("a", "a")]);

        check.Valid.ShouldBeFalse();
        check.Cycles.ShouldHaveSingleItem().ShouldBe(["a", "a"]);
    }

    [Fact]
    public void Two_tasks_that_wait_for_each_other_are_a_cycle()
    {
        TaskGraphCheck check = TaskGraphValidator.Check([Node("a", "b"), Node("b", "a")]);

        check.Valid.ShouldBeFalse();
        check.Cycles.ShouldHaveSingleItem().ShouldBe(["a", "b", "a"]);
    }

    [Fact]
    public void A_longer_cycle_is_reported_with_its_path_and_not_the_tasks_before_it()
    {
        TaskGraphCheck check = TaskGraphValidator.Check([Node("start"), Node("a", "start", "c"), Node("b", "a"), Node("c", "b")]);

        check.Cycles.ShouldHaveSingleItem().ShouldBe(["a", "c", "b", "a"]);
    }

    [Fact]
    public void A_dependency_on_a_missing_task_is_reported_with_the_task_that_has_it()
    {
        TaskGraphCheck check = TaskGraphValidator.Check([Node("a", "ghost")]);

        check.Valid.ShouldBeFalse();
        check.UnknownDependencies.ShouldHaveSingleItem().ShouldBe(new UnknownDependency("a", "ghost"));
    }

    [Fact]
    public void A_key_used_twice_is_reported_once()
    {
        TaskGraphCheck check = TaskGraphValidator.Check([Node("a"), Node("a"), Node("a")]);

        check.Valid.ShouldBeFalse();
        check.DuplicateKeys.ShouldBe(["a"]);
    }

    [Fact]
    public void Every_kind_of_problem_is_reported_together()
    {
        TaskGraphCheck check = TaskGraphValidator.Check([Node("a", "b"), Node("b", "a", "ghost"), Node("c"), Node("c")]);

        check.DuplicateKeys.ShouldBe(["c"]);
        check.UnknownDependencies.ShouldHaveSingleItem().DependsOn.ShouldBe("ghost");
        check.Cycles.ShouldNotBeEmpty();
    }

    [Fact]
    public void Dependencies_are_case_sensitive_so_keys_must_match_exactly()
    {
        TaskGraphCheck check = TaskGraphValidator.Check([Node("a"), Node("b", "A")]);

        check.UnknownDependencies.ShouldHaveSingleItem().DependsOn.ShouldBe("A");
    }
}
