using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Agents.IntakeChecker;
using PlanForge.Agents.Tests.TestData;

namespace PlanForge.Agents.Tests.Agents.IntakeChecker;

public sealed class IntakeClarificationComposerTests
{
    private static IntakeDecision.Clarify Products(IntakeSample sample, params CheckedProduct[] products) =>
        IntakeClarificationComposer.DifferentProducts(products, sample);

    private static IntakeDecision.Clarify Conflicts(IntakeSample sample, params CheckedConflict[] conflicts) =>
        IntakeClarificationComposer.Conflicting(conflicts, sample);

    [Fact]
    public void Different_products_name_both_files_and_the_products()
    {
        IntakeSample sample = IntakeBuilder.Sample("TalentFlowAI.pdf", "Event Planning PRD.pdf");

        IntakeDecision.Clarify decision = Products(sample, new CheckedProduct("hiring platform", [1]), new CheckedProduct("event planning", [2]));

        decision.Reason.ShouldBe(ClarificationReason.DifferentProducts);
        decision.Summary.ShouldBe(
            "These documents describe different products: hiring platform in \"TalentFlowAI.pdf\"; event planning in \"Event Planning PRD.pdf\". One run plans one product.");
        decision.Questions.ShouldBe(["Which product should this project plan?", "Can the documents for the other products move to a project of their own?"]);
    }

    [Fact]
    public void A_blank_product_name_gives_the_file_names_alone()
    {
        IntakeDecision.Clarify decision = Products(IntakeBuilder.Sample("a.pdf", "b.pdf", "c.pdf"), new CheckedProduct(string.Empty, [1, 3]), new CheckedProduct("events", [2]));

        decision.Summary.ShouldContain("different products: \"a.pdf\", \"c.pdf\"; events in \"b.pdf\".");
    }

    [Fact]
    public void A_file_name_longer_than_sixty_characters_is_cut_with_an_ellipsis()
    {
        string name = new string('f', 100) + ".pdf";

        IntakeDecision.Clarify decision = Products(IntakeBuilder.Sample(name, "b.pdf"), new CheckedProduct("one", [1]), new CheckedProduct("two", [2]));

        decision.Summary.ShouldContain($"\"{new string('f', 59)}…\"");
        decision.Summary.ShouldNotContain(new string('f', 60));
    }

    [Fact]
    public void Twelve_documents_with_very_long_names_keep_the_summary_within_the_limit_and_count_the_rest()
    {
        IntakeSample sample = IntakeBuilder.Sample([.. Enumerable.Range(1, 12).Select(index => $"{new string('x', 255)}{index}.pdf")]);
        CheckedProduct[] products = [.. Enumerable.Range(1, 12).Select(index => new CheckedProduct($"product {index}", [index]))];

        IntakeDecision.Clarify decision = Products(sample, products);

        decision.Summary.Length.ShouldBeLessThanOrEqualTo(IntakeLimits.MaxSummaryCharacters);
        decision.Summary.ShouldContain("and ");
        decision.Summary.ShouldContain(" more documents");
        decision.Summary.ShouldEndWith(". One run plans one product.");
    }

    [Fact]
    public void One_product_with_many_long_file_names_still_fits_the_summary_limit()
    {
        IntakeSample sample = IntakeBuilder.Sample([.. Enumerable.Range(1, 12).Select(index => $"{new string('x', 255)}{index}.pdf")]);

        IntakeDecision.Clarify decision = Products(sample, new CheckedProduct("big", [.. Enumerable.Range(1, 6)]), new CheckedProduct("other", [.. Enumerable.Range(7, 6)]));

        decision.Summary.Length.ShouldBeLessThanOrEqualTo(IntakeLimits.MaxSummaryCharacters);
    }

    [Fact]
    public void A_conflict_names_the_topic_and_both_files_in_summary_and_question()
    {
        IntakeSample sample = IntakeBuilder.Sample("Frontend brief.pdf", "Tech standards.pdf");

        IntakeDecision.Clarify decision = Conflicts(sample, new CheckedConflict(IntakeConflictTopic.MandatedTechnology, "One mandates React, the other Angular.", [1, 2]));

        decision.Reason.ShouldBe(ClarificationReason.ConflictingDocuments);
        decision.Summary.ShouldBe("These documents contradict each other on mandated technology: \"Frontend brief.pdf\", \"Tech standards.pdf\".");
        decision.Questions[0].ShouldBe("Mandated technology: \"Frontend brief.pdf\" and \"Tech standards.pdf\" disagree. One mandates React, the other Angular. Which one is right?");
    }

