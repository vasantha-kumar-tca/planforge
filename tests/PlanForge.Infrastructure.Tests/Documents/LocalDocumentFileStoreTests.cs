using System.Text;
using Microsoft.Extensions.Options;
using PlanForge.Domain.Documents;
using PlanForge.Infrastructure.Documents;
using PlanForge.Infrastructure.Tests.TestData;

namespace PlanForge.Infrastructure.Tests.Documents;

public sealed class LocalDocumentFileStoreTests : IDisposable
{
    private readonly string _contentRoot = Path.Combine(Path.GetTempPath(), $"planforge_files_{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_contentRoot))
        {
            Directory.Delete(_contentRoot, recursive: true);
        }
    }

    [Fact]
    public async Task A_written_file_is_named_by_the_document_id_under_the_data_folder()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        LocalDocumentFileStore store = StoreWith("data");
        var id = DocumentId.New();

        long written = await store.WriteAsync(id, TextStream("# Billing"), ct);

        written.ShouldBe(9);
        File.Exists(Path.Combine(_contentRoot, "data", "documents", id.Value.ToString())).ShouldBeTrue();
    }

    [Fact]
    public async Task A_written_file_is_read_back_unchanged()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        LocalDocumentFileStore store = StoreWith("data");
        var id = DocumentId.New();
        await store.WriteAsync(id, TextStream("Invoices are monthly."), ct);

        await using Stream opened = store.OpenRead(id);
        using var reader = new StreamReader(opened, Encoding.UTF8);

        (await reader.ReadToEndAsync(ct)).ShouldBe("Invoices are monthly.");
    }

    [Fact]
    public async Task Writing_again_replaces_the_file()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        LocalDocumentFileStore store = StoreWith("data");
        var id = DocumentId.New();
        await store.WriteAsync(id, TextStream("a much longer first version"), ct);

        long written = await store.WriteAsync(id, TextStream("short"), ct);

        written.ShouldBe(5);
    }

    [Fact]
    public async Task A_file_can_be_deleted_while_it_is_open_for_reading()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        LocalDocumentFileStore store = StoreWith("data");
        var id = DocumentId.New();
        await store.WriteAsync(id, TextStream("text"), ct);

        await using Stream opened = store.OpenRead(id);
        await store.DeleteAsync(id, ct);

        File.Exists(Path.Combine(_contentRoot, "data", "documents", id.Value.ToString())).ShouldBeFalse();
    }

    [Fact]
    public async Task Deleting_a_file_in_a_folder_that_was_never_created_is_fine()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        LocalDocumentFileStore store = StoreWith("never-created");

        await store.DeleteAsync(DocumentId.New(), ct);

        Directory.Exists(Path.Combine(_contentRoot, "never-created")).ShouldBeFalse();
    }

    [Fact]
    public async Task An_absolute_data_folder_is_used_as_it_is()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string absolute = Path.Combine(_contentRoot, "elsewhere");
        LocalDocumentFileStore store = StoreWith(absolute);
        var id = DocumentId.New();

        await store.WriteAsync(id, TextStream("x"), ct);

        File.Exists(Path.Combine(absolute, "documents", id.Value.ToString())).ShouldBeTrue();
    }

    [Fact]
    public async Task TryOpenRead_returns_the_stored_content()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        LocalDocumentFileStore store = StoreWith("data");
        var id = DocumentId.New();
        await store.WriteAsync(id, TextStream("text"), ct);

        await using Stream? opened = store.TryOpenRead(id);

        opened.ShouldNotBeNull();
        using var reader = new StreamReader(opened);
        (await reader.ReadToEndAsync(ct)).ShouldBe("text");
    }

    [Fact]
    public void TryOpenRead_returns_null_when_the_data_folder_was_never_created()
    {
        LocalDocumentFileStore store = StoreWith("never-created");

        store.TryOpenRead(DocumentId.New()).ShouldBeNull();
    }

    [Fact]
    public async Task TryOpenRead_returns_null_when_the_file_was_deleted()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        LocalDocumentFileStore store = StoreWith("data");
        var id = DocumentId.New();
        await store.WriteAsync(id, TextStream("text"), ct);
        await store.DeleteAsync(id, ct);

        store.TryOpenRead(id).ShouldBeNull();
    }

    [Fact]
    public async Task A_file_can_be_deleted_while_TryOpenRead_has_it_open()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        LocalDocumentFileStore store = StoreWith("data");
        var id = DocumentId.New();
        await store.WriteAsync(id, TextStream("text"), ct);

        await using Stream? opened = store.TryOpenRead(id);
        await store.DeleteAsync(id, ct);

        opened.ShouldNotBeNull();
        File.Exists(Path.Combine(_contentRoot, "data", "documents", id.Value.ToString())).ShouldBeFalse();
    }

    private LocalDocumentFileStore StoreWith(string dataFolder) =>
        new(Options.Create(new IngestionOptions { DataFolder = dataFolder }), IngestionData.HostAt(_contentRoot));

    private static MemoryStream TextStream(string text) => new(Encoding.UTF8.GetBytes(text));
}
