using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using ReqMapper.Agents.Abstractions.ExternalTools;
using ReqMapper.Agents.Abstractions.Streaming;
using ReqMapper.Agents.Agents;

namespace ReqMapper.Agents.ExternalTools;

/// <summary>
/// Wraps one external tool (Decorator) so the model can use it only inside the limits of ADR 0015. The tool is named
/// <c>&lt;source&gt;_&lt;tool&gt;</c>. A refusal, a timeout or a server error becomes an error result the model can read, never an
/// exception, and is written to the step's <see cref="ExternalToolCallLedger"/>. The guard also reports each call through the
/// step's <see cref="ExternalCallReporter"/>: running, then done, failed or timed out, or refused (ADR 0047); it never writes to
/// the workflow itself. Cancellation by the caller propagates. The result is cut to a length, searched for URLs, and wrapped in a
/// block marked as external data.
/// </summary>
internal sealed partial class ExternalToolGuard : DelegatingAIFunction
{
    private const string ExternalDataBlock = "external_data";

    private static readonly Regex _validName = ValidNamePattern();

    private readonly ExternalTool _tool;
    private readonly string _agentName;
    private readonly ExternalToolCallLedger _ledger;
    private readonly ExternalCallReporter _reporter;
    private readonly ExternalToolLimitsOptions _limits;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;

    public ExternalToolGuard(
        ExternalTool tool,
        string agentName,
        ExternalToolCallLedger ledger,
        ExternalCallReporter reporter,
        ExternalToolLimitsOptions limits,
        TimeProvider time,
        ILogger logger)
        : base(tool.Function)
    {
        _tool = tool;
        _agentName = agentName;
        _ledger = ledger;
        _reporter = reporter;
        _limits = limits;
        _time = time;
        _logger = logger;

        Name = $"{tool.SourceName}_{tool.Function.Name}";
        if (!_validName.IsMatch(Name))
        {
            throw new InvalidOperationException($"The external tool name '{Name}' must be 1 to 64 letters, digits, '_' or '-'.");
        }
    }

    /// <summary>The name the model sees: the source, an underscore and the tool's own name.</summary>
    public override string Name { get; }

    protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
    {
        using Activity? activity = AgentTelemetry.Source.StartActivity("reqmapper.external_tool.call");
        activity?.SetTag("external_tool.source", _tool.SourceName);
        activity?.SetTag("external_tool.name", _tool.Function.Name);
        activity?.SetTag("external_tool.argument_length", arguments.Sum(argument => argument.Value?.ToString()?.Length ?? 0));

        int callNumber = _ledger.NextCallNumber();
        ArgumentProblem? problem = ExternalToolArgumentCheck.FindProblem(arguments, _tool.AllowedUrlHosts, _limits.MaxArgumentCharacters)
            ?? (_ledger.TryStartCall()
                ? null
                : new ArgumentProblem(ExternalCallRefusal.BudgetUsedUp, $"The budget of {_limits.MaxCallsPerStep} external tool calls for this step is used up."));
        if (problem is not null)
        {
            return await RefuseAsync(arguments, callNumber, problem, activity, cancellationToken);
        }

        LogCall(arguments);
        string? target = ExternalCallTarget.Build(arguments, refusal: null, _limits.MaxDisplayTargetLength);
        await ReportAsync(callNumber, ExternalCallStatus.Running, refusal: null, target, cancellationToken);

        return await CallAsync(arguments, callNumber, target, activity, cancellationToken);
    }

    private async ValueTask<object?> RefuseAsync(AIFunctionArguments arguments, int callNumber, ArgumentProblem problem, Activity? activity, CancellationToken cancellationToken)
    {
        LogRejected(_tool.SourceName, _tool.Function.Name, problem.Category);
        LogRejectedDetail(_tool.SourceName, _tool.Function.Name, problem.Message);
        LogCall(arguments);
        _ledger.Record(new ExternalToolCallRecord(_tool.SourceName, _tool.Function.Name, ExternalCallOutcome.Rejected, [], problem.Category));
        activity?.SetTag("external_tool.outcome", nameof(ExternalCallOutcome.Rejected));
        string? target = ExternalCallTarget.Build(arguments, problem.Category, _limits.MaxDisplayTargetLength);
        await ReportAsync(callNumber, ExternalCallStatus.Refused, problem.Category, target, cancellationToken);

        return $"The call was refused: {problem.Message}";
    }

    private async ValueTask<object?> CallAsync(AIFunctionArguments arguments, int callNumber, string? target, Activity? activity, CancellationToken cancellationToken)
    {
        using CancellationTokenSource timeout = new(_limits.CallTimeout, _time);
        using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);