    [Fact]
    public void One_conflict_is_topped_up_to_the_minimum_questions()
    {
        IntakeDecision.Clarify decision = Conflicts(IntakeBuilder.Sample("a.pdf", "b.pdf"), new CheckedConflict(IntakeConflictTopic.Budget, "x", [1, 2]));

        decision.Questions.Count.ShouldBe(IntakeLimits.MinQuestions);
        decision.Questions[1].ShouldBe("Is one of these documents out of date, and can it be removed?");
    }

    [Fact]
    public void Several_conflicts_give_one_question_each_and_list_each_topic_and_file_once()
    {
        IntakeSample sample = IntakeBuilder.Sample("a.pdf", "b.pdf", "c.pdf");

        IntakeDecision.Clarify decision = Conflicts(
            sample,
            new CheckedConflict(IntakeConflictTopic.Budget, "d1", [1, 2]),
            new CheckedConflict(IntakeConflictTopic.Budget, "d2", [2, 3]),
            new CheckedConflict(IntakeConflictTopic.Deadline, "d3", [1, 3]));

        decision.Questions.Count.ShouldBe(3);
        decision.Summary.ShouldBe("These documents contradict each other on budget and deadline: \"a.pdf\", \"b.pdf\", \"c.pdf\".");
        decision.Questions[2].ShouldStartWith("Deadline: \"a.pdf\" and \"c.pdf\" disagree.");
    }

    [Fact]
    public void Two_documents_with_the_same_file_name_never_give_the_same_question_twice()
    {
        IntakeSample sample = IntakeBuilder.Sample("spec.pdf", "spec.pdf", "spec.pdf");

        IntakeDecision.Clarify decision = Conflicts(
            sample,
            new CheckedConflict(IntakeConflictTopic.Budget, "Same words.", [1, 2]),
            new CheckedConflict(IntakeConflictTopic.Budget, "Same words.", [1, 3]));

        decision.Questions.ShouldBe(decision.Questions.Distinct().ToList());
        decision.Questions.Count.ShouldBe(IntakeLimits.MinQuestions);
    }

    [Fact]
    public void A_conflict_on_three_documents_lists_all_of_them()
    {
        IntakeDecision.Clarify decision = Conflicts(IntakeBuilder.Sample("a.pdf", "b.pdf", "c.pdf"), new CheckedConflict(IntakeConflictTopic.Scope, "d", [1, 2, 3]));

        decision.Questions[0].ShouldStartWith("Scope: \"a.pdf\", \"b.pdf\" and \"c.pdf\" disagree.");
    }

    [Fact]
    public void Texts_stay_within_the_limits_for_any_amount_of_long_text()
    {
        IntakeSample sample = IntakeBuilder.Sample([.. Enumerable.Range(1, 12).Select(index => $"{new string('x', 255)}{index}.pdf")]);
        string description = new('d', IntakeLimits.MaxConflictDescriptionCharacters);
        CheckedConflict[] conflicts =
        [
            new(IntakeConflictTopic.Budget, description, [.. Enumerable.Range(1, 12)]),
            new(IntakeConflictTopic.Deadline, description, [1, 2]),
            new(IntakeConflictTopic.MandatedTechnology, description, [3, 4]),
            new(IntakeConflictTopic.Scope, description, [5, 6]),
            new(IntakeConflictTopic.Scope, description, [7, 8]),
        ];

        IntakeDecision.Clarify decision = Conflicts(sample, conflicts);

        decision.Summary.Length.ShouldBeLessThanOrEqualTo(IntakeLimits.MaxSummaryCharacters);
        decision.Questions.Count.ShouldBeInRange(IntakeLimits.MinQuestions, IntakeLimits.MaxQuestions);
        decision.Questions.ShouldAllBe(question => question.Length <= IntakeLimits.MaxQuestionCharacters);
        decision.Summary.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public void The_limits_are_the_ones_the_domain_promises_to_check()
    {
        // PlanningRunLimits in the domain: summary 400, question 300, 2 to 5 questions. The library does not reference the domain, so the numbers are pinned here.
        IntakeLimits.MaxSummaryCharacters.ShouldBe(400);
        IntakeLimits.MaxQuestionCharacters.ShouldBe(300);
        IntakeLimits.MinQuestions.ShouldBe(2);
        IntakeLimits.MaxQuestions.ShouldBe(5);
    }
}
