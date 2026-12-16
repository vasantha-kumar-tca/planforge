using Microsoft.Extensions.Time.Testing;
using PlanForge.Agents.Abstractions.SkillAliases;
using PlanForge.Application.Contracts.Repositories.ResourcePool;
using PlanForge.Application.Contracts.Repositories.SkillAliases;
using PlanForge.Application.Contracts.Services.Ownership;
using PlanForge.Application.Models.SkillAliases;
using PlanForge.Application.Services.SkillAliases;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.ResourcePool;
using PlanForge.Domain.Results;
using PlanForge.Domain.SkillAliases;

namespace PlanForge.Application.Tests.Services.SkillAliases;

public sealed class SuggestSkillAliasesHandlerTests
{
    private const int DefaultPoolSize = 4;
    private const int LibraryInputCap = 200;

    private static readonly string[] _expectedSentNames = ["C#", "Go", "Kotlin", "sql"];

    private readonly ITeamMemberRepository _members = Substitute.For<ITeamMemberRepository>();
    private readonly ISkillAliasGroupRepository _groups = Substitute.For<ISkillAliasGroupRepository>();
    private readonly ISkillAliasSuggester _suggester = Substitute.For<ISkillAliasSuggester>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly SuggestSkillAliasesHandler _handler;

    public SuggestSkillAliasesHandlerTests()
    {
        _currentUser.Id.Returns(MemberBuilder.Owner);
        GivenGroups();
        GivenPoolSkills("C#", "ASP.NET Core", ".NET", "SQL");
        _handler = new SuggestSkillAliasesHandler(
            _members, _groups, _suggester, _currentUser, new FakeTimeProvider(GroupBuilder.CreatedAt));
    }

