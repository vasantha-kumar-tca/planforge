using PlanForge.Application.Models.Planning;

namespace PlanForge.Application.Helpers.Planning;

/// <summary>
/// Numbers the arrows of a diagram so they read as a story (ADR 0067). The walk is breadth-first from the people in band
/// order; with no people it starts from the nodes that nothing points at, and with none of those from the first node.
/// For each visited node, its outgoing arrows sorted by target band, target order, target id and label (ordinal) get the next
/// numbers. Arrows the walk never reaches come last, sorted by source, then target, then label. Steps start at 1 and have no gaps.
/// Pure: the same nodes and arrows always give the same numbers.
/// </summary>
internal static class ArrowStepNumberer
{
    private const string PeopleBand = "People";

    /// <summary>The arrows with their <c>Step</c> set, in step order. <paramref name="nodes"/> must be in diagram order (band, then order).</summary>
    public static IReadOnlyList<DiagramRelationshipResponse> Number(
        IReadOnlyList<DiagramNodeResponse> nodes, IReadOnlyList<DiagramRelationshipResponse> arrows)
    {
        Dictionary<string, int> position = nodes.Select((node, index) => (node.Id, index)).ToDictionary(pair => pair.Id, pair => pair.index, StringComparer.Ordinal);
        List<DiagramRelationshipResponse> numbered = [];
        HashSet<int> used = [];

        foreach (int arrowIndex in Walk(nodes, arrows, position))
        {
            if (used.Add(arrowIndex))
            {
                numbered.Add(arrows[arrowIndex] with { Step = numbered.Count + 1 });
            }
        }

        foreach (int arrowIndex in Sorted(Enumerable.Range(0, arrows.Count).Where(index => !used.Contains(index)), arrows, position, bySource: true))
        {
            numbered.Add(arrows[arrowIndex] with { Step = numbered.Count + 1 });
        }

        return numbered;
    }

    /// <summary>The arrow indexes in the order the breadth-first walk meets them.</summary>
    private static IEnumerable<int> Walk(
        IReadOnlyList<DiagramNodeResponse> nodes, IReadOnlyList<DiagramRelationshipResponse> arrows, Dictionary<string, int> position)
    {
        Queue<string> queue = new(StartNodes(nodes, arrows).Select(node => node.Id));
        HashSet<string> queued = [.. queue];

        while (queue.TryDequeue(out string? current))
        {
            IEnumerable<int> outgoing = Enumerable.Range(0, arrows.Count).Where(index => arrows[index].FromId == current);
            foreach (int arrowIndex in Sorted(outgoing, arrows, position, bySource: false))
            {
                yield return arrowIndex;

                if (queued.Add(arrows[arrowIndex].ToId))
                {
                    queue.Enqueue(arrows[arrowIndex].ToId);
                }
            }
        }
    }

    private static List<DiagramNodeResponse> StartNodes(IReadOnlyList<DiagramNodeResponse> nodes, IReadOnlyList<DiagramRelationshipResponse> arrows)
    {
        List<DiagramNodeResponse> people = [.. nodes.Where(node => node.Band == PeopleBand)];
        if (people.Count > 0)
        {
            return people;
        }

        HashSet<string> pointedAt = [.. arrows.Select(arrow => arrow.ToId)];
        List<DiagramNodeResponse> roots = [.. nodes.Where(node => !pointedAt.Contains(node.Id))];

        return roots.Count > 0 ? roots : [.. nodes.Take(1)];
    }

    /// <summary>Orders arrows by their target (or, for the unreached ones, by their source and then their target), then by label.</summary>
    private static IEnumerable<int> Sorted(
        IEnumerable<int> indexes, IReadOnlyList<DiagramRelationshipResponse> arrows, Dictionary<string, int> position, bool bySource)
    {
        IOrderedEnumerable<int> ordered = bySource
            ? indexes.OrderBy(index => position[arrows[index].FromId]).ThenBy(index => position[arrows[index].ToId])
            : indexes.OrderBy(index => position[arrows[index].ToId]);

        return ordered.ThenBy(index => arrows[index].Label, StringComparer.Ordinal).ThenBy(index => index);
    }
}
