using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Abstractions.Risk;
using ReqMapper.Agents.Abstractions.Streaming;
using ReqMapper.Api.IntegrationTests.Planning;
using static ReqMapper.Api.IntegrationTests.Plans.PlanApiCalls;
using static ReqMapper.Api.IntegrationTests.Projects.ProjectApiCalls;

namespace ReqMapper.Api.IntegrationTests.Plans;

/// <summary>
/// The gaps and risks of a plan version: findings come from the real analyzer on every read, the explanations from the
/// risk reviewer, which is replaced by a substitute that answers for every finding it is given.
/// </summary>
public sealed class PlanRisksEndpointsTests(ReqMapperApiFactory factory) : IClassFixture<ReqMapperApiFactory>
{
    private readonly Guid _memberId = Guid.NewGuid();

    [Fact]
    public async Task A_plan_run_reviews_its_risks_so_the_first_version_already_has_explanations()
    {
        using WebApplicationFactory<Program> host = HostWithReviewer(new GatedPlanningWorkflow(), HireForEveryUnassignedTask());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Reviewed during the run");

        JsonElement risks = (await LatestAsync(client, projectId)).GetProperty("risks");

        risks.GetProperty("reviewStatus").GetString().ShouldBe("Ready");
        risks.GetProperty("policy").GetProperty("overloadThresholdPercent").GetDecimal().ShouldBe(95m);
        risks.GetProperty("policy").GetProperty("bottleneckMinimumDependants").GetInt32().ShouldBe(3);
        risks.GetProperty("summary").GetProperty("unassignableCount").GetInt32().ShouldBe(1);
        JsonElement unassignable = risks.GetProperty("unassignable").EnumerateArray().ShouldHaveSingleItem();
        unassignable.GetProperty("taskId").GetString().ShouldBe("T1");
        unassignable.GetProperty("recommendation").GetString().ShouldBe("Hire");
        unassignable.GetProperty("nearestMember").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task Asking_for_the_review_of_a_version_that_has_none_returns_200_and_stores_it()
    {
        IRiskReviewer reviewer = Substitute.For<IRiskReviewer>();
        reviewer.ReviewAsync(Arg.Any<RiskReviewRequest>(), Arg.Any<IAgentTextSink?>(), Arg.Any<IExternalToolCallSink?>(), Arg.Any<CancellationToken>()).Returns(new RiskReviewResult(RiskReviewOutcome.LlmUnavailable, null));
        using WebApplicationFactory<Program> host = HostWithReviewer(new GatedPlanningWorkflow(), reviewer);
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Reviewed on demand");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");
        (await LatestAsync(client, projectId)).GetProperty("risks").GetProperty("reviewStatus").GetString().ShouldBe("NotRequested");
        reviewer.ReviewAsync(Arg.Any<RiskReviewRequest>(), Arg.Any<IAgentTextSink?>(), Arg.Any<IExternalToolCallSink?>(), Arg.Any<CancellationToken>()).Returns(call => Task.FromResult(HireFor(call.Arg<RiskReviewRequest>())));

        HttpResponseMessage response = await ReviewAsync(client, projectId, versionId);
        JsonElement risks = await ReadAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        risks.GetProperty("reviewStatus").GetString().ShouldBe("Ready");
        risks.GetProperty("unassignable")[0].GetProperty("recommendation").GetString().ShouldBe("Hire");
        (await LatestAsync(client, projectId)).GetProperty("risks").GetProperty("reviewStatus").GetString().ShouldBe("Ready");
    }

    [Theory]
    [InlineData(RiskReviewOutcome.LlmNotConfigured, "Plans.RiskReviewLlmNotConfigured")]
    [InlineData(RiskReviewOutcome.LlmUnavailable, "Plans.RiskReviewLlmUnavailable")]
    [InlineData(RiskReviewOutcome.InvalidModelResponse, "Plans.RiskReviewInvalid")]
    public async Task A_reviewer_that_cannot_answer_returns_503_with_a_code_and_the_plan_still_loads(RiskReviewOutcome outcome, string code)
    {
        IRiskReviewer reviewer = Substitute.For<IRiskReviewer>();
        reviewer.ReviewAsync(Arg.Any<RiskReviewRequest>(), Arg.Any<IAgentTextSink?>(), Arg.Any<IExternalToolCallSink?>(), Arg.Any<CancellationToken>()).Returns(new RiskReviewResult(outcome, null));
        using WebApplicationFactory<Program> host = HostWithReviewer(new GatedPlanningWorkflow(), reviewer);
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, $"Unavailable {outcome}");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");

