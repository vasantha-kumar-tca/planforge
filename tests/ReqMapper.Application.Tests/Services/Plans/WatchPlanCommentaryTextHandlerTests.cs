using System.Threading.Channels;
using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Contracts.Models.Progress;
using ReqMapper.Application.Contracts.Repositories.Plans;
using ReqMapper.Application.Contracts.Services.Plans;
using ReqMapper.Application.Models.Plans;
using ReqMapper.Application.Services.Plans;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.Services.Plans;

public sealed class WatchPlanCommentaryTextHandlerTests
{
    private readonly IPlanVersionRepository _plans = Substitute.For<IPlanVersionRepository>();
    private readonly ICommentaryTextFeed _feed = Substitute.For<ICommentaryTextFeed>();
    private readonly Channel<CommentaryText> _channel = Channel.CreateUnbounded<CommentaryText>();
    private readonly StoredPlanVersion _stored = PlanVersionBuilder.First();
    private int _released;

    public WatchPlanCommentaryTextHandlerTests()
    {
        _plans.FindAsync(_stored.Version.ProjectId, _stored.Version.Id, Arg.Any<CancellationToken>()).Returns(_stored);
        _feed.Subscribe(_stored.Version.Id).Returns(new ProgressSubscription<CommentaryText>(
            _channel.Reader,
            () =>
            {
                _released++;
                return ValueTask.CompletedTask;
            }));
    }

    [Fact]
    public async Task The_stream_gives_the_draft_text_of_the_version_and_releases_the_subscription_when_it_ends()
    {
        AgentTextResponse first = Text(1, "Asha");
        AgentTextResponse second = Text(1, "Asha knows C#.");
        _channel.Writer.TryWrite(new CommentaryText(_stored.Version.Id, first));
        _channel.Writer.TryWrite(new CommentaryText(_stored.Version.Id, second));
        _channel.Writer.Complete();

        Result<IAsyncEnumerable<AgentTextResponse>> result = await HandleAsync(_stored.Version.ProjectId.Value, _stored.Version.Id.Value);
        List<AgentTextResponse> received = await ReadAllAsync(result.Value);

        received.ShouldBe([first, second]);
        _released.ShouldBe(1);
    }

    [Fact]
    public async Task An_unknown_version_gives_VersionNotFound_and_no_subscription()
    {
        Result<IAsyncEnumerable<AgentTextResponse>> result = await HandleAsync(_stored.Version.ProjectId.Value, Guid.NewGuid());

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.VersionNotFound);
        _feed.DidNotReceiveWithAnyArgs().Subscribe(default);
    }

    [Fact]
    public async Task Empty_ids_give_VersionNotFound_without_asking_the_repository()
    {
        Result<IAsyncEnumerable<AgentTextResponse>> result = await HandleAsync(Guid.Empty, Guid.Empty);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.VersionNotFound);
        await _plans.DidNotReceiveWithAnyArgs().FindAsync(default, default, TestContext.Current.CancellationToken);
    }

    private Task<Result<IAsyncEnumerable<AgentTextResponse>>> HandleAsync(Guid projectId, Guid versionId) =>
        new WatchPlanCommentaryTextHandler(_plans, _feed).HandleAsync(
            new WatchPlanCommentaryTextQuery(projectId, versionId), TestContext.Current.CancellationToken);

    private static AgentTextResponse Text(int line, string text) => new(string.Empty, "ResourceMatcher", 1, line, text);

    private static async Task<List<AgentTextResponse>> ReadAllAsync(IAsyncEnumerable<AgentTextResponse> stream)
    {
        List<AgentTextResponse> received = [];
        await foreach (AgentTextResponse item in stream.WithCancellation(TestContext.Current.CancellationToken))
        {
            received.Add(item);
        }

        return received;
    }
}
