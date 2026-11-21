using MonoTranslator.Core.Abstractions;
using MonoTranslator.Core.Models;

namespace MonoTranslator.Core.Translation;

/// <summary>内置预设 Agent（翻译模式）。</summary>
public sealed class PresetCatalog : IPresetCatalog
{
    public static PresetCatalog Default { get; } = new();

    private static readonly TranslationPreset[] Presets =
    [
        new(
            "translate",
            "直译",
            "忠实准确地翻译，贴近原句结构与信息量",
            "忠实、准确地翻译为【{targetLanguageName}】，尽量贴近原句结构与信息量，不增删内容。"),
        new(
            "polish",
            "润色",
            "先理解再把表达写得更自然专业",
            "先理解原文含义，再用【{targetLanguageName}】表达出更自然、流畅、专业的版本；不改变事实与信息量。"),
        new(
            "colloquial",
            "口语化",
            "自然简洁的日常口语表达",
            "用【{targetLanguageName}】的口语化表达转述原文，自然、简短、像日常说话。"),
        new(
            "explain",
            "解释",
            "不逐字翻译，用目标语言解释含义与背景",
            "不逐字翻译；用【{targetLanguageName}】简洁解释原文的含义与背景（术语、梗、缩写等）。"),
    ];

    public IReadOnlyList<TranslationPreset> BuiltInPresets => Presets;

    public TranslationPreset? Find(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return Presets[0];
        foreach (var preset in Presets)
        {
            if (preset.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) return preset;
        }

        return null;
    }
}
