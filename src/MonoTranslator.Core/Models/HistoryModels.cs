namespace MonoTranslator.Core.Models;

/// <summary>历史记录条目（存 用户主目录 `.monoTranslator` history.json）。</summary>
public sealed record HistoryEntry(
    string Id,
    string SourceText,
    string TranslatedText,
    string SourceLanguage,
    string TargetLanguage,
    string PresetId,
    string ProviderId,
    DateTimeOffset CreatedAt);
