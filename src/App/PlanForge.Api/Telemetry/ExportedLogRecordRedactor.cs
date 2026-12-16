using System.Diagnostics;
using OpenTelemetry;
using OpenTelemetry.Logs;

namespace PlanForge.Api.Telemetry;

/// <summary>
/// Removes the exception message from every log record before it is exported (ADR 0052). An exception message can
/// quote a document, a prompt or a model answer, so only the type and the stack trace leave the process. The
/// console output is not affected. This processor must be registered before the exporter.
/// </summary>
internal sealed class ExportedLogRecordRedactor : BaseProcessor<LogRecord>
{
    public const string ExceptionTypeAttribute = "exception.type";
    public const string ExceptionStackTraceAttribute = "exception.stacktrace";

    public override void OnEnd(LogRecord data)
    {
        ArgumentNullException.ThrowIfNull(data);

        if (data.Exception is not { } exception)
        {
            return;
        }

        List<KeyValuePair<string, object?>> attributes = [.. data.Attributes ?? []];
        attributes.Add(new(ExceptionTypeAttribute, exception.GetType().FullName));
        attributes.Add(new(ExceptionStackTraceAttribute, StackFramesOf(exception)));
        data.Attributes = attributes;
        data.Exception = null;
    }

    // A StackTrace built from the exception lists the frames only; Exception.ToString() would add the message.
    private static string StackFramesOf(Exception exception) => new StackTrace(exception, fNeedFileInfo: false).ToString();
}
