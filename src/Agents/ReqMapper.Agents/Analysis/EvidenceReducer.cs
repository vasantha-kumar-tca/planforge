using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Agents.RequirementsAnalyst;

namespace ReqMapper.Agents.Analysis;

/// <summary>
/// Merges the verified findings of all chunks into one <see cref="RequirementsDigest"/>. It is deterministic:
/// findings are sorted by chunk position first, so the same answers give the same digest, IDs and order in
/// whatever order the workers finished.
/// </summary>
/// <remarks>
/// Technologies are the same technology when the host's <see cref="ISkillNameNormaliser"/> gives the same key.
/// A technology named as Mandated anywhere is Mandated. Capabilities are the same when their names match
/// ignoring case and white space. A quote is one piece of evidence per document.
/// </remarks>
internal sealed class EvidenceReducer(ISkillNameNormaliser normaliser)
{
    public RequirementsDigest Reduce(IReadOnlyList<ChunkFindings> findings)
    {
        ArgumentNullException.ThrowIfNull(findings);

        Reduction reduction = new();
        foreach (ChunkFindings chunk in findings.OrderBy(item => item.Position.DocumentOrdinal).ThenBy(item => item.Position.ChunkIndex))
        {
            foreach (CapabilityFinding capability in chunk.Capabilities)
            {
                reduction.AddCapability(capability, reduction.EvidenceFor(capability.Quotes, chunk));
            }

            foreach (TechnologyFinding technology in chunk.Technologies)
            {
                reduction.AddTechnology(normaliser.ToKey(technology.Technology), technology, reduction.EvidenceFor(technology.Quotes, chunk));
            }
        }

        return reduction.ToDigest(findings.Count);
    }

    /// <summary>The running merge. Insertion order of its dictionaries is the order of the digest.</summary>
    private sealed class Reduction
    {
        private readonly List<Evidence> _evidence = [];
        private readonly Dictionary<(Guid DocumentId, string Quote), EvidenceId> _evidenceIds = [];
        private readonly Dictionary<string, MergedCapability> _capabilities = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, MergedTechnology> _technologies = new(StringComparer.Ordinal);

        public List<EvidenceId> EvidenceFor(IReadOnlyList<string> quotes, ChunkFindings chunk)
        {
            List<EvidenceId> ids = [];
            foreach (string quote in quotes)
            {
                SourceLocation location = chunk.QuoteLocations.FirstOrDefault(item => item.Quote == quote)?.Location ?? chunk.Location;
                if (!_evidenceIds.TryGetValue((location.DocumentId, quote), out EvidenceId id))
                {
                    id = new EvidenceId(_evidence.Count + 1);
                    _evidence.Add(new Evidence(id, quote, location));
                    _evidenceIds.Add((location.DocumentId, quote), id);
                }

                ids.Add(id);
            }

            return ids;
        }

        public void AddCapability(CapabilityFinding finding, List<EvidenceId> ids)
        {
            string key = WhitespaceNormaliser.Normalise(finding.Name);
            if (!_capabilities.TryGetValue(key, out MergedCapability? merged))
            {
                merged = new MergedCapability(finding.Name, finding.Statement);
                _capabilities.Add(key, merged);
            }

            merged.AddEvidence(ids);
        }

        public void AddTechnology(string key, TechnologyFinding finding, List<EvidenceId> ids)
        {
            if (!_technologies.TryGetValue(key, out MergedTechnology? merged))
            {
                merged = new MergedTechnology(finding.Technology, finding.Stance, finding.Statement);
                _technologies.Add(key, merged);
            }
            else if (finding.Stance == TechnologyStance.Mandated && merged.Stance != TechnologyStance.Mandated)
            {
                merged.PromoteToMandated(finding.Statement);
            }

            merged.AddEvidence(ids);
        }

        public RequirementsDigest ToDigest(int chunksAnalysed) => new(
            [.. _capabilities.Values.Select(capability => new Capability(capability.Name, capability.Statement, capability.EvidenceIds))],
            [.. _technologies.Values.Select(technology => new TechEvidence(technology.Name, technology.Stance, technology.Statement, technology.EvidenceIds))],
            _evidence,
            chunksAnalysed);
    }

    private sealed class MergedCapability(string name, string statement)
    {
        public string Name { get; } = name;

        public string Statement { get; } = statement;

        public List<EvidenceId> EvidenceIds { get; } = [];

        public void AddEvidence(List<EvidenceId> ids) => EvidenceIds.AddRange(ids.Where(id => !EvidenceIds.Contains(id)));
    }

    private sealed class MergedTechnology(string name, TechnologyStance stance, string statement)
    {
        public string Name { get; } = name;

        public TechnologyStance Stance { get; private set; } = stance;

        public string Statement { get; private set; } = statement;

        public List<EvidenceId> EvidenceIds { get; } = [];

        public void PromoteToMandated(string statement)
        {
            Stance = TechnologyStance.Mandated;
            Statement = statement;
        }

        public void AddEvidence(List<EvidenceId> ids) => EvidenceIds.AddRange(ids.Where(id => !EvidenceIds.Contains(id)));
    }
}
