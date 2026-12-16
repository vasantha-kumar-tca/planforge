namespace PlanForge.Infrastructure.Documents;

/// <summary>
/// One paragraph, shape or style in a part is larger than <c>Ingestion:MaxPackageElementCharacters</c>.
/// Thrown from inside the XML copy and turned into a failed result by <see cref="OpenXmlGuard"/>, the
/// same way as the Open XML library's own bad-file exceptions.
/// </summary>
internal sealed class PackageElementTooLargeException(int maxCharacters)
    : Exception($"An element in the part is larger than {maxCharacters} characters.");
