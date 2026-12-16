using System.Globalization;

namespace PlanForge.Testing.Database;

/// <summary>
/// Names throwaway test databases and decides whether a leftover one may be dropped. Pure: the
/// caller passes the current time and the number of open connections, so no database is needed.
/// </summary>
/// <remarks>
/// New names are <c>planforge_test_&lt;yyyyMMddHHmmss&gt;_&lt;8 hex&gt;</c> because PostgreSQL keeps no creation
/// time. Old names, <c>planforge_test_&lt;12 hex&gt;</c>, carry no time. Any other name is not ours and is never stale.
/// </remarks>
public static class StaleTestDatabasePolicy
{
    /// <summary>The name prefix, and the LIKE pattern (underscore escaped) that finds candidates on the server.</summary>
    public const string NamePrefix = "planforge_test_";

    public const string NamePrefixLikePattern = @"planforge\_test\_%";

    /// <summary>Longer than any test run, so a database younger than this may belong to a run still going.</summary>
    public static readonly TimeSpan MinimumAge = TimeSpan.FromHours(2);

    private const string TimestampFormat = "yyyyMMddHHmmss";
    private const int RandomCharacters = 8;
    private const int OldFormatRandomCharacters = 12;

    public static string NewName(DateTimeOffset now) =>
        $"{NamePrefix}{now.UtcDateTime.ToString(TimestampFormat, CultureInfo.InvariantCulture)}_{Guid.NewGuid().ToString("N")[..RandomCharacters]}";

    /// <summary>True for <c>planforge_test_&lt;12 hex&gt;</c>: no creation time, so no age guard protects it.</summary>
    public static bool IsOldFormat(string name) =>
        name.StartsWith(NamePrefix, StringComparison.Ordinal) && IsLowerHex(name[NamePrefix.Length..], OldFormatRandomCharacters);

    /// <summary>True when the database is idle and either old enough or an old-format name.</summary>
    public static bool IsStale(string name, DateTimeOffset now, int activeConnections)
    {
        if (activeConnections > 0 || !name.StartsWith(NamePrefix, StringComparison.Ordinal))
        {
            return false;
        }

        string rest = name[NamePrefix.Length..];

        if (IsLowerHex(rest, OldFormatRandomCharacters))
        {
            return true;
        }

        return TryReadCreatedAt(rest, out DateTimeOffset createdAt) && now - createdAt > MinimumAge;
    }

    private static bool TryReadCreatedAt(string rest, out DateTimeOffset createdAt)
    {
        createdAt = default;

        int separator = TimestampFormat.Length;
        if (rest.Length != separator + 1 + RandomCharacters
            || rest[separator] != '_'
            || !IsLowerHex(rest[(separator + 1)..], RandomCharacters))
        {
            return false;
        }

        return DateTimeOffset.TryParseExact(
            rest[..separator], TimestampFormat, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out createdAt);
    }

    private static bool IsLowerHex(string text, int length) =>
        text.Length == length && text.All(character => character is (>= '0' and <= '9') or (>= 'a' and <= 'f'));
}
