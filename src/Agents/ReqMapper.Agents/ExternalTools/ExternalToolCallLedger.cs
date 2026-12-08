namespace ReqMapper.Agents.ExternalTools;

/// <summary>
/// What the external tools did during one agent step: the call budget and a record of each call. One ledger per step,
/// shared by every guard of the step. Tool calls may run at the same time, so it is thread safe.
/// </summary>
internal sealed class ExternalToolCallLedger(int maxCalls)
{
    private readonly Lock _lock = new();
    private readonly List<ExternalToolCallRecord> _calls = [];
    private int _started;

    /// <summary>Takes one call from the budget. Returns <see langword="false"/> when the budget is used up.</summary>
    public bool TryStartCall()
    {
        lock (_lock)
        {
            if (_started >= maxCalls)
            {
                return false;
            }

            _started++;

            return true;
        }
    }

    /// <summary>Adds a record. A refused call is recorded too, but it does not use the budget.</summary>
    public void Record(ExternalToolCallRecord call)
    {
        ArgumentNullException.ThrowIfNull(call);

        lock (_lock)
        {
            _calls.Add(call);
        }
    }

    /// <summary>A snapshot of the calls so far, in the order they ended.</summary>
    public IReadOnlyList<ExternalToolCallRecord> Calls
    {
        get
        {
            lock (_lock)
            {
                return [.. _calls];
            }
        }
    }

    /// <summary>Whether any call failed (a timeout, a transport or a server error). A refused call is not a failure.</summary>
    public bool AnyFailed => Calls.Any(call => call.Outcome == ExternalCallOutcome.Failed);
}
