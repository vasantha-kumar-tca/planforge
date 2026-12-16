using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Contracts.Models.Progress;
using PlanForge.Domain.Planning;
using PlanForge.Infrastructure.Plans;

namespace PlanForge.Infrastructure.Tests.Plans;

public sealed class CommentaryTextHubTests
{
    private readonly CommentaryTextHub _hub = new();
    private readonly PlanVersionId _version = PlanVersionId.New();

    [Fact]
    public async Task A_watcher_receives_the_text_of_its_version_and_the_stream_stays_open()
    {
        await using ProgressSubscription<CommentaryText> subscription = _hub.Subscribe(_version);
        AgentTextResponse first = Text(1, "Asha knows");
        AgentTextResponse second = Text(1, "Asha knows C#.");

        _hub.Publish(_version, first);
        _hub.Publish(PlanVersionId.New(), Text(1, "another version"));
        _hub.Publish(_version, second);

        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        List<AgentTextResponse> received = [];
        await Should.ThrowAsync<OperationCanceledException>(async () =>
        {
            await foreach (CommentaryText item in subscription.ReadAllAsync(cancellation.Token))
            {
                received.Add(item.Text);
                if (received.Count == 2)
                {
                    await cancellation.CancelAsync();
                }
            }
        });

        received.ShouldBe([first, second]);
    }

    [Fact]
    public void Publishing_for_a_version_nobody_watches_does_nothing()
    {
        Should.NotThrow(() => _hub.Publish(_version, Text(1, "x")));
    }

    private static AgentTextResponse Text(int line, string text) => new(string.Empty, "ResourceMatcher", 1, line, text);
}
