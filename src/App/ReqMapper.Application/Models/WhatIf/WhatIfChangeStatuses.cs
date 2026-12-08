namespace ReqMapper.Application.Models.WhatIf;

/// <summary>What the checks decided about one change, as it appears in JSON.</summary>
public static class WhatIfChangeStatuses
{
    /// <summary>The change passed every check and can be applied.</summary>
    public const string Ready = "ready";

    /// <summary>The change fails a check; <see cref="WhatIfChangeResponse.RejectionReason"/> says which.</summary>
    public const string Rejected = "rejected";

    /// <summary>The name matches more than one person; the user must choose.</summary>
    public const string NeedsChoice = "needsChoice";
}
