using System.Globalization;

namespace PlanForge.Application.Helpers.Plans;

/// <summary>
/// Orders plan keys by their numbers, not their characters, so <c>S1.2</c> comes before <c>S1.10</c> and
/// <c>T9</c> before <c>T10</c>. A key is a letter prefix and dot-separated numbers ("E1", "S1.10", "T7").
/// </summary>
public sealed class PlanKeyComparer : IComparer<string>
{
    public static PlanKeyComparer Instance { get; } = new();

    public int Compare(string? x, string? y)
    {
        int[] left = Numbers(x ?? string.Empty);
        int[] right = Numbers(y ?? string.Empty);

        for (int index = 0; index < Math.Min(left.Length, right.Length); index++)
        {
            int byNumber = left[index].CompareTo(right[index]);
            if (byNumber != 0)
            {
                return byNumber;
            }
        }

        int byLength = left.Length.CompareTo(right.Length);
        return byLength != 0 ? byLength : string.CompareOrdinal(x, y);
    }

    private static int[] Numbers(string key)
    {
        string digits = new([.. key.SkipWhile(char.IsLetter)]);
        return [.. digits.Split('.').Select(part => int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out int number) ? number : -1)];
    }
}