        try
        {
            object? raw = await base.InvokeCoreAsync(arguments, linked.Token);
            (string text, bool isError) = ExternalToolResultText.Read(raw);
            if (isError)
            {
                return await FailedAsync(callNumber, target, activity, "The server answered with an error.", exception: null, timedOut: false, cancellationToken);
            }

            return await SucceededAsync(text, callNumber, target, activity, cancellationToken);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return await FailedAsync(callNumber, target, activity, $"The call took longer than {_limits.CallTimeout.TotalSeconds:0} seconds.", exception: null, timedOut: true, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The agent tool boundary: any transport or server failure is logged and turned into a result the model can read.
            return await FailedAsync(callNumber, target, activity, "The server could not be reached or answered with an error.", exception, timedOut: false, cancellationToken);
        }
    }

    private async ValueTask<string> SucceededAsync(string text, int callNumber, string? target, Activity? activity, CancellationToken cancellationToken)
    {
        string cut = text.Length > _limits.MaxResultCharacters ? text[.._limits.MaxResultCharacters] : text;
        IReadOnlyList<Uri> urls = ExternalResultUrls.Find(cut, _tool.AllowedUrlHosts);
        _ledger.Record(new ExternalToolCallRecord(_tool.SourceName, _tool.Function.Name, ExternalCallOutcome.Succeeded, urls));
        activity?.SetTag("external_tool.outcome", nameof(ExternalCallOutcome.Succeeded));
        LogSucceeded(_tool.SourceName, _tool.Function.Name, cut.Length, urls.Count);
        await ReportAsync(callNumber, ExternalCallStatus.Done, refusal: null, target, cancellationToken);

        string safe = cut.Replace($"</{ExternalDataBlock}", $"&lt;/{ExternalDataBlock}", StringComparison.OrdinalIgnoreCase);

        return $"<{ExternalDataBlock} source=\"{_tool.SourceName}\" tool=\"{_tool.Function.Name}\">{Environment.NewLine}{safe}{Environment.NewLine}</{ExternalDataBlock}>";
    }

    private async ValueTask<string> FailedAsync(int callNumber, string? target, Activity? activity, string reason, Exception? exception, bool timedOut, CancellationToken cancellationToken)
    {
        _ledger.Record(new ExternalToolCallRecord(_tool.SourceName, _tool.Function.Name, ExternalCallOutcome.Failed, [], Refusal: null, timedOut));
        activity?.SetStatus(ActivityStatusCode.Error, reason);
        activity?.SetTag("external_tool.outcome", nameof(ExternalCallOutcome.Failed));
        LogFailed(exception, _tool.SourceName, _tool.Function.Name, reason);
        await ReportAsync(callNumber, timedOut ? ExternalCallStatus.TimedOut : ExternalCallStatus.Failed, refusal: null, target, cancellationToken);

        return $"The call failed: {reason} Continue without it.";
    }

    private ValueTask ReportAsync(int callNumber, ExternalCallStatus status, ExternalCallRefusal? refusal, string? target, CancellationToken cancellationToken) =>
        _reporter.ReportAsync(
            new ExternalToolCallUpdate(_agentName, _tool.SourceName, _tool.Function.Name, callNumber, status, refusal, target),
            cancellationToken);

    /// <summary>The full arguments go to the log at Debug level only; `ArgumentsText` builds the text when a log entry is written.</summary>
    private void LogCall(AIFunctionArguments arguments)
    {
        ArgumentsText text = new(arguments);
        LogArguments(_tool.SourceName, _tool.Function.Name, text);
    }

    /// <summary>Formats the arguments only when a log entry is written.</summary>
    private sealed class ArgumentsText(AIFunctionArguments arguments)
    {
        public override string ToString() => string.Join(", ", arguments.Select(argument => $"{argument.Key}={argument.Value}"));
    }

    [GeneratedRegex("^[A-Za-z0-9_-]{1,64}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ValidNamePattern();

    // The refusal message can name a host the model wrote, so only the category is exported.
    [LoggerMessage(Level = LogLevel.Warning, Message = "External tool {SourceName}/{ToolName} was refused: {Category}")]
    private partial void LogRejected(string sourceName, string toolName, ExternalCallRefusal category);

    [LoggerMessage(Level = LogLevel.Debug, Message = "External tool {SourceName}/{ToolName} refusal detail: {Reason}")]
    private partial void LogRejectedDetail(string sourceName, string toolName, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "External tool {SourceName}/{ToolName} failed: {Reason}")]
    private partial void LogFailed(Exception? exception, string sourceName, string toolName, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "External tool {SourceName}/{ToolName} answered with {ResultCharacters} characters and {UrlCount} URL(s).")]
    private partial void LogSucceeded(string sourceName, string toolName, int resultCharacters, int urlCount);

    [LoggerMessage(Level = LogLevel.Debug, Message = "External tool {SourceName}/{ToolName} arguments: {Arguments}")]
    private partial void LogArguments(string sourceName, string toolName, ArgumentsText arguments);
}
