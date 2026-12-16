using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using PlanForge.Api.Http;
using PlanForge.Domain.Results;

namespace PlanForge.Api.IntegrationTests.Http;

public sealed class ResultHttpMappingTests
{
    private static ResultError Validation(string target, string message = "Message.") =>
        new("Test.Code", message, ErrorType.Validation, target);

    private static async Task<(int Status, JsonElement Body)> ExecuteAsync(ProblemHttpResult problem)
    {
        using ServiceProvider services = new ServiceCollection().AddLogging().BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        using var body = new MemoryStream();
        context.Response.Body = body;

        await problem.ExecuteAsync(context);

        body.Position = 0;
        JsonElement json = await JsonSerializer.DeserializeAsync<JsonElement>(
            body, cancellationToken: TestContext.Current.CancellationToken);
        return (context.Response.StatusCode, json);
    }

    [Theory]
    [InlineData("WeeklyCapacityHours", "weeklyCapacityHours")]
    [InlineData("Skills", "skills")]
    [InlineData("Skills[1].Proficiency", "skills[1].proficiency")]
    [InlineData("Skills[12].Name", "skills[12].name")]
    public async Task Validation_targets_become_camel_case_keys_in_every_segment(string target, string expectedKey)
    {
        ProblemHttpResult problem = new[] { Validation(target) }.ToProblem();

        (int status, JsonElement body) = await ExecuteAsync(problem);

        status.ShouldBe(StatusCodes.Status400BadRequest);
        body.GetProperty("errors").EnumerateObject().Select(property => property.Name).ShouldBe([expectedKey]);
    }

    [Fact]
    public async Task Two_errors_on_one_target_give_one_key_with_both_messages_in_order()
    {
        ProblemHttpResult problem = new[]
        {
            Validation("WeeklyCapacityHours", "First."),
            Validation("Name", "Other."),
            Validation("WeeklyCapacityHours", "Second."),
        }.ToProblem();

        (_, JsonElement body) = await ExecuteAsync(problem);

        body.GetProperty("errors").GetProperty("weeklyCapacityHours").EnumerateArray()
            .Select(message => message.GetString()).ShouldBe(["First.", "Second."]);
        body.GetProperty("errors").EnumerateObject().Count().ShouldBe(2);
    }

    [Fact]
    public async Task Not_found_becomes_a_404_problem_with_the_message_as_detail()
    {
        var error = new ResultError("ResourcePool.TeamMemberNotFound", "No team member.", ErrorType.NotFound);

        (int status, JsonElement body) = await ExecuteAsync(new[] { error }.ToProblem());

        status.ShouldBe(StatusCodes.Status404NotFound);
        body.GetProperty("status").GetInt32().ShouldBe(404);
        body.GetProperty("detail").GetString().ShouldBe("No team member.");
        body.TryGetProperty("errors", out _).ShouldBeFalse();
    }

    [Theory]
    [InlineData(ErrorType.NotFound)]
    [InlineData(ErrorType.Conflict)]
    [InlineData(ErrorType.Failure)]
    [InlineData(ErrorType.Unavailable)]
    public async Task Every_non_validation_problem_carries_the_error_code_as_a_top_level_property(ErrorType type)
    {
        var error = new ResultError("Feature.SomeCode", "Message.", type);

        (_, JsonElement body) = await ExecuteAsync(new[] { error }.ToProblem());

        body.GetProperty("code").GetString().ShouldBe("Feature.SomeCode");
        body.TryGetProperty("extensions", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task A_validation_problem_has_no_code()
    {
        (_, JsonElement body) = await ExecuteAsync(new[] { Validation("Name") }.ToProblem());

        body.TryGetProperty("code", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task Unavailable_becomes_a_503_problem_with_the_message_as_detail()
    {
        var error = new ResultError("SkillAliases.LlmNotConfigured", "No model.", ErrorType.Unavailable);

        (int status, JsonElement body) = await ExecuteAsync(new[] { error }.ToProblem());

        status.ShouldBe(StatusCodes.Status503ServiceUnavailable);
        body.GetProperty("status").GetInt32().ShouldBe(503);
        body.GetProperty("detail").GetString().ShouldBe("No model.");
    }

    [Theory]
    [InlineData(ErrorType.Conflict, StatusCodes.Status409Conflict)]
    [InlineData(ErrorType.TooLarge, StatusCodes.Status413PayloadTooLarge)]
    [InlineData(ErrorType.Failure, StatusCodes.Status500InternalServerError)]
    public async Task Other_error_types_map_to_their_status(ErrorType type, int expectedStatus)
    {
        var error = new ResultError("Test.Code", "Message.", type);

        (int status, _) = await ExecuteAsync(new[] { error }.ToProblem());

        status.ShouldBe(expectedStatus);
    }
}
