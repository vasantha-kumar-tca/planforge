namespace ReqMapper.Agents.Presentation.Planning;

/// <summary>The slide caps, line caps, chart sizes and text lengths of a deck. One place, so a pull request shows every change to them.</summary>
internal static class DeckLimits
{
    /// <summary>The most slides an Executive deck has.</summary>
    public const int ExecutiveSlideCap = 12;

    /// <summary>The most slides a Technical deck has.</summary>
    public const int TechnicalSlideCap = 40;

    /// <summary>The most lines of text a cell of an Executive table has; a longer text is shortened.</summary>
    public const int ExecutiveCellLines = 3;

    /// <summary>The most lines of text a cell of a Technical table has; a longer text is shortened.</summary>
    public const int TechnicalCellLines = 4;

    /// <summary>The most lines of text an item of a list or a side panel has; a longer text is shortened.</summary>
    public const int ItemLines = 2;

    /// <summary>The most lines of text the side panel's recommendations have.</summary>
    public const int SideLines = 5;

    /// <summary>The most bars on one utilisation chart.</summary>
    public const int UtilisationBarsPerChart = 12;

    /// <summary>The most bars on a skill gap chart.</summary>
    public const int SkillGapBars = 10;

    /// <summary>The most recommendations in the side panel of a skill gap chart.</summary>
    public const int SideRecommendations = 3;

    /// <summary>Risks listed on the Executive risks slide.</summary>
    public const int ExecutiveRiskRows = 5;

    /// <summary>Decisions listed on the Executive decisions slide.</summary>
    public const int ExecutiveDecisionLines = 6;

    /// <summary>A list with more items than this is set in two columns.</summary>
    public const int SingleColumnListItems = 4;

    /// <summary>The longest narrative summary, in characters.</summary>
    public const int SummaryMaxLength = 600;

    /// <summary>The longest narrative text of one section, in characters.</summary>
    public const int SectionTextMaxLength = 300;
}
