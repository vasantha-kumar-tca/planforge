using PlanForge.Agents.Abstractions.ExternalTools;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Abstractions.Risk;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Helpers.Plans;
using PlanForge.Application.Models.Planning;
using PlanForge.Application.Models.Plans;
using PlanForge.Application.Tests.TestData;
using MemberId = PlanForge.Agents.Abstractions.Matching.MemberId;

namespace PlanForge.Application.Tests.Helpers.Plans;

public sealed class PlanRisksBuilderTests
{
    private static readonly MemberId _asha = new(PlanVersionBuilder.MemberId);
    private static readonly MemberId _bo = new(PlanVersionBuilder.OtherMemberId);
    private static readonly Guid _versionId = Guid.NewGuid();
    private static readonly Dictionary<Guid, string> _names = new() { [PlanVersionBuilder.MemberId] = "Asha", [PlanVersionBuilder.OtherMemberId] = "Bo" };

    private readonly PlanContent _content = PlanVersionBuilder.First().Content;

    [Fact]
    public void A_version_with_findings_and_no_review_is_not_requested_and_shows_no_explanations()
    {
        RiskFindings findings = new([], [new OverloadFinding("R1", _asha, 244m, 256m)], [], []);

        PlanRisksResponse response = Build(findings, review: null);

        response.ReviewStatus.ShouldBe("NotRequested");
        response.Summary.ShouldBe(new RiskSummaryResponse(0, 1, 0, 0));
        OverloadedRiskResponse overloaded = response.Overloaded.ShouldHaveSingleItem();
        overloaded.MemberName.ShouldBe("Asha");
        overloaded.UtilisationPercent.ShouldBe(95.3m);
        overloaded.Narrative.ShouldBeNull();
    }

    [Fact]
    public void The_verified_references_of_a_narrative_reach_its_finding()
    {
        RiskFindings findings = new([], [new OverloadFinding("R1", _asha, 244m, 256m)], [], []);
        ExternalReference reference = new("MicrosoftLearn", "Capacity planning", new Uri("https://learn.microsoft.com/azure/capacity"));
        RiskReview review = new([new RiskNarrative("R1", "Asha is nearly full.", null, null) { ExternalReferences = [reference] }]);

        OverloadedRiskResponse risk = Build(findings, review).Overloaded.ShouldHaveSingleItem();

        risk.References.ShouldBe([new ExternalReferenceResponse("MicrosoftLearn", "Microsoft Learn", "Capacity planning", "https://learn.microsoft.com/azure/capacity")]);
    }

    [Fact]
    public void The_usage_of_the_review_is_mapped_with_display_names_and_a_page_cited_twice_is_listed_once()
    {
        RiskFindings findings = new([], [new OverloadFinding("R1", _asha, 244m, 256m), new OverloadFinding("R2", _bo, 250m, 256m)], [], []);
        ExternalReference reference = new("MicrosoftLearn", "Capacity planning", new Uri("https://learn.microsoft.com/azure/capacity"));
        RiskReview review = new(
        [
            new RiskNarrative("R1", "Asha is nearly full.", null, null) { ExternalReferences = [reference] },
            new RiskNarrative("R2", "Bo is nearly full.", null, null) { ExternalReferences = [reference] },
        ])
        {
            ExternalTools = new ExternalToolUsage("GapRiskReviewer", [new ExternalSourceUsage("MicrosoftLearn", 3, 1, 0, false)]),
        };

        PlanRisksResponse response = Build(findings, review);

        ExternalToolUsageResponse usage = response.ExternalTools.ShouldNotBeNull();
        usage.AgentName.ShouldBe("GapRiskReviewer");
        usage.AgentDisplayName.ShouldBe("Gap & Risk Reviewer");
        usage.Sources.ShouldBe([new ExternalSourceUsageResponse("MicrosoftLearn", "Microsoft Learn", 3, 1, 0, false)]);
        response.CitedPages.ShouldBe([new ExternalReferenceResponse("MicrosoftLearn", "Microsoft Learn", "Capacity planning", "https://learn.microsoft.com/azure/capacity")]);
    }

