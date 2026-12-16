using System.Net;
using System.Net.Http.Json;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;

namespace PlanForge.Api.IntegrationTests.Projects;

/// <summary>The HTTP calls the project and document tests repeat, so each test reads as its scenario.</summary>
internal static class ProjectApiCalls
{
    public const string ProjectsRoute = "/api/projects";

    private static readonly TimeSpan _streamTimeout = TimeSpan.FromSeconds(60);

    public static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    /// <summary>A string property that must be present: fails the test with a clear message instead of returning null.</summary>
    public static string RequiredString(this JsonElement element, string name) =>
        element.GetProperty(name).GetString().ShouldNotBeNull();

    public static Uri Route(string path) => new(path, UriKind.Relative);

    public static string DocumentsRoute(string projectId) => $"{ProjectsRoute}/{projectId}/documents";

    public static string DocumentRoute(string projectId, string documentId) =>
        $"{DocumentsRoute(projectId)}/{documentId}";

    public static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);

    public static async Task<string> CreateProjectAsync(HttpClient client, string name, int weeks = 12)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route(ProjectsRoute), new { name, durationWeeks = weeks }, Cancellation);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);

        return (await ReadAsync(response)).RequiredString("id");
    }

    public static Task<HttpResponseMessage> UploadAsync(HttpClient client, string projectId, string fileName, byte[] bytes) =>
        UploadAsync(client, projectId, fileName, new ByteArrayContent(bytes));

    public static Task<HttpResponseMessage> UploadAsync(
        HttpClient client, string projectId, string fileName, HttpContent content)
    {
        string route = $"{DocumentsRoute(projectId)}?fileName={Uri.EscapeDataString(fileName)}";
        return client.PostAsync(Route(route), content, Cancellation);
    }

    public static Task<HttpResponseMessage> PasteAsync(HttpClient client, string projectId, string text) =>
        client.PostAsync(Route(DocumentsRoute(projectId)), new StringContent(text, Encoding.UTF8, "text/plain"), Cancellation);

    /// <summary>Uploads a file, expects 202 and returns the document ID.</summary>
    public static async Task<string> UploadAcceptedAsync(HttpClient client, string projectId, string fileName, string text)
    {
        HttpResponseMessage response = await UploadAsync(client, projectId, fileName, Encoding.UTF8.GetBytes(text));
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        return (await ReadAsync(response)).RequiredString("id");
    }

    /// <summary>
    /// Reads the progress stream until the server closes it, which it does after Ready or Failed. The first event is
    /// the saved state, sent once the server is subscribed, so <paramref name="afterFirstEvent"/> is the moment from
    /// which no later event can be missed.
    /// </summary>
    public static async Task<IReadOnlyList<JsonElement>> ReadProgressUntilClosedAsync(
        HttpClient client, string projectId, string documentId, Action? afterFirstEvent = null)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        timeout.CancelAfter(_streamTimeout);
        List<JsonElement> events = [];

        await foreach (JsonElement progress in OpenProgressAsync(client, projectId, documentId, timeout.Token))
        {
            events.Add(progress);
            if (events.Count == 1)
            {
                afterFirstEvent?.Invoke();
            }
        }

        return events;
    }

    /// <summary>Reads the progress stream until an event has the given status, then stops reading.</summary>
    public static async Task ReadProgressUntilStatusAsync(
        HttpClient client, string projectId, string documentId, string status)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        timeout.CancelAfter(_streamTimeout);

        await foreach (JsonElement progress in OpenProgressAsync(client, projectId, documentId, timeout.Token))
        {
            if (progress.GetProperty("status").GetString() == status)
            {
                return;
            }
        }

        throw new InvalidOperationException($"The stream closed before the document reached {status}.");
    }

    private static async IAsyncEnumerable<JsonElement> OpenProgressAsync(
        HttpClient client, string projectId, string documentId,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using Stream stream = await client.GetStreamAsync(
            Route($"{DocumentRoute(projectId, documentId)}/events"), cancellationToken);

        await foreach (SseItem<string> item in SseParser.Create(stream).EnumerateAsync(cancellationToken))
        {
            item.EventType.ShouldBe("progress");
            yield return JsonSerializer.Deserialize<JsonElement>(item.Data);
        }
    }
}
