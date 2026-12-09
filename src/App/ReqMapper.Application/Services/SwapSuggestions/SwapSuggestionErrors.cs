using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.SwapSuggestions;

/// <summary>Every named failure of the swap-suggestion use case. Run, layer and status failures reuse the planning errors.</summary>
public static class SwapSuggestionErrors
{
    public const string MessageProperty = "Message";
    public const string EarlierTurnsProperty = "EarlierTurns";

    public static ResultError MessageTooLong(int maxCharacters) => new(
        "SwapSuggestions.MessageTooLong",
        $"A message can have at most {maxCharacters} characters.",
        ErrorType.Validation,
        MessageProperty);

    // BadRequest, not Validation: only a non-validation problem carries the `code` the dialog reads to show its limit-reached state.
    public static ResultError TooManyTurns(int maxTurns) => new(
        "SwapSuggestions.TooManyTurns",
        $"A conversation can have at most {maxTurns} messages. Close the dialog and start again.",
        ErrorType.BadRequest);

    public static ResultError EarlierTurnInvalid { get; } = new(
        "SwapSuggestions.EarlierTurnInvalid",
        "An earlier message or suggestion is missing, too long, or has too many suggestions.",
        ErrorType.Validation,
        EarlierTurnsProperty);

    public static ResultError LlmNotConfigured { get; } = new(
        "SwapSuggestions.LlmNotConfigured",
        "Suggesting alternatives needs an AI model, and none is configured. You can still type the swap yourself.",
        ErrorType.Unavailable);

    public static ResultError LlmUnavailable { get; } = new(
        "SwapSuggestions.LlmUnavailable",
        "The AI model did not respond. Try again, or type the swap yourself.",
        ErrorType.Unavailable);

    public static ResultError InvalidModelResponse { get; } = new(
        "SwapSuggestions.InvalidModelResponse",
        "The AI model gave an answer that could not be used. Try again, or type the swap yourself.",
        ErrorType.Unavailable);
}
