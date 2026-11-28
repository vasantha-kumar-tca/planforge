using Microsoft.Extensions.Options;
using ReqMapper.Infrastructure.Persistence;

namespace ReqMapper.Infrastructure.Tests.Persistence;

public sealed class PersistenceOptionsValidatorTests
{
    private const string Setting = "Persistence:ConnectionString";
    private const string Password = "s3cret-pass-word";

    private readonly PersistenceOptionsValidator _validator = new();

    [Fact]
    public void A_connection_string_with_host_and_database_is_accepted()
    {
        ValidateOptionsResult result = Validate("Host=127.0.0.1;Port=5432;Database=reqmapper;Username=reqmapper;Password=x");

        result.Succeeded.ShouldBeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_missing_connection_string_is_rejected_and_the_message_names_the_setting_and_where_to_set_it(string connectionString)
    {
        ValidateOptionsResult result = Validate(connectionString);

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain(Setting);
        result.FailureMessage.ShouldContain("user-secrets");
        result.FailureMessage.ShouldContain("Persistence__ConnectionString");
    }

    [Fact]
    public void A_string_that_is_not_a_connection_string_is_rejected_without_echoing_it()
    {
        ValidateOptionsResult result = Validate($"this is not a connection string {Password}");

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain(Setting);
        result.FailureMessage.ShouldNotContain(Password);
    }

    [Fact]
    public void A_connection_string_with_an_unparsable_value_is_rejected_without_echoing_it()
    {
        ValidateOptionsResult result = Validate($"Host=localhost;Database=reqmapper;Port=not-a-port;Password={Password}");

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain(Setting);
        result.FailureMessage.ShouldNotContain(Password);
    }

    [Fact]
    public void A_connection_string_without_a_host_is_rejected()
    {
        ValidateOptionsResult result = Validate($"Database=reqmapper;Username=reqmapper;Password={Password}");

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain($"{Setting} must name a Host.");
        result.FailureMessage.ShouldNotContain(Password);
    }

    [Fact]
    public void A_connection_string_without_a_database_is_rejected()
    {
        ValidateOptionsResult result = Validate($"Host=127.0.0.1;Username=reqmapper;Password={Password}");

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain($"{Setting} must name a Database.");
        result.FailureMessage.ShouldNotContain(Password);
    }

    [Fact]
    public void Seeding_is_off_unless_it_is_switched_on()
    {
        new PersistenceOptions().SeedSampleTeam.ShouldBeFalse();
    }

    private ValidateOptionsResult Validate(string connectionString) =>
        _validator.Validate(name: null, new PersistenceOptions { ConnectionString = connectionString });
}
