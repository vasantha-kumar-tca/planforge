using Microsoft.Extensions.Logging;

namespace PlanForge.Infrastructure.Documents;

/// <summary>
/// Log lines of the PDF, Word and PowerPoint extractors: the operator detail (which library
/// exception) that the stored, user-facing failure message leaves out.
/// </summary>
internal static partial class ExtractionLog
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Warning,
        Message = "A file could not be read by {Extractor} ({ExceptionType}); it failed with {ErrorCode}.")]
    public static partial void FileNotRead(ILogger logger, string extractor, string exceptionType, string errorCode);
}
