using System.ComponentModel;
using System.Text.Json.Serialization;

namespace PlanForge.Agents.Agents.IntakeChecker;

/// <summary>What the Intake Checker proposes about the documents. Unverified: <see cref="IntakeVerdictPolicy"/> decides what it means.</summary>
/// <param name="IsBuildable">Whether the documents describe a product, system or piece of software to build.</param>
/// <param name="Summary">One or two sentences on what the documents seem to ask for.</param>
/// <param name="Questions">Questions on what is missing; used only when the documents describe nothing to build.</param>
/// <param name="Products">The products the documents describe, with the numbers of the documents that describe each.</param>
/// <param name="Conflicts">Disagreements between different documents.</param>
internal sealed record IntakeVerdict(
    [property: JsonRequired, Description("True when the documents describe a product, system or software to build, in any wording. False when they ask for something else, such as the content itself or a task to do.")]
    bool IsBuildable,
    [property: JsonRequired, Description("One or two sentences on what the documents seem to ask for.")]
    string Summary,
    [property: JsonRequired, Description("Two to five short questions on what is missing to describe something to build. An empty list when the documents describe something to build.")]
    IReadOnlyList<string> Questions,
    [property: JsonRequired, Description("Each product the documents describe, with the numbers of the documents that describe it. Complementary documents of one product are one entry. An empty list when the documents describe nothing to build.")]
    IReadOnlyList<IntakeProduct> Products,
    [property: JsonRequired, Description("Disagreements between two or more different documents on budget, deadline, mandated technology or scope. Never a contradiction inside one document. An empty list when there is none.")]
    IReadOnlyList<IntakeConflict> Conflicts);

/// <summary>A product the model sees in the documents.</summary>
internal sealed record IntakeProduct(
    [property: JsonRequired, Description("A short plain name for the product, a few words.")]
    string Name,
    [property: JsonRequired, Description("The numbers of the documents that describe this product.")]
    IReadOnlyList<int> Documents);

/// <summary>A disagreement the model sees between documents.</summary>
internal sealed record IntakeConflict(
    [property: JsonRequired, JsonConverter(typeof(IntakeConflictTopicConverter)),
        Description("What the documents disagree on: Budget, Deadline, MandatedTechnology or Scope.")]
    IntakeConflictTopic Topic,
    [property: JsonRequired, Description("One short sentence on what each side says, without file names.")]
    string Description,
    [property: JsonRequired, Description("The numbers of the documents that disagree, at least two different ones.")]
    IReadOnlyList<int> Documents);

/// <summary>What documents can contradict each other on.</summary>
internal enum IntakeConflictTopic
{
    Budget,
    Deadline,
    MandatedTechnology,
    Scope,
}
