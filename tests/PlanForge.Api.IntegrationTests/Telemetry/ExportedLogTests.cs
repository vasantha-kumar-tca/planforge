using System.Diagnostics;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PlanForge.Api.IntegrationTests.Planning;
using PlanForge.Api.Telemetry;

namespace PlanForge.Api.IntegrationTests.Telemetry;

/// <summary>What leaves the process as a log record (ADR 0052): Information and up, tied to the trace, with no exception message.</summary>
public sealed class ExportedLogTests(PlanForgeApiFactory factory) : IClassFixture<PlanForgeApiFactory>
{
    private const string ProductCategory = "PlanForge.Tests.Exported";
    private const string SecretText = "the confidential clause of the contract";

    [Fact]
    public void A_product_information_record_is_exported_with_the_active_trace()
    {
        using ExportedTelemetryHost telemetry = new();
        using WebApplicationFactory<Program> host = StartedHost(telemetry);
        using ActivitySource source = new("PlanForge.Tests.Logs");
        using Activity activity = source.StartActivity("test.span") ?? throw new InvalidOperationException("The SDK did not sample the test span.");

        ILogger logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger(ProductCategory);

        ExportedLogStatements.Information(logger);

        ExportedLogEntry entry = telemetry.Logs.Single(log => log.Category == ProductCategory);
        entry.FormattedMessage.ShouldBe(ExportedLogStatements.InformationText);
        entry.TraceId.ShouldBe(activity.TraceId);
    }

    [Fact]
    public void A_product_debug_record_is_not_exported_even_when_configuration_allows_it()
    {
        using ExportedTelemetryHost telemetry = new();
        using WebApplicationFactory<Program> host = StartedHost(telemetry, LogLevelSettings(("Default", "Trace"), ("PlanForge", "Debug")));
        ILogger logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger(ProductCategory);

        ExportedLogStatements.Debug(logger, SecretText);

        telemetry.Logs.ShouldNotContain(log => log.Category == ProductCategory);
    }

    [Theory]
    [InlineData("Microsoft.Tests.Framework")]
    [InlineData("Other.Library.Category")]
    public void An_information_record_of_another_category_is_not_exported_even_when_configuration_allows_it(string category)
    {
        using ExportedTelemetryHost telemetry = new();
        using WebApplicationFactory<Program> host = StartedHost(telemetry, LogLevelSettings(("Default", "Trace"), ("Microsoft", "Trace"), (category, "Trace")));
        ILogger logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger(category);

        ExportedLogStatements.FrameworkInformation(logger);

        telemetry.Logs.ShouldNotContain(log => log.Category == category);
    }

    [Theory]
    [InlineData("Default")]
    [InlineData("PlanForge")]
    [InlineData("PlanForge.Tests")]
    public void A_level_set_for_the_export_provider_in_configuration_is_ignored(string category)
    {
        using ExportedTelemetryHost telemetry = new();
        using WebApplicationFactory<Program> host = StartedHost(telemetry, new Dictionary<string, string?> { [$"Logging:OpenTelemetry:LogLevel:{category}"] = "Debug" });
        ILogger logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger(ProductCategory);

        ExportedLogStatements.Debug(logger, SecretText);

        telemetry.Logs.ShouldNotContain(log => log.Category == ProductCategory);
    }

    [Fact]
    public void A_level_for_the_export_provider_added_by_a_configuration_reload_is_ignored()
    {
        using ExportedTelemetryHost telemetry = new();
        using WebApplicationFactory<Program> host = StartedHost(telemetry);
        var configuration = (IConfigurationRoot)host.Services.GetRequiredService<IConfiguration>();

        configuration["Logging:OpenTelemetry:LogLevel:PlanForge.Tests"] = "Debug";
        ILogger logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger(ProductCategory);
        ExportedLogStatements.Debug(logger, SecretText);
        ExportedLogStatements.Information(logger);

        telemetry.Logs.Where(log => log.Category == ProductCategory).Select(log => log.FormattedMessage)
            .ShouldBe([ExportedLogStatements.InformationText]);
    }

    [Fact]
    public void A_framework_record_is_exported_from_warning_up()
    {
        using ExportedTelemetryHost telemetry = new();
        using WebApplicationFactory<Program> host = StartedHost(telemetry);
        ILogger framework = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Microsoft.Tests.Framework");

        ExportedLogStatements.FrameworkInformation(framework);
        ExportedLogStatements.FrameworkWarning(framework);

        telemetry.Logs.Where(log => log.Category == "Microsoft.Tests.Framework").Select(log => log.FormattedMessage)
            .ShouldBe([ExportedLogStatements.WarningText]);
    }

    [Fact]
    public void An_exception_is_exported_with_its_type_and_stack_trace_and_never_its_message()
    {
        using ExportedTelemetryHost telemetry = new();
        using WebApplicationFactory<Program> host = StartedHost(telemetry);
        ILogger logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger(ProductCategory);

        ExportedLogStatements.Failed(logger, Thrown());

        ExportedLogEntry entry = telemetry.Logs.Single(log => log.Category == ProductCategory);
        entry.Exception.ShouldBeNull();
        entry.Attributes[ExportedLogRecordRedactor.ExceptionTypeAttribute].ShouldBe(typeof(InvalidOperationException).FullName);
        entry.Attributes[ExportedLogRecordRedactor.ExceptionStackTraceAttribute].ShouldBeOfType<string>().ShouldContain(nameof(Thrown));
        entry.Everything.ShouldNotContain(SecretText);
    }

    private static Dictionary<string, string?> LogLevelSettings(params (string Category, string Level)[] levels) =>
        levels.ToDictionary(level => $"Logging:LogLevel:{level.Category}", level => (string?)level.Level);

    private WebApplicationFactory<Program> StartedHost(ExportedTelemetryHost telemetry, IReadOnlyDictionary<string, string?>? settings = null)
    {
        WebApplicationFactory<Program> host = telemetry.Create(factory, new ScenarioLlmNetwork(SampleScenario.Harbourview), settings);
        host.CreateClient().Dispose();

        return host;
    }

    private static InvalidOperationException Thrown()
    {
        try
        {
            throw new InvalidOperationException(SecretText);
        }
        catch (InvalidOperationException exception)
        {
            return exception;
        }
    }
}
