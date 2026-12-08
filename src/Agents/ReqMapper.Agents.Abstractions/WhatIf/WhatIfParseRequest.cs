namespace ReqMapper.Agents.Abstractions.WhatIf;

/// <summary>What the model needs to read one What-If message. No IDs of people and no hours are sent.</summary>
/// <param name="Message">The user's sentence, untrusted text.</param>
/// <param name="PeopleNames">The display names of the people the message may mention.</param>
/// <param name="Tasks">The tasks the message may mention, by plan task ID and title.</param>
public sealed record WhatIfParseRequest(string Message, IReadOnlyList<string> PeopleNames, IReadOnlyList<WhatIfTaskRef> Tasks);
