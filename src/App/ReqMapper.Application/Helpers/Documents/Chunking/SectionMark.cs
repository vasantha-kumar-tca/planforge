namespace ReqMapper.Application.Helpers.Documents.Chunking;

/// <summary>Where a section begins in the buffer (a line index) and the location it came from.</summary>
internal sealed record SectionMark(int LineIndex, string? HeadingPath, int? PageNumber, int? SlideNumber);
