using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Abstractions.WhatIf;
using ReqMapper.Api.IntegrationTests.Planning;
using static ReqMapper.Api.IntegrationTests.Plans.PlanApiCalls;
using static ReqMapper.Api.IntegrationTests.Projects.ProjectApiCalls;

namespace ReqMapper.Api.IntegrationTests.Plans;

/// <summary>
/// The What-If routes with the real allocator. Only the parser is replaced: each test says what it read from the
/// message. The plan's people are two sample team members, so their names resolve. Rahul holds C# and Angular 3,
/// Priya holds C# and .NET. T1 (C#) is Rahul's, T2 (.NET) is Priya's, T3 (Angular 4) fits nobody and T4 (C#, 300 h)
/// is bigger than anyone's hours.
/// </summary>
public sealed class WhatIfEndpointsTests(ReqMapperApiFactory factory) : IClassFixture<ReqMapperApiFactory>
{
    private const string RahulName = "Rahul Mehta";
    private const string PriyaName = "Priya Nair";
    private const string OtherRahulName = "Rahul Verma";
    private const string MembersRoute = "/api/resource-pool/members";

    private readonly IWhatIfParser _parser = Substitute.For<IWhatIfParser>();

    [Fact]
    public async Task Parsing_a_leave_shows_the_hours_and_changes_nothing()
    {
        using PlanScenario plan = await StartAsync();
        ParserReads(Leave(RahulName, weeks: 2));

        HttpResponseMessage response = await plan.PostAsync("parse", new { message = "Rahul is on leave for two weeks" });
        JsonElement preview = await ReadAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        preview.GetProperty("canApply").GetBoolean().ShouldBeTrue();
        JsonElement change = preview.GetProperty("changes").EnumerateArray().ShouldHaveSingleItem();
        change.RequiredString("kind").ShouldBe("leave");
        change.RequiredString("status").ShouldBe("ready");
        change.RequiredString("memberName").ShouldBe(RahulName);
        change.GetProperty("leaveHours").GetDecimal().ShouldBe(80m);
        (await plan.VersionNumbersAsync()).ShouldBe([1]);
    }

    [Fact]
    public async Task Applying_a_leave_makes_the_next_version_with_less_available_hours_and_nobody_over_them()
    {
        using PlanScenario plan = await StartAsync();
        ParserReads(Leave(RahulName, weeks: 2));
        JsonElement before = await plan.LatestAsync();
        JsonElement preview = await ReadAsync(await plan.PostAsync("parse", new { message = "Rahul is on leave for two weeks" }));

        HttpResponseMessage response = await plan.PostAsync("apply", new { changes = RequestsOf(preview) });
        JsonElement second = await ReadAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.GetProperty("number").GetInt32().ShouldBe(2);
        second.RequiredString("origin").ShouldBe("WhatIf");
        // Leave comes off the raw hours before the 0.8 capacity ceiling, so 80 h of leave takes 64 h of availability.
        AvailableHoursOf(before, plan.RahulId).ShouldBe(AvailableHoursOf(second, plan.RahulId) + 64m);
        second.GetProperty("members").EnumerateArray().Single(member => member.GetProperty("memberId").GetGuid() == plan.RahulId)
            .GetProperty("leaveHours").GetDecimal().ShouldBe(80m);
        second.GetProperty("members").EnumerateArray().ShouldAllBe(member =>
            member.GetProperty("assignedHours").GetDecimal() <= member.GetProperty("availableHours").GetDecimal());
        JsonElement entry = (await plan.VersionsAsync()).First(version => version.GetProperty("number").GetInt32() == 2);
        JsonElement summary = entry.GetProperty("whatIfChanges").EnumerateArray().ShouldHaveSingleItem();
        summary.RequiredString("kind").ShouldBe("leave");
        summary.GetProperty("leaveHours").GetDecimal().ShouldBe(80m);
    }

