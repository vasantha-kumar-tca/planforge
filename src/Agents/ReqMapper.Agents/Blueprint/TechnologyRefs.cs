using System.Globalization;
using ReqMapper.Agents.Abstractions.Planning;

namespace ReqMapper.Agents.Blueprint;

/// <summary>
/// The short references (T1, T2, ...) the model uses to point at a technology of the digest. The reference is the
/// technology's position in <see cref="RequirementsDigest.Technologies"/>, so the step that lists them and the
/// verifier that resolves them cannot disagree.
/// </summary>
internal static class TechnologyRefs
{
    private const string Prefix = "T";

    /// <summary>The reference of the technology at <paramref name="index"/> (zero based).</summary>
    public static string For(int index) => string.Create(CultureInfo.InvariantCulture, $"{Prefix}{index + 1}");

    /// <summary>Finds the digest technology a reference points at, or <see langword="null"/> when there is none.</summary>
    public static TechEvidence? Resolve(string reference, RequirementsDigest digest)
    {
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(digest);

        for (int index = 0; index < digest.Technologies.Count; index++)
        {
            if (string.Equals(For(index), reference.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return digest.Technologies[index];
            }
        }

        return null;
    }
}
