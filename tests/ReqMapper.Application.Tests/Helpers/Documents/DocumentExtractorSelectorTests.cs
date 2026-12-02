using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Application.Contracts.Services.Documents;
using ReqMapper.Application.Helpers.Documents;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.Helpers.Documents;

public sealed class DocumentExtractorSelectorTests
{
    private static readonly ExtractionCandidate _markdown = new(ContentSignature.Text, ".md", DocumentSource.Uploaded);

    [Fact]
    public void The_first_extractor_that_accepts_the_candidate_is_chosen()
    {
        var first = new FakeDocumentTextExtractor([], accepts: _ => true);
        var second = new FakeDocumentTextExtractor([], accepts: _ => true);
        var selector = new DocumentExtractorSelector([first, second]);

        Result<IDocumentTextExtractor> result = selector.Select(_markdown);

        result.Value.ShouldBeSameAs(first);
    }

    [Fact]
    public void An_extractor_that_declines_is_skipped()
    {
        var declining = new FakeDocumentTextExtractor([], accepts: _ => false);
        var accepting = new FakeDocumentTextExtractor([], accepts: _ => true);
        var selector = new DocumentExtractorSelector([declining, accepting]);

        Result<IDocumentTextExtractor> result = selector.Select(_markdown);

        result.Value.ShouldBeSameAs(accepting);
    }

    [Fact]
    public void When_none_accepts_the_failure_lists_every_accepted_extension_once()
    {
        var text = new FakeDocumentTextExtractor([], accepts: _ => false, acceptedExtensions: [".txt", ".md"]);
        var other = new FakeDocumentTextExtractor([], accepts: _ => false, acceptedExtensions: [".md", ".pdf"]);
        var selector = new DocumentExtractorSelector([text, other]);

        Result<IDocumentTextExtractor> result = selector.Select(_markdown);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("Documents.UnsupportedType");
        error.Message.ShouldContain(".txt, .md or .pdf");
    }

    [Fact]
    public void A_file_named_pdf_that_holds_text_is_offered_with_the_text_signature()
    {
        var extractor = new FakeDocumentTextExtractor([], accepts: candidate => candidate.Signature == ContentSignature.Text);
        var selector = new DocumentExtractorSelector([extractor]);

        Result<IDocumentTextExtractor> result = selector.Select(
            new ExtractionCandidate(ContentSignature.Text, ".pdf", DocumentSource.Uploaded));

        result.IsSuccess.ShouldBeTrue();
        extractor.LastCandidate.ShouldNotBeNull().Extension.ShouldBe(".pdf");
    }

    [Fact]
    public void A_text_file_that_holds_pdf_bytes_is_declined_by_a_text_extractor()
    {
        var textOnly = new FakeDocumentTextExtractor([], accepts: candidate => candidate.Signature == ContentSignature.Text);
        var selector = new DocumentExtractorSelector([textOnly]);

        Result<IDocumentTextExtractor> result = selector.Select(
            new ExtractionCandidate(ContentSignature.Pdf, ".txt", DocumentSource.Uploaded));

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("Documents.UnsupportedType");
    }

    [Fact]
    public void With_no_extractors_registered_the_failure_has_an_empty_list()
    {
        var selector = new DocumentExtractorSelector([]);

        Result<IDocumentTextExtractor> result = selector.Select(_markdown);

        result.IsFailure.ShouldBeTrue();
    }
}
