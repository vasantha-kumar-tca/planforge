using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using ReqMapper.Agents.Abstractions.ExternalTools;
using ReqMapper.Agents.ExternalTools;

namespace ReqMapper.Agents.Tests.ExternalTools;

/// <summary>Builds an <see cref="ExternalToolGuard"/> around a fake tool, and counts how often the fake tool was reached.</summary>
internal sealed class GuardedTool
{
    public const string Host = "learn.microsoft.com";

    private readonly CountingFunction _function;

    public GuardedTool(Func<string, CancellationToken, Task<string>> inner, ExternalToolLimitsOptions? limits = null, string toolName = "docs_search", string sourceName = "MicrosoftLearn")
        : this(new CountingFunction(toolName, async (query, cancellationToken) => (object?)await inner(query, cancellationToken)), limits, sourceName)
    {
    }

    public GuardedTool(JsonElement result)
        : this(new CountingFunction("docs_search", (_, _) => Task.FromResult<object?>(result)), limits: null, "MicrosoftLearn")
    {
    }

    private GuardedTool(CountingFunction function, ExternalToolLimitsOptions? limits, string sourceName)
    {
        _function = function;
        Limits = limits ?? new ExternalToolLimitsOptions();
        Ledger = new ExternalToolCallLedger(Limits.MaxCallsPerStep);
        Guard = new ExternalToolGuard(new ExternalTool(sourceName, function, [Host]), Ledger, Limits, Time, NullLogger.Instance);
    }

    public static GuardedTool Replying(string result, ExternalToolLimitsOptions? limits = null) =>
        new((_, _) => Task.FromResult(result), limits);

    public ExternalToolLimitsOptions Limits { get; }

    public ExternalToolCallLedger Ledger { get; }

    public FakeTimeProvider Time { get; } = new();

    public ExternalToolGuard Guard { get; }

    /// <summary>How many times the wrapped tool itself was called.</summary>
    public int InnerCalls => _function.Calls;

    public Task<string> CallAsync(string query, CancellationToken cancellationToken) => CallWithAsync(query, cancellationToken);

    /// <summary>Calls the guard with any value as the <c>query</c> argument, for argument types other than text.</summary>
    public async Task<string> CallWithAsync(object? query, CancellationToken cancellationToken) =>
        (await Guard.InvokeAsync(new AIFunctionArguments { ["query"] = query }, cancellationToken))?.ToString() ?? string.Empty;

    /// <summary>A fake external tool with one <c>query</c> argument that counts its calls.</summary>
    private sealed class CountingFunction : AIFunction
    {
        private readonly Func<string, CancellationToken, Task<object?>> _body;
        private int _calls;

        public CountingFunction(string name, Func<string, CancellationToken, Task<object?>> body)
        {
            Name = name;
            _body = body;
        }

        public override string Name { get; }

        public int Calls => Volatile.Read(ref _calls);

        protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _calls);

            return await _body(arguments["query"]?.ToString() ?? string.Empty, cancellationToken);
        }
    }
}
