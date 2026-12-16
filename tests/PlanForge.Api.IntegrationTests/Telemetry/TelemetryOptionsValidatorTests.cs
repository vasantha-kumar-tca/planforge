using Microsoft.Extensions.Options;
using PlanForge.Api.Telemetry;

namespace PlanForge.Api.IntegrationTests.Telemetry;

public sealed class TelemetryOptionsValidatorTests
{
    private readonly TelemetryOptionsValidator _validator = new();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void No_endpoint_is_valid_and_turns_tracing_off(string? endpoint)
    {
        Validate(endpoint).Succeeded.ShouldBeTrue();
        new TelemetryOptions { OtlpEndpoint = endpoint }.Endpoint().ShouldBeNull();
    }

    [Theory]
    [InlineData("http://127.0.0.1:4317")]
    [InlineData("https://collector.example.test:4317")]
    [InlineData("http://aspire-dashboard:18889")]
    public void An_absolute_http_or_https_url_is_valid(string endpoint)
    {
        Validate(endpoint).Succeeded.ShouldBeTrue();
        new TelemetryOptions { OtlpEndpoint = endpoint }.Endpoint().ShouldNotBeNull();
    }

    [Theory]
    [InlineData("not a url")]
    [InlineData("/relative/path")]
    [InlineData("ftp://collector.example.test")]
    [InlineData("127.0.0.1:4317")]
    public void A_value_that_is_not_an_absolute_http_url_fails_startup(string endpoint)
    {
        ValidateOptionsResult result = Validate(endpoint);

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("Telemetry:OtlpEndpoint");
    }

    [Theory]
    [InlineData("http://user:secret@collector.example.test:4317")]
    [InlineData("http://collector.example.test:4317?api-key=secret")]
    public void User_information_and_a_query_string_are_refused_so_no_secret_sits_in_the_setting(string endpoint)
    {
        ValidateOptionsResult result = Validate(endpoint);

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldNotContain("secret");
    }

    private ValidateOptionsResult Validate(string? endpoint) =>
        _validator.Validate(name: null, new TelemetryOptions { OtlpEndpoint = endpoint });
}
