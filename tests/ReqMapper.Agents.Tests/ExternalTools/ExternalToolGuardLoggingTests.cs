using Microsoft.Extensions.Logging;
using ReqMapper.Agents.Tests.TestDoubles;

namespace ReqMapper.Agents.Tests.ExternalTools;

public sealed class ExternalToolGuardLoggingTests
{
    private const string ModelWrittenUrl = "https://evil.example/model-wrote-this";

    [Fact]
    public async Task A_refusal_at_warning_names_the_category_and_never_the_model_written_url()
    {
        CapturingLogger<ExternalToolGuardLoggingTests> logger = new();
        GuardedTool tool = GuardedTool.Replying("ok", logger: logger);

        await tool.CallAsync(ModelWrittenUrl, TestContext.Current.CancellationToken);

        logger.Entries.Where(entry => entry.Level >= LogLevel.Information)
            .ShouldAllBe(entry => !entry.Message.Contains("evil.example", StringComparison.Ordinal));
        logger.Entries.ShouldContain(entry => entry.Level == LogLevel.Warning && entry.Message.Contains("was refused", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_refusal_keeps_its_detail_at_debug()
    {
        CapturingLogger<ExternalToolGuardLoggingTests> logger = new();
        GuardedTool tool = GuardedTool.Replying("ok", logger: logger);

        await tool.CallAsync(ModelWrittenUrl, TestContext.Current.CancellationToken);

        logger.Entries.ShouldContain(entry => entry.Level == LogLevel.Debug && entry.Message.Contains("refusal detail", StringComparison.Ordinal));
    }
}
