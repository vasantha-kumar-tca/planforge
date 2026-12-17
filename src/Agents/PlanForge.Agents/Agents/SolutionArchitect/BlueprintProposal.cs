using System.ComponentModel;
using System.Text.Json.Serialization;
using PlanForge.Agents.ExternalTools;

namespace PlanForge.Agents.Agents.SolutionArchitect;

/// <summary>What the Solution Architect proposes. Unverified: it carries no origin, no count and no checked evidence.</summary>
/// <param name="Choices">One technology per layer.</param>
/// <param name="People">The user roles around the solution; empty when the documents name none.</param>
/// <param name="ExternalSystems">The systems outside the solution that the documents name; empty when none.</param>
/// <param name="Relationships">The arrows between people, layers and external systems.</param>
/// <param name="Flows">The key user journeys, each an ordered list of messages between those elements.</param>
internal sealed record BlueprintProposal(
    [property: JsonRequired, Description("One technology per layer of the solution. Between 1 and 12 choices, each layer at most once.")]
    IReadOnlyList<ProposedChoice> Choices,
    [property: JsonRequired, Description("User roles the documents name, each backed by a passage that contains the role name. An empty list when none.")]
    IReadOnlyList<ProposedContextItem> People,
    [property: JsonRequired, Description("Systems outside the solution that the documents name, each backed by a passage that contains the system name. An empty list when none.")]
    IReadOnlyList<ProposedContextItem> ExternalSystems,
    [property: JsonRequired, Description("Arrows between people, layers and external systems. An empty list when none.")]
    IReadOnlyList<ProposedRelationship> Relationships,
    [property: JsonRequired, Description("Key user journeys the documents describe, each backed by a passage that contains the name of its actor. An empty list when none.")]
    IReadOnlyList<ProposedFlow> Flows);

/// <summary>One technology for one layer, as the model wrote it.</summary>
/// <param name="Layer">The layer, for example Hosting or Database.</param>
/// <param name="Technology">The technology for the layer.</param>
/// <param name="SkillName">The skill a person needs to build with it.</param>
/// <param name="TechnologyRef">The reference (T1, T2, ...) of the listed technology this choice is, or null for a technology the documents do not name.</param>
/// <param name="Rationale">One short line explaining the choice.</param>
/// <param name="EvidenceIds">Numbers of the listed passages that back the choice; empty when none apply.</param>
/// <param name="ExternalReferences">Pages of the documentation tools the model cites for the choice; empty when none. C# keeps only those a tool returned in the same step.</param>
/// <param name="ContainerKind">The shape of the container, as text; C# maps an unknown value to Other.</param>
/// <param name="Responsibility">What the container does, in one short line.</param>
internal sealed record ProposedChoice(
    [property: JsonRequired, Description("The layer of the solution, for example Hosting or Database. Each layer appears once.")]
    string Layer,
    [property: JsonRequired, Description("The technology chosen for the layer.")]
    string Technology,
    [property: JsonRequired, Description("The skill a person needs to build with it, at most 100 characters, for example Azure or PostgreSQL.")]
    string SkillName,
    [property: JsonRequired, Description("The reference such as T1 of the listed technology this choice is. null when the technology is not in the list.")]
    string? TechnologyRef,
    [property: JsonRequired, Description("One short line explaining why this technology fits.")]
    string Rationale,
    [property: JsonRequired, Description("Numbers of the listed passages that back this choice. An empty list when none apply.")]
    IReadOnlyList<int> EvidenceIds,
    [property: JsonRequired, Description("Documentation pages that back this choice, copied from a documentation tool result of this step. An empty list when you used no documentation tool or no page applies. A program keeps only the first ones, up to its configured limit.")]
    IReadOnlyList<ProposedExternalReference> ExternalReferences,
    [property: JsonRequired, Description("The shape of the container: WebApp, MobileApp, Api, Service, Database, Queue, FileStorage, Cache, Identity or Other.")]
    string ContainerKind,
    [property: JsonRequired, Description("What the container does, at most 120 characters. An empty string when unknown.")]
    string Responsibility);

