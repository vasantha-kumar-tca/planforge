namespace ReqMapper.Application.Helpers.Plans;

/// <summary>The one definition of a member's load percentage: assigned over available hours, to one decimal.</summary>
public static class UtilisationPercentage
{
    private const decimal Hundred = 100m;
    private const int Decimals = 1;

    /// <summary>Null when the member has no available hours, because the share is then undefined.</summary>
    public static decimal? Of(decimal assignedHours, decimal availableHours) =>
        availableHours > 0m ? Math.Round(assignedHours / availableHours * Hundred, Decimals) : null;
}
