using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Agents.SolutionArchitect;
using PlanForge.Agents.Blueprint;
using PlanForge.Agents.ExternalTools;
using PlanForge.Agents.Tests.TestData;
using PlanForge.Agents.Tests.TestDoubles;

namespace PlanForge.Agents.Tests.Blueprint;

public sealed class BlueprintVerifierTests
{
    private static readonly PoolSkillIndex _pool = new(
        PoolBuilder.DemoTeam.Snapshot, [PoolBuilder.DemoTeam.DotNetFamily], new UpperCaseSkillNameNormaliser());

    private const int MaxReferences = 3;

    private static ProposedChoice MandatedHosting => Choice("Hosting", "Azure App Service", "Azure", "T1", 1);

    private static ProposedChoice Choice(string layer, string technology, string skill, string? reference = null, params int[] evidence) =>
        new(layer, technology, skill, reference, "Because.", evidence, [], "Other", "");

    private static BlueprintProposal Proposal(params ProposedChoice[] choices) => new(choices, [], [], [], []);

    private static BlueprintVerification Verify(BlueprintProposal proposal, RequirementsDigest? digest = null) =>
        BlueprintVerifier.Verify(proposal, digest ?? DigestBuilder.Sample, _pool, MaxReferences);

    [Fact]
    public void A_choice_that_points_at_a_mandated_technology_is_mandated_with_its_quote_from_the_digest()
    {
        TechChoice choice = Verify(Proposal(MandatedHosting)).Blueprint.ShouldNotBeNull().Choices.ShouldHaveSingleItem();

        choice.Origin.ShouldBe(OriginTag.Mandated);
        choice.PoolHolderCount.ShouldBe(1);
        choice.Evidence.ShouldHaveSingleItem().Quote.ShouldBe(DigestBuilder.MandatedQuote);
    }

    [Fact]
    public void A_choice_keeps_no_more_cited_pages_than_the_configured_limit()
    {
        Uri[] pages = [new("https://learn.microsoft.com/a"), new("https://learn.microsoft.com/b")];
        ProposedChoice choice = MandatedHosting with { ExternalReferences = [.. pages.Select(page => new ProposedExternalReference(page.AbsoluteUri, "Page"))] };
        ExternalToolCallRecord call = new("MicrosoftLearn", "docs_search", ExternalCallOutcome.Succeeded, pages);

        BlueprintVerification result = BlueprintVerifier.Verify(Proposal(choice), DigestBuilder.Sample, _pool, maxReferencesPerChoice: 1, [call]);

        result.Blueprint.ShouldNotBeNull().Choices.ShouldHaveSingleItem().ExternalReferences.ShouldHaveSingleItem().Url.ShouldBe(pages[0]);
    }

    [Fact]
    public void A_choice_that_points_at_a_preferred_technology_is_preferred_and_a_gap_when_nobody_holds_it()
    {
        BlueprintProposal proposal = Proposal(MandatedHosting, Choice("Frontend", "React", "React", "T2"));

        TechChoice react = Verify(proposal).Blueprint.ShouldNotBeNull().Choices[1];

        react.Origin.ShouldBe(OriginTag.Preferred);
        react.PotentialGap.ShouldBeTrue();
        react.PoolHolderCount.ShouldBe(0);
        react.Evidence.ShouldHaveSingleItem().Id.Value.ShouldBe(2);
    }

    [Fact]
    public void An_open_choice_the_pool_can_build_is_pool_aligned_and_no_gap()
    {
        BlueprintProposal proposal = Proposal(MandatedHosting, Choice("Backend", "ASP.NET Core", "ASP.NET Core"));

        TechChoice backend = Verify(proposal).Blueprint.ShouldNotBeNull().Choices[1];

        backend.Origin.ShouldBe(OriginTag.PoolAligned);
        backend.PotentialGap.ShouldBeFalse();
        backend.PoolHolderCount.ShouldBe(3);
        backend.SkillKey.ShouldBe("ASP.NET CORE");
    }

    [Fact]
    public void An_open_choice_nobody_can_build_is_recommended_and_a_potential_gap()
    {
        BlueprintProposal proposal = Proposal(MandatedHosting, Choice("Messaging", "Kafka", "Kafka"));

        TechChoice messaging = Verify(proposal).Blueprint.ShouldNotBeNull().Choices[1];

        messaging.Origin.ShouldBe(OriginTag.Recommended);
        messaging.PotentialGap.ShouldBeTrue();
        messaging.PoolHolderCount.ShouldBe(0);
    }

