using ReqMapper.Application.Contracts.Models.Documents;

namespace ReqMapper.Application.Models.Documents;

internal static class DocumentPreviewMappings
{
    public static WordPreviewResponse ToResponse(this WordPreview preview) =>
        new([.. preview.Blocks.Select(ToResponse)], preview.IsTruncated);

    private static WordBlockResponse ToResponse(WordBlock block) =>
        new(block.Kind.ToString(), block.Text, block.Level, block.Ordered, block.HasHeaderRow, block.Rows);
}
