using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Options;
using PlanForge.Api.IntegrationTests.Integrations;

namespace PlanForge.Api.IntegrationTests.Startup;

/// <summary>AC 9: a wrong LLM configuration fails startup with a message that names the setting.</summary>
public sealed class LlmConfigurationStartupTests(PlanForgeApiFactory factory) : IClassFixture<PlanForgeApiFactory>
{
    private static string StartupFailureMessage(WebApplicationFactory<Program> host)
    {
        // Creating the client starts the host, and ValidateOnStart throws while it starts.
        Exception error = Should.Throw<Exception>(() => host.CreateClient());

        return FindValidationFailure(error)?.Message
            ?? throw new InvalidOperationException($"Startup failed, but not with an OptionsValidationException: {error}");
    }

    private static OptionsValidationException? FindValidationFailure(Exception? error) => error switch
    {
        null => null,
        OptionsValidationException validation => validation,
        AggregateException aggregate => aggregate.InnerExceptions.Select(FindValidationFailure).OfType<OptionsValidationException>().FirstOrDefault(),
        _ => FindValidationFailure(error.InnerException),
    };

    [Fact]
    public void A_missing_api_key_stops_the_app_and_names_the_setting_and_the_command_to_set_it()
    {
        Dictionary<string, string?> settings = LlmTestHost.ValidSettings();
        settings.Remove("Llm:Endpoints:Primary:ApiKey");
        using WebApplicationFactory<Program> host = LlmTestHost.With(factory, settings);

        string message = StartupFailureMessage(host);

        message.ShouldContain("Llm:Endpoints:Primary:ApiKey is required, because a profile in a chain uses endpoint 'Primary'. Set it with dotnet user-secrets set");
        message.ShouldNotContain(LlmTestHost.SecondaryKey);
    }

    [Fact]
    public void A_missing_base_url_stops_the_app_and_names_the_setting()
    {
        Dictionary<string, string?> settings = LlmTestHost.ValidSettings();
        settings.Remove("Llm:Endpoints:Secondary:BaseUrl");
        using WebApplicationFactory<Program> host = LlmTestHost.With(factory, settings);

        StartupFailureMessage(host).ShouldContain("Llm:Endpoints:Secondary:BaseUrl is required.");
    }

    [Fact]
    public void An_agent_naming_an_unknown_profile_stops_the_app_and_names_the_setting()
    {
        Dictionary<string, string?> settings = LlmTestHost.ValidSettings();
        settings["Llm:Agents:RequirementsAnalyst:Model"] = "Missing";
        using WebApplicationFactory<Program> host = LlmTestHost.With(factory, settings);

        StartupFailureMessage(host).ShouldContain("Llm:Agents:RequirementsAnalyst:Model names 'Missing', which is not in Llm:Models");
    }
}
