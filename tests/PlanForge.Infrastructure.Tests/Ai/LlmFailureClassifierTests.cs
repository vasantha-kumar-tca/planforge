using System.ClientModel;
using System.ClientModel.Primitives;
using PlanForge.Application.Contracts.Models.Integrations;
using PlanForge.Infrastructure.Ai;

namespace PlanForge.Infrastructure.Tests.Ai;

public sealed class LlmFailureClassifierTests
{
    public static TheoryData<int, LlmProbeFailureKind, bool> Statuses => new()
    {
        { 401, LlmProbeFailureKind.Unauthorized, false },
        { 403, LlmProbeFailureKind.Unauthorized, false },
        { 400, LlmProbeFailureKind.HttpError, false },
        { 404, LlmProbeFailureKind.HttpError, false },
        { 408, LlmProbeFailureKind.HttpError, true },
        { 429, LlmProbeFailureKind.HttpError, true },
        { 500, LlmProbeFailureKind.HttpError, true },
        { 502, LlmProbeFailureKind.HttpError, true },
        { 503, LlmProbeFailureKind.HttpError, true },
        { 504, LlmProbeFailureKind.HttpError, true },
        { 501, LlmProbeFailureKind.HttpError, false },
    };

    [Theory]
    [MemberData(nameof(Statuses))]
    public void An_http_status_maps_to_its_kind_and_is_transient_only_for_the_retryable_codes(
        int status, LlmProbeFailureKind kind, bool transient)
    {
        var exception = new ClientResultException(new FakeResponse(status));

        LlmFailure? failure = LlmFailureClassifier.Classify(exception, CancellationToken.None);

        failure.ShouldNotBeNull();
        failure.Kind.ShouldBe(kind);
        failure.HttpStatusCode.ShouldBe(status);
        failure.IsTransient.ShouldBe(transient);
    }

    [Fact]
    public void A_timeout_or_an_attempt_cancellation_is_a_transient_timeout()
    {
        LlmFailure? timeout = LlmFailureClassifier.Classify(new TimeoutException(), CancellationToken.None);
        LlmFailure? cancelled = LlmFailureClassifier.Classify(new OperationCanceledException(), CancellationToken.None);

        timeout.ShouldNotBeNull();
        timeout.ShouldBe(new LlmFailure(LlmProbeFailureKind.Timeout, null));
        cancelled.ShouldBe(new LlmFailure(LlmProbeFailureKind.Timeout, null));
        timeout.IsTransient.ShouldBeTrue();
    }

    [Fact]
    public void A_transport_error_is_a_transient_connection_failure()
    {
        LlmFailure? direct = LlmFailureClassifier.Classify(new HttpRequestException("down"), CancellationToken.None);
        LlmFailure? wrapped = LlmFailureClassifier.Classify(
            new ClientResultException("down", null, new HttpRequestException("down")), CancellationToken.None);
        LlmFailure? io = LlmFailureClassifier.Classify(
            new ClientResultException("reset", null, new IOException("reset")), CancellationToken.None);

        new[] { direct, wrapped, io }.ShouldAllBe(failure => failure != null && failure.Kind == LlmProbeFailureKind.ConnectionFailed && failure.IsTransient);
    }

    [Fact]
    public void A_wrapped_timeout_without_a_response_is_a_timeout()
    {
        LlmFailure? failure = LlmFailureClassifier.Classify(
            new ClientResultException("slow", null, new TimeoutException()), CancellationToken.None);

        failure.ShouldBe(new LlmFailure(LlmProbeFailureKind.Timeout, null));
    }

    [Fact]
    public void Anything_else_is_unexpected_and_not_transient()
    {
        LlmFailure? plain = LlmFailureClassifier.Classify(new InvalidOperationException("boom"), CancellationToken.None);
        LlmFailure? wrapped = LlmFailureClassifier.Classify(
            new ClientResultException("odd", null, new InvalidOperationException("odd")), CancellationToken.None);

        new[] { plain, wrapped }.ShouldAllBe(failure => failure != null && failure.Kind == LlmProbeFailureKind.Unexpected && !failure.IsTransient);
    }

    [Fact]
    public void An_aggregate_of_retry_attempts_is_classified_by_its_last_attempt()
    {
        var unreachable = new AggregateException(
            new ClientResultException("down", null, new HttpRequestException("down")),
            new HttpRequestException("down"));
        var timedOut = new AggregateException(new TaskCanceledException(), new TaskCanceledException());
        var empty = new AggregateException();

        ClassifyWithoutCaller(unreachable).ShouldBe(new LlmFailure(LlmProbeFailureKind.ConnectionFailed, null));
        ClassifyWithoutCaller(timedOut).ShouldBe(new LlmFailure(LlmProbeFailureKind.Timeout, null));
        ClassifyWithoutCaller(empty).ShouldBe(new LlmFailure(LlmProbeFailureKind.Unexpected, null));
    }

    [Fact]
    public void An_aggregate_ending_in_a_client_error_is_not_transient()
    {
        var aggregate = new AggregateException(new HttpRequestException("down"), new ClientResultException(new FakeResponse(401)));

        LlmFailure? failure = ClassifyWithoutCaller(aggregate);

        failure.ShouldNotBeNull();
        failure.Kind.ShouldBe(LlmProbeFailureKind.Unauthorized);
        failure.IsTransient.ShouldBeFalse();
    }

    [Fact]
    public void A_caller_cancellation_wrapped_in_an_aggregate_is_not_a_failure_of_the_endpoint()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();

        LlmFailure? failure = LlmFailureClassifier.Classify(new AggregateException(new OperationCanceledException(source.Token)), source.Token);

        failure.ShouldBeNull();
    }

    private static LlmFailure? ClassifyWithoutCaller(Exception exception) => LlmFailureClassifier.Classify(exception, CancellationToken.None);

    [Fact]
    public void A_caller_cancellation_is_not_a_failure_of_the_endpoint()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();

        LlmFailure? failure = LlmFailureClassifier.Classify(new OperationCanceledException(source.Token), source.Token);

        failure.ShouldBeNull();
    }

    private sealed class FakeResponse(int status) : PipelineResponse
    {
        private Stream? _content = new MemoryStream();

        public override int Status => status;

        public override string ReasonPhrase => string.Empty;

        public override Stream? ContentStream
        {
            get => _content;
            set => _content = value;
        }

        public override BinaryData Content => BinaryData.Empty;

        protected override PipelineResponseHeaders HeadersCore { get; } = new EmptyHeaders();

        public override BinaryData BufferContent(CancellationToken cancellationToken = default) => BinaryData.Empty;

        public override ValueTask<BinaryData> BufferContentAsync(CancellationToken cancellationToken = default) => new(BinaryData.Empty);

        public override void Dispose()
        {
        }

        private sealed class EmptyHeaders : PipelineResponseHeaders
        {
            public override bool TryGetValue(string name, out string? value)
            {
                value = null;
                return false;
            }

            public override bool TryGetValues(string name, out IEnumerable<string>? values)
            {
                values = null;
                return false;
            }

            public override IEnumerator<KeyValuePair<string, string>> GetEnumerator() => Enumerable.Empty<KeyValuePair<string, string>>().GetEnumerator();
        }
    }
}