    [Fact]
    public void A_review_stored_without_usage_has_none_and_lists_no_pages()
    {
        RiskFindings findings = new([], [new OverloadFinding("R1", _asha, 244m, 256m)], [], []);

        PlanRisksResponse response = Build(findings, new RiskReview([new RiskNarrative("R1", "Asha is nearly full.", null, null)]));

        response.ExternalTools.ShouldBeNull();
        response.CitedPages.ShouldBeEmpty();
    }

    [Fact]
    public void A_finding_without_a_narrative_has_no_references()
    {
        RiskFindings findings = new([], [new OverloadFinding("R1", _asha, 244m, 256m)], [], []);

        Build(findings, review: null).Overloaded.ShouldHaveSingleItem().References.ShouldBeEmpty();
    }

    [Fact]
    public void A_version_without_findings_is_ready_even_without_a_review()
    {
        Build(new RiskFindings([], [], [], []), review: null).ReviewStatus.ShouldBe("Ready");
    }

    [Fact]
    public void A_member_removed_since_the_plan_was_made_has_no_name_and_no_percentage_without_available_hours()
    {
        RiskFindings findings = new([], [new OverloadFinding("R1", new MemberId(Guid.NewGuid()), 5m, 0m)], [], []);

        OverloadedRiskResponse overloaded = Build(findings, review: null).Overloaded.ShouldHaveSingleItem();

        overloaded.MemberName.ShouldBeNull();
        overloaded.UtilisationPercent.ShouldBeNull();
    }

    [Fact]
    public void An_upskill_names_the_candidate_with_their_level_and_free_hours()
    {
        RiskFindings findings = new(
            [new UnassignableTaskFinding("R1", "T2", UnassignedReason.NoQualifiedMember, [new UpskillCandidate(_bo, 2, 30m)])], [], [], []);
        RiskReview review = new([new RiskNarrative("R1", "Grow Bo.", RecommendationKind.Upskill, _bo)]);

        UnassignableRiskResponse risk = Build(findings, review).Unassignable.ShouldHaveSingleItem();

        risk.Recommendation.ShouldBe("Upskill");
        risk.NearestMember.ShouldBe(new NearestMemberResponse(_bo.Value, "Bo", 2, 30m));
        risk.TaskTitle.ShouldBe("Task T2");
        risk.UnassignedReason.ShouldBe("NoQualifiedMember");
    }

    [Fact]
    public void A_hire_names_nobody()
    {
        RiskFindings findings = new(
            [new UnassignableTaskFinding("R1", "T2", UnassignedReason.NoQualifiedMember, [new UpskillCandidate(_bo, 2, 30m)])], [], [], []);
        RiskReview review = new([new RiskNarrative("R1", "Hire.", RecommendationKind.Hire, null)]);

        UnassignableRiskResponse risk = Build(findings, review).Unassignable.ShouldHaveSingleItem();

        risk.Recommendation.ShouldBe("Hire");
        risk.NearestMember.ShouldBeNull();
    }

    [Fact]
    public void A_finding_without_a_narrative_has_no_recommendation()
    {
        RiskFindings findings = new([new UnassignableTaskFinding("R1", "T2", UnassignedReason.PinnedMemberNotQualified, [])], [], [], []);

        UnassignableRiskResponse risk = Build(findings, new RiskReview([])).Unassignable.ShouldHaveSingleItem();

        risk.Recommendation.ShouldBeNull();
        risk.Narrative.ShouldBeNull();
    }

    [Fact]
    public void A_bus_factor_lists_its_tasks_with_titles_and_takes_the_skill_name_from_the_first()
    {
        RiskFindings findings = new([], [], [new BusFactorFinding("R1", "c#", _asha, ["T1", "T3"])], []);

        BusFactorRiskResponse risk = Build(findings, review: null).BusFactor.ShouldHaveSingleItem();

        risk.SkillName.ShouldBe("C#");
        risk.MemberName.ShouldBe("Asha");
        risk.Tasks.ShouldBe([new RiskTaskResponse("T1", "Task T1"), new RiskTaskResponse("T3", "Task T3")]);
    }

