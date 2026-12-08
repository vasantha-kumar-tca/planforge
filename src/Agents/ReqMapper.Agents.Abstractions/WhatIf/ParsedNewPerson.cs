namespace ReqMapper.Agents.Abstractions.WhatIf;

/// <summary>A person that does not exist yet, described in the message ("a senior Angular developer").</summary>
/// <param name="Label">A short plain-text name for the placeholder.</param>
/// <param name="Skills">The skills the message asks for.</param>
public sealed record ParsedNewPerson(string Label, IReadOnlyList<ParsedSkill> Skills);
