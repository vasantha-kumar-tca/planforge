using PlanForge.Domain.Planning;

namespace PlanForge.Application.Models.WhatIf;

/// <summary>The kinds of change a What-If request can carry, as they appear in JSON.</summary>
public static class WhatIfChangeKinds
{
    public const string Leave = "leave";
    public const string WeeklyCapacity = "weeklyCapacity";
    public const string AddMember = "addMember";
    public const string AddPlaceholder = "addPlaceholder";
    public const string RemoveMember = "removeMember";
    public const string Pin = "pin";
    public const string Unpin = "unpin";

    /// <summary>Every kind a request may use.</summary>
    public static IReadOnlyList<string> All { get; } =
        [Leave, WeeklyCapacity, AddMember, AddPlaceholder, RemoveMember, Pin, Unpin];

    /// <summary>The JSON name of a stored change's kind.</summary>
    public static string Of(WhatIfChangeKind kind) => kind switch
    {
        WhatIfChangeKind.Leave => Leave,
        WhatIfChangeKind.WeeklyCapacity => WeeklyCapacity,
        WhatIfChangeKind.AddMember => AddMember,
        WhatIfChangeKind.AddPlaceholder => AddPlaceholder,
        WhatIfChangeKind.RemoveMember => RemoveMember,
        WhatIfChangeKind.Pin => Pin,
        WhatIfChangeKind.Unpin => Unpin,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown what-if change kind."),
    };
}