        HttpResponseMessage response = await ReviewAsync(client, projectId, versionId);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await ReadAsync(response)).RequiredString("code").ShouldBe(code);
        (await LatestAsync(client, projectId)).GetProperty("risks").GetProperty("reviewStatus").GetString().ShouldBe("NotRequested");
    }

    [Fact]
    public async Task Asking_for_the_review_of_an_unknown_version_returns_404()
    {
        using WebApplicationFactory<Program> host = HostWithReviewer(new GatedPlanningWorkflow(), HireForEveryUnassignedTask());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Unknown version");

        HttpResponseMessage response = await ReviewAsync(client, projectId, Guid.NewGuid().ToString());

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_plan_without_findings_is_ready_and_the_model_is_never_asked()
    {
        IRiskReviewer reviewer = HireForEveryUnassignedTask();
        using WebApplicationFactory<Program> host = HostWithReviewer(new GatedPlanningWorkflow(WithTwoQualifiedMembers()), reviewer);
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "No findings");

        JsonElement risks = (await LatestAsync(client, projectId)).GetProperty("risks");

        risks.GetProperty("reviewStatus").GetString().ShouldBe("Ready");
        risks.GetProperty("unassignable").GetArrayLength().ShouldBe(0);
        risks.GetProperty("overloaded").GetArrayLength().ShouldBe(0);
        await reviewer.DidNotReceive().ReviewAsync(Arg.Any<RiskReviewRequest>(), Arg.Any<IAgentTextSink?>(), Arg.Any<IExternalToolCallSink?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_estimate_edit_that_fills_a_persons_year_lists_them_as_overloaded_in_the_new_version_without_a_new_run()
    {
        using WebApplicationFactory<Program> host = HostWithReviewer(
            new GatedPlanningWorkflow(GatedPlanningWorkflow.ProposalWith(_memberId)), HireForEveryUnassignedTask());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Overload by estimate");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route($"{VersionsRoute(projectId)}/{versionId}/estimate-changes"), new { taskId = "T1", estimatedHours = 280m }, Cancellation);
        JsonElement second = await ReadAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        JsonElement overloaded = second.GetProperty("risks").GetProperty("overloaded").EnumerateArray().ShouldHaveSingleItem();
        overloaded.GetProperty("memberId").GetGuid().ShouldBe(_memberId);
        overloaded.GetProperty("assignedHours").GetDecimal().ShouldBe(280m);
        overloaded.GetProperty("utilisationPercent").GetDecimal().ShouldBeGreaterThanOrEqualTo(95m);
    }

    // Two people hold C#, so neither is a bus factor, and nobody is near their limit.
    private PlanProposal WithTwoQualifiedMembers()
    {
        PlanProposal proposal = GatedPlanningWorkflow.ProposalWith(_memberId);
        var colleague = new MemberAvailability(new MemberId(Guid.NewGuid()), [new SkillLevel("C#", 5)], 40m, 0m);
        return proposal with { Pool = proposal.Pool with { Members = [.. proposal.Pool.Members, colleague] } };
    }

    private WebApplicationFactory<Program> HostWithReviewer(GatedPlanningWorkflow workflow, IRiskReviewer reviewer) =>
        factory.HostWith(workflow, services =>
        {
            services.RemoveAll<IRiskReviewer>();
            services.AddSingleton(reviewer);
        });

    private static IRiskReviewer HireForEveryUnassignedTask()
    {
        IRiskReviewer reviewer = Substitute.For<IRiskReviewer>();
        reviewer.ReviewAsync(Arg.Any<RiskReviewRequest>(), Arg.Any<IAgentTextSink?>(), Arg.Any<IExternalToolCallSink?>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(HireFor(call.Arg<RiskReviewRequest>())));
        return reviewer;
    }

    private static RiskReviewResult HireFor(RiskReviewRequest request) =>
        new(
            RiskReviewOutcome.Completed,
            new RiskReview([.. request.Findings.Unassignable.Select(
                finding => new RiskNarrative(finding.FindingId, "Nobody holds the skill.", RecommendationKind.Hire, null))]));

    private static Task<HttpResponseMessage> ReviewAsync(HttpClient client, string projectId, string versionId) =>
        client.PostAsync(Route($"{VersionsRoute(projectId)}/{versionId}/risk-review"), content: null, Cancellation);
}