/// <summary>A person or external system, as the model wrote it.</summary>
/// <param name="Name">The name exactly as a cited passage writes it.</param>
/// <param name="Description">A short description.</param>
/// <param name="EvidenceIds">Numbers of the listed passages that contain the name.</param>
internal sealed record ProposedContextItem(
    [property: JsonRequired, Description("The name, at most 60 characters, exactly as a cited passage writes it.")]
    string Name,
    [property: JsonRequired, Description("A short description, at most 120 characters.")]
    string Description,
    [property: JsonRequired, Description("Numbers of the listed passages that contain the name. At least one.")]
    IReadOnlyList<int> EvidenceIds);

/// <summary>An arrow between two diagram elements, as the model wrote it.</summary>
/// <param name="FromKind">Person, Container or ExternalSystem.</param>
/// <param name="From">The name of the start; the layer for a container.</param>
/// <param name="ToKind">Person, Container or ExternalSystem.</param>
/// <param name="To">The name of the end; the layer for a container.</param>
/// <param name="Label">What the interaction is, for example Reads and writes.</param>
internal sealed record ProposedRelationship(
    [property: JsonRequired, Description("Where the arrow starts: Person, Container or ExternalSystem.")]
    string FromKind,
    [property: JsonRequired, Description("The name of the start. For a Container, its layer.")]
    string From,
    [property: JsonRequired, Description("Where the arrow ends: Person, Container or ExternalSystem.")]
    string ToKind,
    [property: JsonRequired, Description("The name of the end. For a Container, its layer.")]
    string To,
    [property: JsonRequired, Description("What the interaction is, at most 60 characters, for example Reads and writes.")]
    string Label);

/// <summary>A key user journey, as the model wrote it. It has no step numbers: C# numbers the kept steps.</summary>
/// <param name="Name">The journey, for example Customer places an order.</param>
/// <param name="ActorKind">Person or ExternalSystem.</param>
/// <param name="Actor">The name of the person or external system that starts the journey.</param>
/// <param name="EvidenceIds">Numbers of the listed passages that contain the actor name.</param>
/// <param name="Steps">The messages in order.</param>
internal sealed record ProposedFlow(
    [property: JsonRequired, Description("The journey in at most 80 characters, for example Customer places an order.")]
    string Name,
    [property: JsonRequired, Description("What kind of element starts the journey: Person or ExternalSystem.")]
    string ActorKind,
    [property: JsonRequired, Description("The name of the person or external system that starts the journey, exactly as you listed it.")]
    string Actor,
    [property: JsonRequired, Description("Numbers of the listed passages that contain the actor name. At least one.")]
    IReadOnlyList<int> EvidenceIds,
    [property: JsonRequired, Description("The messages of the journey in order, without numbers.")]
    IReadOnlyList<ProposedFlowStep> Steps);

/// <summary>One message of a proposed journey, as the model wrote it.</summary>
/// <param name="FromKind">Person, Container or ExternalSystem.</param>
/// <param name="From">The name of the sender; the layer for a container.</param>
/// <param name="ToKind">Person, Container or ExternalSystem.</param>
/// <param name="To">The name of the receiver; the layer for a container.</param>
/// <param name="Label">What happens, for example Submit order.</param>
/// <param name="Kind">Call, Reply or Self.</param>
internal sealed record ProposedFlowStep(
    [property: JsonRequired, Description("The sender: Person, Container or ExternalSystem.")]
    string FromKind,
    [property: JsonRequired, Description("The name of the sender. For a Container, its layer.")]
    string From,
    [property: JsonRequired, Description("The receiver: Person, Container or ExternalSystem.")]
    string ToKind,
    [property: JsonRequired, Description("The name of the receiver. For a Container, its layer.")]
    string To,
    [property: JsonRequired, Description("What happens, at most 60 characters, for example Submit order.")]
    string Label,
    [property: JsonRequired, Description("Call for a request, Reply for an answer, Self for a step inside one part (sender and receiver are the same).")]
    string Kind);
