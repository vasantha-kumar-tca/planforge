namespace ReqMapper.Application.Models.WhatIf;

/// <summary>A question the user must answer before the change at <paramref name="ChangeIndex"/> can be checked: which person was meant.</summary>
public sealed record WhatIfQuestionResponse(int ChangeIndex, string MentionedName, IReadOnlyList<WhatIfQuestionOptionResponse> Options);
