using System.Text.Json.Serialization;

namespace PlanForge.Agents.Agents.IntakeChecker;

/// <summary>Reads a conflict topic by name only. A number, even in quotes, would give an undefined topic, so it makes the answer unusable instead.</summary>
internal sealed class IntakeConflictTopicConverter() : JsonStringEnumConverter<IntakeConflictTopic>(allowIntegerValues: false);