    [Fact]
    public async Task Proposed_groups_are_stored_as_suggested_for_the_current_user_and_returned_with_the_counts()
    {
        GivenSuggestions(new ProposedAliasGroup(".NET", ["C#", "ASP.NET Core"]));

        Result<SkillAliasSuggestionsResponse> result = await Suggest();

        result.IsSuccess.ShouldBeTrue();
        SkillAliasGroupResponse created = result.Value.CreatedGroups.ShouldHaveSingleItem();
        created.CanonicalName.ShouldBe(".NET");
        created.Aliases.ShouldBe(["C#", "ASP.NET Core"]);
        created.Status.ShouldBe("Suggested");
        result.Value.ConsideredSkillCount.ShouldBe(4);
        result.Value.DiscardedGroupCount.ShouldBe(0);
        _groups.Received(1).Add(Arg.Is<SkillAliasGroup>(group =>
            group.Id.Value == created.Id
            && group.OwnerId == MemberBuilder.Owner
            && group.Status == SkillAliasGroupStatus.Suggested
            && group.CreatedAt == GroupBuilder.CreatedAt));
        await _groups.Received(1).SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Only_skills_in_no_suggested_or_confirmed_group_are_sent_in_a_fixed_order()
    {
        GivenPoolSkills("sql", "C#", "ASP.NET Core", ".NET", "Azure", "Go", "Kotlin");
        GivenGroups(
            GroupBuilder.Confirmed(".NET", "ASP.NET Core"),
            GroupBuilder.Suggested("Cloud", "azure"),
            GroupBuilder.Rejected("Golang", "Go"));
        GivenSuggestions();

        Result<SkillAliasSuggestionsResponse> result = await Suggest();

        await _suggester.Received(1).SuggestAsync(
            Arg.Is<AliasSuggestionRequest>(request => request.SkillNames.SequenceEqual(_expectedSentNames)),
            TestContext.Current.CancellationToken);
        result.Value.ConsideredSkillCount.ShouldBe(4);
    }

    [Fact]
    public async Task The_handler_sends_the_whole_pool_and_reports_how_many_the_library_submitted_after_its_cap()
    {
        string[] skills = [.. Enumerable.Range(1, 300).Select(number => $"Skill {number:000}")];
        GivenPoolSkills(skills);
        GivenSuggestions(discardedByLibrary: 0, LibraryInputCap);

        Result<SkillAliasSuggestionsResponse> result = await Suggest();

        await _suggester.Received(1).SuggestAsync(
            Arg.Is<AliasSuggestionRequest>(request => request.SkillNames.Count == skills.Length),
            TestContext.Current.CancellationToken);
        result.Value.ConsideredSkillCount.ShouldBe(LibraryInputCap);
    }

    [Fact]
    public async Task Pending_suggested_groups_stay_and_are_never_removed_or_changed()
    {
        SkillAliasGroup pending = GroupBuilder.Suggested("Cloud", "Azure");
        GivenGroups(pending);
        GivenSuggestions(new ProposedAliasGroup(".NET", ["C#", "ASP.NET Core"]));

        await Suggest();

        _groups.DidNotReceive().Remove(Arg.Any<SkillAliasGroup>());
        pending.Status.ShouldBe(SkillAliasGroupStatus.Suggested);
        pending.UpdatedAt.ShouldBe(GroupBuilder.CreatedAt);
    }

    [Fact]
    public async Task One_skill_alone_makes_no_model_call_and_stores_nothing()
    {
        GivenPoolSkills("C#");

        Result<SkillAliasSuggestionsResponse> result = await Suggest();

        result.IsSuccess.ShouldBeTrue();
        result.Value.CreatedGroups.ShouldBeEmpty();
        result.Value.ConsideredSkillCount.ShouldBe(1);
        result.Value.DiscardedGroupCount.ShouldBe(0);
        await _suggester.DidNotReceive().SuggestAsync(Arg.Any<AliasSuggestionRequest>(), Arg.Any<CancellationToken>());
        await _groups.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_empty_pool_makes_no_model_call()
    {
        GivenPoolSkills();

        Result<SkillAliasSuggestionsResponse> result = await Suggest();

        result.Value.ConsideredSkillCount.ShouldBe(0);
        await _suggester.DidNotReceive().SuggestAsync(Arg.Any<AliasSuggestionRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Skills_left_after_grouping_that_number_fewer_than_two_make_no_model_call()
    {
        GivenGroups(GroupBuilder.Confirmed(".NET", "C#", "ASP.NET Core"));

        Result<SkillAliasSuggestionsResponse> result = await Suggest();

        result.Value.ConsideredSkillCount.ShouldBe(1);
        await _suggester.DidNotReceive().SuggestAsync(Arg.Any<AliasSuggestionRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_proposal_that_touches_a_confirmed_skill_is_dropped_and_counted()
    {
        GivenGroups(GroupBuilder.Confirmed("Cloud", "Azure"));
        GivenSuggestions(
            new ProposedAliasGroup("Microsoft cloud", ["azure", "C#"]),
            new ProposedAliasGroup(".NET", ["C#", "ASP.NET Core"]));

        Result<SkillAliasSuggestionsResponse> result = await Suggest();

        result.Value.CreatedGroups.ShouldHaveSingleItem().CanonicalName.ShouldBe(".NET");
        result.Value.DiscardedGroupCount.ShouldBe(1);
    }

    [Fact]
    public async Task A_proposal_with_the_same_skills_as_a_suggested_group_is_dropped_whatever_the_order_or_casing()
    {
        GivenGroups(GroupBuilder.Suggested(".NET", "C#"));
        GivenSuggestions(new ProposedAliasGroup("c#", [".net"]));

        Result<SkillAliasSuggestionsResponse> result = await Suggest();

        result.Value.CreatedGroups.ShouldBeEmpty();
        result.Value.DiscardedGroupCount.ShouldBe(1);
        await _groups.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_proposal_with_the_same_skills_as_a_rejected_group_is_dropped_so_it_is_not_suggested_again()
    {
        GivenGroups(GroupBuilder.Rejected(".NET", "C#", "ASP.NET Core"));
        GivenSuggestions(new ProposedAliasGroup("C#", ["ASP.NET Core", ".NET"]));

        Result<SkillAliasSuggestionsResponse> result = await Suggest();

        result.Value.CreatedGroups.ShouldBeEmpty();
        result.Value.DiscardedGroupCount.ShouldBe(1);
    }

    [Fact]
    public async Task A_proposal_that_only_overlaps_a_rejected_group_is_kept()
    {
        GivenGroups(GroupBuilder.Rejected(".NET", "C#"));
        GivenSuggestions(new ProposedAliasGroup(".NET", ["C#", "ASP.NET Core"]));

        Result<SkillAliasSuggestionsResponse> result = await Suggest();

        result.Value.CreatedGroups.ShouldHaveSingleItem();
        result.Value.DiscardedGroupCount.ShouldBe(0);
    }

    [Fact]
    public async Task Proposals_that_fail_domain_validation_are_dropped_and_counted()
    {
        GivenSuggestions(
            new ProposedAliasGroup(".NET", ["c#", "C#"]),
            new ProposedAliasGroup(" ", ["SQL"]),
            new ProposedAliasGroup("SQL", []),
            new ProposedAliasGroup(".NET", ["C#"]));

        Result<SkillAliasSuggestionsResponse> result = await Suggest();

        result.Value.CreatedGroups.ShouldHaveSingleItem().Aliases.ShouldBe(["C#"]);
        result.Value.DiscardedGroupCount.ShouldBe(3);
    }

    [Fact]
    public async Task The_discarded_count_adds_the_libraries_drops_to_the_handlers_own()
    {
        GivenGroups(GroupBuilder.Confirmed("Cloud", "Azure"));
        GivenSuggestions(
            discardedByLibrary: 2,
            new ProposedAliasGroup("Cloud", ["Azure"]),
            new ProposedAliasGroup(".NET", ["C#"]));

        Result<SkillAliasSuggestionsResponse> result = await Suggest();

        result.Value.CreatedGroups.ShouldHaveSingleItem();
        result.Value.DiscardedGroupCount.ShouldBe(3);
    }

    [Fact]
    public async Task A_completed_run_with_no_proposals_stores_nothing_and_succeeds()
    {
        GivenSuggestions();

        Result<SkillAliasSuggestionsResponse> result = await Suggest();

        result.IsSuccess.ShouldBeTrue();
        result.Value.CreatedGroups.ShouldBeEmpty();
        await _groups.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(AliasSuggestionOutcome.LlmNotConfigured, "SkillAliases.LlmNotConfigured",
        "Suggestions need an AI model, and none is configured. You can still create groups by hand.")]
    [InlineData(AliasSuggestionOutcome.LlmUnavailable, "SkillAliases.LlmUnavailable",
        "The AI model did not respond. Try again later.")]
    [InlineData(AliasSuggestionOutcome.InvalidModelResponse, "SkillAliases.InvalidModelResponse",
        "The AI model gave an answer that could not be used. Try again.")]
    public async Task A_failed_outcome_becomes_an_unavailable_error_and_stores_nothing(
        AliasSuggestionOutcome outcome, string code, string message)
    {
        _suggester.SuggestAsync(Arg.Any<AliasSuggestionRequest>(), Arg.Any<CancellationToken>())
            .Returns(new AliasSuggestions(outcome, [], 0, SubmittedSkillCountFor(outcome)));

        Result<SkillAliasSuggestionsResponse> result = await Suggest();

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe(code);
        error.Type.ShouldBe(ErrorType.Unavailable);
        error.Message.ShouldBe(message);
        _groups.DidNotReceive().Add(Arg.Any<SkillAliasGroup>());
        await _groups.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_unknown_outcome_is_a_programmer_error()
    {
        _suggester.SuggestAsync(Arg.Any<AliasSuggestionRequest>(), Arg.Any<CancellationToken>())
            .Returns(new AliasSuggestions((AliasSuggestionOutcome)999, [], 0, DefaultPoolSize));

        await Should.ThrowAsync<ArgumentOutOfRangeException>(Suggest);
    }

    private Task<Result<SkillAliasSuggestionsResponse>> Suggest() =>
        _handler.HandleAsync(TestContext.Current.CancellationToken);

    private void GivenSuggestions(params ProposedAliasGroup[] proposals) => GivenSuggestions(0, DefaultPoolSize, proposals);

    private void GivenSuggestions(int discardedByLibrary, params ProposedAliasGroup[] proposals) =>
        GivenSuggestions(discardedByLibrary, DefaultPoolSize, proposals);

    private void GivenSuggestions(int discardedByLibrary, int submittedSkillCount, params ProposedAliasGroup[] proposals) =>
        _suggester.SuggestAsync(Arg.Any<AliasSuggestionRequest>(), Arg.Any<CancellationToken>())
            .Returns(new AliasSuggestions(
                AliasSuggestionOutcome.Completed, proposals, discardedByLibrary, submittedSkillCount));

    // The library sends nothing when no model is configured, and the pool's four names otherwise.
    private static int SubmittedSkillCountFor(AliasSuggestionOutcome outcome) =>
        outcome == AliasSuggestionOutcome.LlmNotConfigured ? 0 : DefaultPoolSize;

    private void GivenPoolSkills(params string[] skills)
    {
        // A member holds a limited number of skills, so a big pool is spread over several members.
        TeamMember[] members =
        [
            .. skills.Chunk(ResourcePoolLimits.MaxSkillsPerMember).Select(chunk =>
                MemberBuilder.Valid("Rahul", 40m, [.. chunk.Select(skill => new SkillEntry(skill, 3))])),
        ];
        _members.ListAsync(Arg.Any<CancellationToken>()).Returns(members);
    }

    private void GivenGroups(params SkillAliasGroup[] groups) =>
        _groups.ListAsync(Arg.Any<CancellationToken>()).Returns(groups);
}
