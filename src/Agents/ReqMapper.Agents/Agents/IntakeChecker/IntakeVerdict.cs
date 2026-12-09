using System.ComponentModel;
using System.Text.Json.Serialization;

namespace ReqMapper.Agents.Agents.IntakeChecker;

/// <summary>What the Intake Checker proposes about the documents. Unverified: <see cref="IntakeVerdictPolicy"/> decides what it means.</summary>
/// <param name="DescribesSomethingToBuild">Whether the documents describe a product, system or piece of software to build.</param>
/// <param name="Summary">One or two sentences on what the documents seem to ask for.</param>
/// <param name="Questions">Questions on what is missing; used only when the documents describe nothing to build.</param>
internal sealed record IntakeVerdict(
    [property: JsonRequired, Description("True when the documents describe a product, system or software to build, in any wording. False when they ask for something else, such as the content itself or a task to do.")]
    bool DescribesSomethingToBuild,
    [property: JsonRequired, Description("One or two sentences on what the documents seem to ask for.")]
    string Summary,
    [property: JsonRequired, Description("Two to five short questions on what is missing to describe something to build. An empty list when the documents describe something to build.")]
    IReadOnlyList<string> Questions);
