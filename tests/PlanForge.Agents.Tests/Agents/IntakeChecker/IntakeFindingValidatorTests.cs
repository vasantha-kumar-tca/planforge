using PlanForge.Agents.Agents.IntakeChecker;
using PlanForge.Agents.Tests.TestData;

namespace PlanForge.Agents.Tests.Agents.IntakeChecker;

public sealed class IntakeFindingValidatorTests
{
    private static readonly IntakeSample _two = IntakeBuilder.Sample("a.pdf", "b.pdf");

    private static IntakeFindings Validate(IntakeSample sample, IEnumerable<IntakeProduct>? products = null, IEnumerable<IntakeConflict>? conflicts = null) =>
        IntakeFindingValidator.Validate(IntakeBuilder.Buildable(products, conflicts), sample);

    [Fact]
    public void Two_products_on_different_documents_are_kept()
    {
        IntakeFindings findings = Validate(_two, [IntakeBuilder.Product("hiring", 1), IntakeBuilder.Product("events", 2)]);

        findings.Products.Select(product => product.Name).ShouldBe(["hiring", "events"]);
        findings.Products.SelectMany(product => product.Documents).ShouldBe([1, 2]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(3)]
    public void A_document_number_outside_the_sample_is_dropped(int number)
    {
        IntakeFindings findings = Validate(_two, [IntakeBuilder.Product("hiring", 1, number), IntakeBuilder.Product("ghost", number)]);

        CheckedProduct product = findings.Products.ShouldHaveSingleItem();
        product.Documents.ShouldBe([1]);
    }

    [Fact]
    public void A_document_repeated_within_a_product_counts_once()
    {
        IntakeFindings findings = Validate(_two, [IntakeBuilder.Product("hiring", 1, 1, 1)]);

        findings.Products.ShouldHaveSingleItem().Documents.ShouldBe([1]);
    }

    [Fact]
    public void A_document_claimed_by_two_products_stays_with_the_first_and_an_emptied_product_is_dropped()
    {
        IntakeFindings findings = Validate(_two, [IntakeBuilder.Product("first", 1, 2), IntakeBuilder.Product("second", 2)]);

        findings.Products.ShouldHaveSingleItem().Name.ShouldBe("first");
    }

    [Fact]
    public void A_document_the_model_left_out_is_ignored()
    {
        IntakeSample three = IntakeBuilder.Sample("a.pdf", "b.pdf", "c.pdf");

        IntakeFindings findings = Validate(three, [IntakeBuilder.Product("hiring", 1), IntakeBuilder.Product("events", 2)]);

        findings.Products.Count.ShouldBe(2);
    }

    [Fact]
    public void A_conflict_between_two_documents_is_kept_with_its_documents_in_order()
    {
        IntakeFindings findings = Validate(_two, conflicts: [IntakeBuilder.Conflict(IntakeConflictTopic.Budget, "100k against 200k.", 2, 1)]);

        CheckedConflict conflict = findings.Conflicts.ShouldHaveSingleItem();
        conflict.Topic.ShouldBe(IntakeConflictTopic.Budget);
        conflict.Documents.ShouldBe([1, 2]);
    }

    [Fact]
    public void A_conflict_naming_one_document_or_the_same_document_twice_is_dropped()
    {
        IntakeFindings findings = Validate(_two, conflicts:
        [
            IntakeBuilder.Conflict(IntakeConflictTopic.Scope, "Inside one document.", 1),
            IntakeBuilder.Conflict(IntakeConflictTopic.Scope, "Same document twice.", 2, 2),
            IntakeBuilder.Conflict(IntakeConflictTopic.Scope, "One real, one invented.", 1, 9),
        ]);

        findings.Conflicts.ShouldBeEmpty();
    }

    [Fact]
    public void A_conflict_with_a_topic_that_is_not_a_defined_value_is_dropped()
    {
        IntakeFindings findings = Validate(_two, conflicts: [IntakeBuilder.Conflict((IntakeConflictTopic)7, "Invented topic.", 1, 2)]);

        findings.Conflicts.ShouldBeEmpty();
    }

    [Fact]
    public void A_sample_with_one_document_ignores_both_findings()
    {
        IntakeSample one = IntakeBuilder.Sample("a.pdf");

        IntakeFindings findings = Validate(
            one,
            [IntakeBuilder.Product("first", 1), IntakeBuilder.Product("second", 1)],
            [IntakeBuilder.Conflict(IntakeConflictTopic.Budget, "Against itself.", 1, 1)]);

        findings.Products.ShouldBeEmpty();
        findings.Conflicts.ShouldBeEmpty();
    }

    [Fact]
    public void An_empty_sample_gives_no_findings()
    {
        Validate(new IntakeSample([]), [IntakeBuilder.Product("x", 1)]).Products.ShouldBeEmpty();
    }

    [Fact]
    public void More_than_five_conflicts_keep_the_first_five()
    {
        IntakeConflictTopic[] topics = Enum.GetValues<IntakeConflictTopic>();
        IntakeConflict[] seven = [.. Enumerable.Range(0, 7).Select(index => IntakeBuilder.Conflict(topics[index % 4], $"Conflict {index}.", index < 4 ? [1, 2] : [2, 1, 3]))];
        IntakeSample three = IntakeBuilder.Sample("a.pdf", "b.pdf", "c.pdf");

        IntakeFindings findings = Validate(three, conflicts: seven);

        findings.Conflicts.Count.ShouldBe(5);
        findings.Conflicts.Select(conflict => conflict.Description).ShouldBe(["Conflict 0.", "Conflict 1.", "Conflict 2.", "Conflict 3.", "Conflict 4."]);
    }

    [Fact]
    public void A_conflict_repeating_a_topic_and_document_set_is_kept_once()
    {
        IntakeFindings findings = Validate(_two, conflicts:
        [
            IntakeBuilder.Conflict(IntakeConflictTopic.Deadline, "First.", 1, 2),
            IntakeBuilder.Conflict(IntakeConflictTopic.Deadline, "Again.", 2, 1),
            IntakeBuilder.Conflict(IntakeConflictTopic.Budget, "Other topic.", 1, 2),
        ]);

        findings.Conflicts.Select(conflict => conflict.Description).ShouldBe(["First.", "Other topic."]);
    }

    [Fact]
    public void Names_and_descriptions_are_cleaned_and_cut()
    {
        string longName = new('n', 200);
        string longDescription = new('d', 500);

        IntakeFindings findings = Validate(
            _two,
            [IntakeBuilder.Product("  Talent\nFlow   AI  ", 1), IntakeBuilder.Product(longName, 2)],
            [IntakeBuilder.Conflict(IntakeConflictTopic.Scope, longDescription, 1, 2)]);

        findings.Products[0].Name.ShouldBe("Talent Flow AI");
        findings.Products[1].Name.Length.ShouldBe(IntakeLimits.MaxProductNameCharacters);
        findings.Conflicts.ShouldHaveSingleItem().Description.Length.ShouldBe(IntakeLimits.MaxConflictDescriptionCharacters);
    }

    [Fact]
    public void A_null_verdict_or_sample_is_rejected()
    {
        Should.Throw<ArgumentNullException>(() => IntakeFindingValidator.Validate(null!, _two));
        Should.Throw<ArgumentNullException>(() => IntakeFindingValidator.Validate(IntakeBuilder.Buildable(), null!));
    }
}
