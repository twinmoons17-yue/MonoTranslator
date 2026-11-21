namespace MonoTranslator.Core.Models;

public enum TranslationUpdateKind { Started, Delta, Completed, Failed }

public sealed record TranslationRequest(
    string Text,
    string SourceLanguage,
    string TargetLanguage,
    string PresetId = "translate",
    string Tone = "formal");

public sealed record TranslationDelta(string Text);

public sealed record TranslationFailure(
    string Code,
    string Message,
    int? HttpStatusCode = null,
    string? ProviderMessage = null,
    bool IsRetryable = false);

public sealed record TranslationAttempt(
    string ProviderId,
    bool Success,
    long ElapsedMilliseconds,
    string? ErrorCode = null);

public sealed record TranslationUpdate(
    TranslationUpdateKind Kind,
    string Text = "",
    string? ProviderId = null,
    string? DetectedSourceLanguage = null,
    TranslationFailure? Failure = null);

public sealed record TranslationOutcome(
    bool Success,
    string Text,
    string SourceLanguage,
    string TargetLanguage,
    string? ProviderId,
    long ElapsedMilliseconds,
    TranslationFailure? Failure,
    IReadOnlyList<TranslationAttempt> Attempts);