    [Fact]
    public void Citing_a_mandated_passage_without_the_reference_does_not_make_a_choice_mandated()
    {
        BlueprintProposal proposal = Proposal(MandatedHosting, Choice("Frontend", "Vue", "Vue", reference: null, 1));

        Verify(proposal).Blueprint.ShouldNotBeNull().Choices[1].Origin.ShouldBe(OriginTag.Recommended);
    }

    [Fact]
    public void A_cited_passage_that_is_not_in_the_digest_rejects_the_proposal()
    {
        BlueprintProposal proposal = Proposal(MandatedHosting, Choice("Backend", "ASP.NET Core", "ASP.NET Core", null, 99));

        BlueprintVerification result = Verify(proposal);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldHaveSingleItem().ShouldContain("99");
    }

    [Fact]
    public void A_technology_reference_that_does_not_exist_rejects_the_proposal()
    {
        BlueprintProposal proposal = Proposal(MandatedHosting, Choice("Backend", "Go", "Go", "T7"));

        Verify(proposal).Errors.ShouldHaveSingleItem().ShouldContain("T7");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void An_empty_skill_name_rejects_the_proposal(string skill)
    {
        Verify(Proposal(MandatedHosting, Choice("Backend", "Go", skill))).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void A_skill_name_of_one_hundred_characters_is_accepted_and_one_more_is_rejected()
    {
        Verify(Proposal(MandatedHosting, Choice("Backend", "Go", new string('a', 100)))).IsValid.ShouldBeTrue();
        Verify(Proposal(MandatedHosting, Choice("Backend", "Go", new string('a', 101)))).IsValid.ShouldBeFalse();
    }

    [Theory]
    [InlineData("C# / ASP.NET Core")]
    [InlineData("C#, ASP.NET Core")]
    [InlineData("C# & ASP.NET Core")]
    [InlineData("C# + ASP.NET Core")]
    [InlineData("C# and ASP.NET Core")]
    public void A_skill_name_that_joins_two_pool_skills_is_rejected(string skill)
    {
        BlueprintVerification result = Verify(
            Proposal(MandatedHosting, Choice("Backend", "C# and ASP.NET Core Web API", skill)));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(error =>
            error.Contains("joins the pool skills", StringComparison.Ordinal)
            && error.Contains("'C#'", StringComparison.Ordinal)
            && error.Contains("'ASP.NET Core'", StringComparison.Ordinal));
    }

    [Fact]
    public void A_skill_name_with_a_separator_that_does_not_join_pool_skills_is_accepted()
    {
        BlueprintProposal proposal = Proposal(
            MandatedHosting,
            Choice("Identity", "OAuth 2.0 / OpenID Connect", "OAuth 2.0 / OpenID Connect"));

        TechChoice identity = Verify(proposal).Blueprint.ShouldNotBeNull().Choices[1];

        identity.SkillName.ShouldBe("OAuth 2.0 / OpenID Connect");
        identity.PotentialGap.ShouldBeTrue();
    }

    [Fact]
    public void A_single_pool_skill_is_still_accepted_when_a_confirmed_group_covers_it()
    {
        BlueprintProposal proposal = Proposal(MandatedHosting, Choice("Backend", "C#", "C#"));

        TechChoice backend = Verify(proposal).Blueprint.ShouldNotBeNull().Choices[1];

        backend.PoolHolderCount.ShouldBe(3);
    }

    [Fact]
    public void An_empty_layer_rejects_the_proposal()
    {
        Verify(Proposal(MandatedHosting, Choice("  ", "Go", "Go"))).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void A_repeated_layer_rejects_the_proposal_whatever_its_case()
    {
        Verify(Proposal(MandatedHosting, Choice("hosting", "Go", "Go"))).Errors.ShouldHaveSingleItem().ShouldContain("repeats the layer");
    }

    [Fact]
    public void A_mandated_technology_with_no_choice_rejects_the_proposal()
    {
        BlueprintVerification result = Verify(Proposal(Choice("Backend", "ASP.NET Core", "ASP.NET Core")));

        result.Errors.ShouldHaveSingleItem().ShouldContain("T1");
    }

    [Fact]
    public void A_missing_choice_in_the_list_rejects_the_proposal_instead_of_failing()
    {
        BlueprintProposal proposal = Proposal([.. new ProposedChoice?[] { MandatedHosting, null }.Cast<ProposedChoice>()]);

        Verify(proposal).Errors.ShouldHaveSingleItem().ShouldContain("Choice 2 is missing");
    }

    [Fact]
    public void A_blueprint_with_no_choice_is_rejected()
    {
        Verify(Proposal(), DigestBuilder.WithQuote("nothing mandated")).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void Twelve_choices_are_accepted_and_thirteen_are_rejected()
    {
        RequirementsDigest open = DigestBuilder.WithQuote("open");
        ProposedChoice[] twelve = [.. Enumerable.Range(1, 12).Select(number => Choice($"Layer {number}", "Go", "Go"))];

        Verify(Proposal(twelve), open).IsValid.ShouldBeTrue();
        Verify(Proposal([.. twelve, Choice("Layer 13", "Go", "Go")]), open).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void Every_problem_is_listed_so_one_repair_round_can_fix_them_all()
    {
        BlueprintProposal proposal = Proposal(Choice("Hosting", "Go", "", "T9", 42));

        Verify(proposal).Errors.Count.ShouldBeGreaterThan(2);
    }

    [Theory]
    [InlineData("Database", ContainerKind.Database)]
    [InlineData(" webapp ", ContainerKind.WebApp)]
    [InlineData("Cache", ContainerKind.Cache)]
    [InlineData("identity", ContainerKind.Identity)]
    [InlineData("Spaceship", ContainerKind.Other)]
    [InlineData("99", ContainerKind.Other)]
    [InlineData("", ContainerKind.Other)]
    public void The_container_kind_is_parsed_and_an_unknown_one_becomes_other(string text, ContainerKind expected)
    {
        BlueprintProposal proposal = Proposal(MandatedHosting with { ContainerKind = text });

        Verify(proposal).Blueprint.ShouldNotBeNull().Choices.ShouldHaveSingleItem().Kind.ShouldBe(expected);
    }

    [Fact]
    public void A_responsibility_is_trimmed_and_one_over_one_hundred_and_twenty_characters_becomes_empty()
    {
        string atLimit = new('r', SystemContextVerifier.MaxDescriptionLength);
        BlueprintProposal proposal = Proposal(
            MandatedHosting with { Responsibility = $"  {atLimit} " },
            Choice("Backend", "Go", "Go") with { Responsibility = atLimit + "r" },
            Choice("Frontend", "Vue", "Vue") with { Responsibility = "   " });

        IReadOnlyList<TechChoice> choices = Verify(proposal).Blueprint.ShouldNotBeNull().Choices;

        choices[0].Responsibility.ShouldBe(atLimit);
        choices[1].Responsibility.ShouldBe("");
        choices[2].Responsibility.ShouldBe("");
    }

    [Fact]
    public void A_bad_person_or_arrow_never_rejects_the_proposal()
    {
        ProposedContextItem ghost = new("Ghost", "Not in any quote.", [99]);
        ProposedRelationship loose = new("Container", "Nowhere", "Container", "Hosting", "Uses");
        BlueprintProposal proposal = new([MandatedHosting], [ghost], [ghost], [loose], []);

        BlueprintVerification result = Verify(proposal);

        result.Errors.ShouldBeEmpty();
        SystemContext context = result.Blueprint.ShouldNotBeNull().Context.ShouldNotBeNull();
        context.People.ShouldBeEmpty();
        context.ExternalSystems.ShouldBeEmpty();
        context.Relationships.ShouldBeEmpty();
    }

    [Fact]
    public void A_flow_of_a_kept_person_is_attached_and_a_bad_flow_never_rejects_the_proposal()
    {
        RequirementsDigest digest = DigestBuilder.WithQuote("Customers place orders.");
        ProposedChoice frontend = Choice("Frontend", "Vue", "Vue");
        ProposedFlowStep ask = new("Person", "Customers", "Container", "Frontend", "Order", "Call");
        ProposedFlowStep answer = new("Container", "Frontend", "Person", "Customers", "Confirm", "Reply");
        ProposedFlow good = new("Customer orders", "Person", "Customers", [1], [ask, answer]);
        ProposedFlow ghost = new("Ghost journey", "Person", "Ghost", [99], [ask, answer]);
        BlueprintProposal proposal = new([frontend], [new ProposedContextItem("Customers", "Buys.", [1])], [], [], [ghost, good]);

        BlueprintVerification result = BlueprintVerifier.Verify(proposal, digest, _pool, MaxReferences);

        result.Errors.ShouldBeEmpty();
        SequenceFlow flow = result.Blueprint.ShouldNotBeNull().Context.ShouldNotBeNull().Flows.ShouldNotBeNull().ShouldHaveSingleItem();
        flow.Steps.Select(step => step.Number).ShouldBe([1, 2]);
    }

    [Fact]
    public void A_person_named_in_a_verified_quote_ends_up_in_the_blueprint_context()
    {
        ProposedContextItem owner = new("Azure App Service", "The host.", [1]);
        BlueprintProposal proposal = new([MandatedHosting], [], [owner], [], []);

        Verify(proposal).Blueprint.ShouldNotBeNull().Context.ShouldNotBeNull().ExternalSystems.ShouldHaveSingleItem().Name.ShouldBe("Azure App Service");
    }
}
