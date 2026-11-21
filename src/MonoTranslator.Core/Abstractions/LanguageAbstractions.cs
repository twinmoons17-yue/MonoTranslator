namespace MonoTranslator.Core.Abstractions;

public sealed record LanguageOption(string Code, string DisplayName);

public interface ILanguageCatalog
{
    IReadOnlyList<LanguageOption> SourceLanguages { get; }
    IReadOnlyList<LanguageOption> TargetLanguages { get; }
    LanguageOption? Find(string code);
}
