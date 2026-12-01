namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>Identifies one <see cref="Evidence"/> item within a <see cref="RequirementsDigest"/>.</summary>
/// <param name="Value">The identifier, unique within the digest.</param>
public readonly record struct EvidenceId(int Value);
