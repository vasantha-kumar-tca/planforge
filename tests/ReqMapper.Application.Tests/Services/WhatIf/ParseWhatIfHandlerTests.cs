using ReqMapper.Agents.Abstractions.WhatIf;
using ReqMapper.Application.Models.WhatIf;
using ReqMapper.Application.Services.WhatIf;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.Services.WhatIf;

public sealed class ParseWhatIfHandlerTests
{
    private readonly WhatIfFixture _fixture = new();

    [Fact]
    public async Task Two_weeks_of_leave_is_80_hours_at_40_a_week_and_nothing_is_saved()
    {
        _fixture.ParserReads(Leave("Rahul", weeks: 2m));
        _fixture.AllocatorGives(0m);

        Result<WhatIfPreviewResponse> result = await _fixture.ParseAsync("Rahul is on leave for two weeks");

        WhatIfPreviewResponse preview = result.Value;
        preview.CanApply.ShouldBeTrue();
        preview.BasedOnVersionNumber.ShouldBe(1);
        WhatIfChangeResponse change = preview.Changes.ShouldHaveSingleItem();
        change.Kind.ShouldBe(WhatIfChangeKinds.Leave);
        change.Status.ShouldBe(WhatIfChangeStatuses.Ready);
        change.MemberName.ShouldBe("Rahul Mehta");
        change.LeaveHours.ShouldBe(80m);
        change.LeaveWeeks.ShouldBe(2m);
        preview.Impact.ShouldNotBeNull().MemberHours.ShouldHaveSingleItem().ShouldBe(
            new WhatIfMemberHoursResponse(_fixture.Rahul.Id.Value, "Rahul Mehta", false, 20m, 0m));
        await _fixture.Plans.DidNotReceive().TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<ReqMapper.Application.Contracts.Models.Plans.PlanContent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_parser_is_given_names_and_task_titles_never_ids_of_people()
    {
        _fixture.ParserReads();
        WhatIfParseRequest? seen = null;
        _fixture.Parser.ParseAsync(Arg.Do<WhatIfParseRequest>(request => seen = request), Arg.Any<CancellationToken>())
            .Returns(new WhatIfParse(WhatIfParseOutcome.Completed, [], true));

        await _fixture.ParseAsync("  hello  ");

        seen.ShouldNotBeNull().Message.ShouldBe("hello");
        seen.PeopleNames.ShouldBe(["Rahul Mehta"]);
        seen.Tasks.Select(task => task.TaskId).ShouldBe(["T1", "T2", "T3"]);
    }

    [Fact]
    public async Task A_first_name_two_people_share_asks_which_one_and_cannot_be_applied()
    {
        TeamMember other = MemberBuilder.Valid("Rahul Shah");
        _fixture.Team = [MemberBuilder.Valid("Rahul Iyer"), other];
        _fixture.ParserReads(Leave("Rahul", weeks: 1m));

        Result<WhatIfPreviewResponse> result = await _fixture.ParseAsync("Rahul is away a week");

        WhatIfPreviewResponse preview = result.Value;
        preview.CanApply.ShouldBeFalse();
        preview.Changes.ShouldHaveSingleItem().Status.ShouldBe(WhatIfChangeStatuses.NeedsChoice);
        WhatIfQuestionResponse question = preview.Questions.ShouldHaveSingleItem();
        question.ChangeIndex.ShouldBe(0);
        question.MentionedName.ShouldBe("Rahul");
        question.Options.Select(option => option.Name).ShouldBe(["Rahul Iyer", "Rahul Shah"], ignoreOrder: true);
    }

    [Fact]
    public async Task A_new_person_becomes_a_plan_local_placeholder_with_seniority_as_proficiency()
    {
        _fixture.ParserReads(new ParsedWhatIfChange(
            "addPerson", null, null, null, 40m, null, null,
            new ParsedNewPerson("Senior Angular developer", [new ParsedSkill("Angular", "senior", null)])));

        Result<WhatIfPreviewResponse> result = await _fixture.ParseAsync("Add a senior Angular dev, 40 h");

        WhatIfChangeResponse change = result.Value.Changes.ShouldHaveSingleItem();
        change.Kind.ShouldBe(WhatIfChangeKinds.AddPlaceholder);
        change.Status.ShouldBe(WhatIfChangeStatuses.Ready);
        change.PlaceholderLabel.ShouldBe("Senior Angular developer");
        change.PlaceholderSkills.ShouldNotBeNull().ShouldHaveSingleItem().ShouldBe(new WhatIfPlaceholderSkillRequest("Angular", WhatIfSeniority4));
        result.Value.CanApply.ShouldBeTrue();
    }

    [Fact]
    public async Task An_unknown_name_is_rejected_and_cannot_be_applied()
    {
        _fixture.ParserReads(Leave("Sunita", weeks: 1m));

        Result<WhatIfPreviewResponse> result = await _fixture.ParseAsync("Sunita is away");

        WhatIfChangeResponse change = result.Value.Changes.ShouldHaveSingleItem();
        change.Status.ShouldBe(WhatIfChangeStatuses.Rejected);
        change.RejectionReason.ShouldBe(nameof(WhatIfRejectionReason.UnknownPerson));
        change.MentionedName.ShouldBe("Sunita");
        result.Value.CanApply.ShouldBeFalse();
    }

    [Fact]
    public async Task An_unknown_task_is_rejected_and_cannot_be_applied()
    {
        _fixture.ParserReads(new ParsedWhatIfChange("pin", "Rahul", null, null, null, "T99", "the login screen", null));

        Result<WhatIfPreviewResponse> result = await _fixture.ParseAsync("Give the login screen to Rahul");

        WhatIfChangeResponse change = result.Value.Changes.ShouldHaveSingleItem();
        change.RejectionReason.ShouldBe(nameof(WhatIfRejectionReason.UnknownTask));
        change.TaskMention.ShouldBe("the login screen");
        result.Value.CanApply.ShouldBeFalse();
    }

    [Fact]
    public async Task A_message_with_nothing_recognised_has_no_changes_and_cannot_be_applied()
    {
        _fixture.Parser.ParseAsync(Arg.Any<WhatIfParseRequest>(), Arg.Any<CancellationToken>())
            .Returns(new WhatIfParse(WhatIfParseOutcome.Completed, [], true));

        Result<WhatIfPreviewResponse> result = await _fixture.ParseAsync("What is the weather?");

        result.Value.Changes.ShouldBeEmpty();
        result.Value.HasUnrecognisedText.ShouldBeTrue();
        result.Value.CanApply.ShouldBeFalse();
    }

    [Theory]
    [InlineData(WhatIfParseOutcome.LlmNotConfigured, "WhatIf.LlmNotConfigured")]
    [InlineData(WhatIfParseOutcome.LlmUnavailable, "WhatIf.LlmUnavailable")]
    [InlineData(WhatIfParseOutcome.InvalidModelResponse, "WhatIf.InvalidModelResponse")]
    public async Task A_parser_that_cannot_answer_gives_an_unavailable_error_and_applies_nothing(WhatIfParseOutcome outcome, string code)
    {
        _fixture.Parser.ParseAsync(Arg.Any<WhatIfParseRequest>(), Arg.Any<CancellationToken>())
            .Returns(new WhatIfParse(outcome, [], false));

        Result<WhatIfPreviewResponse> result = await _fixture.ParseAsync("Rahul is on leave");

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe(code);
        error.Type.ShouldBe(ErrorType.Unavailable);
    }

    [Fact]
    public async Task A_version_that_is_not_the_latest_is_refused_before_the_parser_runs()
    {
        _fixture.Plans.NextNumberAsync(_fixture.Stored.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(3);

        Result<WhatIfPreviewResponse> result = await _fixture.ParseAsync("Rahul is on leave");

        result.Errors.ShouldHaveSingleItem().ShouldBe(WhatIfErrors.VersionNotCurrent);
        await _fixture.Parser.DidNotReceive().ParseAsync(Arg.Any<WhatIfParseRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_unknown_version_is_not_found()
    {
        Result<WhatIfPreviewResponse> result = await _fixture.Parse.HandleAsync(
            new ParseWhatIfCommand(_fixture.ProjectId, Guid.NewGuid(), "hello"), WhatIfFixture.Token);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.VersionNotFound);
    }

    [Theory]
    [InlineData("", "WhatIf.MessageRequired")]
    [InlineData("   ", "WhatIf.MessageRequired")]
    public async Task A_blank_message_is_refused(string message, string code)
    {
        Result<WhatIfPreviewResponse> result = await _fixture.ParseAsync(message);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe(code);
    }

    [Fact]
    public async Task A_message_at_the_limit_is_read_and_one_over_is_refused()
    {
        _fixture.ParserReads();

        (await _fixture.ParseAsync(new string('a', WhatIfLimits.MaxMessageLength))).IsSuccess.ShouldBeTrue();
        Result<WhatIfPreviewResponse> over = await _fixture.ParseAsync(new string('a', WhatIfLimits.MaxMessageLength + 1));

        over.Errors.ShouldHaveSingleItem().ShouldBe(WhatIfErrors.MessageTooLong);
    }

    private const int WhatIfSeniority4 = 4;

    private static ParsedWhatIfChange Leave(string name, decimal? weeks = null, decimal? hours = null) =>
        new("leave", name, weeks, hours, null, null, null, null);
}