    [Fact]
    public void A_bottleneck_lists_its_dependants_cause_and_holders()
    {
        RiskFindings findings = new([], [], [], [new BottleneckFinding("R1", "T1", ["T2", "T3"], BottleneckCause.SingleQualifiedMember, [_asha])]);

        BottleneckRiskResponse risk = Build(findings, review: null).Bottlenecks.ShouldHaveSingleItem();

        risk.DependantCount.ShouldBe(2);
        risk.DependantTaskIds.ShouldBe(["T2", "T3"]);
        risk.Cause.ShouldBe("SingleQualifiedMember");
        risk.Members.ShouldHaveSingleItem().ShouldBe(new RiskMemberResponse(_asha.Value, "Asha"));
    }

    [Fact]
    public void A_recommendation_stored_for_a_finding_that_is_now_another_kind_is_dropped_with_its_text()
    {
        RiskFindings findings = new([], [new OverloadFinding("R1", _asha, 244m, 256m)], [], []);
        RiskReview review = new([new RiskNarrative("R1", "Hire for the gap.", RecommendationKind.Hire, null)]);

        PlanRisksResponse response = Build(findings, review);

        response.Overloaded.ShouldHaveSingleItem().Narrative.ShouldBeNull();
    }

    [Fact]
    public void A_text_stored_without_a_recommendation_for_an_unassignable_task_that_needs_one_is_dropped()
    {
        RiskFindings findings = new(
            [new UnassignableTaskFinding("R1", "T2", UnassignedReason.NoQualifiedMember, [])], [], [], []);
        RiskReview review = new([new RiskNarrative("R1", "Asha is nearly full.", null, null)]);

        UnassignableRiskResponse risk = Build(findings, review).Unassignable.ShouldHaveSingleItem();

        risk.Narrative.ShouldBeNull();
        risk.Recommendation.ShouldBeNull();
    }

    [Fact]
    public void An_upskill_naming_someone_who_is_not_a_candidate_of_the_finding_is_dropped()
    {
        RiskFindings findings = new(
            [new UnassignableTaskFinding("R1", "T2", UnassignedReason.NoQualifiedMember, [new UpskillCandidate(_bo, 2, 30m)])], [], [], []);
        RiskReview review = new([new RiskNarrative("R1", "Grow Asha.", RecommendationKind.Upskill, _asha)]);

        UnassignableRiskResponse risk = Build(findings, review).Unassignable.ShouldHaveSingleItem();

        risk.Narrative.ShouldBeNull();
        risk.Recommendation.ShouldBeNull();
        risk.NearestMember.ShouldBeNull();
    }

    [Fact]
    public void A_recommendation_stored_for_a_task_that_is_now_unassigned_because_of_a_pin_is_dropped()
    {
        RiskFindings findings = new([new UnassignableTaskFinding("R1", "T2", UnassignedReason.PinnedMemberOverCapacity, [])], [], [], []);
        RiskReview review = new([new RiskNarrative("R1", "Hire.", RecommendationKind.Hire, null)]);

        Build(findings, review).Unassignable.ShouldHaveSingleItem().Recommendation.ShouldBeNull();
    }

    [Fact]
    public void A_text_without_a_recommendation_for_a_pin_caused_task_is_kept()
    {
        RiskFindings findings = new([new UnassignableTaskFinding("R1", "T2", UnassignedReason.PinnedMemberNotQualified, [])], [], [], []);
        RiskReview review = new([new RiskNarrative("R1", "The pin cannot do it.", null, null)]);

        Build(findings, review).Unassignable.ShouldHaveSingleItem().Narrative.ShouldBe("The pin cannot do it.");
    }

    private PlanRisksResponse Build(RiskFindings findings, RiskReview? review) =>
        PlanRisksBuilder.Build(_versionId, _content, PlanRiskFinderBuilder.Policy, findings, review, _names);
}
