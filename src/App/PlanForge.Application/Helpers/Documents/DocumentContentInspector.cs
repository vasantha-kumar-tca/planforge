using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Helpers.Documents;

/// <summary>
/// The <c>Checking</c> stage: finds out what a file really is, whatever its name says, and refuses
/// what no extractor can read safely. Old Office files (OLE) fail here. A ZIP file is opened by
/// <see cref="OfficePackageInspector"/>, which enforces <see cref="PackageLimits"/> before any
/// third-party reader sees the file.
/// </summary>
public sealed class DocumentContentInspector(PackageLimits limits)
{
    /// <param name="content">A seekable stream over the whole file. Left open.</param>
    /// <param name="cancellationToken">Stops the inspection.</param>
    public async Task<Result<ContentSignature>> InspectAsync(Stream content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        byte[] window = new byte[ContentSniffer.WindowSize];
        int read = await content.ReadAtLeastAsync(window, window.Length, throwOnEndOfStream: false, cancellationToken);
        ContentSignature signature = ContentSniffer.Identify(window.AsSpan(0, read));

        return signature switch
        {
            ContentSignature.OleCompound => Result.Failure<ContentSignature>(DocumentErrors.LegacyOfficeFile),
            ContentSignature.ZipPackage => OfficePackageInspector.Inspect(content, limits, cancellationToken),
            _ => Result.Success(signature),
        };
    }
}
