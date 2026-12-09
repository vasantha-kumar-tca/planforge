using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace ReqMapper.Api.IntegrationTests.Telemetry;

/// <summary>A copy of one log record as the exporter would have received it, kept because the SDK reuses its records.</summary>
internal sealed record ExportedLogEntry(
    string? Category,
    LogLevel Level,
    string? FormattedMessage,
    Exception? Exception,
    IReadOnlyDictionary<string, object?> Attributes,
    ActivityTraceId TraceId)
{
    /// <summary>Every text the record carries, for asserting that something forbidden is nowhere in it.</summary>
    public string Everything => string.Join(
        '|',
        new[] { Category, FormattedMessage, Exception?.ToString() }.Concat(Attributes.Select(attribute => $"{attribute.Key}={attribute.Value}")));
}
