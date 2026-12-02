namespace ReqMapper.Application.Models.Documents;

/// <summary>Why a document failed: a stable code and text for the user.</summary>
public sealed record DocumentFailureResponse(string Code, string Message);
