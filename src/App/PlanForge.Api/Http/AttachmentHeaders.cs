using Microsoft.Net.Http.Headers;

namespace PlanForge.Api.Http;

/// <summary>The response headers of a file the browser may only save: a download, never a page.</summary>
internal static class AttachmentHeaders
{
    private const string NoSniff = "nosniff";
    private const string SandboxedNothing = "default-src 'none'; sandbox";
    private const string SameOrigin = "same-origin";
    private const string CrossOriginResourcePolicy = "Cross-Origin-Resource-Policy";

    /// <summary>Only the <c>Content-Disposition</c> header: attachment, with the plain and the RFC 5987 file name.</summary>
    public static void SetContentDisposition(IHeaderDictionary headers, string fileName) =>
        headers[HeaderNames.ContentDisposition] = ContentDisposition(fileName);

    /// <summary>
    /// Everything for a user-supplied file: a download that cannot run as a page (nosniff, sandboxing CSP),
    /// is not cached and is not embeddable by another origin.
    /// </summary>
    public static void SetSafeDownload(IHeaderDictionary headers, string fileName)
    {
        SetContentDisposition(headers, fileName);
        headers[HeaderNames.XContentTypeOptions] = NoSniff;
        headers[HeaderNames.ContentSecurityPolicy] = SandboxedNothing;
        headers[HeaderNames.CacheControl] = "no-store";
        headers[CrossOriginResourcePolicy] = SameOrigin;
    }

    // Both forms, so every client finds the name: the plain one and the RFC 5987 one.
    private static string ContentDisposition(string fileName)
    {
        var disposition = new ContentDispositionHeaderValue("attachment") { FileName = fileName, FileNameStar = fileName };

        return disposition.ToString();
    }
}