    [Fact]
    public async Task Discarding_a_preview_makes_no_version()
    {
        using PlanScenario plan = await StartAsync();
        ParserReads(Leave(RahulName, weeks: 1));

        await plan.PostAsync("parse", new { message = "Rahul is away one week" });

        (await plan.VersionNumbersAsync()).ShouldBe([1]);
    }

    [Fact]
    public async Task Two_people_with_the_same_first_name_make_the_chat_ask_and_block_apply()
    {
        using PlanScenario plan = await StartAsync(secondRahul: true);
        ParserReads(Leave("Rahul", weeks: 1));

        JsonElement preview = await ReadAsync(await plan.PostAsync("parse", new { message = "Rahul is away one week" }));

        preview.GetProperty("canApply").GetBoolean().ShouldBeFalse();
        preview.GetProperty("changes")[0].RequiredString("status").ShouldBe("needsChoice");
        JsonElement question = preview.GetProperty("questions").EnumerateArray().ShouldHaveSingleItem();
        question.RequiredString("mentionedName").ShouldBe("Rahul");
        question.GetProperty("options").GetArrayLength().ShouldBe(2);
        HttpResponseMessage apply = await plan.PostAsync("apply", new { changes = RequestsOf(preview) });
        apply.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await plan.VersionNumbersAsync()).ShouldBe([1]);
    }

    [Fact]
    public async Task Two_open_questions_are_answered_one_at_a_time_through_check_until_the_preview_can_be_applied()
    {
        using PlanScenario plan = await StartAsync(secondRahul: true);
        Guid otherRahul = await TeamMemberIdAsync(OtherRahulName);
        ParserReads(Leave("Rahul", weeks: 1), new ParsedWhatIfChange("weeklyCapacity", "Rahul", null, null, 30m, null, null, null));
        JsonElement asked = await ReadAsync(await plan.PostAsync("parse", new { message = "Rahul is away a week and Rahul works 30 h" }));

        JsonElement afterFirst = await ReadAsync(await plan.PostAsync("check", new { changes = AnswerFirst(asked, plan.RahulId) }));
        JsonElement afterSecond = await ReadAsync(await plan.PostAsync("check", new { changes = AnswerSecond(afterFirst, otherRahul) }));

        asked.GetProperty("questions").GetArrayLength().ShouldBe(2);
        afterFirst.GetProperty("changes")[0].RequiredString("status").ShouldBe("ready");
        afterFirst.GetProperty("changes")[1].RequiredString("status").ShouldBe("needsChoice");
        afterFirst.GetProperty("questions").EnumerateArray().ShouldHaveSingleItem().GetProperty("changeIndex").GetInt32().ShouldBe(1);
        afterFirst.GetProperty("canApply").GetBoolean().ShouldBeFalse();
        afterSecond.GetProperty("canApply").GetBoolean().ShouldBeTrue();
        afterSecond.GetProperty("questions").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task An_unknown_person_is_still_an_unknown_person_after_a_check()
    {
        using PlanScenario plan = await StartAsync();
        ParserReads(Leave("Zaphod Beeblebrox", weeks: 1));
        JsonElement parsed = await ReadAsync(await plan.PostAsync("parse", new { message = "Zaphod is away" }));

        JsonElement checkedAgain = await ReadAsync(await plan.PostAsync("check", new { changes = RequestsOf(parsed) }));

        JsonElement change = checkedAgain.GetProperty("changes")[0];
        change.RequiredString("rejectionReason").ShouldBe("UnknownPerson");
        change.RequiredString("mentionedName").ShouldBe("Zaphod Beeblebrox");
    }

    [Fact]
    public async Task Adding_a_senior_Angular_developer_makes_a_placeholder_that_takes_the_task_and_leaves_the_pool_alone()
    {
        using PlanScenario plan = await StartAsync();
        int teamBefore = await TeamCountAsync();
        ParserReads(new ParsedWhatIfChange(
            "addPerson", null, null, null, 40m, null, null,
            new ParsedNewPerson("Senior Angular dev", [new ParsedSkill("Angular", "senior", null)])));
        JsonElement preview = await ReadAsync(await plan.PostAsync("parse", new { message = "Add a senior Angular dev, 40 h" }));

        HttpResponseMessage response = await plan.PostAsync("apply", new { changes = RequestsOf(preview) });
        JsonElement second = await ReadAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        JsonElement placeholder = second.GetProperty("placeholders").EnumerateArray().ShouldHaveSingleItem();
        placeholder.RequiredString("label").ShouldBe("Senior Angular dev");
        JsonElement task = TaskOf(second, "T3");
        task.GetProperty("assignments").EnumerateArray().ShouldHaveSingleItem()
            .GetProperty("memberId").GetGuid().ShouldBe(placeholder.GetProperty("memberId").GetGuid());
        (await TeamCountAsync()).ShouldBe(teamBefore);
    }

    [Fact]
    public async Task Removing_a_person_hands_their_task_to_someone_qualified()
    {
        using PlanScenario plan = await StartAsync();
        ParserReads(Remove(RahulName));
        JsonElement preview = await ReadAsync(await plan.PostAsync("parse", new { message = "Remove Rahul" }));

        JsonElement second = await ReadAsync(await plan.PostAsync("apply", new { changes = RequestsOf(preview) }));

        TaskOf(second, "T1").GetProperty("assignments").EnumerateArray().ShouldHaveSingleItem()
            .GetProperty("memberId").GetGuid().ShouldBe(plan.PriyaId);
        second.GetProperty("members").EnumerateArray().ShouldNotContain(member => member.GetProperty("memberId").GetGuid() == plan.RahulId);
    }

    [Fact]
    public async Task Removing_the_only_person_with_a_skill_flags_the_task_as_a_gap_with_a_reason()
    {
        using PlanScenario plan = await StartAsync();
        ParserReads(Remove(PriyaName));
        JsonElement preview = await ReadAsync(await plan.PostAsync("parse", new { message = "Remove Priya" }));
        JsonElement newlyUnassigned = preview.GetProperty("impact").GetProperty("newlyUnassignedTasks").EnumerateArray().ShouldHaveSingleItem();

        JsonElement second = await ReadAsync(await plan.PostAsync("apply", new { changes = RequestsOf(preview) }));

        newlyUnassigned.RequiredString("taskId").ShouldBe("T2");
        newlyUnassigned.RequiredString("reason").ShouldBe("NoQualifiedMember");
        TaskOf(second, "T2").RequiredString("unassignedReason").ShouldBe("NoQualifiedMember");
    }

    [Fact]
    public async Task A_pin_to_an_unqualified_person_is_rejected_with_the_allocator_reason()
    {
        using PlanScenario plan = await StartAsync();

        JsonElement preview = await ReadAsync(await plan.PostAsync("check", new { changes = new[] { PinRequest("T3", plan.RahulId) } }));

        preview.GetProperty("canApply").GetBoolean().ShouldBeFalse();
        preview.GetProperty("changes")[0].RequiredString("status").ShouldBe("rejected");
        preview.GetProperty("changes")[0].RequiredString("rejectionReason").ShouldBe("MemberNotQualified");
    }

    [Fact]
    public async Task A_pin_that_needs_more_hours_than_the_person_has_is_rejected_with_the_allocator_reason()
    {
        using PlanScenario plan = await StartAsync();

        JsonElement preview = await ReadAsync(await plan.PostAsync("check", new { changes = new[] { PinRequest("T4", plan.RahulId) } }));

        preview.GetProperty("changes")[0].RequiredString("rejectionReason").ShouldBe("ExceedsAvailableHours");
    }

    [Fact]
    public async Task A_qualified_pin_can_be_applied_and_shows_on_the_task()
    {
        using PlanScenario plan = await StartAsync();

        HttpResponseMessage response = await plan.PostAsync("apply", new { changes = new[] { PinRequest("T1", plan.PriyaId) } });
        JsonElement second = await ReadAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        TaskOf(second, "T1").GetProperty("pinnedMemberId").GetGuid().ShouldBe(plan.PriyaId);
    }

    [Fact]
    public async Task Applying_a_rejected_change_returns_400_with_the_rejected_list_and_makes_no_version()
    {
        using PlanScenario plan = await StartAsync();

        HttpResponseMessage response = await plan.PostAsync("apply", new { changes = new[] { PinRequest("T3", plan.RahulId) } });
        JsonElement problem = await ReadAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        problem.RequiredString("code").ShouldBe("WhatIf.ChangesRejected");
        problem.GetProperty("rejected").EnumerateArray().ShouldHaveSingleItem().RequiredString("rejectionReason").ShouldBe("MemberNotQualified");
        (await plan.VersionNumbersAsync()).ShouldBe([1]);
    }

    [Fact]
    public async Task A_message_with_no_recognisable_change_says_so_and_cannot_be_applied()
    {
        using PlanScenario plan = await StartAsync();
        _parser.ParseAsync(default!, TestContext.Current.CancellationToken).ReturnsForAnyArgs(new WhatIfParse(WhatIfParseOutcome.Completed, [], true));

        JsonElement preview = await ReadAsync(await plan.PostAsync("parse", new { message = "What a nice day" }));

        preview.GetProperty("changes").GetArrayLength().ShouldBe(0);
        preview.GetProperty("hasUnrecognisedText").GetBoolean().ShouldBeTrue();
        preview.GetProperty("canApply").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task An_unknown_person_is_rejected_and_cannot_be_applied()
    {
        using PlanScenario plan = await StartAsync();
        ParserReads(Leave("Zaphod Beeblebrox", weeks: 1));

        JsonElement preview = await ReadAsync(await plan.PostAsync("parse", new { message = "Zaphod is away" }));

        preview.GetProperty("changes")[0].RequiredString("rejectionReason").ShouldBe("UnknownPerson");
        preview.GetProperty("canApply").GetBoolean().ShouldBeFalse();
    }

    [Theory]
    [InlineData(WhatIfParseOutcome.LlmNotConfigured, "WhatIf.LlmNotConfigured")]
    [InlineData(WhatIfParseOutcome.LlmUnavailable, "WhatIf.LlmUnavailable")]
    [InlineData(WhatIfParseOutcome.InvalidModelResponse, "WhatIf.InvalidModelResponse")]
    public async Task A_parser_that_cannot_answer_returns_503_with_its_code_and_changes_nothing(WhatIfParseOutcome outcome, string code)
    {
        using PlanScenario plan = await StartAsync();
        _parser.ParseAsync(default!, TestContext.Current.CancellationToken).ReturnsForAnyArgs(new WhatIfParse(outcome, [], false));

        HttpResponseMessage response = await plan.PostAsync("parse", new { message = "Rahul is away" });

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await ReadAsync(response)).RequiredString("code").ShouldBe(code);
        (await plan.VersionNumbersAsync()).ShouldBe([1]);
    }

    [Fact]
    public async Task A_message_that_is_blank_returns_400()
    {
        using PlanScenario plan = await StartAsync();

        HttpResponseMessage response = await plan.PostAsync("parse", new { message = "   " });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).GetProperty("errors").GetProperty("message").GetArrayLength().ShouldBeGreaterThan(0);
    }

    [Theory]
    [InlineData("check")]
    [InlineData("apply")]
    public async Task A_leave_of_an_absurd_length_returns_400_not_500_and_makes_no_version(string action)
    {
        using PlanScenario plan = await StartAsync();

        HttpResponseMessage response = await plan.PostAsync(
            action, new { changes = new[] { new { kind = "leave", memberId = plan.RahulId, leaveWeeks = 1e27m } } });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await plan.VersionNumbersAsync()).ShouldBe([1]);
    }

    [Fact]
    public async Task Applying_on_a_version_that_is_not_the_latest_returns_409()
    {
        using PlanScenario plan = await StartAsync();
        string firstVersionId = plan.VersionId;
        (await plan.PostAsync("apply", new { changes = new[] { PinRequest("T1", plan.PriyaId) } })).StatusCode.ShouldBe(HttpStatusCode.Created);

        HttpResponseMessage response = await plan.PostAsync("apply", new { changes = new[] { PinRequest("T1", plan.RahulId) } }, firstVersionId);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync(response)).RequiredString("code").ShouldBe("WhatIf.PreviewStale");
        (await plan.VersionNumbersAsync()).ShouldBe([2, 1]);
    }

    private static object PinRequest(string taskId, Guid memberId) => new
    {
        kind = "pin",
        memberId,
        taskId,
    };

    private static ParsedWhatIfChange Leave(string person, decimal weeks) =>
        new("leave", person, weeks, null, null, null, null, null);

    private static ParsedWhatIfChange Remove(string person) =>
        new("removePerson", person, null, null, null, null, null, null);

    private static object[] AnswerFirst(JsonElement preview, Guid memberId) => AnswerAt(preview, 0, memberId);

    private static object[] AnswerSecond(JsonElement preview, Guid memberId) => AnswerAt(preview, 1, memberId);

    // The client sends every request back as it received it, with the chosen person set on the answered one.
    private static object[] AnswerAt(JsonElement preview, int index, Guid memberId) =>
        [.. RequestsOf(preview).Select((request, position) => position == index ? WithMember(request, memberId) : (object)request)];

    private static Dictionary<string, JsonElement> WithMember(JsonElement request, Guid memberId)
    {
        Dictionary<string, JsonElement> fields = request.EnumerateObject().ToDictionary(field => field.Name, field => field.Value);
        fields["memberId"] = JsonSerializer.SerializeToElement(memberId);
        return fields;
    }

    private static JsonElement[] RequestsOf(JsonElement preview) =>
        [.. preview.GetProperty("changes").EnumerateArray().Select(change => change.GetProperty("request"))];

    private static JsonElement TaskOf(JsonElement version, string taskId) =>
        version.GetProperty("tasks").EnumerateArray().Single(task => task.RequiredString("taskId") == taskId);

    private static decimal AvailableHoursOf(JsonElement version, Guid memberId) =>
        version.GetProperty("members").EnumerateArray()
            .Single(member => member.GetProperty("memberId").GetGuid() == memberId)
            .GetProperty("availableHours").GetDecimal();

    private void ParserReads(params ParsedWhatIfChange[] changes) =>
        _parser.ParseAsync(default!, TestContext.Current.CancellationToken).ReturnsForAnyArgs(new WhatIfParse(WhatIfParseOutcome.Completed, changes, false));

    private async Task<int> TeamCountAsync()
    {
        using HttpClient client = factory.CreateClient();
        return (await client.GetFromJsonAsync<JsonElement>(Route(MembersRoute), Cancellation)).GetArrayLength();
    }

    private async Task AddTeamMemberAsync(string name)
    {
        using HttpClient client = factory.CreateClient();
        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route(MembersRoute), new { name, weeklyCapacityHours = 40m, skills = new[] { new { name = "C#", proficiency = 3 } } }, Cancellation);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    private async Task<bool> TeamHasAsync(string name)
    {
        using HttpClient client = factory.CreateClient();
        JsonElement members = await client.GetFromJsonAsync<JsonElement>(Route(MembersRoute), Cancellation);
        return members.EnumerateArray().Any(member => member.RequiredString("name") == name);
    }

    private async Task<Guid> TeamMemberIdAsync(string name)
    {
        using HttpClient client = factory.CreateClient();
        JsonElement members = await client.GetFromJsonAsync<JsonElement>(Route(MembersRoute), Cancellation);
        return members.EnumerateArray().Single(member => member.RequiredString("name") == name).GetProperty("id").GetGuid();
    }

    private async Task<PlanScenario> StartAsync(bool secondRahul = false)
    {
        Guid rahul = await TeamMemberIdAsync(RahulName);
        Guid priya = await TeamMemberIdAsync(PriyaName);
        Guid? other = null;
        if (secondRahul)
        {
            if (!await TeamHasAsync(OtherRahulName))
            {
                await AddTeamMemberAsync(OtherRahulName);
            }

            other = await TeamMemberIdAsync(OtherRahulName);
        }

        WebApplicationFactory<Program> host = factory.HostWith(
            new GatedPlanningWorkflow(Proposal(rahul, priya, other)),
            services =>
            {
                services.RemoveAll<IWhatIfParser>();
                services.AddSingleton(_parser);
            });
        HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, $"What-if {Guid.NewGuid():N}");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");
        return new PlanScenario(host, client, projectId, versionId, rahul, priya);
    }

    private static PlanProposal Proposal(Guid rahulId, Guid priyaId, Guid? otherRahulId)
    {
        var rahul = new MemberId(rahulId);
        var priya = new MemberId(priyaId);
        return GatedPlanningWorkflow.Proposal with
        {
            Tasks =
            [
                new PlanTask("T1", "S1.1", "Build invoices", "Backend", "C#", "C#", 3, 20m, []),
                new PlanTask("T2", "S1.1", "Build reports", "Backend", ".NET", ".NET", 3, 20m, []),
                new PlanTask("T3", "S1.1", "Build dashboard", "Frontend", "Angular", "ANGULAR", 4, 10m, []),
                new PlanTask("T4", "S1.1", "Migrate legacy data", "Backend", "C#", "C#", 3, 300m, []),
            ],
            Allocation = new AllocationResult(
                [new Assignment("T1", rahul, 20m), new Assignment("T2", priya, 20m)],
                [new UnassignedTask("T3", UnassignedReason.NoQualifiedMember), new UnassignedTask("T4", UnassignedReason.InsufficientCapacity)],
                [new MemberLoad(rahul, 288m, 20m), new MemberLoad(priya, 288m, 20m)],
                [new StoryOwner("S1.1", rahul, 20m)]),
            Pool = new PoolAvailability(
                [
                    new MemberAvailability(rahul, [new SkillLevel("C#", 5), new SkillLevel("ANGULAR", 3)], 40m, 0m),
                    new MemberAvailability(priya, [new SkillLevel("C#", 4), new SkillLevel(".NET", 4)], 40m, 0m),
                    ..(otherRahulId is { } other ? [new MemberAvailability(new MemberId(other), [new SkillLevel("C#", 3)], 40m, 0m)] : Array.Empty<MemberAvailability>()),
                ],
                []),
        };
    }

    /// <summary>A planned project on its own host, with the routes the tests call.</summary>
    private sealed class PlanScenario(
        WebApplicationFactory<Program> host, HttpClient client, string projectId, string versionId, Guid rahulId, Guid priyaId) : IDisposable
    {
        public string VersionId { get; } = versionId;

        public Guid RahulId { get; } = rahulId;

        public Guid PriyaId { get; } = priyaId;

        public Task<HttpResponseMessage> PostAsync(string action, object body, string? versionId = null) =>
            client.PostAsJsonAsync(
                Route($"{VersionsRoute(projectId)}/{versionId ?? VersionId}/what-if/{action}"), body, Cancellation);

        public Task<JsonElement> LatestAsync() => PlanApiCalls.LatestAsync(client, projectId);

        public async Task<IReadOnlyList<JsonElement>> VersionsAsync()
        {
            JsonElement list = await ReadAsync(await client.GetAsync(Route(VersionsRoute(projectId)), Cancellation));
            return [.. list.GetProperty("versions").EnumerateArray()];
        }

        public async Task<int[]> VersionNumbersAsync() =>
            [.. (await VersionsAsync()).Select(version => version.GetProperty("number").GetInt32())];

        public void Dispose()
        {
            client.Dispose();
            host.Dispose();
        }
    }
}
