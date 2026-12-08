namespace ReqMapper.Application.Helpers.WhatIf;

/// <summary>The proficiency a seniority word stands for when the user gave no level: junior 2, mid 3, senior 4, otherwise 3.</summary>
public static class WhatIfSeniority
{
    public const int Junior = 2;
    public const int Mid = 3;
    public const int Senior = 4;
    public const int Default = Mid;

    public static int ProficiencyOf(string? seniority) => seniority?.ToUpperInvariant() switch
    {
        "JUNIOR" => Junior,
        "MID" => Mid,
        "SENIOR" => Senior,
        _ => Default,
    };
}
