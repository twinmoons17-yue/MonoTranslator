using MonoTranslator.Core.Models;

namespace MonoTranslator.Core.Abstractions;

public interface IPresetCatalog
{
    IReadOnlyList<TranslationPreset> BuiltInPresets { get; }
    TranslationPreset? Find(string id);
}
