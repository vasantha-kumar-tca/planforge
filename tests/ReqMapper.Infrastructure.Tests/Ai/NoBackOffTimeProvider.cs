namespace ReqMapper.Infrastructure.Tests.Ai;

/// <summary>A clock whose timers fire at once, so a retry back-off or other delay costs no real time.</summary>
internal sealed class NoBackOffTimeProvider : TimeProvider
{
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
        base.CreateTimer(callback, state, TimeSpan.Zero, period);
}
