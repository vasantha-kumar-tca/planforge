using ReqMapper.Agents.ExternalTools;

namespace ReqMapper.Agents.Tests.ExternalTools;

public sealed class ExternalToolCallLedgerTests
{
    [Fact]
    public void The_budget_allows_exactly_the_configured_number_of_calls()
    {
        ExternalToolCallLedger ledger = new(2);

        bool[] results = [ledger.TryStartCall(), ledger.TryStartCall(), ledger.TryStartCall()];

        results.ShouldBe([true, true, false]);
    }

    [Fact]
    public void A_refused_call_is_not_a_failure_but_a_failed_call_is()
    {
        ExternalToolCallLedger ledger = new(5);

        ledger.Record(new ExternalToolCallRecord("S", "t", ExternalCallOutcome.Rejected, []));
        ledger.AnyFailed.ShouldBeFalse();

        ledger.Record(new ExternalToolCallRecord("S", "t", ExternalCallOutcome.Failed, []));
        ledger.AnyFailed.ShouldBeTrue();
        ledger.Calls.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Calls_from_many_threads_never_exceed_the_budget()
    {
        ExternalToolCallLedger ledger = new(5);

        bool[] results = await Task.WhenAll(Enumerable.Range(0, 50).Select(_ => Task.Run(ledger.TryStartCall, TestContext.Current.CancellationToken)));

        results.Count(started => started).ShouldBe(5);
    }
}
