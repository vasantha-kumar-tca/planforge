using System.Globalization;

namespace ReqMapper.Agents.Presentation.Planning;

/// <summary>How a deck writes figures: the plan view's formatting, invariant of the machine's culture.</summary>
internal static class DeckFormat
{
    /// <summary>Hours with at most one decimal: 24, 7.5.</summary>
    public static string Hours(decimal hours) => hours.ToString("0.#", CultureInfo.InvariantCulture);

    /// <summary>A percentage with at most one decimal and a percent sign: 87%, 87.5%. A missing value is a dash.</summary>
    public static string Percent(decimal? percent) =>
        percent is { } value ? value.ToString("0.#", CultureInfo.InvariantCulture) + "%" : "-";

    /// <summary>A whole number: 12.</summary>
    public static string Count(int count) => count.ToString(CultureInfo.InvariantCulture);

    /// <summary>A plain decimal such as weeks: 12, 8.5.</summary>
    public static string Number(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>A date as 2026-12-09.</summary>
    public static string Date(DateTimeOffset date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
