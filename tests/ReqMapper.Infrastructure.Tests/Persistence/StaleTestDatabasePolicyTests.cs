using ReqMapper.Testing.Database;

namespace ReqMapper.Infrastructure.Tests.Persistence;

public sealed class StaleTestDatabasePolicyTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    public static TheoryData<string> ProtectedNames => new()
    {
        "reqmapper", "reqmapper_demo", "litellm", "postgres", "template1", "reqmapper_tests_x",
    };

    public static TheoryData<string> MalformedNames => new()
    {
        "reqmapper_test_",
        "reqmapper_test_20261210060000",
        "reqmapper_test_20261210060000_abc",
        "reqmapper_test_20261210060000-abcdef12",
        "reqmapper_test_20261210060000_ABCDEF12",
        "reqmapper_test_2026121006000x_abcdef12",
        "reqmapper_test_20261340060000_abcdef12",
        "reqmapper_test_abcdef12345",
        "reqmapper_test_abcdef1234567",
        "reqmapper_test_ABCDEF123456",
    };

    [Fact]
    public void A_new_name_carries_the_time_and_is_not_stale_when_fresh()
    {
        string name = StaleTestDatabasePolicy.NewName(_now);

        name.ShouldStartWith("reqmapper_test_20261210120000_");
        name.Length.ShouldBeLessThanOrEqualTo(63);
        StaleTestDatabasePolicy.IsStale(name, _now, activeConnections: 0).ShouldBeFalse();
    }

    [Fact]
    public void A_new_name_older_than_the_threshold_and_idle_is_stale()
    {
        string name = StaleTestDatabasePolicy.NewName(_now - StaleTestDatabasePolicy.MinimumAge - TimeSpan.FromSeconds(1));

        StaleTestDatabasePolicy.IsStale(name, _now, activeConnections: 0).ShouldBeTrue();
    }

    [Fact]
    public void A_new_name_exactly_at_the_threshold_is_not_stale()
    {
        string name = StaleTestDatabasePolicy.NewName(_now - StaleTestDatabasePolicy.MinimumAge);

        StaleTestDatabasePolicy.IsStale(name, _now, activeConnections: 0).ShouldBeFalse();
    }

    [Fact]
    public void A_new_name_just_inside_the_threshold_is_not_stale()
    {
        string name = StaleTestDatabasePolicy.NewName(_now - StaleTestDatabasePolicy.MinimumAge + TimeSpan.FromSeconds(1));

        StaleTestDatabasePolicy.IsStale(name, _now, activeConnections: 0).ShouldBeFalse();
    }

    [Fact]
    public void A_name_dated_in_the_future_is_not_stale()
    {
        string name = StaleTestDatabasePolicy.NewName(_now.AddHours(5));

        StaleTestDatabasePolicy.IsStale(name, _now, activeConnections: 0).ShouldBeFalse();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    public void An_old_new_name_with_active_connections_is_never_stale(int activeConnections)
    {
        string name = StaleTestDatabasePolicy.NewName(_now.AddDays(-3));

        StaleTestDatabasePolicy.IsStale(name, _now, activeConnections).ShouldBeFalse();
    }

    [Fact]
    public void An_old_format_name_without_connections_is_stale()
    {
        StaleTestDatabasePolicy.IsStale("reqmapper_test_0123456789ab", _now, activeConnections: 0).ShouldBeTrue();
    }

    [Fact]
    public void An_old_format_name_with_active_connections_is_not_stale()
    {
        StaleTestDatabasePolicy.IsStale("reqmapper_test_0123456789ab", _now, activeConnections: 1).ShouldBeFalse();
    }

    [Theory]
    [MemberData(nameof(ProtectedNames))]
    public void Other_databases_are_never_stale(string name)
    {
        StaleTestDatabasePolicy.IsStale(name, _now, activeConnections: 0).ShouldBeFalse();
    }

    [Theory]
    [MemberData(nameof(MalformedNames))]
    public void Names_with_the_prefix_but_a_malformed_rest_are_never_stale(string name)
    {
        StaleTestDatabasePolicy.IsStale(name, _now, activeConnections: 0).ShouldBeFalse();
    }
}
