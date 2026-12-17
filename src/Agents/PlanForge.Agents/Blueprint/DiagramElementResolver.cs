using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Agents.Blueprint;

/// <summary>
/// Turns the kind and name a model wrote into the canonical <see cref="DiagramElementRef"/> of a kept person, a chosen
/// layer or a kept external system, or reports that no such element exists. Names match ignoring case.
/// </summary>
internal sealed class DiagramElementResolver
{
    private readonly Dictionary<DiagramElementKind, Dictionary<string, string>> _names;

    /// <summary>Indexes the elements that exist.</summary>
    /// <param name="people">The names of the kept people.</param>
    /// <param name="layers">The layers of the chosen containers.</param>
    /// <param name="externalSystems">The names of the kept external systems.</param>
    public DiagramElementResolver(IEnumerable<string> people, IEnumerable<string> layers, IEnumerable<string> externalSystems) =>
        _names = new()
        {
            [DiagramElementKind.Person] = NameIndex(people),
            [DiagramElementKind.Container] = NameIndex(layers),
            [DiagramElementKind.ExternalSystem] = NameIndex(externalSystems),
        };

    /// <summary>Builds a resolver for a context and the choices it surrounds.</summary>
    public static DiagramElementResolver For(SystemContext context, IEnumerable<TechChoice> choices) =>
        new(
            context.People.Select(person => person.Name),
            choices.Select(choice => choice.Layer),
            context.ExternalSystems.Select(external => external.Name));

    /// <summary>Resolves what the model wrote, or returns <see langword="null"/> for an unknown kind or name.</summary>
    public DiagramElementRef? Resolve(string? kindText, string? name)
    {
        bool known = Enum.TryParse(kindText?.Trim(), ignoreCase: true, out DiagramElementKind kind) && Enum.IsDefined(kind);

        return known ? Resolve(kind, name) : null;
    }

    /// <summary>Resolves a stored reference against the elements that exist now, or returns <see langword="null"/>.</summary>
    public DiagramElementRef? Resolve(DiagramElementKind kind, string? name) =>
        _names[kind].TryGetValue(name?.Trim() ?? "", out string? canonical) ? new DiagramElementRef(kind, canonical) : null;

    private static Dictionary<string, string> NameIndex(IEnumerable<string> names) =>
        names.ToDictionary(name => name, name => name, StringComparer.OrdinalIgnoreCase);
}
