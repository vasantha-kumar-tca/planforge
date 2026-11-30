namespace ReqMapper.Domain.Documents;

/// <summary>Why a document failed, stored with it so the screen can show the reason after a reload.</summary>
/// <param name="Code">Stable identifier such as <c>Documents.TooManyChunks</c>.</param>
/// <param name="Message">Text that can be shown to the user.</param>
public sealed record DocumentFailure(string Code, string Message);
