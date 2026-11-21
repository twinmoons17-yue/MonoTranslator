namespace MonoTranslator.Core.Models;

/// <summary>预设 Agent（翻译模式）。SystemPrompt 是拼接到基础模板后的任务指令。</summary>
public sealed record TranslationPreset(
    string Id,
    string Name,
    string Description,
    string SystemPrompt);
