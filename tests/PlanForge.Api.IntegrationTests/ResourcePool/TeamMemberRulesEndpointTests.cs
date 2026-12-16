using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace PlanForge.Api.IntegrationTests.ResourcePool;

public sealed class TeamMemberRulesEndpointTests(PlanForgeApiFactory factory) : IClassFixture<PlanForgeApiFactory>
{
    [Fact]
    public async Task The_rules_report_hours_limits_and_the_proficiency_scale_under_camel_case_names()
    {
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync(
            new Uri("/api/resource-pool/member-rules", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonElement rules = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        rules.GetProperty("defaultWeeklyCapacityHours").GetDecimal().ShouldBe(40m);
        rules.GetProperty("maximumWeeklyCapacityHours").GetDecimal().ShouldBe(60m);
        rules.GetProperty("maximumWeeklyCapacityDecimalPlaces").GetInt32().ShouldBe(2);
        rules.GetProperty("minimumProficiency").GetInt32().ShouldBe(1);
        rules.GetProperty("maximumProficiency").GetInt32().ShouldBe(5);
        rules.GetProperty("minimumYearsOfExperience").GetInt32().ShouldBe(0);
        rules.GetProperty("maximumYearsOfExperience").GetInt32().ShouldBe(50);
    }
}
