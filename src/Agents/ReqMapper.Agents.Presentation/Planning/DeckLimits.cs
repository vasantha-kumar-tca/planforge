namespace ReqMapper.Agents.Presentation.Planning;

/// <summary>The slide caps, rows per slide and text lengths of a deck. One place, so a pull request shows every change to them.</summary>
internal static class DeckLimits
{
    /// <summary>The most slides an Executive deck has.</summary>
    public const int ExecutiveSlideCap = 12;

    /// <summary>The most slides a Technical deck has.</summary>
    public const int TechnicalSlideCap = 40;

    /// <summary>Rows of the "Mandated versus proposed" table on one Executive slide.</summary>
    public const int ExecutiveStackRowsPerSlide = 8;

    /// <summary>Skill gaps listed on the Executive risks slide.</summary>
    public const int ExecutiveGapRows = 5;

    /// <summary>Risks listed on the Executive risks slide.</summary>
    public const int ExecutiveRiskRows = 5;

    /// <summary>Decisions listed on the Executive decisions slide.</summary>
    public const int ExecutiveDecisionLines = 6;

    /// <summary>Technology choices on one Technical blueprint slide.</summary>
    public const int BlueprintChoicesPerSlide = 2;

    /// <summary>Task rows on one Technical breakdown slide.</summary>
    public const int TaskRowsPerSlide = 10;

    /// <summary>Assignment rows on one Technical slide of a member.</summary>
    public const int AssignmentRowsPerSlide = 10;

    /// <summary>Member rows on one utilisation slide.</summary>
    public const int MemberRowsPerSlide = 12;

    /// <summary>Skill gap rows on one Technical slide.</summary>
    public const int GapRowsPerSlide = 10;

    /// <summary>Risk rows on one Technical slide.</summary>
    public const int RiskRowsPerSlide = 10;

    /// <summary>The longest narrative summary, in characters.</summary>
    public const int SummaryMaxLength = 600;

    /// <summary>The longest narrative text of one section, in characters.</summary>
    public const int SectionTextMaxLength = 300;
}
