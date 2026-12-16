using PlanForge.Domain.Documents;

namespace PlanForge.Domain.Tests.Documents;

public sealed class DocumentIdTests
{
    [Fact]
    public void An_empty_guid_is_not_a_document_id()
    {
        Should.Throw<ArgumentException>(() => new DocumentId(Guid.Empty));
    }

    [Fact]
    public void A_new_id_is_not_empty_and_differs_each_time()
    {
        DocumentId first = DocumentId.New();

        first.Value.ShouldNotBe(Guid.Empty);
        first.ShouldNotBe(DocumentId.New());
    }
}
